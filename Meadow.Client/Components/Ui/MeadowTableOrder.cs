namespace Meadow.Client.Components.Ui;

/// <summary>
/// Die Reihenfolge der MeadowTable, aus der Komponente gezogen, damit sie
/// ohne Renderer testbar ist.
///
/// Angeheftete Zeilen (z. B. die Halsband-Treffer einer Ziffernsuche) stehen
/// IMMER oben - die Spaltensortierung gilt nur innerhalb der beiden Gruppen.
/// Ohne diesen Vorrang wuerde jede Sortierung nach Halsband oder Datum die
/// Treffer wieder zwischen die Ohrmarken-Zeilen mischen. Nulls stehen wie
/// bisher in beiden Richtungen hinten, jetzt eben je Gruppe.
/// </summary>
public static class MeadowTableOrder
{
    public static List<TItem> Sort<TItem>(
        IEnumerable<TItem> items,
        Func<TItem, IComparable?>? sortBy,
        bool descending,
        Func<TItem, bool>? pinToTop)
    {
        // OrderBy ist stabil: ohne Anheften und ohne Spalte bleibt die
        // Reihenfolge der Seite unangetastet.
        var query = items.OrderBy(i => pinToTop is not null && !pinToTop(i));

        if (sortBy is null)
        {
            return query.ToList();
        }

        query = query.ThenBy(i => sortBy(i) is null);
        return (descending ? query.ThenByDescending(sortBy) : query.ThenBy(sortBy)).ToList();
    }
}
