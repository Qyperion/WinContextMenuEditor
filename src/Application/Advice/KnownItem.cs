using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Advice;

public enum AdviceGroup
{
    /// <summary>Many turn it off, and next to nothing is lost.</summary>
    HardlyMissed,

    /// <summary>It is of use to some, so only the user can tell.</summary>
    OnlyIfUnused,
}

/// <summary>An item, or a few that belong together, that many people turn off.</summary>
/// <param name="Id">What its texts are named after.</param>
/// <param name="Signs">One of them is enough.</param>
public sealed record KnownItem(string Id, AdviceGroup Group, params IReadOnlyList<ItemSign> Signs)
{
    /// <summary>What does the same in its place: only where one of these is in the menu is it told that the item can go. None for one that can go anywhere.</summary>
    public IReadOnlyList<ItemSign> OnlyBeside { get; init; } = [];

    /// <summary>True for what only a company has a use for, so that nobody there is told to turn it off.</summary>
    public bool IsForWork { get; init; }

    public bool Fits(MenuItem item) => Signs.Any(sign => sign.Fits(item));
}
