using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Finds where else files have an item. What there is by name is read once, as soon as somebody may ask for it, and not in the way of anything else.</summary>
internal sealed class SameItemsFinder(MenuCatalogReader reader)
{
    private Task<TypePlaces>? _places;
    private IReadOnlyList<string> _extensions = [];

    /// <summary>Begins to read, if that was not done yet. What the switches of this app do changes no names.</summary>
    public Task<TypePlaces> Prepare(MenuCatalog catalog)
    {
        if (_places is null || _places.IsFaulted || !_extensions.SequenceEqual(catalog.Extensions, StringComparer.OrdinalIgnoreCase))
            (_extensions, _places) = (catalog.Extensions, Task.Run(() => reader.ReadTypePlaces(catalog)));
        return _places;
    }

    /// <returns>Null for an item that is nowhere else by itself.</returns>
    public async Task<SameItems?> OfAsync(MenuCatalog catalog, MenuItem item)
    {
        if (item is not ClassicMenuItem { Place.IsFileType: true })
            return null;

        var places = await Prepare(catalog);
        return await Task.Run(() => reader.SameAs(catalog, places, item));
    }

    /// <summary>Something else may have registered or taken away items since.</summary>
    public void Forget() => _places = null;
}
