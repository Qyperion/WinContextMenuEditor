using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Looks;

namespace WinContextMenuEditor.Desktop.Looks;

/// <summary>What there is to ask of the menus of all usual things. The page Speed asks it to know how long they wait, and the search to know what they show: whoever has done one has
/// the other as well.</summary>
internal sealed class SurveyedMenus(MenuCatalogReader reader, Looker looker)
{
    private (MenuCatalog Catalog, Task<IReadOnlyList<SurveyQuestion>> Asked)? _last;

    public Looker Looker => looker;

    /// <summary>True once somebody wanted to know. Before that there is no need to find out what there would be to ask.</summary>
    public bool WereAsked { get; private set; }

    /// <summary>Reads the menus of the things beside the catalog.</summary>
    public Task<IReadOnlyList<SurveyQuestion>> QuestionsAsync(MenuCatalog catalog)
    {
        if (_last is not { } last || !ReferenceEquals(last.Catalog, catalog))
            _last = last = (catalog, Task.Run(() => MenuSurvey.QuestionsIn(catalog, reader)));
        return last.Asked;
    }

    /// <inheritdoc cref="Looker.AskAllAsync(IReadOnlyList{LookQuestion}, Action{int}, CancellationToken, bool)"/>
    public Task AskAsync(IReadOnlyList<SurveyQuestion> asked, Action<int> next, CancellationToken cancellation, bool leavesKnown = false)
    {
        WereAsked = true;
        return looker.AskAllAsync(asked.Select(entry => entry.Question).ToList(), next, cancellation, leavesKnown);
    }

    /// <summary>The user wants to know everything anew.</summary>
    public void Forget() => WereAsked = false;
}
