namespace WinContextMenuEditor.Domain;

/// <summary>Where the app is developed and released.</summary>
public static class OwnRepository
{
    private const string Name = "Qyperion/WinContextMenuEditor";

    public static readonly Uri Page = new($"https://github.com/{Name}");

    /// <summary>Sets of commands that anybody may add to and take from.</summary>
    public static readonly Uri Commands = new($"{Page.AbsoluteUri}/tree/main/commands");

    /// <summary>The page of the newest release, with the files of all editions.</summary>
    public static readonly Uri Downloads = new($"{Page.AbsoluteUri}/releases/latest");

    /// <summary>Tells of the newest release that is neither a draft nor a preview.</summary>
    public static readonly Uri LatestRelease = new($"https://api.github.com/repos/{Name}/releases/latest");

    public static Uri PageOf(string tag) => new($"{Page.AbsoluteUri}/releases/tag/{Uri.EscapeDataString(tag)}");
}
