using Meadow.Client.Components.Ui;
using Meadow.Shared.Kpi;
using Meadow.Shared.Models;
using Microsoft.AspNetCore.Components;

namespace Meadow.Data.Tests.Kpi;

/// <summary>
/// The other half of the drill-down, which had no tests at all: KpiDrillDownUrl builds the link,
/// and THESE adapters lay it onto the pages' existing filter objects.
///
/// The gap that made this worth writing: the claw table was the only one of the four without a
/// Range, so "range=30" arrived and was dropped on the floor. The tile said 4 and the table behind
/// it opened all 80 rows - exactly the disagreement KpiTimeframe was pinned to DateRange to avoid.
/// </summary>
public class KpiDrillDownApplyTests
{
    /// <summary>
    /// The smallest NavigationManager that can hold a URI. The adapters only ever read Uri.
    /// </summary>
    private sealed class FakeNav : NavigationManager
    {
        public FakeNav(string query)
            => Initialize("http://localhost/", "http://localhost/Klauen_Daten" + query);
    }

    private static string Link(KpiDefinition definition, string? label = null)
        => KpiDrillDownUrl.Build(new KpiTileModel
        {
            Kpi = new KPI { Kind = (int)KpiKind.Builder, Definition = KpiDefinition.Serialize(definition) },
            Result = new KpiResult { State = KpiResultState.Ok, Display = "1", Label = label }
        });

    private static string QueryOf(string href)
    {
        var index = href.IndexOf('?');
        return index < 0 ? "" : href[index..];
    }

    [Theory]
    [InlineData(KpiTimeframe.Days7, DateRange.Days7)]
    [InlineData(KpiTimeframe.Days30, DateRange.Days30)]
    [InlineData(KpiTimeframe.Days90, DateRange.Days90)]
    public void A_claw_tile_carries_its_timeframe_into_the_claw_table(
        KpiTimeframe timeframe, DateRange expected)
    {
        var definition = KpiTestData.Definition(
            source: KpiSourceId.ClawTreatment, timeframe: timeframe);

        var filter = new ClawTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav(QueryOf(Link(definition))));

        Assert.Equal(expected, filter.Range);
    }

    [Fact]
    public void A_claw_tile_without_a_timeframe_leaves_the_table_alone()
    {
        // "All" writes no range at all, and the page keeps whatever the user had set.
        var filter = new ClawTableFilter { Range = DateRange.Days7 };

        KpiDrillDown.ApplyTo(
            filter,
            new FakeNav(QueryOf(Link(KpiTestData.Definition(source: KpiSourceId.ClawTreatment)))));

        Assert.Equal(DateRange.Days7, filter.Range);
    }

    [Fact]
    public void An_unknown_range_leaves_the_table_alone_instead_of_guessing()
    {
        // The adapters used to read "7 => Days7, 30 => Days30, _ => unchanged". That silently did
        // nothing for a 90 - and would do nothing for whatever comes next.
        var filter = new ClawTableFilter { Range = DateRange.Days30 };

        KpiDrillDown.ApplyTo(filter, new FakeNav("?range=45"));

        Assert.Equal(DateRange.Days30, filter.Range);
    }

    [Theory]
    [InlineData(KpiTimeframe.Days90, DateRange.Days90)]
    [InlineData(KpiTimeframe.Days7, DateRange.Days7)]
    public void A_cow_tile_carries_its_timeframe_into_the_cow_table(
        KpiTimeframe timeframe, DateRange expected)
    {
        var definition = KpiTestData.Definition(timeframe: timeframe);

        var filter = new CowTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav(QueryOf(Link(definition))));

        Assert.Equal(expected, filter.Range);
    }

    [Fact]
    public void A_planned_tile_carries_ninety_days_forward()
    {
        var definition = KpiTestData.Definition(
            source: KpiSourceId.PlannedCowTreatment, timeframe: KpiTimeframe.Days90);

        var filter = new PlannedCowTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav(QueryOf(Link(definition))));

        Assert.Equal(PlannedDateRange.Next90, filter.Range);
    }

    [Fact]
    public void A_reason_filter_reaches_the_cow_tables_reason_chips()
    {
        var definition = KpiTestData.Definition();
        definition.Filters[KpiTagKeys.Reason] = new List<string> { "Mastitis", KpiFlags.NoReason };

        var filter = new CowTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav(QueryOf(Link(definition))));

        Assert.Equal(2, filter.Reasons.Count);
        Assert.Contains("Mastitis", filter.Reasons);
        Assert.Contains(KpiFlags.NoReason, filter.Reasons);
    }

    [Fact]
    public void A_reason_filter_reaches_the_planned_cow_table_too()
    {
        var definition = KpiTestData.Definition(source: KpiSourceId.PlannedCowTreatment);
        definition.Filters[KpiTagKeys.Reason] = new List<string> { "Mastitis" };

        var filter = new PlannedCowTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav(QueryOf(Link(definition))));

        Assert.Contains("Mastitis", filter.Reasons);
    }

    [Fact]
    public void The_settings_preview_link_carries_the_filters_the_url_column_used_to_drop()
    {
        // The list printed KPI.Url, which for a builder KPI is only the bare route - the fallback
        // for an unreadable definition, not the target a click takes.
        var definition = KpiTestData.Definition(timeframe: KpiTimeframe.Days30);
        definition.Filters[KpiTagKeys.Medicine] = new List<string> { "Penicillin" };

        var kpi = new KPI
        {
            Kind = (int)KpiKind.Builder,
            Definition = KpiDefinition.Serialize(definition),
            Url = "Kuh_Daten"
        };

        var preview = KpiDrillDownUrl.Build(kpi);

        Assert.Contains("medicine=Penicillin", preview);
        Assert.Contains("range=30", preview);
    }

    [Fact]
    public void The_preview_link_of_a_sql_kpi_is_still_its_hand_typed_url()
    {
        var kpi = new KPI { Kind = (int)KpiKind.Sql, Url = "Klauen_Daten", Script = "SELECT 1 AS value" };

        Assert.Equal("Klauen_Daten", KpiDrillDownUrl.Build(kpi));
    }

    [Fact]
    public void The_claw_range_counts_towards_the_filter_badge()
    {
        // The badge, "reset" and the row counter all read ActiveCount. A range that filtered rows
        // without showing up there would look like a bug in the table.
        var filter = new ClawTableFilter();
        Assert.Equal(0, filter.ActiveCount);

        filter.Range = DateRange.Days30;
        Assert.Equal(1, filter.ActiveCount);

        filter.Reset();
        Assert.Equal(DateRange.All, filter.Range);
    }

    // ---- Verbaende-Seite -----------------------------------------------

    [Fact]
    public void A_bandage_link_with_both_states_opens_all_bandages()
    {
        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav("?bandageStatus=Offen,Entfernt"));

        Assert.Equal(FlagStates.Any, filter.Status);
    }

    [Fact]
    public void A_bandage_link_with_one_state_opens_that_state()
    {
        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav("?bandageStatus=Entfernt"));

        Assert.Equal(KpiFlags.BandageRemoved, filter.Status);
    }

    [Fact]
    public void A_bandage_link_without_a_state_keeps_the_open_default()
    {
        // Ein Lesezeichen oder handgeschriebener Link ohne Status darf die Seite nicht auf "Alle"
        // umstellen - die Seite war immer eine Liste offener Verbaende.
        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav("?clawPosition=LV"));

        Assert.Equal(KpiFlags.BandageOpen, filter.Status);
        Assert.Equal(new[] { "LV" }, filter.Positions);
    }

    [Fact]
    public void A_bandage_link_carries_every_group_onto_the_page()
    {
        var query = "?bandageOverdue=" + Uri.EscapeDataString(KpiFlags.Overdue)
                    + "&clawFinding=Mortellaro"
                    + "&block=" + Uri.EscapeDataString(KpiFlags.WithBlock)
                    + "&cow=11"
                    + "&range=30";

        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav(query));

        Assert.Equal(KpiFlags.Overdue, filter.Overdue);
        Assert.Equal(new[] { "Mortellaro" }, filter.Findings);
        Assert.Equal(KpiFlags.WithBlock, filter.Block);
        Assert.Equal(new[] { "11" }, filter.Cows);
        Assert.Equal(DateRange.Days30, filter.Range);
    }

    // ---- Rundreise Verbaende: Kachel -> Link -> Seite ------------------

    private sealed class FakeNavAt : NavigationManager
    {
        public FakeNavAt(string href) => Initialize("http://localhost/", "http://localhost/" + href);
    }

    private static ClawTreatment BandageClaw(
        int id, string cow, DateTime date,
        bool lv = false, bool lh = false, bool rv = false, bool rh = false,
        int? lvFinding = null, bool rhBlock = false, bool removed = false)
        => new(id, cow, date,
            lvFinding, lv, false,
            null, lh, false,
            null, rv, false,
            null, rh, rhBlock,
            removed);

    public static TheoryData<string, KpiDefinition> BandageDefinitions()
    {
        KpiDefinition With(string key, string value, KpiTimeframe timeframe = KpiTimeframe.All)
            => new()
            {
                Source = KpiSourceId.Bandage,
                Timeframe = timeframe,
                Filters = { [key] = new List<string> { value } }
            };

        return new TheoryData<string, KpiDefinition>
        {
            { "alle", new KpiDefinition { Source = KpiSourceId.Bandage } },
            { "alle 7 Tage", new KpiDefinition { Source = KpiSourceId.Bandage, Timeframe = KpiTimeframe.Days7 } },
            { "offen", With(KpiTagKeys.BandageStatus, KpiFlags.BandageOpen) },
            { "entfernt", With(KpiTagKeys.BandageStatus, KpiFlags.BandageRemoved) },
            { "ueberfaellig", With(KpiTagKeys.BandageOverdue, KpiFlags.Overdue) },
            { "nicht ueberfaellig", With(KpiTagKeys.BandageOverdue, KpiFlags.NotOverdue) },
            { "klaue RH", With(KpiTagKeys.ClawPosition, "RH") },
            { "befund", With(KpiTagKeys.ClawFinding, "Mortellaro") },
            { "klotz", With(KpiTagKeys.Block, KpiFlags.WithBlock) },
            { "kuh 11 / 30 Tage", With(KpiTagKeys.Cow, "11", KpiTimeframe.Days30) }
        };
    }

    [Theory]
    [MemberData(nameof(BandageDefinitions))]
    public void The_bandage_tile_and_the_bandage_page_count_the_same_bandages(
        string name, KpiDefinition definition)
    {
        // DateRanges.Matches auf der Seite liest die Uhr selbst, also rechnet auch die Kachel
        // mit dem echten heute.
        var today = DateTime.Today;
        var lookups = new FakeKpiLookups { Today = today, BandageReminderDays = 14 };
        lookups.Collars["c1"] = "11";
        lookups.Collars["c2"] = "22";
        lookups.ClawFindings[1] = "Mortellaro";
        lookups.ClawTreatmentList.Add(BandageClaw(1, "c1", today.AddDays(-20), lv: true, rh: true, lvFinding: 1, rhBlock: true));
        lookups.ClawTreatmentList.Add(BandageClaw(2, "c2", today.AddDays(-3), rv: true));
        lookups.ClawTreatmentList.Add(BandageClaw(3, "c1", today.AddDays(-40), lh: true, removed: true));
        lookups.ClawTreatmentList.Add(BandageClaw(4, "c2", today.AddDays(-5)));

        var source = KpiSourceRegistry.Find(KpiSourceId.Bandage)!;
        var tile = KpiEvaluator.Evaluate(definition, source, source.BuildRows(lookups), today);

        var href = KpiDrillDownUrl.Build(new KpiTileModel
        {
            Kpi = new KPI { Kind = (int)KpiKind.Builder, Definition = KpiDefinition.Serialize(definition) },
            Result = tile
        });

        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNavAt(href));

        var shown = BandagedClaw.ProjectAll(lookups.ClawTreatmentList, lookups.ClawFindingName)
            .Count(r => filter.Matches(r, lookups.CollarLabel(r.CowId), lookups.BandageReminderDays, today));

        Assert.True(tile.Number.HasValue, name);
        Assert.Equal((int)tile.Number.Value, shown);
    }
}
