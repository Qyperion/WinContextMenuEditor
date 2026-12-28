using System.Collections.ObjectModel;

namespace WinContextMenuEditor.Desktop;

internal static class ShownLines
{
    /// <summary>Brings the lines of a list up to date. Those that are the same stay: the keyboard may be on one of them.</summary>
    /// <returns>True when there is one among them that was not there before.</returns>
    public static bool Renew<T>(this ObservableCollection<T> shown, IReadOnlyList<T> now)
    {
        foreach (var gone in shown.Except(now).ToList())
            shown.Remove(gone);

        var hasNew = false;
        for (var index = 0; index < now.Count; index++)
        {
            if (index < shown.Count && Equals(shown[index], now[index]))
                continue;

            hasNew |= !shown.Contains(now[index]);
            shown.Insert(index, now[index]);
        }

        while (shown.Count > now.Count)
            shown.RemoveAt(now.Count);
        return hasNew;
    }
}
