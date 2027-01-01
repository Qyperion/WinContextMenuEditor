using Microsoft.UI.Xaml.Controls;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.ModernMenu;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Desktop.Arranging;
using WinContextMenuEditor.Desktop.Changes;
using WinContextMenuEditor.Desktop.Items;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Commands;

/// <summary>Lets the user's commands into the modern menu, and takes them out again. That is no change of the registry this app could
/// undo: Windows keeps its own record of packages.</summary>
/// <param name="version">That of the app.</param>
/// <param name="refresh">Shows what has become of the menus.</param>
internal sealed class MenuPackageActions(OwnMenuPackage package, string version, ChangeActions changes, UserPreferences preferences, IShell shell, Action<Notice> notify, Func<Task> refresh)
{
    private static readonly Uri DeveloperSettings = new("ms-settings:developers");

    private static Notice NotDone => new(InfoBarSeverity.Warning, UiText.PackageNotDone, UiText.PackageNotDoneHint);

    private bool _isBusy;
    private bool _opensClassicFirst;

    /// <summary>As it was last read.</summary>
    public MenuPackageState State { get; private set; } = MenuPackageState.NotRegistered;

    /// <summary>That of the package that is registered, when it was last read; null for none.</summary>
    public string? FamilyName { get; private set; }

    /// <summary>True when Windows shows the commands of the user in the modern menu, those of an older version of the app too.</summary>
    public bool IsLetIn => State is MenuPackageState.Registered or MenuPackageState.Outdated or MenuPackageState.Behind;

    public bool CanBeRegistered => State is not (MenuPackageState.NotIncluded or MenuPackageState.ForOtherProcessor or MenuPackageState.NeedsDeveloperMode);

    /// <summary>The menus a new command is for unless the user says otherwise.</summary>
    public CommandMenus UsualMenus => CanBeRegistered ? CommandMenus.Both : CommandMenus.Classic;

    public string StateText => State switch
    {
        MenuPackageState.NotIncluded => UiText.MenuPackageNotIncluded,
        MenuPackageState.ForOtherProcessor => UiText.MenuPackageForOtherProcessor,
        MenuPackageState.NeedsDeveloperMode => UiText.MenuPackageNeedsDeveloperMode,
        _ when _opensClassicFirst => UiText.Sentences(IsLetIn ? UiText.MenuPackageRegistered : UiText.MenuPackageNotRegistered, UiText.ClassicMenuOpensInstead),
        _ => IsLetIn ? UiText.MenuPackageRegistered : UiText.MenuPackageNotRegistered,
    };

    public async Task ReadAsync()
    {
        _opensClassicFirst = (await changes.FirstMenuAsync())?.Menu is MenuKind.Classic;
        try
        {
            (State, FamilyName) = await Task.Run(() => (package.Read(), package.FamilyName));
        }
        catch (Exception)
        {
            // Windows did not give the list of packages, or cannot tell of this one. Whoever wants to register it will hear why.
            (State, FamilyName) = (MenuPackageState.NotRegistered, null);
        }
    }

    /// <summary>Puts the package of this version in the place of an older one the user has let in.</summary>
    /// <returns>True when the user was told that it did not work.</returns>
    public async Task<bool> RenewAsync()
    {
        await ReadAsync();

        // What Windows was not done with in time it may have done by then.
        if (State is not (MenuPackageState.Outdated or MenuPackageState.Stale) || _isBusy || await RunAsync(package.Renew, isAsked: false)
            || State is MenuPackageState.Registered || !preferences.TellsNotRenewed(version))
        {
            return false;
        }

        notify(new Notice(InfoBarSeverity.Warning, UiText.PackageNotRenewed, IsLetIn ? UiText.PackageNotRenewedHint : UiText.PackageNotRenewedLostHint));
        return true;
    }

    /// <summary>Asks for what is missing before a command goes to the modern menu.</summary>
    /// <returns>False when the menu cannot show it; the user was told why, or did not want it.</returns>
    public async Task<bool> EnsureAsync()
    {
        if (!await CanShowAsync())
            return false;
        if (IsLetIn)
            return true;
        if (!await RegisterAsync())
            return false;

        // What comes of the command is about to take the place of what was just told.
        changes.Remark = WhyAddedIsNotSeenAsync;
        return true;
    }

    /// <returns>False when this computer shows no commands of the user in the modern menu, whatever they do here; they were told why.</returns>
    public async Task<bool> CanShowAsync()
    {
        await ReadAsync();
        if (!CanBeRegistered)
            notify(new Notice(InfoBarSeverity.Warning, UiText.NothingChanged, StateText, State is MenuPackageState.NeedsDeveloperMode ? [new ItemAction(UiText.OpenDeveloperSettings, "", OpenSettings)] : []));
        return CanBeRegistered;

        Task OpenSettings()
        {
            OpenDeveloperSettings();
            return Task.CompletedTask;
        }
    }

    public async Task<bool> RegisterAsync()
    {
        // What it says of the place has to be so afterwards.
        var place = await changes.PlaceOfOwnFirstAsync() switch
        {
            ArrangedPlace.MainMenu => UiText.RegisterPackageMainMenu,
            null => "",
            _ => UiText.RegisterPackageExtensions,
        };
        if (!await changes.AskAsync(new ChangeDialog(UiText.RegisterPackageTitle, UiText.Sentences(UiText.RegisterPackageHint, place), UiText.RegisterPackage, new List<StepLine>()))
            || !await RunAsync(package.Register))
        {
            return false;
        }

        notify(await WhereTheyAreAsync());
        return true;
    }

    /// <summary>Says where the commands of the user are now that they are let in.</summary>
    private async Task<Notice> WhereTheyAreAsync()
    {
        if (await WhyNotSeenAsync() is { } notSeen)
            return notSeen;

        return await changes.ArrangementAsync(FamilyName) switch
        {
            { OwnCommands.Place: ArrangedPlace.MainMenu } => new Notice(InfoBarSeverity.Success, UiText.OwnPutIntoMainMenu, ""),
            { OwnCommands: not null, IsProtected: true } => new Notice(InfoBarSeverity.Success, UiText.OwnUnderExtensions, UiText.PlaceOnlyInWindows, changes.AppExtensionsSettings),
            { OwnCommands: not null } => new Notice(InfoBarSeverity.Success, UiText.OwnUnderExtensions, ""),
            _ => new Notice(InfoBarSeverity.Success, UiText.OwnInModernMenu, ""),
        };
    }

    /// <summary>What keeps the user from seeing the commands that are let in; null when nothing does, and when they are not let in.</summary>
    private async Task<Notice?> WhyNotSeenAsync()
    {
        await ReadAsync();
        if (!IsLetIn)
            return null;
        if (_opensClassicFirst)
            return new Notice(InfoBarSeverity.Success, UiText.PackageLetIn, UiText.ClassicMenuOpensInstead);

        return await changes.ArrangementAsync(FamilyName) is { OwnCommands.Place: ArrangedPlace.Nowhere } arrangement
            ? new Notice(InfoBarSeverity.Warning, UiText.PackageLetIn, PlacedCommands.OwnNotShown(arrangement), arrangement.IsProtected ? [changes.AppExtensionsSettings] : [])
            : null;
    }

    /// <summary>The same once a command was added. Where the classic menu opens first, those for both menus are to be seen.</summary>
    private async Task<Notice?> WhyAddedIsNotSeenAsync()
    {
        var notSeen = await WhyNotSeenAsync();
        return _opensClassicFirst && changes.Catalog?.OwnCommands.Any(own => own.Parts.All(part => part is ModernVerb)) is not true ? null : notSeen;
    }

    public async Task RemoveAsync()
    {
        if (await changes.AskAsync(new ChangeDialog(UiText.RemovePackageTitle, UiText.RemovePackageHint, UiText.RemovePackage, new List<StepLine>()))
            && await RunAsync(package.Remove))
        {
            notify(new Notice(InfoBarSeverity.Success, UiText.PackageRemoved, ""));
        }
    }

    public void OpenDeveloperSettings()
    {
        try
        {
            shell.OpenLink(DeveloperSettings);
        }
        catch (IOException exception)
        {
            notify(ItemActions.Failure(exception));
        }
    }

    /// <param name="isAsked">False for what the app does by itself. What goes wrong with that is not told here.</param>
    private async Task<bool> RunAsync(Action action, bool isAsked = true)
    {
        if (_isBusy)
        {
            Tell(NotDone);
            return false;
        }

        _isBusy = true;
        try
        {
            await Task.Run(action);
            await Task.Run(shell.AnnounceMenusChanged);
            return true;
        }
        catch (PackagesBusyException)
        {
            Tell(NotDone);
            return false;
        }
        catch (Exception exception)
        {
            // Whatever it was, the app goes on without the package, also when it renews it at the start.
            Tell(new Notice(InfoBarSeverity.Error, UiText.PackageFailed, ErrorWording.Of(exception)));
            return false;
        }
        finally
        {
            _isBusy = false;
            await ReadAsync();
            await refresh();
        }

        void Tell(Notice notice)
        {
            if (isAsked)
                notify(notice);
        }
    }
}
