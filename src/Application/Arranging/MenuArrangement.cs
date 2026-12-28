using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Arranging;

/// <summary>How the modern menu is arranged that the user can arrange. There is one only where Windows has that menu.</summary>
/// <param name="Switches">The <see cref="MenuSwitch.OfMenu"/>, in that order.</param>
/// <param name="IsProtected">True when Windows takes the switches from nobody but its own page of settings. They are only shown then.</param>
/// <param name="OwnCommands">Null as long as the user's own commands are not let into the menu.</param>
public sealed record MenuArrangement(IReadOnlyList<MenuSwitchState> Switches, bool IsProtected, OwnCommandsPlace? OwnCommands)
{
    /// <summary>The commands of Windows, and the apps that somebody has given a place.</summary>
    public IReadOnlyList<MenuSwitchState> Others { get; init; } = [];

    public bool IsOn(MenuSwitch option) => Switches.Single(state => state.Switch == option).IsOn;

    /// <summary>True when "Show more options" is in the menu. Without it only Shift with a right-click opens the classic one.</summary>
    public bool HasMoreOptions => IsOn(MenuSwitch.ShowMore);

    /// <summary>True when nothing was moved between the two, here or in the settings of Windows.</summary>
    public bool IsSameAs(MenuArrangement other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return (IsProtected, OwnCommands) == (other.IsProtected, other.OwnCommands) && Switches.SequenceEqual(other.Switches) && Others.SequenceEqual(other.Others);
    }
}

/// <summary>Where the user's own commands are.</summary>
/// <param name="FamilyName">That of the package that brings them.</param>
/// <param name="IsChosen">False when nobody has said where: they are under "App extensions" then, where few will look for them.</param>
public sealed record OwnCommandsPlace(string FamilyName, ArrangedPlace Place, bool IsChosen)
{
    /// <summary>See <see cref="MenuSwitchState.Problem"/>.</summary>
    public ReadProblem? Problem { get; init; }
}

/// <summary>A switch whose value keeps the modern menu from opening.</summary>
/// <param name="Name">The command or the app; null for a switch of the menu itself, and for the own commands of the user.</param>
public sealed record BrokenSwitch(MenuSwitch Switch, ReadProblem Problem, string? Name);
