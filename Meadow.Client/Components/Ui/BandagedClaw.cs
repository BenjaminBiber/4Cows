using Meadow.Shared.Models;

namespace Meadow.Client.Components.Ui;

/// <summary>
/// Eine Zeile der Verbaende-Tabelle: ein Verband an einer Klaue.
///
/// Das Design zeichnet eine Zeile pro Klaue, die Datenbank kennt aber nur
/// ein gemeinsames IsBandageRemoved pro Behandlung. Deshalb ist das eine
/// reine Projektion - und deshalb muss die Entfernen-Bestaetigung die
/// Geschwister-Klauen derselben Behandlung benennen.
/// </summary>
public sealed record BandagedClaw(
    int TreatmentId,
    string CowId,
    HoofPosition Position,
    string Finding,
    bool HasBlock,
    DateTime Since,
    bool IsRemoved)
{
    public string Key => $"{TreatmentId}:{Position}";

    /// <summary>Tage seit dem Anlegen. Nur fuer OFFENE Verbaende aussagekraeftig - wann ein
    /// entfernter abgenommen wurde, speichert die Datenbank nicht.</summary>
    public int Days => (DateTime.Today - Since.Date).Days;

    /// <summary>
    /// Ueber die EINE Regel (ClawTreatmentExtensions.BandageIsOverdue) und die Einstellung -
    /// frueher fest "Days >= 7", waehrend Hinweis und Push mit der Einstellung rechneten.
    /// </summary>
    public bool IsOverdue(int reminderDays, DateTime today)
        => ClawTreatmentExtensions.BandageIsOverdue(Since, IsRemoved, reminderDays, today);

    /// <summary>"LV · Vorne links"</summary>
    public string HoofText => $"{Position} · {HoofPositions.SideLabel(Position)}";

    /// <summary>
    /// Nur OFFENE Verbaende - fuer die Kuh-Detailseite (BandagesPanel). Ueber OpenBandages,
    /// damit die Zeilenzahl nicht von der Kachel "offene Verbaende" abweichen kann.
    /// </summary>
    /// <param name="findingName">
    /// Loest eine Befund-ID auf, in aller Regel ClawFindingService.GetNameById.
    /// Leeres Ergebnis heisst "an dieser Klaue nichts erfasst" - die Tabelle
    /// zeigt dafuer einen Gedankenstrich.
    /// </param>
    public static IReadOnlyList<BandagedClaw> Project(
        IEnumerable<ClawTreatment> withBandage, Func<int?, string> findingName)
        => Rows(withBandage, t => t.OpenBandages(), findingName);

    /// <summary>
    /// ALLE Verbaende, offen und entfernt - fuer die Verbaende-Seite. Ueber Bandages(), dieselbe
    /// Projektion wie die KPI-Quelle "Verbaende": Kachel und Tabelle zaehlen dieselbe Menge.
    /// </summary>
    public static IReadOnlyList<BandagedClaw> ProjectAll(
        IEnumerable<ClawTreatment> treatments, Func<int?, string> findingName)
        => Rows(treatments, t => t.Bandages(), findingName);

    private static IReadOnlyList<BandagedClaw> Rows(
        IEnumerable<ClawTreatment> treatments,
        Func<ClawTreatment, IEnumerable<HoofPosition>> positions,
        Func<int?, string> findingName)
        => treatments
            .SelectMany(t => positions(t)
                .Select(p => new BandagedClaw(
                    t.ClawTreatmentId,
                    t.EarTagNumber,
                    p,
                    findingName(t.GetFindingId(p))?.Trim() ?? string.Empty,
                    t.GetBlock(p),
                    t.TreatmentDate,
                    t.IsBandageRemoved)))
            .ToList();
}
