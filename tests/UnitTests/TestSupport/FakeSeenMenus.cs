using WinContextMenuEditor.Application.News;

namespace WinContextMenuEditor.UnitTests.TestSupport;

internal sealed class FakeSeenMenus : ISeenMenus
{
    public SeenMenus? Kept { get; set; }

    /// <summary>Whoever would change something makes a mistake.</summary>
    public bool IsClosed { get; set; }

    public SeenMenus? Read() => Kept;

    public void Change(Func<SeenMenus?, SeenMenus?> change) => Kept = IsClosed ? throw new InvalidOperationException("Nothing is to be changed.") : change(Kept) ?? Kept;

    public void Clear() => Kept = null;
}
