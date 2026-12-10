namespace Meadow.Shared.Models;

public enum TreatmentPlanRunStatus
{
    /// <summary>Offen, heute nichts zu tun.</summary>
    Upcoming,

    /// <summary>Heute ist eine Gabe faellig.</summary>
    DueToday,

    /// <summary>
    /// Interval: Faelligkeit ueberschritten. Window: Fenster vorbei, noch
    /// nicht alle Gaben erhalten und heute keine Gabe. Ein Plan laeuft nicht
    /// aus - er bleibt ueberfaellig, bis er voll oder abgebrochen ist.
    /// </summary>
    Overdue,

    /// <summary>Alle Gaben erhalten.</summary>
    Completed,

    /// <summary>Manuell abgebrochen.</summary>
    Cancelled
}

/// <summary>
/// Ein berechneter Durchlauf eines Behandlungsplans fuer eine Kuh. Momentaufnahme
/// zu einem "heute" - Neuberechnung heisst neues Objekt.
/// </summary>
public sealed record TreatmentPlanRun
{
    public required string CowId { get; init; }
    public required int MedicineId { get; init; }
    public required Guid StartTreatmentClientId { get; init; }
    public required TreatmentPlanMode Mode { get; init; }
    public required int DoseCount { get; init; }
    public required int PlanDays { get; init; }

    /// <summary>Die gezaehlten Gaben, aufsteigend nach Datum. Nie leer.</summary>
    public required IReadOnlyList<CowTreatment> Doses { get; init; }

    public required TreatmentPlanRunStatus Status { get; init; }

    /// <summary>Nur Interval und nur solange aktiv: Tag der naechsten Gabe.</summary>
    public DateTime? NextDueDate { get; init; }

    /// <summary>
    /// Nur Window: letzter Tag der Frist (einschliesslich). Spaetere Gaben
    /// zaehlen trotzdem noch zum Durchlauf.
    /// </summary>
    public DateTime? WindowEnd { get; init; }

    public TreatmentPlanCancellation? Cancellation { get; init; }

    public DateTime StartDate => Doses[0].AdministrationDate.Date;
    public int DosesDone => Doses.Count;

    public bool IsActive => Status is TreatmentPlanRunStatus.Upcoming
        or TreatmentPlanRunStatus.DueToday
        or TreatmentPlanRunStatus.Overdue;

    public bool IsDue => Status is TreatmentPlanRunStatus.DueToday or TreatmentPlanRunStatus.Overdue;

    /// <summary>
    /// Tage seit der verpassten Frist: Interval ab der naechsten Faelligkeit,
    /// Window ab dem Fensterende. 0, solange der Durchlauf nicht ueberfaellig ist.
    /// </summary>
    public int OverdueDays(DateTime today)
    {
        var deadline = Mode == TreatmentPlanMode.Window ? WindowEnd : NextDueDate;
        return Status != TreatmentPlanRunStatus.Overdue || deadline is null
            ? 0
            : Math.Max(0, (today.Date - deadline.Value.Date).Days);
    }
}
