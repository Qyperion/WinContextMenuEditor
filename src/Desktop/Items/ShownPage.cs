using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Clicked;
using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Application.News;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>A page of the list: what it is called and which items it takes.</summary>
internal abstract record ShownPage(string Title)
{
    public abstract CatalogPage Of(MenuCatalog catalog, ShownItems shown);

    public abstract string HintFor(CatalogPage? page);

    /// <summary>What to ask the code behind an item on this page; null when there is nothing to ask.</summary>
    public virtual LookQuestion? QuestionOf(MenuItem item, MenuCatalog catalog) => LookQuestion.For(item);

    /// <summary>The same page with what this one leaves out, or without it; null for a page that has nothing to do with it.</summary>
    public virtual ShownPage? WithOtherTypes => null;

    /// <summary>True for a page that lists the items of all single types of files with the others, which takes seconds to read.</summary>
    public virtual bool HasTypes => false;

    /// <summary>True for the same page with other lines in it.</summary>
    public bool IsLike(ShownPage? other) => other?.GetType() == GetType() && this is SearchPage or AppsPage or LeftoversPage or NewsPage;
}

internal sealed record TargetPage(ClickTarget Target) : ShownPage(Wording.Of(Target).Title)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.Of(catalog, Target, shown);

    public override string HintFor(CatalogPage? page) => Wording.Of(Target).Hint;

    public override LookQuestion? QuestionOf(MenuItem item, MenuCatalog catalog) => LookQuestion.For(item, Target);
}

/// <summary>The menus of a single file, folder or drive.</summary>
/// <param name="Thing">Null until the user has chosen one.</param>
internal sealed record ThingPage(ClickedThing? Thing) : ShownPage(UiText.OneThing)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfClicked(catalog, shown);

    public override string HintFor(CatalogPage? page) => UiText.OneThingHint;

    public override LookQuestion? QuestionOf(MenuItem item, MenuCatalog catalog) => catalog.Clicked is { } menu ? LookQuestion.For(item, menu) : null;
}

internal sealed record TypePage(FileType Type) : ShownPage(UiText.FileTypes)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfType(catalog, shown);

    public override string HintFor(CatalogPage? page) => Type.IsKindOfFolder ? UiText.FileTypesHintOfFolders : UiText.FileTypesHint;

    public override LookQuestion? QuestionOf(MenuItem item, MenuCatalog catalog) => catalog.Type is { } type && type.Type == Type ? LookQuestion.For(item, type) : LookQuestion.For(item);
}

/// <summary>The submenu that makes new files.</summary>
internal sealed record NewFilesPage() : ShownPage(UiText.NewFiles)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfNewFiles(catalog, shown);

    public override string HintFor(CatalogPage? page) => UiText.NewFilesHint;
}

internal sealed record SendToPage() : ShownPage(UiText.SendTo)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfSendTo(catalog, shown);

    public override string HintFor(CatalogPage? page) => UiText.SendToHint;
}

internal sealed record OpenWithPage() : ShownPage(UiText.OpenWith)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfOpenWith(catalog, shown);

    public override string HintFor(CatalogPage? page) => UiText.OpenWithHint;
}

/// <summary>The menu under Win+X.</summary>
internal sealed record WinXPage() : ShownPage(UiText.WinX)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfWinX(catalog, shown);

    public override string HintFor(CatalogPage? page) => UiText.WinXHint;
}

/// <summary>What the user made with this app.</summary>
internal sealed record OwnPage() : ShownPage(UiText.MyCommands)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfOwn(catalog, shown);

    public override string HintFor(CatalogPage? page) => UiText.MyCommandsHint;
}

internal sealed record AppsPage(bool IsWithTypes = false) : ShownPage(UiText.ByApp)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.ByApp(catalog, shown, IsWithTypes);

    public override string HintFor(CatalogPage? page) => IsWithTypes ? UiText.ByAppWithTypesHint : UiText.ByAppHint;

    public override ShownPage? WithOtherTypes => new AppsPage(!IsWithTypes);

    public override bool HasTypes => IsWithTypes;
}

/// <summary>What removed apps have left behind.</summary>
internal sealed record LeftoversPage(bool IsWithTypes = false) : ShownPage(UiText.Leftovers)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfLeftovers(catalog, IsWithTypes);

    public override string HintFor(CatalogPage? page) => page?.Groups.Any(group => group.Items.Any(item => item.Lock is ItemLock.OpensFiles)) is true
        ? UiText.Sentences(UiText.LeftoversHint, UiText.LeftoversDoubleClickHint)
        : UiText.LeftoversHint;

    public override ShownPage? WithOtherTypes => new LeftoversPage(!IsWithTypes);

    public override bool HasTypes => IsWithTypes;
}

/// <summary>What one of the suggestions stands for.</summary>
internal sealed record SuggestedPage(KnownItem Known) : ShownPage(UiText.Suggested(Known.Id))
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfKnown(catalog, Known, shown);

    public override string HintFor(CatalogPage? page) =>
        page?.Groups.Any(group => group.Items.Any(item => !item.CanBeSwitched)) is true ? UiText.Sentences(UiText.SuggestedItemsHint, UiText.SuggestedLockedHint) : UiText.SuggestedItemsHint;

    public override bool HasTypes => true;
}

/// <summary>What other programs have added to the menus since the user looked last.</summary>
internal sealed record NewsPage(IReadOnlyList<NewsEntry> News) : ShownPage(UiText.News)
{
    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.OfNews(catalog, News);

    public override string HintFor(CatalogPage? page) => UiText.NewsHint;
}

internal sealed record SearchPage(SearchQuery Query) : ShownPage(UiText.SearchResults)
{
    /// <summary>What the extensions are known to show by now.</summary>
    public ShownTexts Texts { get; init; } = ShownTexts.None;

    public override CatalogPage Of(MenuCatalog catalog, ShownItems shown) => CatalogPage.Of(catalog, Query, shown, Texts);

    public override string HintFor(CatalogPage? page) => page is null ? "" : UiText.Found(page.Count);

    // Whoever has found an item by its words wants to see them there, and it may show others for another thing.
    public override LookQuestion? QuestionOf(MenuItem item, MenuCatalog catalog) => Texts.Find(Query, item)?.Question ?? base.QuestionOf(item, catalog);
}
