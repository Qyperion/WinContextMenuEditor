namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Where the keyboard goes on in a list that was filled anew.</summary>
internal static class NextLine
{
    /// <param name="now">The ids of the items of the new lines.</param>
    /// <param name="before">Those of the old ones.</param>
    /// <param name="at">The old line the user was on.</param>
    /// <param name="idNow">The id that the item of this line has by now.</param>
    /// <returns>The same line, or the one that has come into its place; -1 when there are none.</returns>
    public static int IndexIn(IReadOnlyList<string> now, IReadOnlyList<string> before, int at, string idNow)
    {
        var there = now.ToHashSet(StringComparer.Ordinal);
        foreach (var index in Enumerable.Range(at, before.Count - at).Concat(Enumerable.Range(0, at).Reverse()))
        {
            var id = index == at ? idNow : before[index];
            if (!there.Contains(id))
                continue;

            // An item that is in both menus has a line in each.
            var lines = Enumerable.Range(0, now.Count).Where(line => now[line] == id).ToList();
            return lines[Math.Min(before.Take(index).Count(other => other == before[index]), lines.Count - 1)];
        }

        return now.Count > 0 ? 0 : -1;
    }
}
