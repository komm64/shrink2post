#include <windows.h>
#include <shobjidl.h>

#include <iostream>
#include <string_view>

namespace
{
using DllGetClassObjectFunction = HRESULT(__stdcall*)(
    REFCLSID,
    REFIID,
    void**);
using DllCanUnloadNowFunction = HRESULT(__stdcall*)();

constexpr CLSID CommandClsid = {
    0x66d9879d,
    0x8547,
    0x4f26,
    {0x9a, 0xe0, 0x14, 0x64, 0xeb, 0xb3, 0xf7, 0x3f},
};

bool Check(const bool condition, const std::wstring_view message)
{
    if (!condition)
    {
        std::wcerr << message << L'\n';
    }
    return condition;
}
}

int wmain(int argumentCount, wchar_t** arguments)
{
    if (!Check(argumentCount == 2, L"Expected the shell DLL path."))
    {
        return 1;
    }

    const HMODULE module = LoadLibraryW(arguments[1]);
    if (!Check(module != nullptr, L"Could not load the shell DLL."))
    {
        return 1;
    }

    const auto getClassObject = reinterpret_cast<DllGetClassObjectFunction>(
        GetProcAddress(module, "DllGetClassObject"));
    const auto canUnloadNow = reinterpret_cast<DllCanUnloadNowFunction>(
        GetProcAddress(module, "DllCanUnloadNow"));
    if (!Check(
            getClassObject != nullptr && canUnloadNow != nullptr,
            L"Required COM exports are missing."))
    {
        FreeLibrary(module);
        return 1;
    }

    IClassFactory* factory = nullptr;
    HRESULT result = getClassObject(
        CommandClsid,
        IID_IClassFactory,
        reinterpret_cast<void**>(&factory));
    if (!Check(SUCCEEDED(result) && factory != nullptr, L"Could not create the class factory."))
    {
        FreeLibrary(module);
        return 1;
    }

    IExplorerCommand* root = nullptr;
    result = factory->CreateInstance(
        nullptr,
        IID_IExplorerCommand,
        reinterpret_cast<void**>(&root));
    factory->Release();
    if (!Check(SUCCEEDED(result) && root != nullptr, L"Could not create the root command."))
    {
        FreeLibrary(module);
        return 1;
    }

    PWSTR title = nullptr;
    EXPCMDFLAGS flags = ECF_DEFAULT;
    result = root->GetTitle(nullptr, &title);
    const bool titleOk = Check(
        SUCCEEDED(result)
            && title != nullptr
            && std::wstring_view(title) == L"Shrink2Post",
        L"Unexpected root title.");
    CoTaskMemFree(title);
    const bool flagsOk = Check(
        SUCCEEDED(root->GetFlags(&flags))
            && flags == ECF_HASSUBCOMMANDS,
        L"The root command is not a submenu.");

    IEnumExplorerCommand* enumerator = nullptr;
    result = root->EnumSubCommands(&enumerator);
    root->Release();
    if (!Check(SUCCEEDED(result) && enumerator != nullptr, L"Could not enumerate subcommands."))
    {
        FreeLibrary(module);
        return 1;
    }

    ULONG commandCount = 0;
    for (;;)
    {
        IExplorerCommand* command = nullptr;
        ULONG fetched = 0;
        result = enumerator->Next(1, &command, &fetched);
        if (result == S_FALSE)
        {
            break;
        }
        if (!Check(SUCCEEDED(result) && fetched == 1 && command != nullptr, L"Invalid subcommand."))
        {
            enumerator->Release();
            FreeLibrary(module);
            return 1;
        }

        ++commandCount;
        command->Release();
    }
    enumerator->Release();

    const bool unloadOk = Check(
        canUnloadNow() == S_OK,
        L"The shell DLL retained a COM object after all releases.");
    FreeLibrary(module);

    const bool countOk = Check(
        commandCount == 7,
        L"Unexpected subcommand count.");
    return titleOk && flagsOk && countOk && unloadOk ? 0 : 1;
}
