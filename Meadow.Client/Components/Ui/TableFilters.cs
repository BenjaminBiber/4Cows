using Meadow.Shared.Kpi;
using Meadow.Shared.Lookups;
using Meadow.Shared.Models;
using Meadow.Shared.Profile;

namespace Meadow.Client.Components.Ui;

/// <summary>
/// Zeitraum-Chips der Kuh-Tabelle.
///
/// Bewusst MIT Obergrenze: der Prototyp filtert nur "hoechstens N Tage alt",
/// wodurch zukunftsdatierte Behandlungen in "7 Tage" auftauchten. Die
/// Dialoge koennen vordatieren, also gehoeren Zukunftszeilen nur unter "Alle".
/// </summary>
public enum DateRange
{
    All,
    Days7,
    Days30,
    Days90
}

public static class DateRanges
{
    public const string AllLabel = "Alle";
    public const string Days7Label = "7 Tage";
    public const string Days30Label = "30 Tage";
    public const string Days90Label = "90 Tage";

    public static readonly string[] Labels = { AllLabel, Days7Label, Days30Label, Days90Label };

    public static DateRange Parse(string label) => label switch
    {
        Days7Label => DateRange.Days7,
        Days30Label => DateRange.Days30,
        Days90Label => DateRange.Days90,
        _ => DateRange.All
    };

    public static string ToLabel(DateRange range) => range switch
    {
        DateRange.Days7 => Days7Label,
        DateRange.Days30 => Days30Label,
        DateRange.Days90 => Days90Label,
        _ => AllLabel
    };

    /// <summary>
    /// Die Chip-Reihe und KpiTimeframe sind absichtlich deckungsgleich: eine Kachel drillt in diese
    /// Tabelle, und beide muessen dieselbe Menge zeigen. Frueher war das nur ein Kommentar und zwei
    /// getrennte "? 7 : 30"-Ausdruecke. Jetzt ist es eine Abbildung, die bei einem neuen Zeitraum
    /// WIRFT statt still auf 30 Tage zu fallen - und ueber die KpiTotalityTests laufen kann.
    /// </summary>
    public static KpiTimeframe ToTimeframe(DateRange range) => range switch
    {
        DateRange.All => KpiTimeframe.All,
        DateRange.Days7 => KpiTimeframe.Days7,
        DateRange.Days30 => KpiTimeframe.Days30,
        DateRange.Days90 => KpiTimeframe.Days90,
        _ => throw new ArgumentOutOfRangeException(
            nameof(range), range, "Für diesen Zeitraum gibt es kein KPI-Gegenstück.")
    };

    public static DateRange FromTimeframe(KpiTimeframe timeframe) => timeframe switch
    {
        KpiTimeframe.All => DateRange.All,
        KpiTimeframe.Days7 => DateRange.Days7,
        KpiTimeframe.Days30 => DateRange.Days30,
        KpiTimeframe.Days90 => DateRange.Days90,
        _ => throw new ArgumentOutOfRangeException(
            nameof(timeframe), timeframe, "Für diesen KPI-Zeitraum gibt es keinen Tabellen-Chip.")
    };

    public static bool Matches(DateRange range, DateTime date)
    {
        if (range == DateRange.All)
        {
            return true;
        }

        var today = DateTime.Today;
        var days = KpiTimeframes.Days(ToTimeframe(range));
        return date.Date >= today.AddDays(-days) && date.Date <= today;
    }
}

/// <summary>
/// Die Grund-Auswahl der beiden Kuh-Tabellen.
///
/// "Ohne Grund" ist ausschliesslich eine Anzeigeoption: sie steht in derselben
/// Auswahlmenge wie die echten Gruende, entsteht aber nie in der Datenbank und
/// wird nie an TreatmentReasonService.GetIdByNameAsync weitergereicht. Die
/// Konstante liegt hier, damit Filterleiste und Zeilenpruefung nicht mit zwei
/// getrennten Literalen auseinanderdriften.
/// </summary>
public static class ReasonFilter
{
    // Aus KpiFlags, nicht als eigenes Literal - genau wie ClawTableFilter.BandageOption. Eine
    // KPI-Kachel verlinkt mit diesem Wert hierher und speichert ihn in ihrer Definition; zwei
    // getrennte Konstanten wuerden auseinanderdriften, sobald eine davon umbenannt wird.
    public const string NoneOption = KpiFlags.NoReason;

    /// <summary>
    /// Ist <paramref name="name"/> der reservierte Sammelwert?
    ///
    /// Die Basisdaten-Seite lehnt genau diesen Namen fuer einen Behandlungsgrund ab, aus demselben
    /// Grund wie <see cref="ClawTableFilter.IsReservedFindingName"/>: echte Gruende und dieser
    /// Sammelwert teilen sich hier und in KpiDefinition.Filters denselben Wertebereich. Ein Grund
    /// namens "Ohne Grund" waere von den grundlosen Behandlungen nicht mehr zu unterscheiden, und
    /// eine gespeicherte Kachel wuerde still beides zaehlen.
    /// </summary>
    public static bool IsReservedReasonName(string? name)
        => string.Equals(name?.Trim() ?? "", NoneOption, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Die Optionsliste aus den tatsaechlich vorkommenden Gruenden - nicht aus
    /// dem gesamten Stammdatenbestand, gleiche Regel wie bei den Medikamenten.
    /// "Ohne Grund" steht vorn, aber nur, wenn es ueberhaupt eine Zeile ohne
    /// Grund gibt: sonst stuende dort eine Option, die garantiert nichts findet.
    /// </summary>
    public static IReadOnlyList<string> Options(IEnumerable<string?> reasonNames)
    {
        var names = reasonNames.ToList();

        var known = names
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.CurrentCulture)
            .ToList();

        if (!names.Any(string.IsNullOrEmpty))
        {
            return known;
        }

        var withNone = new List<string>(known.Count + 1) { NoneOption };
        withNone.AddRange(known);
        return withNone;
    }

    /// <summary>
    /// Leere Auswahl = kein Filter. Sonst ODER innerhalb der Gruppe: die Zeile
    /// passt, wenn ihr Grund gewaehlt ist - oder wenn sie keinen hat und
    /// "Ohne Grund" gewaehlt ist.
    /// </summary>
    public static bool Matches(HashSet<string> selected, string? reasonName)
    {
        if (selected.Count == 0)
        {
            return true;
        }

        return string.IsNullOrEmpty(reasonName)
            ? selected.Contains(NoneOption)
            : selected.Contains(reasonName);
    }
}

/// <summary>
/// Die Freitextsuche der Tabellen - an einer Stelle, weil alle dieselbe
/// Ziffernregel brauchen. Die Regel selbst steht in
/// <see cref="CowNumberSearch"/>, weil Basisdaten und Plus-Knopf (Meadow.Shared)
/// sie ebenfalls brauchen.
///
/// Rein numerische Suchen sind an den Nummern mehrdeutig: "52" ist eine
/// Halsbandnummer, steckt als Teilstring aber in fast jeder Ohrmarke
/// ("DE 0989778364") und schleppt so fremde Tiere in die Liste. Deshalb trifft
/// eine reine Ziffernsuche mit weniger als drei Ziffern NUR die ganze
/// Halsbandnummer. Ab drei Ziffern werden Halsband und Ohrmarke als Teilstring
/// durchsucht - Horizon-Halsbaender koennen siebenstellig sein (2026201). Die
/// Halsband-Treffer stellt die Tabelle dann ueber <see cref="IsCollarHit"/>
/// nach oben. Eine Ziffernsuche bleibt vom Freitext (Medikament, Befund,
/// Notiz) fern - "2" soll Halsband 2 finden, nicht jede Zeile mit "2 Verbände".
///
/// Nicht-numerische Suchen sind davon unberuehrt und durchsuchen wie bisher
/// alle Felder.
/// </summary>
public static class TableSearch
{
    /// <summary>Rein numerisch (mind. eine Ziffer, nur Ziffern)?</summary>
    public static bool IsNumeric(string search) => CowNumberSearch.IsNumeric(search);

    /// <summary>
    /// Passt die Zeile? <paramref name="collar"/> ist die Halsbandnummer,
    /// <paramref name="earTag"/> die Ohrmarke, <paramref name="text"/> der
    /// zusaetzliche Freitext der jeweiligen Tabelle (Medikament, Befund, Notiz).
    ///
    /// Reine Ziffernsuche: unter drei Ziffern trifft nur die ganze
    /// Halsbandnummer ("86" findet Halsband 86, nicht 186 oder 860), ab drei
    /// Ziffern Halsband und Ohrmarke als Teilstring. Sonst treffen Halsband,
    /// Ohrmarke und Freitext als Teilstring.
    /// </summary>
    public static bool Matches(string search, string collar, string earTag, string? text = null)
    {
        if (IsNumeric(search))
        {
            return CowNumberSearch.MatchesCollar(search, collar)
                   || (CowNumberSearch.IsLongEnough(search) && Contains(earTag, search));
        }

        return Contains(collar, search)
               || Contains(earTag, search)
               || (text is { Length: > 0 } && Contains(text, search));
    }

    /// <summary>
    /// Trifft die Suche die Halsbandnummer der Zeile? Fuer
    /// MeadowTable.PinToTop: Halsband-Treffer stehen vor den Ohrmarken-Treffern.
    /// </summary>
    public static bool IsCollarHit(string search, string collar)
        => CowNumberSearch.MatchesCollar(search.Trim(), collar);

    private static bool Contains(string haystack, string needle)
        => haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Suchtext und Filter der Kuh-Tabelle.</summary>
public sealed class CowTableFilter
{
    public string Search { get; set; } = "";

    /// <summary>
    /// Mehrfachauswahl. Leer heisst "Alle", also kein Filter - vorher war
    /// "Alle" ein Sentinel-Wert im Feld selbst. Innerhalb der Gruppe gilt
    /// ODER: eine Zeile passt, wenn ihr Medikament EINES der gewaehlten ist.
    /// OrdinalIgnoreCase, damit der Vergleich sich wie das fruehere
    /// string.Equals(..., OrdinalIgnoreCase) verhaelt.
    /// </summary>
    public HashSet<string> Medicines { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Halsbandnummern. Gebraucht fuer den Drill-down der Kachel "Kuh mit den
    /// meisten Behandlungen": ueber den Suchtext war das zu unscharf, weil er
    /// als Teilstring auch in Ohrmarken trifft ("104" steckt in "...1042") und
    /// die Tabelle dann fremde Tiere mitzeigte.
    /// </summary>
    public HashSet<string> Cows { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Behandlungsgruende. Leer heisst "Alle". Kann neben echten Gruenden den
    /// Sentinel <see cref="ReasonFilter.NoneOption"/> enthalten, der fuer
    /// Zeilen ohne Grund steht.
    /// </summary>
    public HashSet<string> Reasons { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Einfachauswahl: die Zeitraeume schliessen sich gegenseitig aus, "7 Tage"
    /// UND "30 Tage" waere dasselbe wie "30 Tage".
    /// </summary>
    public DateRange Range { get; set; } = DateRange.All;

    /// <summary>
    /// Nur die Filter zaehlen in das Badge, nicht der Suchtext. Gezaehlt werden
    /// aktive Gruppen, nicht einzelne Werte - das Badge beantwortet "wie viele
    /// Filter engen die Liste ein", nicht "wie viele Haken sind gesetzt".
    /// </summary>
    public int ActiveCount
        => (Medicines.Count > 0 ? 1 : 0)
           + (Cows.Count > 0 ? 1 : 0)
           + (Reasons.Count > 0 ? 1 : 0)
           + (Range != DateRange.All ? 1 : 0);

    public bool HasAny => ActiveCount > 0 || !string.IsNullOrWhiteSpace(Search);

    /// <summary>Zuruecksetzen laesst den Suchtext stehen (wie im Prototyp).</summary>
    public void Reset()
    {
        Medicines.Clear();
        Cows.Clear();
        Reasons.Clear();
        Range = DateRange.All;
    }
}

/// <summary>Suchtext und Befund-Filter der Klauen-Tabelle.</summary>
public sealed class ClawTableFilter
{
    // Aus KpiFlags, nicht als eigene Literale: eine KPI-Kachel verlinkt mit
    // genau diesen Werten hierher. Zwei getrennte Konstanten wuerden
    // auseinanderdriften, sobald eine davon umbenannt wird.
    public const string BandageOption = KpiFlags.Bandage;
    public const string BlockOption = KpiFlags.Block;

    /// <summary>
    /// Ist <paramref name="name"/> einer der beiden Zustands-Chips?
    ///
    /// Die Basisdaten-Seite lehnt genau diese Bezeichnungen fuer einen Befund
    /// ab: Befunde und die beiden Zustaende teilen sich hier und in
    /// KpiDefinition.Filters denselben Wertebereich. Ein Befund namens
    /// "Verband" waere im Filter von den bandagierten Klauen nicht mehr zu
    /// unterscheiden, und eine gespeicherte KPI-Kachel wuerde still beides
    /// zaehlen.
    /// </summary>
    public static bool IsReservedFindingName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        return string.Equals(trimmed, BandageOption, StringComparison.OrdinalIgnoreCase)
               || string.Equals(trimmed, BlockOption, StringComparison.OrdinalIgnoreCase);
    }

    public string Search { get; set; } = "";

    /// <summary>
    /// Mehrfachauswahl aus Befunden plus den beiden Zustaenden Verband und
    /// Klotz. Leer heisst "Alle". ODER innerhalb der Gruppe, damit sich
    /// "Mortellaro oder Sohlengeschwuer" in einem Durchgang zeigen laesst -
    /// mit der alten Einfachauswahl brauchte das zwei Durchgaenge.
    /// </summary>
    public HashSet<string> Findings { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Halsbandnummern - siehe <see cref="CowTableFilter.Cows"/>.</summary>
    public HashSet<string> Cows { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Der Zeitraum, den diese Tabelle als EINZIGE der vier nicht hatte.
    ///
    /// Das war kein Schoenheitsfehler: eine Klauen-KPI mit "letzte 30 Tage" baut ihren Link mit
    /// range=30, KpiDrillDown.ApplyTo fand hier aber nichts zum Setzen und liess ihn fallen. Die
    /// Kachel zeigte 4, die Tabelle dahinter alle 80 Zeilen - genau die Uneinigkeit, gegen die
    /// KpiDefinition den Zeitraum ueberhaupt auf DateRange eingenordet hat.
    /// </summary>
    public DateRange Range { get; set; } = DateRange.All;

    public int ActiveCount
        => (Findings.Count > 0 ? 1 : 0)
           + (Cows.Count > 0 ? 1 : 0)
           + (Range != DateRange.All ? 1 : 0);

    public bool HasAny => ActiveCount > 0 || !string.IsNullOrWhiteSpace(Search);

    public void Reset()
    {
        Findings.Clear();
        Cows.Clear();
        Range = DateRange.All;
    }
}

/// <summary>
/// Suchtext und Filter der Verbaende-Seite (/Verband_Daten). Die Gruppen sind genau die der
/// KPI-Quelle "Verbaende" - ein Drill-down legt sie ueber KpiDrillDown.ApplyTo hierher.
/// </summary>
public sealed class BandageTableFilter
{
    public string Search { get; set; } = "";

    /// <summary>
    /// Vorgabe "Offen": die Seite war immer die Arbeitsliste offener Verbaende. "Alle" zeigt auch
    /// entfernte - die kommen nur ueber den Filter oder eine KPI-Kachel herein.
    /// </summary>
    public string Status { get; set; } = KpiFlags.BandageOpen;

    /// <summary>Alle / Ueberfaellig / Nicht ueberfaellig. Der Chip "Nur ueberfaellig" schaltet
    /// zwischen Alle und Ueberfaellig.</summary>
    public string Overdue { get; set; } = FlagStates.Any;

    /// <summary>Klauen (LV/RV/LH/RH). Leer heisst "Alle", ODER innerhalb der Gruppe.</summary>
    public HashSet<string> Positions { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Befund an der bandagierten Klaue. Gleichheit auf dem Namen.</summary>
    public HashSet<string> Findings { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string Block { get; set; } = FlagStates.Any;

    /// <summary>Halsbandnummern - siehe <see cref="CowTableFilter.Cows"/>.</summary>
    public HashSet<string> Cows { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Rueckblickend auf den Tag des Anlegens, wie bei den Klauenbehandlungen.</summary>
    public DateRange Range { get; set; } = DateRange.All;

    public bool OnlyOverdue => string.Equals(Overdue, KpiFlags.Overdue, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Der Status zaehlt nur, wenn er von "Offen" abweicht - anders als bei der Kuh-Uebersicht:
    /// "nur offene" ist hier keine Einschraenkung, sondern was die Seite schon immer war.
    /// </summary>
    public int ActiveCount
        => (Status != KpiFlags.BandageOpen ? 1 : 0)
           + (Overdue != FlagStates.Any ? 1 : 0)
           + (Positions.Count > 0 ? 1 : 0)
           + (Findings.Count > 0 ? 1 : 0)
           + (Block != FlagStates.Any ? 1 : 0)
           + (Cows.Count > 0 ? 1 : 0)
           + (Range != DateRange.All ? 1 : 0);

    public bool HasAny => ActiveCount > 0 || !string.IsNullOrWhiteSpace(Search);

    public void Reset()
    {
        Status = KpiFlags.BandageOpen;
        Overdue = FlagStates.Any;
        Positions.Clear();
        Findings.Clear();
        Block = FlagStates.Any;
        Cows.Clear();
        Range = DateRange.All;
    }

    /// <summary>
    /// Alle Gruppen ausser der Freitextsuche - dieselben Regeln wie die KPI-Quelle "Verbaende",
    /// damit Kachel und Tabelle dieselbe Menge zeigen. <paramref name="collar"/> ist die
    /// Halsbandnummer der Zeile (die Seite loest sie ueber den CowService auf).
    /// </summary>
    public bool Matches(BandagedClaw row, string collar, int reminderDays, DateTime today)
        => FlagStates.Matches(Status, row.IsRemoved, KpiFlags.BandageRemoved)
           && FlagStates.Matches(Overdue, row.IsOverdue(reminderDays, today), KpiFlags.Overdue)
           && (Positions.Count == 0 || Positions.Contains(row.Position.ToString()))
           && (Findings.Count == 0 || Findings.Contains(row.Finding))
           && FlagStates.Matches(Block, row.HasBlock, KpiFlags.WithBlock)
           && (Cows.Count == 0 || Cows.Contains(collar))
           && DateRanges.Matches(Range, row.Since);
}

/// <summary>
/// Zeitraum-Auswahl der GEPLANTEN Tabellen - bewusst in die andere Richtung
/// als <see cref="DateRange"/>.
///
/// DateRanges.Matches schliesst Zukunftsdaten aus, weil die Dialoge
/// vordatieren koennen und eine vordatierte Behandlung nichts in "letzte 7
/// Tage" zu suchen hat. Geplante Behandlungen sind aber ABSICHTLICH
/// zukunftsdatiert: derselbe Filter wuerde dort schlicht alles wegfiltern.
/// Fuer sie heisst "7 Tage" also "die naechsten 7 Tage".
///
/// Der Evaluator wendet fuer die geplanten Quellen dieselbe Regel an
/// (KpiSourceInfo.IsPlanned) - sonst zeigte die Tabelle eine andere Menge
/// als die Kachel, aus der man sie geoeffnet hat.
/// </summary>
public enum PlannedDateRange
{
    All,
    Next7,
    Next30,
    Next90
}

public static class PlannedDateRanges
{
    public const string AllLabel = "Alle";
    public const string Next7Label = "Nächste 7 Tage";
    public const string Next30Label = "Nächste 30 Tage";
    public const string Next90Label = "Nächste 90 Tage";

    public static readonly string[] Labels = { AllLabel, Next7Label, Next30Label, Next90Label };

    public static PlannedDateRange Parse(string label) => label switch
    {
        Next7Label => PlannedDateRange.Next7,
        Next30Label => PlannedDateRange.Next30,
        Next90Label => PlannedDateRange.Next90,
        _ => PlannedDateRange.All
    };

    public static string ToLabel(PlannedDateRange range) => range switch
    {
        PlannedDateRange.Next7 => Next7Label,
        PlannedDateRange.Next30 => Next30Label,
        PlannedDateRange.Next90 => Next90Label,
        _ => AllLabel
    };

    /// <summary>Wie bei DateRanges: dieselbe Abbildung fuer beide Richtungen, und sie WIRFT.</summary>
    public static KpiTimeframe ToTimeframe(PlannedDateRange range) => range switch
    {
        PlannedDateRange.All => KpiTimeframe.All,
        PlannedDateRange.Next7 => KpiTimeframe.Days7,
        PlannedDateRange.Next30 => KpiTimeframe.Days30,
        PlannedDateRange.Next90 => KpiTimeframe.Days90,
        _ => throw new ArgumentOutOfRangeException(
            nameof(range), range, "Für diesen Zeitraum gibt es kein KPI-Gegenstück.")
    };

    public static PlannedDateRange FromTimeframe(KpiTimeframe timeframe) => timeframe switch
    {
        KpiTimeframe.All => PlannedDateRange.All,
        KpiTimeframe.Days7 => PlannedDateRange.Next7,
        KpiTimeframe.Days30 => PlannedDateRange.Next30,
        KpiTimeframe.Days90 => PlannedDateRange.Next90,
        _ => throw new ArgumentOutOfRangeException(
            nameof(timeframe), timeframe, "Für diesen KPI-Zeitraum gibt es keinen Tabellen-Chip.")
    };

    public static bool Matches(PlannedDateRange range, DateTime date)
    {
        if (range == PlannedDateRange.All)
        {
            return true;
        }

        var today = DateTime.Today;
        var days = KpiTimeframes.Days(ToTimeframe(range));
        return date.Date >= today && date.Date <= today.AddDays(days);
    }
}

/// <summary>
/// Dreiwertige Ja/Nein-Auswahl fuer die Booleans der geplanten Tabellen.
///
/// Bewusst eine Einfachauswahl und keine Mehrfachauswahl mit zwei Haken:
/// bei zwei Optionen ist ein Dropdown mit "Alle / Gefunden / Nicht gefunden"
/// verstaendlicher als zwei Checkboxen, deren gleichzeitige Auswahl dasselbe
/// wie "Alle" bedeutet. Die Werte sind die aus <see cref="KpiFlags"/>, damit
/// eine KPI-Kachel direkt hierher verlinken kann.
/// </summary>
public static class FlagStates
{
    public const string Any = "Alle";

    public static readonly string[] FoundLabels = { Any, KpiFlags.Found, KpiFlags.NotFound };
    public static readonly string[] TreatedLabels = { Any, KpiFlags.Treated, KpiFlags.NotTreated };
    public static readonly string[] BandageStatusLabels = { Any, KpiFlags.BandageOpen, KpiFlags.BandageRemoved };
    public static readonly string[] OverdueLabels = { Any, KpiFlags.Overdue, KpiFlags.NotOverdue };
    public static readonly string[] BlockLabels = { Any, KpiFlags.WithBlock, KpiFlags.WithoutBlock };

    /// <summary>Der einzige gewaehlte Wert einer KPI-Filtergruppe, sonst "Alle".</summary>
    public static string FromSelection(IReadOnlyList<string>? values, string[] allowed)
        => values is { Count: 1 } && allowed.Contains(values[0], StringComparer.OrdinalIgnoreCase)
            ? allowed.First(a => string.Equals(a, values[0], StringComparison.OrdinalIgnoreCase))
            : Any;

    public static bool Matches(string state, bool actual, string yes)
        => state == Any || (string.Equals(state, yes, StringComparison.OrdinalIgnoreCase) == actual);
}

/// <summary>Suchtext und Filter der Tabelle geplanter Kuh-Behandlungen.</summary>
public sealed class PlannedCowTableFilter
{
    public string Search { get; set; } = "";

    /// <summary>Leer heisst "Alle", ODER innerhalb der Gruppe - wie CowTableFilter.</summary>
    public HashSet<string> Medicines { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Behandlungsgruende - siehe <see cref="CowTableFilter.Reasons"/>.</summary>
    public HashSet<string> Reasons { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Getrennte Gruppen, damit sie sich UND-verknuepfen: "gefunden, aber
    /// noch nicht behandelt" ist der Hauptzweck dieser Tabelle.</summary>
    public string Found { get; set; } = FlagStates.Any;

    public string Treated { get; set; } = FlagStates.Any;

    public PlannedDateRange Range { get; set; } = PlannedDateRange.All;

    public int ActiveCount
        => (Medicines.Count > 0 ? 1 : 0)
           + (Reasons.Count > 0 ? 1 : 0)
           + (Found != FlagStates.Any ? 1 : 0)
           + (Treated != FlagStates.Any ? 1 : 0)
           + (Range != PlannedDateRange.All ? 1 : 0);

    public bool HasAny => ActiveCount > 0 || !string.IsNullOrWhiteSpace(Search);

    public void Reset()
    {
        Medicines.Clear();
        Reasons.Clear();
        Found = FlagStates.Any;
        Treated = FlagStates.Any;
        Range = PlannedDateRange.All;
    }
}

/// <summary>Suchtext und Filter der Tabelle geplanter Klauen-Behandlungen.</summary>
public sealed class PlannedClawTableFilter
{
    public string Search { get; set; } = "";

    /// <summary>
    /// Klauenpositionen (LV/RV/LH/RH). Planned_Claw_Treatment speichert die
    /// Befunde als vier Booleans, nicht als Namen - die Position ist also
    /// alles, was diese Tabelle ueber einen Befund weiss.
    /// </summary>
    public HashSet<string> Positions { get; } = new(StringComparer.OrdinalIgnoreCase);

    public PlannedDateRange Range { get; set; } = PlannedDateRange.All;

    public int ActiveCount
        => (Positions.Count > 0 ? 1 : 0) + (Range != PlannedDateRange.All ? 1 : 0);

    public bool HasAny => ActiveCount > 0 || !string.IsNullOrWhiteSpace(Search);

    public void Reset()
    {
        Positions.Clear();
        Range = PlannedDateRange.All;
    }
}

/// <summary>
/// Statusfilter der Kuh-Uebersicht.
///
/// Bewusst eine EINFACHauswahl ueber nicht disjunkte Praedikate und keine
/// Partition: ein Kalb ist auch im Bestand. "Nur Kaelber" ist deshalb eine
/// Verschaerfung von "Nur im Bestand", keine Alternative dazu - und genau so
/// liest es sich auch im Panel.
///
/// "Alle" gehoert dazu, weil es sonst keinen Weg gaebe, Abgaenge UND
/// Bestandstiere zusammen zu sehen.
/// </summary>
public enum CowStatus
{
    InHerd,
    Calves,
    Gone,
    All
}

public static class CowStatusFilter
{
    public const string InHerdLabel = "Nur im Bestand";
    public const string CalvesLabel = "Nur Kälber";
    public const string GoneLabel = "Nur Abgänge";
    public const string AllLabel = "Alle";

    public static readonly string[] Labels = { InHerdLabel, CalvesLabel, GoneLabel, AllLabel };

    public static CowStatus Parse(string label) => label switch
    {
        CalvesLabel => CowStatus.Calves,
        GoneLabel => CowStatus.Gone,
        AllLabel => CowStatus.All,
        _ => CowStatus.InHerd
    };

    public static string ToLabel(CowStatus status) => status switch
    {
        CowStatus.Calves => CalvesLabel,
        CowStatus.Gone => GoneLabel,
        CowStatus.All => AllLabel,
        _ => InHerdLabel
    };

    public static bool Matches(CowStatus status, CowOverviewRow row) => status switch
    {
        CowStatus.Calves => row.IsCalf && !row.IsGone,
        CowStatus.Gone => row.IsGone,
        CowStatus.All => true,
        _ => !row.IsGone
    };

    /// <summary>
    /// Uebersetzt die KPI-Filtergruppen "calf" und "herd" in den einen Status,
    /// den diese Seite kennt.
    ///
    /// Der Auswerter verknuepft die beiden Gruppen mit UND, die Uebersicht hat
    /// aber nur eine Einfachauswahl - abbilden lassen sich deshalb nur die
    /// Faelle, die einer der vier Optionen entsprechen. Alles andere laesst den
    /// aktuellen Wert stehen, statt eine Auswahl zu erfinden, die die Kachel
    /// nicht gemeint hat.
    /// </summary>
    public static CowStatus FromKpi(
        IReadOnlyList<string>? calf, IReadOnlyList<string>? herd, CowStatus current)
    {
        var onlyCalves = calf is { Count: 1 } && calf[0] == KpiFlags.Calf;
        var gone = herd is { Count: 1 } && herd[0] == KpiFlags.Gone;
        var inHerd = herd is { Count: 1 } && herd[0] == KpiFlags.InHerd;

        // Abgang schlaegt alles: ein Drill-down auf "Abgaenge" muss die
        // Vorgabe "Nur im Bestand" ueberschreiben duerfen, sonst zeigte er
        // garantiert null Zeilen.
        if (gone) return CowStatus.Gone;
        if (onlyCalves) return CowStatus.Calves;
        if (inHerd) return CowStatus.InHerd;

        return current;
    }
}

public sealed class CowOverviewFilter
{
    public string Search { get; set; } = "";

    /// <summary>
    /// Vorgabe "Nur im Bestand": Abgaenge sind Historie und wuerden die Liste
    /// sonst um alles erweitern, was den Hof je verlassen hat.
    /// </summary>
    public CowStatus Status { get; set; } = CowStatus.InHerd;

    /// <summary>
    /// Zaehlt den Status MIT, auch in der Vorgabe - anders als bei den vier
    /// Behandlungstabellen, wo die Vorgabe nichts ausblendet. Hier tut sie es,
    /// und ein Badge, das das verschweigt, laesst die Liste kaputt aussehen
    /// ("wo ist Nummer 118?").
    /// </summary>
    public int ActiveCount
        => 1
           + (Groups.Count > 0 ? 1 : 0)
           + (Locations.Count > 0 ? 1 : 0);

    /// <summary>Lely-Gruppen aus Horizon. Leer heisst "Alle", ODER innerhalb der Gruppe.</summary>
    public HashSet<string> Groups { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Lely-Standorte aus Horizon. Leer heisst "Alle", ODER innerhalb der Gruppe.</summary>
    public HashSet<string> Locations { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Ob vom Zuruecksetzen etwas betroffen waere.</summary>
    public bool IsModified => Status != CowStatus.InHerd || Groups.Count > 0 || Locations.Count > 0;

    public bool HasAny => IsModified || !string.IsNullOrWhiteSpace(Search);

    public void Reset()
    {
        Status = CowStatus.InHerd;
        Groups.Clear();
        Locations.Clear();
    }

    /// <summary>
    /// Platzhalter fuer Tiere ohne Wert aus Horizon - sonst liessen sich die
    /// nicht zugeordneten Tiere gar nicht herausfiltern.
    /// </summary>
    public const string NoValueOption = "Ohne Angabe";

    public static bool MatchesAny(HashSet<string> selected, string? value)
    {
        if (selected.Count == 0)
        {
            return true;
        }

        return string.IsNullOrWhiteSpace(value)
            ? selected.Contains(NoValueOption)
            : selected.Contains(value.Trim());
    }
}
