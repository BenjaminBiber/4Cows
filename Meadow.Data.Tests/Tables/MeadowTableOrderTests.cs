using Meadow.Client.Components.Ui;

namespace Meadow.Data.Tests.Tables;

/// <summary>
/// Die Reihenfolge der MeadowTable. Sie zaehlt, weil die Spaltensortierung
/// sonst jede Vorab-Reihenfolge der Seite ueberschreibt: die Halsband-Treffer
/// einer Ziffernsuche sollen oben stehen, egal nach welcher Spalte sortiert
/// ist.
/// </summary>
public class MeadowTableOrderTests
{
    private sealed record Row(string Name, int? Number, bool Pinned = false);

    private static IComparable? ByNumber(Row r) => r.Number;

    private static List<string> Names(IEnumerable<Row> rows) => rows.Select(r => r.Name).ToList();

    [Fact]
    public void Pinned_rows_come_first_and_each_group_keeps_the_column_sort()
    {
        var rows = new[]
        {
            new Row("a", 1),
            new Row("b", 9, Pinned: true),
            new Row("c", 5),
            new Row("d", 3, Pinned: true)
        };

        var sorted = MeadowTableOrder.Sort(rows, ByNumber, descending: false, r => r.Pinned);

        Assert.Equal(new[] { "d", "b", "a", "c" }, Names(sorted));
    }

    [Fact]
    public void Pinned_rows_stay_on_top_when_sorting_descending()
    {
        var rows = new[]
        {
            new Row("a", 1),
            new Row("b", 9, Pinned: true),
            new Row("c", 5),
            new Row("d", 3, Pinned: true)
        };

        var sorted = MeadowTableOrder.Sort(rows, ByNumber, descending: true, r => r.Pinned);

        Assert.Equal(new[] { "b", "d", "c", "a" }, Names(sorted));
    }

    [Fact]
    public void Nulls_go_last_inside_each_group()
    {
        var rows = new[]
        {
            new Row("a", null, Pinned: true),
            new Row("b", 2, Pinned: true),
            new Row("c", null),
            new Row("d", 1)
        };

        var sorted = MeadowTableOrder.Sort(rows, ByNumber, descending: false, r => r.Pinned);

        Assert.Equal(new[] { "b", "a", "d", "c" }, Names(sorted));
    }

    [Fact]
    public void Without_a_sort_column_pinned_rows_still_come_first_in_input_order()
    {
        var rows = new[]
        {
            new Row("a", 1),
            new Row("b", 2, Pinned: true),
            new Row("c", 3),
            new Row("d", 4, Pinned: true)
        };

        var sorted = MeadowTableOrder.Sort(rows, sortBy: null, descending: false, r => r.Pinned);

        Assert.Equal(new[] { "b", "d", "a", "c" }, Names(sorted));
    }

    [Fact]
    public void Without_pinning_only_the_column_sort_applies()
    {
        var rows = new[] { new Row("a", 3), new Row("b", null), new Row("c", 1) };

        var sorted = MeadowTableOrder.Sort(rows, ByNumber, descending: true, pinToTop: null);

        Assert.Equal(new[] { "a", "c", "b" }, Names(sorted));
    }
}
