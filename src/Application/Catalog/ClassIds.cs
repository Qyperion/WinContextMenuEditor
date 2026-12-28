namespace WinContextMenuEditor.Application.Catalog;

public static class ClassIds
{
    /// <summary>Class ids are compared as numbers: programs write them in either case, and some leave out the braces.</summary>
    public static Guid? Parse(string? text) => Guid.TryParse(text, out var id) ? id : null;

    public static string Text(Guid id) => id.ToString("B").ToUpperInvariant();
}
