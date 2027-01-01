using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Commands;

public enum ReadyMadeGroup
{
    OpenHere,
    FilesAndFolders,
    Programs,
    Explorer,
    Windows,
}

/// <summary>A part of a ready-made command: what it starts, or a command of the store of Windows.</summary>
/// <param name="Id">The window has its texts by this name, and the key of the command is named by it.</param>
/// <param name="Settings">Everything but the name.</param>
/// <param name="StoreName">See <see cref="StoreCommandDraft"/>; null for a command of its own.</param>
/// <param name="Needs">The program that a script starts; null when the one of the command is all there is.</param>
public sealed record ReadyMadeEntry(string Id, CommandSettings Settings, string? StoreName = null, string? Needs = null);

/// <summary>A command the user can add as it is.</summary>
/// <param name="Entries">What is in it when it is a submenu; otherwise empty.</param>
public sealed record ReadyMade(
    ReadyMadeGroup Group, IReadOnlyList<MenuPlace> Places, ReadyMadeEntry Command, IReadOnlyList<ReadyMadeEntry> Entries)
{
    private const string System = @"%SystemRoot%\System32\";
    private const string Cmd = System + "cmd.exe";
    private const string PowerShell = System + @"WindowsPowerShell\v1.0\powershell.exe";
    private const string Mmc = System + "mmc.exe";
    private const string Explorer = @"%SystemRoot%\explorer.exe";
    private const string Terminal = @"Microsoft\WindowsApps\wt.exe";
    private const string Pictures = System + "imageres.dll,";
    private const string Path = "\"%V\"";
    private const string FirewallGroup = "WinContextMenuEditor";
    private const string Unseen = "-NoProfile " + CommandLine.HiddenByPowerShell;

    private static readonly MenuPlace[] InFolders = [MenuPlace.Directory, MenuPlace.DirectoryBackground, MenuPlace.Drive];
    private static readonly MenuPlace[] OnFiles = [MenuPlace.AllFiles];
    private static readonly MenuPlace[] OnFilesAndFolders = [MenuPlace.AllFiles, MenuPlace.Directory];
    private static readonly MenuPlace[] InBackground = [MenuPlace.DirectoryBackground];

    /// <summary>Each of them can be taken back by the user or changes nothing that lasts. What cannot, such as deleting for good or
    /// taking over the rights of files, is left out. The one exception is "Unblock", which is what Windows has in the properties of a file.</summary>
    public static IReadOnlyList<ReadyMade> All { get; } =
    [
        OfTerminal("TerminalHere", Pictures + "-5323"),
        OfTerminal("TerminalHereAsAdministrator", Pictures + "-5324", asAdministrator: true),
        Of(ReadyMadeGroup.OpenHere, InFolders, "CommandPromptHere", Cmd, $"/k pushd {Path}", Cmd),
        Of(ReadyMadeGroup.OpenHere, InFolders, "CommandPromptHereAsAdministrator", Cmd, $"/k pushd {Path}", Cmd, asAdministrator: true),
        Of(ReadyMadeGroup.OpenHere, InFolders, "PowerShellHere", PowerShell, Script("-NoExit", "Set-Location -LiteralPath $p"), PowerShell),
        Of(ReadyMadeGroup.OpenHere, InFolders, "PowerShellHereAsAdministrator", PowerShell, Script("-NoExit", "Set-Location -LiteralPath $p"), PowerShell, asAdministrator: true),

        Of(ReadyMadeGroup.FilesAndFolders, [.. OnFilesAndFolders, MenuPlace.DirectoryBackground, MenuPlace.Drive], "CopyPath", PowerShell,
            Script(Unseen, "Set-Clipboard ([IO.Path]::GetFullPath($p))"), Pictures + "-5302", SelectionLimit.One),
        Of(ReadyMadeGroup.FilesAndFolders, OnFilesAndFolders, "CopyName", PowerShell,
            Script(Unseen, "Set-Clipboard ([IO.Path]::GetFileName($p))"), Pictures + "-5302", SelectionLimit.One),
        Of(ReadyMadeGroup.FilesAndFolders, OnFiles, "CopyText", PowerShell,
            Script(Unseen, "Set-Clipboard ([IO.File]::ReadAllText($p))"), Pictures + "-5304", SelectionLimit.One),
        Of(ReadyMadeGroup.FilesAndFolders, InFolders, "CopyListing", PowerShell,
            Script(Unseen, "Set-Clipboard (Get-ChildItem -LiteralPath $p -Name)"), Pictures + "-5304", SelectionLimit.One),
        Of(ReadyMadeGroup.FilesAndFolders, OnFiles, "OpenInNotepad", System + "notepad.exe", Path, System + "notepad.exe"),
        Of(ReadyMadeGroup.FilesAndFolders, OnFiles, "OpenInNotepadAsAdministrator", System + "notepad.exe", Path, System + "notepad.exe", asAdministrator: true),
        OfStore(ReadyMadeGroup.FilesAndFolders, OnFilesAndFolders, "CopyTo", "Windows.CopyToMenu"),
        OfStore(ReadyMadeGroup.FilesAndFolders, OnFilesAndFolders, "MoveTo", "Windows.MoveToMenu"),
        Of(ReadyMadeGroup.FilesAndFolders, [MenuPlace.Directory, MenuPlace.Drive], "NewWindow", Explorer, Path, Explorer),
        // The classic menu would start it for each of the files, and ask for as many folders.
        Of(ReadyMadeGroup.FilesAndFolders, OnFilesAndFolders, "MoveToNewFolder", PowerShell, ScriptForAll(ReadyMadeScripts.MoveToNewFolder), Pictures + "-5382", SelectionLimit.Together) with { FitsClassicMenu = false },
        Of(ReadyMadeGroup.FilesAndFolders, InBackground, "PasteAsLink", PowerShell, Script(Unseen, ReadyMadeScripts.PasteAsLink), Pictures + "-5301"),
        Of(ReadyMadeGroup.FilesAndFolders, OnFiles, "ResizePicture", Pictures + "-1305", SelectionLimit.None,
            Entry("ResizePictureTo1920", ReadyMadeScripts.Resize("[Math]::Min(1.0,1920/$m)")),
            Entry("ResizePictureTo1280", ReadyMadeScripts.Resize("[Math]::Min(1.0,1280/$m)")),
            Entry("ResizePictureToHalf", ReadyMadeScripts.Resize("0.5"))).For(".jpg, .jpeg, .png, .bmp"),
        Of(ReadyMadeGroup.FilesAndFolders, OnFiles, "ConvertPicture", Pictures + "-113", SelectionLimit.None,
            Entry("ConvertPictureToJpeg", ReadyMadeScripts.Convert(toJpeg: true)),
            Entry("ConvertPictureToPng", ReadyMadeScripts.Convert(toJpeg: false))).For(".jpg, .jpeg, .png, .bmp, .gif, .tif, .tiff, .webp, .heic, .heif, .avif"),
        Of(ReadyMadeGroup.FilesAndFolders, OnFiles, "Unblock", PowerShell, ScriptForAll(ReadyMadeScripts.Unblock), Pictures + "-1400", SelectionLimit.Together),
        Of(ReadyMadeGroup.FilesAndFolders, OnFiles, "FileHash", Pictures + "-106", SelectionLimit.One,
            [.. new[] { "Sha256", "Sha1", "Md5", "Sha512" }.Select(name => Entry($"FileHash{name}", PowerShell, Script("-NoProfile -NoExit", $"Get-FileHash -LiteralPath $p -Algorithm {name.ToUpperInvariant()} | Format-List")))]),
        Of(ReadyMadeGroup.FilesAndFolders, OnFilesAndFolders, "Attributes", Pictures + "-5367", SelectionLimit.None,
            Entry("AttributesHide", System + "attrib.exe", $"+h {Path}"),
            Entry("AttributesShow", System + "attrib.exe", $"-h {Path}"),
            Entry("AttributesProtect", System + "attrib.exe", $"+r {Path}"),
            Entry("AttributesUnprotect", System + "attrib.exe", $"-r {Path}")),

        // Start-Process would take "setup[1].exe" for a pattern, and start "setup1.exe".
        Of(ReadyMadeGroup.Programs, OnFiles, "RunWithArguments", PowerShell,
            Script(Unseen, "Add-Type -AssemblyName Microsoft.VisualBasic; $n=[IO.Path]::GetFileName($p); $a=[Microsoft.VisualBasic.Interaction]::InputBox($n,$n); "
                + "if($a){[void][Diagnostics.Process]::Start([Diagnostics.ProcessStartInfo]@{FileName=$p;Arguments=$a;WorkingDirectory=[Environment]::CurrentDirectory})}"),
            Pictures + "-5325", SelectionLimit.One).For(".exe"),
        // The rules carry the name of this app, so that those of the user and of other programs are never taken away.
        Of(ReadyMadeGroup.Programs, OnFiles, "Firewall", System + "FirewallControlPanel.dll,-1", SelectionLimit.One,
            Entry("FirewallBlock", PowerShell, Script(Unseen, $"$n=[IO.Path]::GetFileName($p); foreach($d in 'Inbound','Outbound'){{New-NetFirewallRule -DisplayName $n -Group {FirewallGroup} -Direction $d -Program $p -Action Block}}"), asAdministrator: true),
            Entry("FirewallAllow", PowerShell, Script(Unseen, $"Get-NetFirewallRule -Group {FirewallGroup} | Where-Object {{[Environment]::ExpandEnvironmentVariables(($_ | Get-NetFirewallApplicationFilter).Program) -eq $p}} | Remove-NetFirewallRule"), asAdministrator: true)).For(".exe"),
        Of(ReadyMadeGroup.Programs, OnFiles, "Library", Pictures + "-67", SelectionLimit.One,
            Entry("LibraryRegister", System + "regsvr32.exe", Path, asAdministrator: true),
            Entry("LibraryUnregister", System + "regsvr32.exe", $"/u {Path}", asAdministrator: true)).For(".dll, .ocx"),

        OfStore(ReadyMadeGroup.Explorer, InBackground, "HiddenFiles", "Windows.ShowHiddenFiles"),
        OfStore(ReadyMadeGroup.Explorer, InBackground, "FileExtensions", "Windows.ShowFileExtensions"),
        OfStore(ReadyMadeGroup.Explorer, InBackground, "EmptyBin", "Windows.RecycleBin.Empty"),
        Of(ReadyMadeGroup.Explorer, InBackground, "RefreshIcons", System + "ie4uinit.exe", "-show", Pictures + "-5315"),
        // By a bare name cmd would start whatever lies in the folder that was clicked.
        Of(ReadyMadeGroup.Explorer, InBackground, "RestartExplorer", Cmd, $"/c {System}taskkill.exe /f /im explorer.exe & start {Explorer}", Explorer),

        Of(ReadyMadeGroup.Windows, InBackground, "Screenshot", Explorer, "ms-screenclip:", Pictures + "-5322"),
        Of(ReadyMadeGroup.Windows, InBackground, "SwitchTheme", PowerShell, Script(Unseen, ReadyMadeScripts.SwitchTheme), System + "themecpl.dll,-1"),
        Of(ReadyMadeGroup.Windows, InBackground, "WindowsTools", Pictures + "-114", SelectionLimit.Fifteen,
            Entry("TaskManager", System + "taskmgr.exe", "", System + "taskmgr.exe"),
            Entry("WindowsSettings", Explorer, "ms-settings:", System + "shell32.dll,-16826"),
            Entry("InstalledApps", Explorer, "ms-settings:appsfeatures", Pictures + "-87"),
            Entry("ControlPanel", System + "control.exe", "", System + "control.exe"),
            Entry("DeviceManager", Mmc, System + "devmgmt.msc", System + "devmgr.dll,-201"),
            Entry("DiskManagement", Mmc, System + "diskmgmt.msc", System + "dmdskres.dll"),
            Entry("NetworkConnections", System + "control.exe", "ncpa.cpl", System + "ncpa.cpl"),
            Entry("HostsFile", System + "notepad.exe", System + @"drivers\etc\hosts", System + "notepad.exe", asAdministrator: true),
            Entry("FlushDns", System + "ipconfig.exe", "/flushdns", System + "shell32.dll,-14"),
            Entry("Services", Mmc, System + "services.msc", System + "filemgmt.dll"),
            Entry("EventViewer", System + "eventvwr.exe", "", System + "eventvwr.exe"),
            Entry("SystemInformation", System + "msinfo32.exe", "", System + "msinfo32.exe"),
            Entry("RegistryEditor", @"%SystemRoot%\regedit.exe", "", @"%SystemRoot%\regedit.exe"),
            Entry("EnvironmentVariables", System + "rundll32.exe", "sysdm.cpl,EditEnvironmentVariables", System + "sysdm.cpl")),
        Of(ReadyMadeGroup.Windows, InBackground, "Power", System + "shell32.dll,-28", SelectionLimit.Fifteen,
            Entry("PowerLock", System + "rundll32.exe", "user32.dll,LockWorkStation", System + "shell32.dll,-48"),
            Entry("PowerSignOut", System + "shutdown.exe", "/l", System + "shell32.dll,-45"),
            // Windows' own call for it puts a computer that can hibernate into hibernation.
            Entry("PowerSleep", PowerShell, $"{Unseen} -Command \"Add-Type -AssemblyName System.Windows.Forms; [Windows.Forms.Application]::SetSuspendState('Suspend',$false,$false)\"", Pictures + "-101"),
            Entry("PowerHibernate", System + "shutdown.exe", "/h", Pictures + "-101"),
            // With any other time Windows closes the programs without a question to them.
            Entry("PowerRestart", System + "shutdown.exe", "/r /t 0", System + "shell32.dll,-16739"),
            Entry("PowerRecovery", System + "shutdown.exe", "/r /o /t 0", System + "shell32.dll,-16739"),
            Entry("PowerShutDown", System + "shutdown.exe", "/s /t 0", System + "shell32.dll,-28")),
        Of(ReadyMadeGroup.Windows, InBackground, "PowerPlan", System + "powercpl.dll,-1", SelectionLimit.Fifteen,
            Entry("PowerPlanSaver", System + "powercfg.exe", "/setactive SCHEME_MAX", window: CommandWindow.Hidden),
            Entry("PowerPlanBalanced", System + "powercfg.exe", "/setactive SCHEME_BALANCED", window: CommandWindow.Hidden),
            Entry("PowerPlanPerformance", System + "powercfg.exe", "/setactive SCHEME_MIN", window: CommandWindow.Hidden)),
    ];

    /// <summary>The one whose command the user has to choose first, since each computer has other profiles; see <see cref="TerminalProfiles"/>. It starts nothing by itself.</summary>
    public static ReadyMade TerminalProfile { get; } =
        new(ReadyMadeGroup.OpenHere, InFolders, new ReadyMadeEntry("TerminalProfile", new CommandSettings { Icon = Pictures + "-5323", SelectionLimit = SelectionLimit.Fifteen }), []);

    /// <summary>All of them as they are listed, that one behind the others for the terminal.</summary>
    public static IReadOnlyList<ReadyMade> Listed { get; } = [All[0], All[1], TerminalProfile, .. All.Skip(2)];

    public string Id => Command.Id;

    /// <summary>The name of the keys it is added with.</summary>
    public string KeyName => OwnCommand.KeyPrefix + Id;

    public bool IsSubmenu => Entries.Count > 0;

    /// <summary>False for a command of the store of Windows, which only Windows itself can run.</summary>
    public bool FitsModernMenu => Command.StoreName is null;

    /// <summary>False for what has to get all that is selected at once.</summary>
    public bool FitsClassicMenu { get; init; } = true;

    /// <param name="nameOf">The name for the menu by the id.</param>
    public MenuDraft ToDraft(Func<string, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);

        return IsSubmenu
            ? new SubmenuDraft(Named(Command).Settings, [.. Entries.Select(DraftOf)])
            : DraftOf(Command);

        MenuDraft DraftOf(ReadyMadeEntry entry) => entry.StoreName is { } store
            ? new StoreCommandDraft(store, MenuText.Shown(nameOf(entry.Id)))
            : new CommandDraft(Named(entry).Settings);

        ReadyMadeEntry Named(ReadyMadeEntry entry) => entry with { Settings = entry.Settings with { Name = nameOf(entry.Id) } };
    }

    /// <summary>False when this Windows lacks the program or the command.</summary>
    public bool IsAvailable(IFiles files, IRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(registry);

        return (IsSubmenu ? Entries : [Command]).All(entry => entry.StoreName is { } store
            ? registry.Read(new RegistryLocation(Hive.LocalMachine, RegistryLocation.CommandStore).Child(store)) is not null
            : files.Find(entry.Needs ?? entry.Settings.Line.Program) is not null);
    }

    /// <summary>A script that has the path of what was clicked in <c>$p</c>. The path comes to it as an argument behind the sign of a
    /// comment, never as a part of the script: a file may be named "$(calc).txt" or have an apostrophe in its name.</summary>
    private static string Script(string options, string script) =>
        $"{options} -Command \"$p=[Environment]::GetCommandLineArgs()[-1]; {script} #\" {Path}";

    /// <summary>The same with the paths of all that was clicked, for a program that is started once.</summary>
    private static string ScriptForAll(string script) =>
        $"{Unseen} -Command \"$a=[Environment]::GetCommandLineArgs(); $p=@($a[([Array]::IndexOf($a,'-Command')+2)..($a.Length-1)]); {script} #\" {Path}";

    private static ReadyMade Of(
        ReadyMadeGroup group, IReadOnlyList<MenuPlace> places, string id, string program, string arguments, string icon,
        SelectionLimit limit = SelectionLimit.Fifteen, bool asAdministrator = false) => new(group, places, new ReadyMadeEntry(id, new CommandSettings
        {
            Line = LineOf(program, arguments, asAdministrator),
            Icon = icon,
            SelectionLimit = limit,
            HasShield = asAdministrator,
            IsNeverDefault = true,
        }), []);

    /// <remarks>The terminal takes a semicolon for the start of another command, between quotation marks as well, and the name of a folder may have
    /// one. Only a script can tell those of the path from others in the line.</remarks>
    private static ReadyMade OfTerminal(string id, string icon, bool asAdministrator = false)
    {
        var made = Of(ReadyMadeGroup.OpenHere, InFolders, id, PowerShell, ScriptOfTerminal($"{Terminal} ('", asAdministrator), icon);
        return made with
        {
            Command = made.Command with
            {
                Needs = $@"%LOCALAPPDATA%\{Terminal}",
                Settings = made.Command.Settings with { HasShield = asAdministrator },
            },
        };
    }

    /// <summary>What opens the terminal with one of its profiles. It is told by its number: the terminal takes its name as well, but anybody may choose that, and a script would have it
    /// in it.</summary>
    /// <param name="family">The package of the terminal.</param>
    internal static CommandSettings OfTerminal(string family, Guid profile, bool asAdministrator) =>
        TerminalProfile.Command.Settings with { Line = LineOf(PowerShell, ScriptOfTerminal(NameInTerminal(family, profile) + " ", asAdministrator), asAdministrator: false), HasShield = asAdministrator, IsNeverDefault = true };

    /// <summary>What such a command has in its line, and no other.</summary>
    internal static string NameInTerminal(string family, Guid profile) => $@"{ProgramInTerminal(family)} ('-p {profile:B}";

    /// <summary>The name Windows keeps for the package itself. The usual one is that of whichever terminal was installed last.</summary>
    internal static string ProgramOfTerminal(string family) => $@"%LOCALAPPDATA%\{ProgramInTerminal(family)}";

    private static string ProgramInTerminal(string family) => $@"Microsoft\WindowsApps\{family}\wt.exe";

    /// <remarks>It waits for a moment at its end: started from a submenu of the classic menu, the terminal was seen not to open about one time in four when the script had ended at once.</remarks>
    /// <param name="program">Beneath the folder of the user, with the start of its arguments.</param>
    private static string ScriptOfTerminal(string program, bool asAdministrator) =>
        Script(Unseen, $@"Start-Process {(asAdministrator ? "-Verb RunAs " : "")}$env:LOCALAPPDATA\{program}-d '+[char]34+$p.Replace(';','\;')+'\.'+[char]34); Start-Sleep -Milliseconds 500");

    private static ReadyMade Of(
        ReadyMadeGroup group, IReadOnlyList<MenuPlace> places, string id, string icon, SelectionLimit limit, params IReadOnlyList<ReadyMadeEntry> entries) =>
        new(group, places, new ReadyMadeEntry(id, new CommandSettings { Icon = icon, SelectionLimit = limit }), entries);

    private static ReadyMade OfStore(ReadyMadeGroup group, IReadOnlyList<MenuPlace> places, string id, string name) =>
        new(group, places, new ReadyMadeEntry(id, new CommandSettings(), name), []);

    private static ReadyMadeEntry Entry(string id, string program, string arguments, string icon = "", bool asAdministrator = false, CommandWindow window = CommandWindow.Usual) =>
        new(id, new CommandSettings { Line = LineOf(program, arguments, asAdministrator, window), Icon = icon, HasShield = asAdministrator });

    /// <summary>A script for all that is selected, within a submenu.</summary>
    private static ReadyMadeEntry Entry(string id, string script) =>
        new(id, new CommandSettings { Line = LineOf(PowerShell, ScriptForAll(script), asAdministrator: false), SelectionLimit = SelectionLimit.Together });

    // Without this PowerShell opens a window and hides it then, which is seen for a moment.
    private static CommandLine LineOf(string program, string arguments, bool asAdministrator, CommandWindow window = CommandWindow.Usual) =>
        new(program, arguments, asAdministrator, arguments.Contains(CommandLine.HiddenByPowerShell, StringComparison.Ordinal) ? CommandWindow.Hidden : window);

    /// <summary>The same, only for files with one of the extensions.</summary>
    private ReadyMade For(string extensions) =>
        this with { Command = Command with { Settings = Command.Settings with { Files = new FileFilter(FileFilterKind.Extensions, extensions) } } };
}
