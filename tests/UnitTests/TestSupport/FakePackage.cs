using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.UnitTests.TestSupport;

internal sealed class FakePackage : IMenuPackage
{
    public MenuPackageState State { get; set; } = MenuPackageState.Registered;

    /// <summary>What Windows makes of the package that is registered next.</summary>
    public string Family { get; set; } = "WinContextMenuEditor_zbf2e7rmd6mea";

    public string? FamilyName { get; private set; } = "WinContextMenuEditor_zbf2e7rmd6mea";

    public string? IncludedFamilyName => Family;

    /// <summary>Windows takes no package, and takes none away.</summary>
    public bool IsStuck { get; set; }

    /// <summary>Windows is not done in time. It may still do what it was asked for.</summary>
    public bool IsBusy { get; set; }

    public MenuPackageState Read() => State;

    public void Register() => Bring(MenuPackageState.Registered, Family);

    public void Remove() => Bring(MenuPackageState.NotRegistered, family: null);

    private void Bring(MenuPackageState state, string? family)
    {
        if (IsStuck)
            throw new IOException("The service is off.");
        if (IsBusy)
            throw new PackagesBusyException();

        (State, FamilyName) = (state, family);
    }
}
