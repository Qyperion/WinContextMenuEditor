using Microsoft.UI;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Copies;
using WinContextMenuEditor.Desktop.Items;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>What the pages of commands work with.</summary>
internal sealed record CommandTools(
    CommandReader Reader, CommandRules Rules, IRegistry Registry, IFiles Files, IShell Shell, IconImages Icons, ChangeActions Changes, MenuPackageActions Package,
    IInstalledApps Apps, IAppIcons AppIcons, TerminalProfiles Terminals, CopyActions Copies, ClassicCommands Classic, ILookSamples Samples, IStarter Starter, WindowId Window);
