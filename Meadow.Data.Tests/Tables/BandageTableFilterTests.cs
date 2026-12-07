using Meadow.Client.Components.Ui;
using Meadow.Shared.Kpi;
using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Tables;

public class BandageTableFilterTests
{
    // DateRanges.Matches liest die Uhr selbst - deshalb hier die echte.
    private static readonly DateTime Today = DateTime.Today;

    private static BandagedClaw Row(
        HoofPosition position = HoofPosition.LV, string finding = "", bool block = false,
        int daysAgo = 3, bool removed = false)
        => new(1, "c1", position, finding, block, Today.AddDays(-daysAgo), removed);

    private static bool Shows(BandageTableFilter filter, BandagedClaw row, string collar = "11")
        => filter.Matches(row, collar, 14, Today);

    [Fact]
    public void By_default_only_open_bandages_are_shown()
    {
        var filter = new BandageTableFilter();

        Assert.Equal(KpiFlags.BandageOpen, filter.Status);
        Assert.True(Shows(filter, Row()));
        Assert.False(Shows(filter, Row(removed: true)));
    }

    [Fact]
    public void Status_removed_and_all()
    {
        var removedOnly = new BandageTableFilter { Status = KpiFlags.BandageRemoved };
        Assert.False(Shows(removedOnly, Row()));
        Assert.True(Shows(removedOnly, Row(removed: true)));

        var all = new BandageTableFilter { Status = FlagStates.Any };
        Assert.True(Shows(all, Row()));
        Assert.True(Shows(all, Row(removed: true)));
    }

    [Fact]
    public void Overdue_uses_the_reminder_days()
    {
        var filter = new BandageTableFilter { Overdue = KpiFlags.Overdue };

        Assert.True(filter.OnlyOverdue);
        Assert.False(Shows(filter, Row(daysAgo: 13)));
        Assert.True(Shows(filter, Row(daysAgo: 14)));

        var notOverdue = new BandageTableFilter { Overdue = KpiFlags.NotOverdue };
        Assert.True(Shows(notOverdue, Row(daysAgo: 13)));
        Assert.False(Shows(notOverdue, Row(daysAgo: 14)));
    }

    [Fact]
    public void Claw_finding_block_and_cow_narrow_the_list()
    {
        var filter = new BandageTableFilter { Block = KpiFlags.WithBlock };
        filter.Positions.Add("RH");
        filter.Findings.Add("mortellaro");
        filter.Cows.Add("11");

        Assert.True(Shows(filter, Row(HoofPosition.RH, "Mortellaro", block: true)));
        Assert.False(Shows(filter, Row(HoofPosition.LV, "Mortellaro", block: true)));
        Assert.False(Shows(filter, Row(HoofPosition.RH, "Rusterholz", block: true)));
        Assert.False(Shows(filter, Row(HoofPosition.RH, "Mortellaro", block: false)));
        Assert.False(Shows(filter, Row(HoofPosition.RH, "Mortellaro", block: true), collar: "22"));
    }

    [Fact]
    public void A_claw_without_finding_never_matches_a_finding_filter()
    {
        var filter = new BandageTableFilter();
        filter.Findings.Add("Mortellaro");

        Assert.False(Shows(filter, Row(finding: "")));
    }

    [Fact]
    public void The_range_counts_from_the_day_the_bandage_was_applied()
    {
        var filter = new BandageTableFilter { Range = DateRange.Days7 };

        Assert.True(Shows(filter, Row(daysAgo: 7)));
        Assert.False(Shows(filter, Row(daysAgo: 8)));
    }

    [Fact]
    public void The_open_default_is_not_an_active_filter_but_other_states_are()
    {
        var filter = new BandageTableFilter();
        Assert.Equal(0, filter.ActiveCount);
        Assert.False(filter.HasAny);

        filter.Status = FlagStates.Any;
        filter.Overdue = KpiFlags.Overdue;
        filter.Positions.Add("LV");
        Assert.Equal(3, filter.ActiveCount);

        filter.Reset();
        Assert.Equal(KpiFlags.BandageOpen, filter.Status);
        Assert.Equal(FlagStates.Any, filter.Overdue);
        Assert.Equal(0, filter.ActiveCount);
    }
}
