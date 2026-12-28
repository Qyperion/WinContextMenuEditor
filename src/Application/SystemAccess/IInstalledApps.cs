using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

public interface IInstalledApps
{
    /// <summary>What the list of apps in the Start menu has, by name. It takes noticeable time.</summary>
    /// <exception cref="IOException">Windows did not give the list.</exception>
    IReadOnlyList<InstalledApp> OfCurrentUser();
}

/// <param name="Program">What starts it: a program, or a link for an app of the Store, which Windows starts by its id alone. By that it is only opened, and
/// gets no file.</param>
/// <param name="Arguments">What the Start menu gives to the program.</param>
public sealed record InstalledApp(string Name, string Program, string Arguments)
{
    /// <summary>The start of the link to an app by its id.</summary>
    public const string ById = @"shell:AppsFolder\";

    public bool IsProgram => CommandLine.IsProgram(Program);

    /// <summary>True for an app of the Store that has a name to start it by like a program. The file of that name is empty: it has no icon.</summary>
    public bool IsStoreProgram { get; init; }

    /// <summary>The picture that an app of the Store has in its package; null for any other, and for one without.</summary>
    public AppPicture? Picture { get; init; }

    /// <summary>True for a program that has its icon in itself.</summary>
    public bool HasIconInside => IsProgram && !IsStoreProgram;

    public IconSource? Icon => HasIconInside ? new ModuleIcon(Program, 0) : Picture?.Image;
}

/// <param name="Id">What Windows calls the app: its package, and the app in that.</param>
public sealed record AppPicture(string Id, ImageIcon Image);
