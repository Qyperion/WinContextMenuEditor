using WinContextMenuEditor.Application.Arranging;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Application.ModernMenu;

/// <summary>The package of this app, together with the place that the user's commands have in the menu they can arrange. Windows puts them under "App
/// extensions", two levels down, where nobody finds them. So they go into the main menu when the package is let in, and what says so goes with it.</summary>
/// <param name="package">What Windows knows of the package itself.</param>
/// <param name="isRaised">True when this process has more rights than others of the user. Nothing is written to their history then: any of those could have
/// put a link to another folder in its place.</param>
public sealed class OwnMenuPackage(IMenuPackage package, IRegistry registry, ChangeRunner runner, bool isRaised = false) : IMenuPackage
{
    public string? FamilyName => package.FamilyName;

    public string? IncludedFamilyName => package.IncludedFamilyName;

    public MenuPackageState Read() => package.Read();

    /// <summary>The user has let the commands in, and was told where they go.</summary>
    public void Register() => Register(isAsked: true);

    /// <summary>Puts the package of this copy of the app in the place of an older one, and asks nobody. So the commands stay where they are: that is for the
    /// user to say.</summary>
    public void Renew() => Register(isAsked: false);

    private void Register(bool isAsked)
    {
        var before = package.FamilyName;
        Do(package.Register, isDone =>
        {
            if ((isDone ? package.FamilyName : package.IncludedFamilyName) is not { } family)
                return;

            if (before is not null && !string.Equals(before, family, StringComparison.OrdinalIgnoreCase))
                TryMake(menu => menu.CarryOwn(before, family, isGone: isDone));
            if (isAsked)
                TryMake(menu => menu.PlaceOwnFirst(family));
        });
    }

    public void Remove() => Do(package.Remove, _ => TryMake(menu => menu.ForgetOwn()));

    /// <summary>What Windows has not come to the end of it may still do, and nobody comes back for the rest then. What the switches say of a package that is
    /// not there has no effect.</summary>
    /// <param name="rest">Gets false when Windows is not done.</param>
    private static void Do(Action action, Action<bool> rest)
    {
        try
        {
            action();
        }
        catch (PackagesBusyException)
        {
            rest(false);
            throw;
        }

        rest(true);
    }

    /// <summary>The package is what the user has asked for. Without the rest its commands are in the menu all the same, or a key stays that nobody
    /// reads.</summary>
    private void TryMake(Func<ArrangedMenu, ChangePlan> plan)
    {
        if (isRaised)
            return;

        try
        {
            if (plan(new ArrangedMenu(registry)) is { Writes.Count: > 0 } change)
                runner.Make(change);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
