#include <windows.h>
#include <initguid.h>
#include <shlwapi.h>
#include <shobjidl.h>

#include <algorithm>
#include <array>
#include <atomic>
#include <new>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

// This CLSID must match packaging/AppxManifest.xml.
DEFINE_GUID(
    CLSID_Shrink2PostExplorerCommand,
    0x66d9879d,
    0x8547,
    0x4f26,
    0x9a,
    0xe0,
    0x14,
    0x64,
    0xeb,
    0xb3,
    0xf7,
    0x3f);

namespace
{
HMODULE moduleHandle = nullptr;
std::atomic<long> objectCount = 0;

enum class CommandKind
{
    Root,
    Discord,
    X,
    Bluesky,
    Square,
    Shorts,
    Separator,
    Options,
};

constexpr std::array<std::wstring_view, 7> VideoExtensions = {
    L".mp4",
    L".mov",
    L".mkv",
    L".webm",
    L".avi",
    L".m4v",
    L".wmv",
};

bool ReadBooleanSetting(const wchar_t* valueName)
{
    DWORD value = 0;
    DWORD valueSize = sizeof(value);
    const LSTATUS status = RegGetValueW(
        HKEY_CURRENT_USER,
        L"Software\\komm64\\Shrink2Post",
        valueName,
        RRF_RT_REG_DWORD,
        nullptr,
        &value,
        &valueSize);
    return status == ERROR_SUCCESS && value != 0;
}

bool HasXPremium()
{
    return ReadBooleanSetting(L"XPremium");
}

bool UsesDiscord10MbFallback()
{
    return ReadBooleanSetting(L"Discord10MB");
}

std::vector<CommandKind> BuildChildCommands()
{
    std::vector<CommandKind> commands;
    commands.reserve(7);
    commands.push_back(CommandKind::Discord);
    commands.push_back(CommandKind::X);
    commands.push_back(CommandKind::Bluesky);
    commands.push_back(CommandKind::Square);
    commands.push_back(CommandKind::Shorts);
    commands.push_back(CommandKind::Separator);
    commands.push_back(CommandKind::Options);
    return commands;
}

std::wstring ModuleDirectory()
{
    std::array<wchar_t, 32768> path{};
    const DWORD length = GetModuleFileNameW(
        moduleHandle,
        path.data(),
        static_cast<DWORD>(path.size()));
    if (length == 0 || length == static_cast<DWORD>(path.size()))
    {
        return {};
    }

    if (!PathRemoveFileSpecW(path.data()))
    {
        return {};
    }

    return path.data();
}

std::wstring ApplicationPath()
{
    std::wstring directory = ModuleDirectory();
    if (directory.empty())
    {
        return {};
    }

    directory += L"\\Shrink2Post.exe";
    return directory;
}

HRESULT DuplicateString(const std::wstring_view value, PWSTR* output)
{
    if (output == nullptr)
    {
        return E_POINTER;
    }

    return SHStrDupW(std::wstring(value).c_str(), output);
}

bool IsSupportedVideoPath(const std::wstring_view path)
{
    const size_t dot = path.find_last_of(L'.');
    if (dot == std::wstring_view::npos)
    {
        return false;
    }

    const std::wstring_view extension = path.substr(dot);
    for (const std::wstring_view supported : VideoExtensions)
    {
        if (CompareStringOrdinal(
                extension.data(),
                static_cast<int>(extension.size()),
                supported.data(),
                static_cast<int>(supported.size()),
                TRUE) == CSTR_EQUAL)
        {
            return true;
        }
    }

    return false;
}

HRESULT GetSingleSelectedPath(
    IShellItemArray* items,
    std::wstring& selectedPath)
{
    selectedPath.clear();
    if (items == nullptr)
    {
        return E_INVALIDARG;
    }

    DWORD count = 0;
    HRESULT result = items->GetCount(&count);
    if (FAILED(result) || count != 1)
    {
        return FAILED(result) ? result : E_INVALIDARG;
    }

    IShellItem* item = nullptr;
    result = items->GetItemAt(0, &item);
    if (FAILED(result))
    {
        return result;
    }

    PWSTR path = nullptr;
    result = item->GetDisplayName(SIGDN_FILESYSPATH, &path);
    item->Release();
    if (FAILED(result))
    {
        return result;
    }

    selectedPath = path;
    CoTaskMemFree(path);
    return S_OK;
}

HRESULT LaunchApplication(
    const std::wstring_view arguments)
{
    const std::wstring executable = ApplicationPath();
    if (executable.empty() || GetFileAttributesW(executable.c_str()) == INVALID_FILE_ATTRIBUTES)
    {
        return HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND);
    }

    std::wstring commandLine = L"\"";
    commandLine += executable;
    commandLine += L"\" ";
    commandLine += arguments;

    STARTUPINFOW startupInfo{
        .cb = sizeof(STARTUPINFOW),
    };
    PROCESS_INFORMATION processInfo{};
    if (!CreateProcessW(
            executable.c_str(),
            commandLine.data(),
            nullptr,
            nullptr,
            FALSE,
            0,
            nullptr,
            ModuleDirectory().c_str(),
            &startupInfo,
            &processInfo))
    {
        return HRESULT_FROM_WIN32(GetLastError());
    }

    CloseHandle(processInfo.hThread);
    CloseHandle(processInfo.hProcess);

    return S_OK;
}

HRESULT LaunchPreset(
    IShellItemArray* items,
    const std::wstring_view preset)
{
    std::wstring selectedPath;
    const HRESULT result = GetSingleSelectedPath(items, selectedPath);
    if (FAILED(result) || !IsSupportedVideoPath(selectedPath))
    {
        return FAILED(result) ? result : E_INVALIDARG;
    }

    std::wstring arguments = L"--quick ";
    arguments += preset;
    arguments += L" \"";
    arguments += selectedPath;
    arguments += L"\"";
    return LaunchApplication(arguments);
}

class ExplorerCommand final : public IExplorerCommand
{
public:
    explicit ExplorerCommand(const CommandKind kind)
        : kind_(kind)
    {
        ++objectCount;
    }

    HRESULT STDMETHODCALLTYPE QueryInterface(
        REFIID interfaceId,
        void** object) override
    {
        if (object == nullptr)
        {
            return E_POINTER;
        }

        *object = nullptr;
        if (interfaceId == IID_IUnknown || interfaceId == IID_IExplorerCommand)
        {
            *object = static_cast<IExplorerCommand*>(this);
            AddRef();
            return S_OK;
        }

        return E_NOINTERFACE;
    }

    ULONG STDMETHODCALLTYPE AddRef() override
    {
        return ++referenceCount_;
    }

    ULONG STDMETHODCALLTYPE Release() override
    {
        const ULONG remaining = --referenceCount_;
        if (remaining == 0)
        {
            delete this;
        }
        return remaining;
    }

    HRESULT STDMETHODCALLTYPE GetTitle(
        IShellItemArray*,
        PWSTR* name) override
    {
        switch (kind_)
        {
        case CommandKind::Root:
            return DuplicateString(L"Shrink2Post", name);
        case CommandKind::Discord:
            return DuplicateString(
                UsesDiscord10MbFallback()
                    ? L"Discord — under 10 MB"
                    : L"Discord — under 20 MB",
                name);
        case CommandKind::X:
            return DuplicateString(
                HasXPremium()
                    ? L"X — Premium, post-ready"
                    : L"X — under 512 MB",
                name);
        case CommandKind::Bluesky:
            return DuplicateString(L"Bluesky — under 300 MB", name);
        case CommandKind::Square:
            return DuplicateString(L"Square — 1:1 blurred background", name);
        case CommandKind::Shorts:
            return DuplicateString(L"Shorts — 9:16 blurred background", name);
        case CommandKind::Options:
            return DuplicateString(L"Options…", name);
        case CommandKind::Separator:
            if (name != nullptr)
            {
                *name = nullptr;
            }
            return S_OK;
        }

        return E_UNEXPECTED;
    }

    HRESULT STDMETHODCALLTYPE GetIcon(
        IShellItemArray*,
        PWSTR* icon) override
    {
        if (icon == nullptr)
        {
            return E_POINTER;
        }

        *icon = nullptr;
        if (kind_ != CommandKind::Root)
        {
            return E_NOTIMPL;
        }

        const std::wstring executable = ApplicationPath();
        return executable.empty()
            ? E_FAIL
            : SHStrDupW(executable.c_str(), icon);
    }

    HRESULT STDMETHODCALLTYPE GetToolTip(
        IShellItemArray*,
        PWSTR* toolTip) override
    {
        if (toolTip != nullptr)
        {
            *toolTip = nullptr;
        }
        return E_NOTIMPL;
    }

    HRESULT STDMETHODCALLTYPE GetCanonicalName(
        GUID* commandName) override
    {
        if (commandName == nullptr)
        {
            return E_POINTER;
        }

        *commandName = GUID{};
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE GetState(
        IShellItemArray* items,
        BOOL,
        EXPCMDSTATE* state) override
    {
        if (state == nullptr)
        {
            return E_POINTER;
        }

        *state = ECS_ENABLED;
        if (kind_ != CommandKind::Root)
        {
            return S_OK;
        }

        DWORD count = 0;
        *state = items != nullptr
                && SUCCEEDED(items->GetCount(&count))
                && count == 1
            ? ECS_ENABLED
            : ECS_HIDDEN;
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE Invoke(
        IShellItemArray* items,
        IBindCtx*) override
    {
        switch (kind_)
        {
        case CommandKind::Discord:
            return LaunchPreset(items, L"discord-10mb");
        case CommandKind::X:
            return LaunchPreset(items, L"x");
        case CommandKind::Bluesky:
            return LaunchPreset(items, L"bluesky-300mb");
        case CommandKind::Square:
            return LaunchPreset(items, L"square-blur");
        case CommandKind::Shorts:
            return LaunchPreset(items, L"vertical-blur");
        case CommandKind::Options:
            return LaunchApplication(L"--options");
        case CommandKind::Root:
        case CommandKind::Separator:
            return E_NOTIMPL;
        }

        return E_UNEXPECTED;
    }

    HRESULT STDMETHODCALLTYPE GetFlags(
        EXPCMDFLAGS* flags) override
    {
        if (flags == nullptr)
        {
            return E_POINTER;
        }

        switch (kind_)
        {
        case CommandKind::Root:
            *flags = ECF_HASSUBCOMMANDS;
            break;
        case CommandKind::Separator:
            *flags = ECF_ISSEPARATOR;
            break;
        default:
            *flags = ECF_DEFAULT;
            break;
        }
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE EnumSubCommands(
        IEnumExplorerCommand** commands) override;

private:
    ~ExplorerCommand()
    {
        --objectCount;
    }

    std::atomic<ULONG> referenceCount_ = 1;
    CommandKind kind_;
};

class ExplorerCommandEnumerator final : public IEnumExplorerCommand
{
public:
    ExplorerCommandEnumerator()
        : commands_(BuildChildCommands())
    {
        ++objectCount;
    }

    ExplorerCommandEnumerator(
        std::vector<CommandKind> commands,
        const size_t index)
        : commands_(std::move(commands)),
          index_(index)
    {
        ++objectCount;
    }

    HRESULT STDMETHODCALLTYPE QueryInterface(
        REFIID interfaceId,
        void** object) override
    {
        if (object == nullptr)
        {
            return E_POINTER;
        }

        *object = nullptr;
        if (interfaceId == IID_IUnknown
            || interfaceId == IID_IEnumExplorerCommand)
        {
            *object = static_cast<IEnumExplorerCommand*>(this);
            AddRef();
            return S_OK;
        }

        return E_NOINTERFACE;
    }

    ULONG STDMETHODCALLTYPE AddRef() override
    {
        return ++referenceCount_;
    }

    ULONG STDMETHODCALLTYPE Release() override
    {
        const ULONG remaining = --referenceCount_;
        if (remaining == 0)
        {
            delete this;
        }
        return remaining;
    }

    HRESULT STDMETHODCALLTYPE Next(
        ULONG requested,
        IExplorerCommand** commands,
        ULONG* fetched) override
    {
        if (commands == nullptr || (requested != 1 && fetched == nullptr))
        {
            return E_POINTER;
        }

        ULONG count = 0;
        while (count < requested && index_ < commands_.size())
        {
            ExplorerCommand* command = new (std::nothrow)
                ExplorerCommand(commands_[index_++]);
            if (command == nullptr)
            {
                for (ULONG releaseIndex = 0; releaseIndex < count; ++releaseIndex)
                {
                    commands[releaseIndex]->Release();
                }
                if (fetched != nullptr)
                {
                    *fetched = 0;
                }
                return E_OUTOFMEMORY;
            }

            commands[count++] = command;
        }

        if (fetched != nullptr)
        {
            *fetched = count;
        }
        return count == requested ? S_OK : S_FALSE;
    }

    HRESULT STDMETHODCALLTYPE Skip(const ULONG count) override
    {
        const size_t remaining = commands_.size() - index_;
        index_ += (std::min)(
            static_cast<size_t>(count),
            remaining);
        return count <= remaining ? S_OK : S_FALSE;
    }

    HRESULT STDMETHODCALLTYPE Reset() override
    {
        index_ = 0;
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE Clone(
        IEnumExplorerCommand** enumerator) override
    {
        if (enumerator == nullptr)
        {
            return E_POINTER;
        }

        *enumerator = new (std::nothrow)
            ExplorerCommandEnumerator(commands_, index_);
        return *enumerator == nullptr ? E_OUTOFMEMORY : S_OK;
    }

private:
    ~ExplorerCommandEnumerator()
    {
        --objectCount;
    }

    std::atomic<ULONG> referenceCount_ = 1;
    std::vector<CommandKind> commands_;
    size_t index_ = 0;
};

HRESULT ExplorerCommand::EnumSubCommands(
    IEnumExplorerCommand** commands)
{
    if (commands == nullptr)
    {
        return E_POINTER;
    }

    *commands = nullptr;
    if (kind_ != CommandKind::Root)
    {
        return E_NOTIMPL;
    }

    *commands = new (std::nothrow) ExplorerCommandEnumerator();
    return *commands == nullptr ? E_OUTOFMEMORY : S_OK;
}

class ExplorerCommandFactory final : public IClassFactory
{
public:
    ExplorerCommandFactory()
    {
        ++objectCount;
    }

    HRESULT STDMETHODCALLTYPE QueryInterface(
        REFIID interfaceId,
        void** object) override
    {
        if (object == nullptr)
        {
            return E_POINTER;
        }

        *object = nullptr;
        if (interfaceId == IID_IUnknown || interfaceId == IID_IClassFactory)
        {
            *object = static_cast<IClassFactory*>(this);
            AddRef();
            return S_OK;
        }

        return E_NOINTERFACE;
    }

    ULONG STDMETHODCALLTYPE AddRef() override
    {
        return ++referenceCount_;
    }

    ULONG STDMETHODCALLTYPE Release() override
    {
        const ULONG remaining = --referenceCount_;
        if (remaining == 0)
        {
            delete this;
        }
        return remaining;
    }

    HRESULT STDMETHODCALLTYPE CreateInstance(
        IUnknown* outer,
        REFIID interfaceId,
        void** object) override
    {
        if (outer != nullptr)
        {
            return CLASS_E_NOAGGREGATION;
        }
        if (object == nullptr)
        {
            return E_POINTER;
        }

        *object = nullptr;
        ExplorerCommand* command = new (std::nothrow)
            ExplorerCommand(CommandKind::Root);
        if (command == nullptr)
        {
            return E_OUTOFMEMORY;
        }

        const HRESULT result = command->QueryInterface(interfaceId, object);
        command->Release();
        return result;
    }

    HRESULT STDMETHODCALLTYPE LockServer(const BOOL lock) override
    {
        objectCount += lock ? 1 : -1;
        return S_OK;
    }

private:
    ~ExplorerCommandFactory()
    {
        --objectCount;
    }

    std::atomic<ULONG> referenceCount_ = 1;
};
}

BOOL APIENTRY DllMain(
    HMODULE module,
    DWORD reason,
    LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        moduleHandle = module;
        DisableThreadLibraryCalls(module);
    }
    return TRUE;
}

STDAPI DllGetClassObject(
    REFCLSID classId,
    REFIID interfaceId,
    void** object)
{
    if (classId != CLSID_Shrink2PostExplorerCommand)
    {
        return CLASS_E_CLASSNOTAVAILABLE;
    }
    if (object == nullptr)
    {
        return E_POINTER;
    }

    *object = nullptr;
    ExplorerCommandFactory* factory = new (std::nothrow)
        ExplorerCommandFactory();
    if (factory == nullptr)
    {
        return E_OUTOFMEMORY;
    }

    const HRESULT result = factory->QueryInterface(interfaceId, object);
    factory->Release();
    return result;
}

STDAPI DllCanUnloadNow()
{
    return objectCount == 0 ? S_OK : S_FALSE;
}
