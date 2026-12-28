using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Catalog;

/// <summary>Reads what the menu that the user can arrange has beside any other: the commands of Windows with a switch, and a place for each app.</summary>
internal sealed class ArrangedMenuReader(ArrangedMenu menu, ItemTexts texts, FileOwners owners)
{
    // The page of Windows has names for all of them. Those of the classic menu are for a Windows whose page has others.
    private static readonly (MenuSwitch Switch, string OnPage, string Otherwise, string Icon, SwitchedFor Files, MenuPlace[] Places)[] Known =
    [
        (MenuSwitch.SendTo, "ST", "@shell32.dll,-30312", "", SwitchedFor.AllFiles, [MenuPlace.AllFiles, MenuPlace.Directory, MenuPlace.LibraryFolder]),
        (MenuSwitch.Print, "PNT", "@windows.storage.dll,-8497", "shell32.dll,-245", SwitchedFor.Printable, [MenuPlace.AllFiles]),
        (MenuSwitch.CreateShortcut, "CS", "@appwiz.cpl,-2200", "", SwitchedFor.AllFiles, [MenuPlace.AllFiles, MenuPlace.Directory, MenuPlace.Drive, MenuPlace.ThisPC, MenuPlace.LibraryFolder, MenuPlace.RecycleBin]),
        (MenuSwitch.CopyAsPath, "CAP", "@shell32.dll,-30328", "imageres.dll,-5302", SwitchedFor.AllFiles, [MenuPlace.AllFiles, MenuPlace.Directory]),
        (MenuSwitch.Rotate, "RLR", "@shell32.dll,-37612", "imageres.dll,-5345", SwitchedFor.Pictures, [MenuPlace.AllFiles]),
    ];

    public IEnumerable<SwitchedCommand> Commands()
    {
        var isProtected = menu.IsProtected;
        foreach (var (option, onPage, otherwise, icon, files, places) in Known)
        {
            var state = menu.StateOf(option);
            yield return new SwitchedCommand
            {
                Key = ArrangedMenu.KeyOfUser(option),
                Name = texts.Shown(OnPage(onPage)) ?? texts.Shown(otherwise) ?? option.Name,
                Owner = new OwnerApp(OwnerApp.Windows, Publisher: null, File: null),
                Icon = owners.IconFrom(icon),
                ShownFor = places,
                Files = files,
                Lock = isProtected ? ItemLock.OnlyInWindows : null,
                DisableMarks = state.IsOn ? [] : [state.IsSet ? new DisableMark(DisableMarkKind.SwitchedOff, state.Key, ArrangedMenu.Value) : new DisableMark(DisableMarkKind.OffByDefault, state.Key, ValueName: null)],
                Problems = ProblemsOf(state),
            };
        }
    }

    public PackagedCommand Placed(PackagedCommand command)
    {
        var option = MenuSwitch.OfExtensions(command.Package.FamilyName);
        return command with { ArrangedIn = menu.PlaceOf(command.Package.FamilyName), Problems = [.. command.Problems, .. ProblemsOf(menu.StateOf(option))] };
    }

    private static ReadProblem[] ProblemsOf(MenuSwitchState state) => state.Problem is { } problem ? [problem] : [];

    private static string OnPage(string name) => Environment.ExpandEnvironmentVariables(
        $@"@{{%SystemRoot%\SystemResources\Windows.UI.SettingsAppThreshold\Windows.UI.SettingsAppThreshold.pri?ms-resource://Windows.UI.SettingsAppThreshold/SystemSettings/Resources/SystemSettings_CM_{name}/DisplayName}}");
}
