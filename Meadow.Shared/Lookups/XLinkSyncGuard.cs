using Meadow.Shared.Models;

namespace Meadow.Shared.Lookups;

/// <summary>
/// Schutzregel vor dem XLink-Abgleich, das Gegenstueck zu der im
/// <see cref="HorizonSyncPlanner"/>. XLink wird per Regex aus HTML gelesen: eine
/// falsche XLinkID, eine Fehlerseite mit Status 200 oder ein geaendertes Layout
/// liefern keinen Fehler, sondern einfach keine Zeilen - und ohne diese Pruefung
/// gaelte danach jede Kuh mit Ohrmarke als abgegangen.
/// </summary>
public static class XLinkSyncGuard
{
    /// <summary>Begruendung, warum nichts geschrieben werden darf, sonst null.</summary>
    /// <param name="cows">Die Herde in Meadow.</param>
    /// <param name="earTags">Die von XLink gelieferten Ohrmarken.</param>
    public static string? RejectedReason(IEnumerable<Cow> cows, IReadOnlySet<string> earTags)
    {
        if (earTags.Count == 0)
            return "XLink hat keine Tiere geliefert – abgelehnt. XLinkUrl und XLinkID prüfen.";

        // Nur Kuehe mit Ohrmarke: Kaelber kennt XLink nicht, sie koennen hier nicht
        // abgehen und wuerden den Anteil nur schoenrechnen.
        var active = cows.Where(c => !c.IsGone && !string.IsNullOrWhiteSpace(c.EarTagNumber)).ToList();
        var goingGone = active.Count(c => !earTags.Contains(c.EarTagNumber!));

        if (active.Count >= HorizonSyncPlanner.MassGoneMinActiveCows && goingGone * 2 > active.Count)
            return $"{goingGone} von {active.Count} aktiven Kühen würden abgehen – abgelehnt.";

        return null;
    }
}
