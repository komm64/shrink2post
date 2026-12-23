using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Shrink2Post.Application;
using Shrink2Post.Core;

namespace Shrink2Post.Desktop.Platform;

internal sealed class LinuxShellIntegration : IShellIntegration
{
    private const int SchemaVersion = 4;
    private const string ActionPrefix = "shrink2post-";
    private const string ThunarIdPrefix = "shrink2post-";
    private const string NativeDesktopList =
        "GNOME;KDE;XFCE;X-Cinnamon;MATE;LXDE;LXQt;Pantheon;Unity;";
    private static readonly HashSet<string> NativeDesktopNames =
        new(
            NativeDesktopList.Split(
                ';',
                StringSplitOptions.RemoveEmptyEntries),
            StringComparer.OrdinalIgnoreCase);
    private static readonly string[] VideoExtensions =
    [
        ".mp4",
        ".mov",
        ".mkv",
        ".webm",
        ".avi",
        ".m4v",
    ];
    private static readonly UnixFileMode ExecutableMode =
        UnixFileMode.UserRead
        | UnixFileMode.UserWrite
        | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead
        | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead
        | UnixFileMode.OtherExecute;

    private readonly IAppSettings _settings;
    private readonly string _executablePath;
    private readonly string _dataRoot;
    private readonly string _configRoot;

    public LinuxShellIntegration(
        IAppSettings settings,
        string executablePath)
        : this(
            settings,
            executablePath,
            AppDirectories.GetLocalDataRoot(),
            AppDirectories.GetConfigRoot())
    {
    }

    internal LinuxShellIntegration(
        IAppSettings settings,
        string executablePath,
        string dataRoot,
        string configRoot)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(configRoot);

        _settings = settings;
        _executablePath = Path.GetFullPath(executablePath);
        _dataRoot = Path.GetFullPath(dataRoot);
        _configRoot = Path.GetFullPath(configRoot);
    }

    public bool IsInstalled()
    {
        IntegrationMarker? marker = ReadMarker();
        return marker is not null
            && marker.SchemaVersion == SchemaVersion
            && string.Equals(
                marker.ExecutablePath,
                _executablePath,
                StringComparison.Ordinal)
            && RequiredPaths().All(File.Exists);
    }

    public void Install()
    {
        IReadOnlyList<VideoPreset> presets = VideoPreset.ExplorerPresets(
            _settings.HasXPremium,
            _settings.UseDiscord10MbFallback).ToArray();
        XDocument thunarDocument = BuildThunarDocument(presets);

        WriteDesktopApplication();
        WriteDolphinServiceMenu(
            DolphinServiceMenuPath,
            presets,
            legacyKde: false);
        WriteDolphinServiceMenu(
            LegacyDolphinServiceMenuPath,
            presets,
            legacyKde: true);
        WritePcManFmActions(presets);
        WriteThunarDocument(thunarDocument);
        WritePythonExtensions(presets);
        WriteFileManagerScripts(presets);
        WriteContractorActions(presets);
        WriteMarker();

        _settings.ShellIntegrationEnabled = true;
    }

    public void Uninstall()
    {
        if (File.Exists(ThunarConfigurationPath))
        {
            XDocument thunarDocument = BuildThunarDocument([]);
            WriteThunarDocument(thunarDocument);
        }

        foreach (string directory in PythonExtensionDirectories())
        {
            DeletePythonBytecode(directory);
        }

        foreach (string path in GeneratedPaths())
        {
            DeleteFile(path);
        }

        foreach (string directory in GeneratedDirectories())
        {
            DeleteDirectoryIfEmpty(directory);
        }

        _settings.ShellIntegrationEnabled = false;
    }

    public void PrepareForUpdate()
    {
    }

    public void RestoreAfterUpdate()
    {
        if (_settings.ShellIntegrationEnabled)
        {
            Install();
        }
    }

    public void PrepareForUninstall() => Uninstall();

    public void RefreshCommands()
    {
        if (_settings.ShellIntegrationEnabled)
        {
            Install();
        }
    }

    private string ApplicationsDirectory =>
        Path.Combine(_dataRoot, "applications");

    private string DesktopApplicationPath =>
        Path.Combine(ApplicationsDirectory, "shrink2post.desktop");

    private string DolphinServiceMenuPath =>
        Path.Combine(
            _dataRoot,
            "kio",
            "servicemenus",
            "shrink2post.desktop");

    private string LegacyDolphinServiceMenuPath =>
        Path.Combine(
            _dataRoot,
            "kservices5",
            "ServiceMenus",
            "shrink2post.desktop");

    private string PcManFmActionsDirectory =>
        Path.Combine(_dataRoot, "file-manager", "actions");

    private string PcManFmMenuPath =>
        Path.Combine(PcManFmActionsDirectory, "shrink2post-menu.desktop");

    private string ThunarConfigurationPath =>
        Path.Combine(_configRoot, "Thunar", "uca.xml");

    private string MarkerPath =>
        Path.Combine(_dataRoot, "shrink2post", "shell-integration.json");

    private void WriteDesktopApplication()
    {
        string mimeType = HasNativeDesktopSession()
            ? string.Empty
            : "MimeType=video/mp4;video/quicktime;video/x-matroska;"
                + "video/webm;video/x-msvideo;video/x-m4v;";
        string contents =
            $"""
            [Desktop Entry]
            Type=Application
            Name=Shrink2Post
            Comment=Post-ready video compression
            Exec={DesktopExecutable(_executablePath)} %f
            Icon=shrink2post
            Terminal=false
            Categories=AudioVideo;Utility;
            {mimeType}
            NotShowIn={NativeDesktopList}
            StartupNotify=true
            """;
        WriteTextAtomically(DesktopApplicationPath, contents + "\n");
    }

    private static bool HasNativeDesktopSession()
    {
        string? currentDesktop =
            Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP");
        return currentDesktop?.Split(
                ':',
                StringSplitOptions.RemoveEmptyEntries
                | StringSplitOptions.TrimEntries)
            .Any(NativeDesktopNames.Contains) == true;
    }

    private void WriteDolphinServiceMenu(
        string path,
        IReadOnlyList<VideoPreset> presets,
        bool legacyKde)
    {
        string actionList = string.Join(
            string.Empty,
            presets.Select(preset => $"{DesktopId(preset.Id)};"))
            + "options;";
        var contents = new StringBuilder();
        contents.AppendLine("[Desktop Entry]");
        contents.AppendLine("Type=Service");
        if (legacyKde)
        {
            contents.AppendLine("ServiceTypes=KonqPopupMenu/Plugin;");
        }

        contents.AppendLine("MimeType=video/*;");
        contents.AppendLine("Icon=shrink2post");
        contents.AppendLine("X-KDE-Submenu=Shrink2Post");
        contents.AppendLine("X-KDE-Priority=TopLevel");
        contents.AppendLine($"Actions={actionList}");

        foreach (VideoPreset preset in presets)
        {
            contents.AppendLine();
            contents.AppendLine(
                $"[Desktop Action {DesktopId(preset.Id)}]");
            contents.AppendLine($"Name={DesktopValue(preset.Name)}");
            contents.AppendLine("Icon=shrink2post");
            contents.AppendLine(
                $"Exec={QuickDesktopCommand(preset.Id, "%f")}");
        }

        contents.AppendLine();
        contents.AppendLine("[Desktop Action options]");
        contents.AppendLine("Name=Options…");
        contents.AppendLine("Icon=preferences-system");
        contents.AppendLine(
            $"Exec={DesktopExecutable(_executablePath)} --options");

        WriteTextAtomically(path, contents.ToString());
        MarkExecutable(path);
    }

    private void WritePcManFmActions(IReadOnlyList<VideoPreset> presets)
    {
        foreach (VideoPreset preset in presets)
        {
            string itemId = ActionPrefix + DesktopId(preset.Id);
            string path = Path.Combine(
                PcManFmActionsDirectory,
                itemId + ".desktop");
            string contents =
                $"""
                [Desktop Entry]
                Type=Action
                Name={DesktopValue(preset.Name)}
                Icon=shrink2post
                Profiles=profile-zero;

                [X-Action-Profile profile-zero]
                Name=Default profile
                MimeTypes=video/*;
                SelectionCount==1
                Exec={QuickDesktopCommand(preset.Id, "%f")}
                """;
            WriteTextAtomically(path, contents + "\n");
        }

        string optionsContents =
            $"""
            [Desktop Entry]
            Type=Action
            Name=Options…
            Icon=preferences-system
            Profiles=profile-zero;

            [X-Action-Profile profile-zero]
            Name=Default profile
            MimeTypes=video/*;
            SelectionCount==1
            Exec={DesktopExecutable(_executablePath)} --options
            """;
        WriteTextAtomically(
            Path.Combine(
                PcManFmActionsDirectory,
                ActionPrefix + "options.desktop"),
            optionsContents + "\n");

        string itemList = string.Join(
            string.Empty,
            presets.Select(
                preset => ActionPrefix + DesktopId(preset.Id) + ";"))
            + ActionPrefix
            + "options;";
        string menuContents =
            $"""
            [Desktop Entry]
            Type=Menu
            Name=Shrink2Post
            Tooltip=Shrink2Post
            Icon=shrink2post
            ItemsList={itemList}
            """;
        WriteTextAtomically(PcManFmMenuPath, menuContents + "\n");
    }

    private XDocument BuildThunarDocument(
        IReadOnlyList<VideoPreset> presets)
    {
        XDocument document;
        if (File.Exists(ThunarConfigurationPath))
        {
            try
            {
                document = XDocument.Load(
                    ThunarConfigurationPath,
                    LoadOptions.PreserveWhitespace);
            }
            catch (Exception exception)
                when (exception is InvalidOperationException
                      or IOException
                      or System.Xml.XmlException)
            {
                throw new InvalidOperationException(
                    "Thunar's custom-action file is not valid XML. "
                    + $"Shrink2Post left it unchanged: {ThunarConfigurationPath}",
                    exception);
            }

            if (document.Root?.Name.LocalName != "actions")
            {
                throw new InvalidOperationException(
                    "Thunar's custom-action file has an unexpected root element. "
                    + $"Shrink2Post left it unchanged: {ThunarConfigurationPath}");
            }
        }
        else
        {
            document = new XDocument(
                new XDeclaration("1.0", "UTF-8", null),
                new XElement("actions"));
        }

        XElement root = document.Root!;
        root.Elements()
            .Where(IsShrink2PostThunarAction)
            .Remove();

        foreach (VideoPreset preset in presets)
        {
            root.Add(CreateThunarAction(
                ThunarIdPrefix + DesktopId(preset.Id),
                preset.Name,
                $"Process this video using the {preset.Name} preset",
                $"--quick {ShellArgument(preset.Id)} %f"));
        }

        if (presets.Count > 0)
        {
            root.Add(CreateThunarAction(
                ThunarIdPrefix + "options",
                "Options…",
                "Open Shrink2Post options",
                "--options"));
        }

        return document;
    }

    private XElement CreateThunarAction(
        string uniqueId,
        string name,
        string description,
        string arguments) =>
        new(
            "action",
            new XElement("icon", "shrink2post"),
            new XElement("name", name),
            new XElement("submenu", "Shrink2Post"),
            new XElement("unique-id", uniqueId),
            new XElement(
                "command",
                $"{ShellArgument(_executablePath)} {arguments}"),
            new XElement("description", description),
            new XElement("range", "*"),
            new XElement("patterns", "*"),
            new XElement("video-files"));

    private static bool IsShrink2PostThunarAction(XElement element) =>
        element.Name.LocalName == "action"
        && element.Elements().FirstOrDefault(
                child => child.Name.LocalName == "unique-id")?.Value
            .StartsWith(
                ThunarIdPrefix,
                StringComparison.OrdinalIgnoreCase) == true;

    private void WriteThunarDocument(XDocument document)
    {
        string? directory = Path.GetDirectoryName(ThunarConfigurationPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException(
                "Could not determine Thunar's configuration directory.");
        }

        Directory.CreateDirectory(directory);
        string temporaryPath =
            $"{ThunarConfigurationPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var writerSettings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(
                    encoderShouldEmitUTF8Identifier: false),
                Indent = false,
            };
            using (XmlWriter writer = XmlWriter.Create(
                       temporaryPath,
                       writerSettings))
            {
                document.Save(writer);
            }

            File.Move(
                temporaryPath,
                ThunarConfigurationPath,
                overwrite: true);
        }
        finally
        {
            DeleteFile(temporaryPath);
        }
    }

    private void WritePythonExtensions(
        IReadOnlyList<VideoPreset> presets)
    {
        WritePythonExtension(
            Path.Combine(
                _dataRoot,
                "nautilus-python",
                "extensions",
                "shrink2post.py"),
            "Nautilus",
            presets);
        WritePythonExtension(
            Path.Combine(
                _dataRoot,
                "nemo-python",
                "extensions",
                "shrink2post.py"),
            "Nemo",
            presets);
        WritePythonExtension(
            Path.Combine(
                _dataRoot,
                "caja-python",
                "extensions",
                "shrink2post.py"),
            "Caja",
            presets);
    }

    private void WritePythonExtension(
        string path,
        string apiNamespace,
        IReadOnlyList<VideoPreset> presets)
    {
        string presetValues = string.Join(
            ",\n",
            presets.Select(
                preset =>
                    $"    ({PythonString(preset.Id)}, "
                    + $"{PythonString(preset.Name)})"));
        string extensions = string.Join(
            ", ",
            VideoExtensions.Select(PythonString));
        string contents =
            $$"""
            # Generated by Shrink2Post. Reinstall from Options to update.
            import subprocess
            from urllib.parse import unquote, urlparse

            from gi.repository import GLib, GObject, {{apiNamespace}}

            EXECUTABLE = {{PythonString(_executablePath)}}
            PRESETS = [
            {{presetValues}}
            ]
            VIDEO_EXTENSIONS = ({{extensions}},)


            class Shrink2PostExtension(GObject.GObject, {{apiNamespace}}.MenuProvider):
                def __init__(self):
                    super().__init__()
                    self._processes = set()

                def get_file_items(self, *args):
                    files = args[-1]
                    if len(files) != 1:
                        return []

                    file_info = files[0]
                    uri = file_info.get_uri()
                    mime_type = file_info.get_mime_type() or ""
                    parsed = urlparse(uri)
                    if parsed.scheme != "file":
                        return []
                    if not mime_type.startswith("video/"):
                        path = unquote(parsed.path).lower()
                        if not path.endswith(VIDEO_EXTENSIONS):
                            return []

                    root = {{apiNamespace}}.MenuItem(
                        name="Shrink2Post::Root",
                        label="Shrink2Post",
                        tip="Make this video ready to post",
                        icon="shrink2post",
                    )
                    submenu = {{apiNamespace}}.Menu()
                    for preset_id, label in PRESETS:
                        item = {{apiNamespace}}.MenuItem(
                            name="Shrink2Post::" + preset_id,
                            label=label,
                            tip="Process and copy this video",
                            icon="shrink2post",
                        )
                        item.connect("activate", self._run_quick, uri, preset_id)
                        submenu.append_item(item)

                    options = {{apiNamespace}}.MenuItem(
                        name="Shrink2Post::Options",
                        label="Options…",
                        tip="Open Shrink2Post options",
                        icon="preferences-system",
                    )
                    options.connect("activate", self._open_options)
                    submenu.append_item(options)
                    root.set_submenu(submenu)
                    return [root]

                def _run_quick(self, _item, uri, preset_id):
                    path = unquote(urlparse(uri).path)
                    self._spawn([EXECUTABLE, "--quick", preset_id, path])

                def _open_options(self, _item):
                    self._spawn([EXECUTABLE, "--options"])

                def _spawn(self, arguments):
                    process = subprocess.Popen(
                        arguments,
                        start_new_session=True,
                    )
                    self._processes.add(process)
                    GLib.timeout_add(250, self._poll_process, process)

                def _poll_process(self, process):
                    if process.poll() is None:
                        return True

                    self._processes.discard(process)
                    return False
            """;
        WriteTextAtomically(path, contents + "\n");
    }

    private void WriteFileManagerScripts(
        IReadOnlyList<VideoPreset> presets)
    {
        foreach (string directory in ScriptDirectories())
        {
            DeleteFile(Path.Combine(
                directory,
                DiscordScriptFileName(use20MbLimit: false)));
            DeleteFile(Path.Combine(
                directory,
                DiscordScriptFileName(use20MbLimit: true)));
            foreach (VideoPreset preset in presets)
            {
                string path = Path.Combine(
                    directory,
                    ScriptFileName(preset));
                WriteTextAtomically(
                    path,
                    QuickScript(preset.Id));
                MarkExecutable(path);
            }

            string optionsPath = Path.Combine(directory, "Options");
            WriteTextAtomically(
                optionsPath,
                LaunchScript("--options"));
            MarkExecutable(optionsPath);
        }
    }

    private void WriteContractorActions(
        IReadOnlyList<VideoPreset> presets)
    {
        string contractorDirectory = Path.Combine(
            _dataRoot,
            "contractor");
        foreach (VideoPreset preset in presets)
        {
            string contents =
                $"""
                [Contractor Entry]
                Name={DesktopValue("Shrink2Post — " + preset.Name)}
                Icon=shrink2post
                Description={DesktopValue(preset.Description)}
                MimeType=video
                Exec={QuickDesktopCommand(preset.Id, "%f")}
                """;
            WriteTextAtomically(
                Path.Combine(
                    contractorDirectory,
                    ActionPrefix
                    + DesktopId(preset.Id)
                    + ".contract"),
                contents + "\n");
        }

        string optionsContents =
            $"""
            [Contractor Entry]
            Name=Shrink2Post — Options…
            Icon=preferences-system
            Description=Open Shrink2Post options
            MimeType=video
            Exec={DesktopExecutable(_executablePath)} --options
            """;
        WriteTextAtomically(
            Path.Combine(
                contractorDirectory,
                ActionPrefix + "options.contract"),
            optionsContents + "\n");
    }

    private string QuickScript(string presetId) =>
        LaunchScript(
            $"--quick {ShellArgument(presetId)} \"$selected_path\"");

    private string LaunchScript(string arguments) =>
        $$"""
        #!/usr/bin/env sh
        set -eu
        selected_path=${1:-}
        if [ -z "$selected_path" ]; then selected_path=${NAUTILUS_SCRIPT_SELECTED_FILE_PATHS:-}; fi
        if [ -z "$selected_path" ]; then selected_path=${NEMO_SCRIPT_SELECTED_FILE_PATHS:-}; fi
        if [ -z "$selected_path" ]; then selected_path=${CAJA_SCRIPT_SELECTED_FILE_PATHS:-}; fi
        selected_path=$(printf '%s\n' "$selected_path" | sed -n '1p')
        {{ShellArgument(_executablePath)}} {{arguments}} >/dev/null 2>&1 &
        """;

    private string QuickDesktopCommand(
        string presetId,
        string filePlaceholder) =>
        $"{DesktopExecutable(_executablePath)} --quick "
        + $"{DesktopArgument(presetId)} {filePlaceholder}";

    private void WriteMarker()
    {
        string contents = JsonSerializer.Serialize(
            new IntegrationMarker(SchemaVersion, _executablePath),
            new JsonSerializerOptions { WriteIndented = true });
        WriteTextAtomically(MarkerPath, contents + "\n");
    }

    private IntegrationMarker? ReadMarker()
    {
        if (!File.Exists(MarkerPath))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<IntegrationMarker>(
                File.ReadAllText(MarkerPath));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private IEnumerable<string> RequiredPaths()
    {
        yield return DesktopApplicationPath;
        yield return DolphinServiceMenuPath;
        yield return LegacyDolphinServiceMenuPath;
        yield return PcManFmMenuPath;
        yield return ThunarConfigurationPath;
        foreach (string directory in PythonExtensionDirectories())
        {
            yield return Path.Combine(directory, "shrink2post.py");
        }
    }

    private IEnumerable<string> GeneratedPaths()
    {
        yield return MarkerPath;
        yield return DesktopApplicationPath;
        yield return DolphinServiceMenuPath;
        yield return LegacyDolphinServiceMenuPath;
        yield return PcManFmMenuPath;
        yield return Path.Combine(
            PcManFmActionsDirectory,
            ActionPrefix + "options.desktop");
        yield return Path.Combine(
            _dataRoot,
            "contractor",
            ActionPrefix + "options.contract");
        foreach (string directory in PythonExtensionDirectories())
        {
            yield return Path.Combine(directory, "shrink2post.py");
        }

        foreach (VideoPreset preset in VideoPreset.ExplorerPresets(
                     _settings.HasXPremium,
                     _settings.UseDiscord10MbFallback))
        {
            string id = DesktopId(preset.Id);
            yield return Path.Combine(
                PcManFmActionsDirectory,
                ActionPrefix + id + ".desktop");
            yield return Path.Combine(
                _dataRoot,
                "contractor",
                ActionPrefix + id + ".contract");
            foreach (string directory in ScriptDirectories())
            {
                yield return Path.Combine(
                    directory,
                    ScriptFileName(preset));
            }
        }

        foreach (string directory in ScriptDirectories())
        {
            yield return Path.Combine(
                directory,
                DiscordScriptFileName(use20MbLimit: false));
            yield return Path.Combine(
                directory,
                DiscordScriptFileName(use20MbLimit: true));
            yield return Path.Combine(directory, "Options");
        }
    }

    private IEnumerable<string> GeneratedDirectories()
    {
        foreach (string directory in ScriptDirectories())
        {
            yield return directory;
        }

        yield return Path.GetDirectoryName(DolphinServiceMenuPath)!;
        yield return Path.GetDirectoryName(LegacyDolphinServiceMenuPath)!;
        yield return PcManFmActionsDirectory;
        foreach (string directory in PythonExtensionDirectories())
        {
            yield return Path.Combine(directory, "__pycache__");
            yield return directory;
        }

        yield return Path.Combine(_dataRoot, "contractor");
        yield return Path.GetDirectoryName(MarkerPath)!;
    }

    private IEnumerable<string> PythonExtensionDirectories()
    {
        yield return Path.Combine(
            _dataRoot,
            "nautilus-python",
            "extensions");
        yield return Path.Combine(
            _dataRoot,
            "nemo-python",
            "extensions");
        yield return Path.Combine(
            _dataRoot,
            "caja-python",
            "extensions");
    }

    private IEnumerable<string> ScriptDirectories()
    {
        yield return Path.Combine(
            _dataRoot,
            "nautilus",
            "scripts",
            "Shrink2Post");
        yield return Path.Combine(
            _dataRoot,
            "nemo",
            "scripts",
            "Shrink2Post");
        yield return Path.Combine(
            _configRoot,
            "caja",
            "scripts",
            "Shrink2Post");
    }

    private static string ScriptFileName(VideoPreset preset) =>
        $"{DesktopId(preset.Id)} — {SafeFileName(ScriptLabel(preset))}";

    private static string DiscordScriptFileName(bool use20MbLimit) =>
        $"{DesktopId(VideoPreset.DiscordId)} — Discord under "
            + $"{(use20MbLimit ? 20 : 10)} MB";

    private static string ScriptLabel(VideoPreset preset) =>
        preset.Id switch
        {
            VideoPreset.DiscordId =>
                $"Discord under {preset.TargetBytes / 1_000_000} MB",
            VideoPreset.XId => "X",
            "bluesky-300mb" => "Bluesky under 300 MB",
            "square-blur" => "Square 1:1",
            "vertical-blur" => "Shorts 9:16",
            _ => preset.Id,
        };

    private static string SafeFileName(string value)
    {
        char[] invalidCharacters = Path.GetInvalidFileNameChars();
        return string.Concat(
            value.Select(
                character => invalidCharacters.Contains(character)
                    ? '_'
                    : character));
    }

    private static string DesktopId(string value) =>
        string.Concat(
            value.Select(
                character => char.IsAsciiLetterOrDigit(character)
                    ? char.ToLowerInvariant(character)
                    : '_'));

    private static string DesktopValue(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\r", string.Empty, StringComparison.Ordinal);

    // GLib checks that Exec's program exists before expanding %% back to %,
    // so a path containing % is launched through env instead.
    internal static string DesktopExecutable(string path) =>
        (path.Contains('%', StringComparison.Ordinal) ? "env " : string.Empty)
        + DesktopArgument(path);

    // Desktop Entry Specification, "The Exec key": an argument is first
    // quoted for Exec (\, ", ` and $ escaped inside double quotes, literal %
    // written as %%), then the whole value is escaped again as a key-file
    // string, whose parser consumes one level of backslashes before Exec is
    // tokenized.
    internal static string DesktopArgument(string value)
    {
        string execQuoted =
            "\""
            + value.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal)
                .Replace("`", "\\`", StringComparison.Ordinal)
                .Replace("$", "\\$", StringComparison.Ordinal)
            + "\"";
        return execQuoted
            .Replace("%", "%%", StringComparison.Ordinal)
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal);
    }

    private static string ShellArgument(string value) =>
        "'"
        + value.Replace("'", "'\\''", StringComparison.Ordinal)
        + "'";

    private static string PythonString(string value) =>
        JsonSerializer.Serialize(value);

    private static void WriteTextAtomically(
        string path,
        string contents)
    {
        string? directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException(
                $"Could not determine the output directory for {path}.");
        }

        Directory.CreateDirectory(directory);
        string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(
                temporaryPath,
                contents,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            DeleteFile(temporaryPath);
        }
    }

    private static void MarkExecutable(string path)
    {
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            File.SetUnixFileMode(path, ExecutableMode);
        }
    }

    private static void DeleteFile(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static void DeleteDirectoryIfEmpty(string path)
    {
        if (Directory.Exists(path)
            && !Directory.EnumerateFileSystemEntries(path).Any())
        {
            Directory.Delete(path);
        }
    }

    private static void DeletePythonBytecode(string extensionDirectory)
    {
        string bytecodeDirectory = Path.Combine(
            extensionDirectory,
            "__pycache__");
        if (!Directory.Exists(bytecodeDirectory))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(
                     bytecodeDirectory,
                     "shrink2post.*.pyc",
                     SearchOption.TopDirectoryOnly))
        {
            DeleteFile(path);
        }
    }

    private sealed record IntegrationMarker(
        int SchemaVersion,
        string ExecutablePath);
}
