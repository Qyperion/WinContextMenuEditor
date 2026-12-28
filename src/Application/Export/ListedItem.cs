using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Export;

/// <summary>What a list tells of an item in the terms of Windows, by which it is found again on another computer.</summary>
/// <param name="Starts">The command line, or the file whose code does the work; empty when nobody knows it.</param>
/// <param name="Registered">The keys, each in a line, the package or the file that makes the item.</param>
/// <param name="ClassId">The class whose code stands behind it; empty when it has none.</param>
public sealed record ListedItem(string Starts, string Registered, string ClassId)
{
    public static ListedItem Of(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var starts = item switch
        {
            OpenWithItem program => program.Command,
            FileItem { Target.Length: > 0 } shortcut => $"{shortcut.Target} {shortcut.Arguments}".TrimEnd(),
            NewFileItem { Template: { Content: NewFileContent.Copy or NewFileContent.Program, Detail.Length: > 0 } template } => template.Detail,
            PackagedNewFile { Template.Detail: { Length: > 0 } copied } => copied,
            _ => (item.Parts[0] as IKeyedCommand)?.Command,
        };
        var registered = item switch
        {
            IOfPackage packaged => packaged.Package.FullName,
            FileItem file => file.File.ToString(),
            SwitchedCommand command => command.Key.ToString(),
            _ => string.Join('\n', item.AllKeys),
        };
        return new ListedItem(string.IsNullOrWhiteSpace(starts) ? item.Owner.File ?? "" : starts, registered, item.ClassOfCode is { } classId ? ClassIds.Text(classId) : "");
    }
}
