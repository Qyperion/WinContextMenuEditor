namespace WinContextMenuEditor.Application.SystemAccess;

public enum MenuPackageState
{
    /// <summary>This copy of the app was built without it.</summary>
    NotIncluded,

    /// <summary>This is the edition of the app for another processor than that of the computer.</summary>
    ForOtherProcessor,

    /// <summary>Windows would refuse it: the package has no signature, so that it takes developer mode, and that is off.</summary>
    NeedsDeveloperMode,
    NotRegistered,

    /// <summary>The files of what is registered are gone, and the menu shows nothing of it.</summary>
    Stale,

    /// <summary>What is registered is older than what this copy of the app brings. It goes on to work until it is renewed.</summary>
    Outdated,

    /// <summary>The same, but Windows would not take the new one: developer mode was turned off since.</summary>
    Behind,
    Registered,
}

/// <summary>The package by which Windows lets the user's commands into the modern menu; see <see cref="Domain.OwnPackage"/>. It is
/// registered for the current user, from a folder of its own: the app may be moved, updated or deleted, and the commands stay.</summary>
/// <remarks>None of it is for the thread of a window.</remarks>
public interface IMenuPackage
{
    MenuPackageState Read();

    /// <summary>The family name of what is registered, whichever copy of the app has done that; null for nothing. Windows makes it of the name and of who
    /// signed the package.</summary>
    /// <exception cref="IOException">Windows did not give the list of packages.</exception>
    string? FamilyName { get; }

    /// <summary>The one Windows gives to what this copy of the app brings, registered or not; null when it brings nothing.</summary>
    string? IncludedFamilyName { get; }

    /// <summary>Puts the package of this copy of the app in the place of whatever is registered.</summary>
    /// <exception cref="PackagesBusyException"/>
    /// <exception cref="IOException">Windows refused, and tells why.</exception>
    void Register();

    /// <exception cref="PackagesBusyException"/>
    /// <exception cref="IOException"/>
    void Remove();
}
