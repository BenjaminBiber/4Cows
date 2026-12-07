using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Models;

/// <summary>
/// Die eine Definition "bandagierte Klaue". KPI-Quelle "Verbaende" und Verbaende-Seite iterieren
/// beide Bandages() - weichen sie ab, zeigt die Kachel eine andere Zahl als die Tabelle.
/// </summary>
public class ClawTreatmentBandagesTests
{
    private static ClawTreatment Claw(
        bool lv = false, bool lh = false, bool rv = false, bool rh = false, bool removed = false)
        => new(0, "c1", new DateTime(2026, 6, 1),
            null, lv, false,
            null, lh, false,
            null, rv, false,
            null, rh, false,
            removed);

    [Fact]
    public void Bandages_lists_every_bandaged_claw_in_drawing_order()
    {
        Assert.Equal(new[] { HoofPosition.RV, HoofPosition.RH }, Claw(rv: true, rh: true).Bandages());
    }

    [Fact]
    public void Bandages_keeps_removed_bandages_but_OpenBandages_drops_them()
    {
        var t = Claw(lv: true, lh: true, removed: true);

        Assert.Equal(new[] { HoofPosition.LV, HoofPosition.LH }, t.Bandages());
        Assert.Empty(t.OpenBandages());
    }

    [Fact]
    public void A_treatment_without_bandage_has_no_bandages()
    {
        Assert.Empty(Claw().Bandages());
    }
}
