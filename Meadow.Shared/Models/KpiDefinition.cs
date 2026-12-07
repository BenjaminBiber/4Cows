using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadow.Shared.Models;

/// <summary>
/// How a KPI computes its value. Persisted as the KPI.Kind column.
///
/// Sql is 0 ON PURPOSE: it makes the C# default and the migration's column default say the same
/// thing - "behave exactly as before". Every KPI row that already exists in a customer database
/// gets Kind = 0, Definition = NULL and an untouched Script, so nothing about it changes. A new
/// KPI created in the dialog sets Kind = Builder explicitly.
/// </summary>
public enum KpiKind
{
    Sql = 0,
    Builder = 1
}

/// <summary>The table a KPI counts over. Per-source metadata and capabilities live in KpiSourceRegistry.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KpiSourceId
{
    CowTreatment,
    ClawTreatment,
    PlannedCowTreatment,
    PlannedClawTreatment,
    Cow,

    // Angehaengt: persistiert als String. Ein aelterer Build kann "Bandage" nicht lesen und
    // zeigt die Kachel als Fehler - derselbe akzeptierte Fall wie KpiTimeframe.Days90.
    Bandage
}

/// <summary>
/// What is computed over the filtered rows.
///
/// TopValue is not an aggregate but a ranking: group by <see cref="KpiDefinition.GroupBy"/>, take
/// the most frequent group, show its label. It exists because three of the seven shipped KPIs are
/// "GROUP BY ... ORDER BY COUNT(*) DESC LIMIT 1" and return TEXT, not a number.
///
/// SumDosage/AvgDosage target Medicine_Dosage, the only meaningful numeric field in the schema
/// (there is no milk yield, weight or lactation data anywhere), and it exists on Cow_Treatment and
/// Planned_Cow_Treatment only. Summing Collar_Number would be nonsense, hence the per-source
/// capability gate rather than one uniform measure list.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KpiMeasure
{
    Count,
    CountDistinctCows,
    SumDosage,
    AvgDosage,
    TopValue
}

/// <summary>
/// Ranking dimension for <see cref="KpiMeasure.TopValue"/>.
///
/// UdderQuarter means the COMBINATION ("LV/RH"), not the individual quarter. The seeded SQL groups
/// by COW_QUARTER_ID, so a multi-quarter treatment is its own group; exploding into single quarters
/// would change the value the tile has always shown.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KpiGroupBy
{
    None,
    Cow,
    UdderQuarter,
    Medicine,
    ClawFinding,

    // Appended rather than inserted. The values persist as strings, so order does not matter to the
    // data - but a diff that renumbers four members to add one is a diff nobody can read.
    Reason,
    WhereHow,

    /// <summary>Welche Klaue (LV/RV/LH/RH). Bisher nur von der Quelle "Verbaende" angeboten.</summary>
    ClawPosition
}

/// <summary>
/// Deliberately congruent with the frontend's DateRange (All/Days7/Days30).
///
/// A tile drills down into the matching table page, and that page can only express these three
/// ranges. A KPI with "90 days" would make the table show a different set than the tile it was
/// opened from. Widening this means widening DateRange and every table page with it.
///
/// Direction is a property of the source, not of the timeframe: DateRanges.Matches deliberately
/// excludes the future, but planned treatments are deliberately future-dated, so for the two
/// planned sources "30 days" means the NEXT 30 days. See KpiSourceRegistry.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KpiTimeframe
{
    All,
    Days7,
    Days30,

    /// <summary>
    /// The one timeframe that is NOT backwards compatible: an older build fails to parse
    /// "Days90" at the JsonStringEnumConverter, Deserialize catches the JsonException and the tile
    /// reads Error. Forwards is fine, and there are no downgrades here, so this is accepted rather
    /// than unnoticed.
    ///
    /// It earns its place by having the same SHAPE as the other two - a sliding N-day window that
    /// ends today, whose previous period is a clean offset and whose drill-down still says
    /// "range=90". A calendar month or year has none of those properties and would need a real
    /// from/to model through every table page; the twelve-month series answers that question
    /// better anyway. And 91 days are exactly thirteen weeks, so the series divides evenly.
    /// </summary>
    Days90
}

/// <summary>
/// Whether, and how, a tile shows its history.
///
/// None is the default and therefore what every definition written before this existed says - which
/// matters for more than compatibility: the series is only COMPUTED when this is not None, so a
/// dashboard of plain tiles still costs exactly what it used to.
/// </summary>
// Nachsichtig, nicht streng: ein unbekannter Wert degradiert auf None, statt die ganze
// Definition unlesbar zu machen. Siehe KpiLenientEnumConverter - das hier entscheidet nur das
// Aussehen, nicht was gezaehlt wird.
[JsonConverter(typeof(KpiLenientEnumConverter<KpiSeriesDisplay>))]
public enum KpiSeriesDisplay
{
    None,

    /// <summary>A small line in the tile's footer, next to the delta. Costs no extra height.</summary>
    Inline,

    /// <summary>
    /// A chart band UNDER the value, Lely-Horizon style: filled area, a dot per period, and the
    /// range labelled at the left edge.
    ///
    /// Under and not behind. Drawing it as a backdrop meant trading the value's contrast against
    /// the chart's visibility and losing both a little; a band of its own costs about 56px and
    /// settles the argument. It also earns the second number beside the value, because a figure
    /// with a curve under it invites the question "compared to what".
    /// </summary>
    Chart
}

/// <summary>
/// Which way is good.
///
/// There is deliberately no default "up is better". MeadowKpiTile's delta arrow refuses to judge
/// for exactly that reason - more cow treatments is not per se worse, it depends on the farm and on
/// the KPI. A traffic light does not contradict that rule, it inverts it: it may colour a tile
/// BECAUSE someone wrote down, on this KPI, what good means. So the direction is part of the target
/// rather than an assumption, and None means no light at all.
/// </summary>
// Ebenfalls nachsichtig: ohne erkennbare Richtung gibt es keine Ampel, und das ist genau der
// Zustand, den ein aelterer Build ohnehin gezeigt haette.
[JsonConverter(typeof(KpiLenientEnumConverter<KpiTargetDirection>))]
public enum KpiTargetDirection
{
    None,
    HigherIsBetter,
    LowerIsBetter
}

/// <summary>
/// A KPI defined by clicking instead of by writing SQL. Persisted as JSON in KPI.Definition.
///
/// JSON rather than normalised columns: the project has no fluent configuration and no declared
/// relationships at all (DatabaseContext is a list of Set-of-T properties), so a filter table would
/// be its first one and would have no cascade delete - KPIService.DeleteDataAsync would have to
/// delete children by hand and its ImmutableDictionary cache would have to hydrate them. That is a
/// lot of machinery for data nobody ever queries; the whole table is loaded into memory anyway.
/// Script is the precedent: already an opaque longtext that is never joined or filtered.
///
/// The accepted cost is no database-level validation. A malformed row must therefore surface as
/// KpiResultState.Error with a message, never as the old catch-all "--".
/// </summary>
public sealed class KpiDefinition
{
    public KpiSourceId Source { get; set; }

    public KpiMeasure Measure { get; set; }

    /// <summary>Only meaningful for <see cref="KpiMeasure.TopValue"/>; None otherwise.</summary>
    public KpiGroupBy GroupBy { get; set; }

    public KpiTimeframe Timeframe { get; set; }

    /// <summary>
    /// Show the delta against the previous equally long period. See <see cref="AllowsComparison"/>:
    /// impossible for <see cref="KpiTimeframe.All"/> (there is no previous period) and meaningless
    /// for TopValue, which yields a label rather than a number.
    /// </summary>
    public bool CompareToPrevious { get; set; }

    /// <summary>Suffix on the tile, e.g. "ml". Null or empty renders nothing.</summary>
    public string? Unit { get; set; }

    /// <summary>Decimal places for Sum/Avg. Ignored by Count and TopValue.</summary>
    public int Decimals { get; set; }

    /// <summary>
    /// Filter key (see KpiFilterKeys) to selected values.
    ///
    /// Mirrors MeadowMultiSelect exactly, so that component is reusable unchanged: an empty or
    /// missing list means "all" (no filter), values inside one group are OR-ed, separate groups are
    /// AND-ed. Booleans are expressed as synthetic values in the flag group rather than as their own
    /// operator kind - the same trick ClawTableFilter already uses for "Verband"/"Klotz". That is why
    /// no operator model and no numeric range editor is needed here.
    ///
    /// CRITICAL: values are DISPLAY NAMES, never lookup ids. DemoResetBackgroundService clears
    /// Medicine and WhereHow nightly with ALTER TABLE ... AUTO_INCREMENT = 1 but deliberately does
    /// NOT clear KPI, so those ids are re-assigned every night while these definitions survive - an
    /// id stored here would silently start counting a different medicine. Names are compared
    /// OrdinalIgnoreCase, matching CowTableFilter.Medicines. The trade-off is that renaming a
    /// medicine breaks the filter, which the evaluator reports as a hint instead of a silent zero.
    /// </summary>
    public Dictionary<string, List<string>> Filters { get; set; } = new();

    /// <summary>
    /// Which way is good. <see cref="KpiTargetDirection.None"/> - the default, and therefore what
    /// every definition written before targets existed says - means no traffic light.
    /// </summary>
    public KpiTargetDirection TargetDirection { get; set; }

    /// <summary>
    /// The threshold up to (or from) which the value counts as good. Inclusive.
    /// </summary>
    public double? TargetGood { get; set; }

    /// <summary>
    /// The threshold for the middle band, inclusive. Optional: without it there are two bands
    /// rather than three. "Warning but no good" is not a band anybody could mean, which is why
    /// <see cref="HasTarget"/> hangs on TargetGood alone.
    /// </summary>
    public double? TargetWarning { get; set; }

    /// <summary>
    /// Whether the tile draws its history, and how. See <see cref="AllowsSeries"/> for when it can.
    /// </summary>
    public KpiSeriesDisplay SeriesDisplay { get; set; }

    /// <summary>
    /// Show the mean across the shown periods as a second figure beside the value.
    ///
    /// Its OWN switch and not a property of the chart: the second number is useful without a
    /// curve ("120, im Schnitt 8,2 pro Monat" needs no picture), and a chart is useful without it.
    /// Tying them together would have forced one to carry the other.
    ///
    /// It does need the series to be computed, though - see <see cref="WantsSeries"/>.
    /// </summary>
    public bool ShowAverage { get; set; }

    /// <summary>
    /// Everything a NEWER build wrote that this one does not know, carried through untouched.
    ///
    /// Not a nicety - it closes a data-loss hole. KPIDialog deserialises a definition, mutates it
    /// and serialises it back (see its OnInitialized and SaveKPI). System.Text.Json drops unknown
    /// members on the way in, so a client still being served from an older ServiceWorker precache
    /// would silently strip every field it predates - on ANY edit, even one that only fixed a typo
    /// in the title. Clone() runs the same round trip.
    ///
    /// The existing guarantee was only that an old build does not CRASH on new JSON
    /// (KpiDefinitionTests.Ignores_properties_it_does_not_know). This is what makes the fields
    /// SURVIVE. It has to ship before the first new field does: the version that is missing a
    /// property is exactly the version that deletes it.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>A previous period only exists for a bounded timeframe, and only numbers can be compared.</summary>
    [JsonIgnore]
    public bool AllowsComparison
        => Timeframe != KpiTimeframe.All && Measure != KpiMeasure.TopValue;

    /// <summary>TopValue needs a ranking dimension; every other measure must not carry one.</summary>
    [JsonIgnore]
    public bool RequiresGroupBy => Measure == KpiMeasure.TopValue;

    /// <summary>Sum and average need a numeric field, which only the two cow-treatment sources have.</summary>
    [JsonIgnore]
    public bool RequiresDosage => Measure is KpiMeasure.SumDosage or KpiMeasure.AvgDosage;

    /// <summary>
    /// Whether the tile shows a number rather than a name. False only for a Top-1 ranking.
    ///
    /// One predicate for three questions the dialog asks - may it carry a unit, a target, a series -
    /// so those three cannot drift apart.
    /// </summary>
    [JsonIgnore]
    public bool YieldsNumber => Measure != KpiMeasure.TopValue;

    /// <summary>
    /// Only a number can miss a threshold. A Top-1 ranking yields a NAME - and its Number field
    /// carries the winner's hit count, not the value on the tile, so rating it would colour the
    /// tile by something nobody can see. Mirrors <see cref="AllowsComparison"/> on purpose, so the
    /// dialog hides the section the same way it hides the comparison switch.
    /// </summary>
    [JsonIgnore]
    public bool AllowsTarget => YieldsNumber;

    /// <summary>
    /// Whether a history is even meaningful. Same reason as the target: a Top-1 winner changes from
    /// period to period, so a curve of it would be a different KPI from the one on the tile.
    ///
    /// Whether the SOURCE has a date is not knowable from here - KpiSourceInfo.HasDate answers
    /// that, and KpiEvaluator.Series checks it.
    /// </summary>
    [JsonIgnore]
    public bool AllowsSeries => YieldsNumber;

    /// <summary>
    /// The definition asks for something the series provides - a curve, the average, or both - AND
    /// could have one. The average alone is reason enough to compute it.
    /// </summary>
    [JsonIgnore]
    public bool WantsSeries
        => (SeriesDisplay != KpiSeriesDisplay.None || ShowAverage) && AllowsSeries;

    /// <summary>A light needs both a direction and something to compare against.</summary>
    [JsonIgnore]
    public bool HasTarget => TargetDirection != KpiTargetDirection.None && TargetGood.HasValue;

    /// <summary>
    /// Whether the warning threshold lies on the far side of the good one.
    ///
    /// With "lower is better", good must be at most warning - otherwise the warning band is empty
    /// and every value is either good or bad, which is not what the person who typed two numbers
    /// meant. This is NOT an error: the number on the tile is still correct. The light is withheld
    /// and the reason is said out loud, the same way a renamed filter value is reported.
    /// </summary>
    [JsonIgnore]
    public bool TargetIsConsistent
        => !HasTarget
           || TargetWarning is not double warning
           || (TargetDirection == KpiTargetDirection.LowerIsBetter
               ? TargetGood!.Value <= warning
               : TargetGood!.Value >= warning);

    public KpiDefinition Clone() => Deserialize(Serialize(this)) ?? new KpiDefinition();

    // Enums are written as strings so reordering a member later cannot silently reinterpret every
    // stored definition. Unknown members are ignored rather than rejected (the System.Text.Json
    // default), so a row written by a newer build does not crash an older one.
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(KpiDefinition definition)
        => JsonSerializer.Serialize(definition, Options);

    /// <summary>Returns null for null, empty or malformed JSON - the caller turns that into an Error state.</summary>
    public static KpiDefinition? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<KpiDefinition>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
