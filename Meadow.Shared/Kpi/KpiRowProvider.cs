using Meadow.Shared.Models;
using Meadow.Shared.Services;

namespace Meadow.Shared.Kpi;

/// <summary>
/// Connects the pure evaluator to the running application: implements <see cref="IKpiLookups"/> on
/// top of the ten singleton data services and builds the rows for one source on demand.
///
/// NOT memoised, on purpose. The data layer has no change event of any kind - the comment on
/// DemoResetBackgroundService.ReloadCachesAsync says so explicitly - so a cache here would need an
/// invalidation hook in ten services and would go stale the moment one of them was missed. Building
/// a few thousand rows out of dictionaries that are already in memory costs microseconds and can
/// never be out of date. Please do not "optimise" this into a cache.
/// </summary>
public sealed class KpiRowProvider : IKpiLookups
{
    private readonly ICowService _cows;
    private readonly IMedicineService _medicines;
    private readonly IWhereHowService _whereHows;
    private readonly IClawFindingService _clawFindings;
    private readonly IUdderService _udders;

    // CowTreatmentService lag als einzige Klasse im globalen Namensraum, waehrend ihre
    // Geschwister in BB_Cow.Services lagen - deshalb stand hier frueher kein using dafuer.
    // Mit der Umbenennung auf Meadow hat sie denselben Namensraum wie die anderen bekommen.
    private readonly ICowTreatmentService _cowTreatments;
    private readonly IClawTreatmentService _clawTreatments;
    private readonly IPCowTreatmentService _plannedCowTreatments;
    private readonly IPClawTreatmentService _plannedClawTreatments;
    private readonly ITreatmentReasonService _reasons;
    private readonly ISettingsService _settings;

    public KpiRowProvider(
        ICowService cows,
        IMedicineService medicines,
        IWhereHowService whereHows,
        IClawFindingService clawFindings,
        IUdderService udders,
        ICowTreatmentService cowTreatments,
        IClawTreatmentService clawTreatments,
        IPCowTreatmentService plannedCowTreatments,
        IPClawTreatmentService plannedClawTreatments,
        ITreatmentReasonService reasons,
        ISettingsService settings)
    {
        _reasons = reasons;
        _settings = settings;
        _cows = cows;
        _medicines = medicines;
        _whereHows = whereHows;
        _clawFindings = clawFindings;
        _udders = udders;
        _cowTreatments = cowTreatments;
        _clawTreatments = clawTreatments;
        _plannedCowTreatments = plannedCowTreatments;
        _plannedClawTreatments = plannedClawTreatments;
    }

    /// <summary>Rows of one source, built from the current caches.</summary>
    public IReadOnlyList<KpiRow> Rows(KpiSourceId source)
    {
        var info = KpiSourceRegistry.Find(source);
        return info is null ? Array.Empty<KpiRow>() : info.BuildRows(this);
    }

    // ---- IKpiLookups ---------------------------------------------------

    // Die Uhr liest nur der Provider; die Registry bekommt den Tag gereicht.
    public DateTime Today => DateTime.Today;

    // Client: MeadowDataLoader.EnsureLookupsAsync laedt die Einstellungen. Server: siehe
    // /kpi/dashboard in KpiEvaluationEndpoints - dort muss der Cache eigens gewaermt werden.
    public int BandageReminderDays => _settings.BandageRemovalReminderDays;

    public string CollarLabel(string cowId)
    {
        var collar = _cows.GetCollarNumberByCowId(cowId);
        // int.MinValue is this service's "unknown" marker, not a collar number.
        return collar == int.MinValue ? string.Empty : collar.ToString();
    }

    // These may return the literal "--" for an unknown id. Passed through as-is: KpiSourceRegistry
    // drops that placeholder when it builds the tag, so the rule holds for every IKpiLookups
    // implementation rather than only for this one.
    public string MedicineName(int medicineId) => _medicines.GetMedicineNameById(medicineId);

    // Leerer Rueckfallwert, nicht "ml": eine fehlende Einheit soll die
    // Mischungspruefung in KpiEvaluator nicht als zweite Einheit auslegen.
    public string MedicineDosageUnit(int medicineId) => _medicines.GetDosageUnit(medicineId, "");

    public string WhereHowName(int whereHowId) => _whereHows.GetWhereHowNameById(whereHowId);

    public string ClawFindingName(int? clawFindingId) => _clawFindings.GetNameById(clawFindingId);

    /// <summary>
    /// Straight out of the cache, NOT through TreatmentReasonLookups.GetNameById: that one returns
    /// the display dash "–" for an unknown id, and this library must not have to tell that dash
    /// apart from a real reason. It also exists as two separate constants, one per service, which
    /// Meadow.Shared could not reference even if it wanted to.
    /// </summary>
    public string TreatmentReasonName(int? treatmentReasonId)
        => treatmentReasonId is int id && _reasons.Reasons.TryGetValue(id, out var reason)
            ? reason.TreatmentReasonName
            : string.Empty;

    /// <summary>
    /// Reuses WhereHowService.GetUdderString, which is what the tables already display, so a tile
    /// and a table never spell the same udder differently. It returns "" for the all-false sentinel
    /// row - and that empty string is exactly what replaces the hardcoded "WHERE UDDER_ID != 16".
    ///
    /// Only the surrounding parentheses are stripped: "(LV/ RH)" reads as a suffix behind a
    /// where/how name, but a KPI tile shows the value on its own.
    /// </summary>
    public string UdderLabel(int udderId)
        => _whereHows.GetUdderString(_udders.GetById(udderId)).Trim('(', ')').Trim();

    public IEnumerable<Cow> Cows => _cows.Cows.Values;

    public IEnumerable<CowTreatment> CowTreatments => _cowTreatments.Treatments.Values;

    public IEnumerable<ClawTreatment> ClawTreatments => _clawTreatments.Treatments.Values;

    public IEnumerable<PlannedCowTreatment> PlannedCowTreatments => _plannedCowTreatments.Treatments.Values;

    public IEnumerable<PlannedClawTreatment> PlannedClawTreatments => _plannedClawTreatments.Treatments.Values;
}
