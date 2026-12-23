using Meadow.Shared.Lookups;
using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Lookups;

/// <summary>
/// Ein kaputter XLink-Bericht darf nicht die ganze Herde als abgegangen markieren.
/// </summary>
public class XLinkSyncGuardTests
{
    private static List<Cow> Herd(int count) =>
        Enumerable.Range(1, count).Select(i => new Cow($"DE{i}", i, false)).ToList();

    private static HashSet<string> Tags(int count) =>
        Enumerable.Range(1, count).Select(i => $"de{i}").ToHashSet(StringComparer.OrdinalIgnoreCase);

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(50)]
    public void Empty_report_is_rejected_for_any_herd_size(int herd)
        => Assert.NotNull(XLinkSyncGuard.RejectedReason(Herd(herd), Tags(0)));

    [Theory]
    [InlineData(10, 4, true)]   // 6 von 10 gingen ab
    [InlineData(10, 5, false)]  // genau die Haelfte ist noch erlaubt
    [InlineData(10, 10, false)]
    [InlineData(9, 1, false)]   // unter der Mindestgroesse
    [InlineData(0, 5, false)]   // Erstimport
    public void Mass_departure_is_rejected(int herd, int delivered, bool rejected)
        => Assert.Equal(rejected, XLinkSyncGuard.RejectedReason(Herd(herd), Tags(delivered)) is not null);

    [Fact]
    public void Calves_and_gone_cows_do_not_dilute_the_share()
    {
        var cows = Herd(10);
        cows.AddRange(Enumerable.Range(100, 20).Select(i => new Cow($"calf{i}", null, i, isCalv: true, isGone: false)));
        cows.AddRange(Enumerable.Range(200, 20).Select(i => new Cow($"DE{i}", i, true)));

        Assert.Equal("6 von 10 aktiven Kühen würden abgehen – abgelehnt.",
            XLinkSyncGuard.RejectedReason(cows, Tags(4)));
    }
}
