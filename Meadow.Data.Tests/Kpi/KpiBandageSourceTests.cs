using Meadow.Shared.Kpi;
using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Kpi;

/// <summary>
/// Die Quelle "Verbaende": eine Zeile je bandagierter Klaue, offen und entfernt. Jeder Fall hier
/// ist einer, bei dem ein Fehler eine plausible falsche Zahl ergaebe statt eines Absturzes.
/// </summary>
public class KpiBandageSourceTests
{
    private static readonly DateTime Today = KpiTestData.Now;

    private static ClawTreatment Claw(
        int id, string cow, DateTime date,
        bool lv = false, bool lh = false, bool rv = false, bool rh = false,
        int? lvFinding = null, bool rhBlock = false, bool removed = false)
        => new(id, cow, date,
            lvFinding, lv, false,
            null, lh, false,
            null, rv, false,
            null, rh, rhBlock,
            removed);

    /// <summary>
    /// Vier Verbaende: Behandlung 1 (Kuh 11, vor 20 Tagen, offen = ueberfaellig) an LV mit Befund
    /// Mortellaro und an RH mit Klotz; Behandlung 2 (Kuh 22, vor 3 Tagen) an RV; Behandlung 3
    /// (Kuh 11, vor 40 Tagen, entfernt) an LH. Behandlung 4 hat keinen Verband.
    /// </summary>
    private static FakeKpiLookups Farm()
    {
        var lookups = new FakeKpiLookups { Today = Today, BandageReminderDays = 14 };
        lookups.Collars["c1"] = "11";
        lookups.Collars["c2"] = "22";
        lookups.ClawFindings[1] = "Mortellaro";
        lookups.ClawTreatmentList.Add(Claw(1, "c1", Today.AddDays(-20), lv: true, rh: true, lvFinding: 1, rhBlock: true));
        lookups.ClawTreatmentList.Add(Claw(2, "c2", Today.AddDays(-3), rv: true));
        lookups.ClawTreatmentList.Add(Claw(3, "c1", Today.AddDays(-40), lh: true, removed: true));
        lookups.ClawTreatmentList.Add(Claw(4, "c2", Today.AddDays(-5)));
        return lookups;
    }

    private static KpiSourceInfo Source => KpiSourceRegistry.Find(KpiSourceId.Bandage)!;

    private static IReadOnlyList<KpiRow> Rows(FakeKpiLookups lookups) => Source.BuildRows(lookups);

    private static KpiRow At(IReadOnlyList<KpiRow> rows, string position)
        => rows.Single(r => r.TagValues(KpiTagKeys.ClawPosition).Contains(position));

    private static KpiResult Evaluate(KpiDefinition definition, FakeKpiLookups lookups)
        => KpiEvaluator.Evaluate(definition, Source, Rows(lookups), Today);

    private static KpiDefinition Count(params (string Key, string Value)[] filters)
    {
        var definition = new KpiDefinition { Source = KpiSourceId.Bandage, Measure = KpiMeasure.Count };
        foreach (var (key, value) in filters)
        {
            definition.Filters[key] = new List<string> { value };
        }

        return definition;
    }

    // ---- Deklaration ---------------------------------------------------

    [Fact]
    public void The_source_is_declared_like_a_recorded_treatment_source()
    {
        Assert.Equal("Verbände", Source.Label);
        Assert.Equal("Verband_Daten", Source.Route);
        Assert.False(Source.IsPlanned);
        Assert.True(Source.HasDate);
        Assert.False(Source.HasDosage);
        Assert.Equal(
            new[] { KpiMeasure.Count, KpiMeasure.CountDistinctCows, KpiMeasure.TopValue },
            Source.Measures);
        Assert.Equal(
            new[] { KpiGroupBy.Cow, KpiGroupBy.ClawPosition, KpiGroupBy.ClawFinding },
            Source.Groupings);
        Assert.Equal(
            new[]
            {
                KpiTagKeys.BandageStatus, KpiTagKeys.BandageOverdue, KpiTagKeys.ClawPosition,
                KpiTagKeys.ClawFinding, KpiTagKeys.Block, KpiTagKeys.Cow
            },
            Source.Tags.Select(t => t.Key));
    }

    // ---- Projektion ----------------------------------------------------

    [Fact]
    public void One_row_per_bandaged_claw_including_removed_ones()
    {
        Assert.Equal(4, Rows(Farm()).Count);
    }

    [Fact]
    public void Each_row_carries_its_claw_status_finding_block_and_cow()
    {
        var rows = Rows(Farm());

        var lv = At(rows, "LV");
        Assert.Equal("c1", lv.CowId);
        Assert.Equal("11", lv.CowLabel);
        Assert.Equal(Today.AddDays(-20), lv.Date);
        Assert.Null(lv.Dosage);
        Assert.Equal(new[] { KpiFlags.BandageOpen }, lv.TagValues(KpiTagKeys.BandageStatus));
        Assert.Equal(new[] { "Mortellaro" }, lv.TagValues(KpiTagKeys.ClawFinding));
        Assert.Equal(new[] { KpiFlags.WithoutBlock }, lv.TagValues(KpiTagKeys.Block));
        Assert.Equal(new[] { "11" }, lv.TagValues(KpiTagKeys.Cow));

        Assert.Equal(new[] { KpiFlags.BandageRemoved }, At(rows, "LH").TagValues(KpiTagKeys.BandageStatus));
    }

    [Fact]
    public void The_finding_belongs_to_that_claw_and_is_missing_when_none_was_recorded()
    {
        // RH sitzt an derselben Behandlung wie LV (Mortellaro), hat selbst aber keinen Befund.
        var rh = At(Rows(Farm()), "RH");

        Assert.Empty(rh.TagValues(KpiTagKeys.ClawFinding));
        Assert.Equal(new[] { KpiFlags.WithBlock }, rh.TagValues(KpiTagKeys.Block));
    }

    [Theory]
    [InlineData(13, KpiFlags.NotOverdue)]
    [InlineData(14, KpiFlags.Overdue)]
    public void Overdue_follows_the_reminder_setting(int daysAgo, string expected)
    {
        var lookups = new FakeKpiLookups { Today = Today, BandageReminderDays = 14 };
        lookups.ClawTreatmentList.Add(Claw(1, "c1", Today.AddDays(-daysAgo), lv: true));

        Assert.Equal(new[] { expected }, Assert.Single(Rows(lookups)).TagValues(KpiTagKeys.BandageOverdue));
    }

    [Fact]
    public void Overdue_reads_the_days_from_the_lookups_not_a_constant()
    {
        var lookups = new FakeKpiLookups { Today = Today, BandageReminderDays = 30 };
        lookups.ClawTreatmentList.Add(Claw(1, "c1", Today.AddDays(-20), lv: true));

        Assert.Equal(
            new[] { KpiFlags.NotOverdue },
            Assert.Single(Rows(lookups)).TagValues(KpiTagKeys.BandageOverdue));
    }

    [Fact]
    public void A_removed_bandage_is_never_overdue()
    {
        Assert.Equal(
            new[] { KpiFlags.NotOverdue },
            At(Rows(Farm()), "LH").TagValues(KpiTagKeys.BandageOverdue));
    }

    // ---- Auswertung ----------------------------------------------------

    [Fact]
    public void Counting_all_bandages_includes_removed_ones()
    {
        Assert.Equal(4d, Evaluate(Count(), Farm()).Number);
    }

    [Fact]
    public void Counting_open_bandages()
    {
        Assert.Equal(3d, Evaluate(Count((KpiTagKeys.BandageStatus, KpiFlags.BandageOpen)), Farm()).Number);
    }

    [Fact]
    public void Counting_overdue_bandages_counts_claws_not_treatments()
    {
        // Behandlung 1 ist ueberfaellig und traegt zwei Verbaende.
        Assert.Equal(2d, Evaluate(Count((KpiTagKeys.BandageOverdue, KpiFlags.Overdue)), Farm()).Number);
    }

    [Fact]
    public void Counting_cows_with_an_open_bandage()
    {
        var definition = Count((KpiTagKeys.BandageStatus, KpiFlags.BandageOpen));
        definition.Measure = KpiMeasure.CountDistinctCows;

        Assert.Equal(2d, Evaluate(definition, Farm()).Number);
    }

    [Theory]
    [InlineData(KpiTimeframe.Days7, 1d)]
    [InlineData(KpiTimeframe.Days30, 3d)]
    public void A_timeframe_counts_bandages_applied_in_the_window(KpiTimeframe timeframe, double expected)
    {
        var definition = Count();
        definition.Timeframe = timeframe;

        Assert.Equal(expected, Evaluate(definition, Farm()).Number);
    }

    [Fact]
    public void Top_claw_ranks_by_position()
    {
        var lookups = Farm();
        lookups.ClawTreatmentList.Add(Claw(5, "c2", Today.AddDays(-1), rh: true));

        var definition = new KpiDefinition
        {
            Source = KpiSourceId.Bandage, Measure = KpiMeasure.TopValue, GroupBy = KpiGroupBy.ClawPosition
        };

        Assert.Equal("RH", Evaluate(definition, lookups).Display);
    }

    [Fact]
    public void Top_finding_ranks_the_finding_on_the_bandaged_claw()
    {
        var definition = new KpiDefinition
        {
            Source = KpiSourceId.Bandage, Measure = KpiMeasure.TopValue, GroupBy = KpiGroupBy.ClawFinding
        };

        Assert.Equal("Mortellaro", Evaluate(definition, Farm()).Display);
    }
}
