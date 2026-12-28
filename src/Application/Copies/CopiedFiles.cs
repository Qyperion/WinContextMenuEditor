using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Copies;

/// <summary>Finds the items under Win+X again. There the name of a file tells its place, so an item that was moved has another one, and
/// Windows itself has two items that differ in nothing but that.</summary>
internal static class CopiedFiles
{
    /// <returns>The items that are there now by the ids of those in the copy.</returns>
    public static Dictionary<string, WinXItem> Match(IEnumerable<CopiedItem> copied, IEnumerable<WinXItem> now, Func<WinXItem, CopiedFile, bool> areSame)
    {
        var wanted = copied.OfType<CopiedFile>().Where(file => file.Folder is MenuFolder.WinX).ToList();
        var left = now.ToList();
        var found = new Dictionary<string, WinXItem>(StringComparer.OrdinalIgnoreCase);

        // The surest sign first: a later one must not take what an earlier one would have found.
        Take((item, file) => string.Equals(item.ActivePath, FileItemReader.ActivePathOf(file.Path), StringComparison.OrdinalIgnoreCase));
        Take((item, file) => HasLabelOf(item, file) && areSame(item, file));
        Take(HasLabelOf);
        return found;

        void Take(Func<WinXItem, CopiedFile, bool> fits)
        {
            foreach (var file in wanted.Where(file => !found.ContainsKey(file.Id)))
            {
                if (left.Find(item => fits(item, file)) is not { } item)
                    continue;

                left.Remove(item);
                found.Add(file.Id, item);
            }
        }
    }

    private static bool HasLabelOf(WinXItem item, CopiedFile file) =>
        string.Equals(FileItemReader.LabelOf(item.ActivePath), FileItemReader.LabelOf(FileItemReader.ActivePathOf(file.Path)), StringComparison.OrdinalIgnoreCase);
}
