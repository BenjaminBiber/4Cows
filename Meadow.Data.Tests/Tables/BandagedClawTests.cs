using Meadow.Client.Components.Ui;
using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Tables;

public class BandagedClawTests
{
    private static readonly DateTime Today = new(2026, 6, 15);

    private static ClawTreatment Claw(
        int id, DateTime date, bool lv = false, bool rh = false,
        int? lvFinding = null, bool rhBlock = false, bool removed = false)
        => new(id, "c1", date,
            lvFinding, lv, false,
            null, false, false,
            null, false, false,
            null, rh, rhBlock,
            removed);

    private static string Finding(int? id) => id == 1 ? " Mortellaro " : "";

    [Fact]
    public void ProjectAll_lists_removed_bandages_and_marks_them()
    {
        var rows = BandagedClaw.ProjectAll(
            new[] { Claw(1, Today, lv: true), Claw(2, Today, rh: true, removed: true) }, Finding);

        Assert.Equal(2, rows.Count);
        Assert.False(rows.Single(r => r.TreatmentId == 1).IsRemoved);
        Assert.True(rows.Single(r => r.TreatmentId == 2).IsRemoved);
    }

    [Fact]
    public void Project_still_lists_only_open_bandages()
    {
        var rows = BandagedClaw.Project(
            new[] { Claw(1, Today, lv: true), Claw(2, Today, rh: true, removed: true) }, Finding);

        Assert.Equal(1, Assert.Single(rows).TreatmentId);
    }

    [Fact]
    public void Each_row_carries_its_own_claw_finding_and_block()
    {
        var rows = BandagedClaw.ProjectAll(
            new[] { Claw(1, Today, lv: true, rh: true, lvFinding: 1, rhBlock: true) }, Finding);

        var lv = rows.Single(r => r.Position == HoofPosition.LV);
        var rh = rows.Single(r => r.Position == HoofPosition.RH);
        Assert.Equal("Mortellaro", lv.Finding);
        Assert.False(lv.HasBlock);
        Assert.Equal("", rh.Finding);
        Assert.True(rh.HasBlock);
    }

    [Theory]
    [InlineData(13, false)]
    [InlineData(14, true)]
    public void IsOverdue_uses_the_reminder_days(int daysAgo, bool expected)
    {
        var row = Assert.Single(BandagedClaw.ProjectAll(new[] { Claw(1, Today.AddDays(-daysAgo), lv: true) }, Finding));

        Assert.Equal(expected, row.IsOverdue(14, Today));
    }

    [Fact]
    public void A_removed_bandage_is_never_overdue()
    {
        var row = Assert.Single(BandagedClaw.ProjectAll(
            new[] { Claw(1, Today.AddDays(-100), lv: true, removed: true) }, Finding));

        Assert.False(row.IsOverdue(14, Today));
    }
}
