# KPI-Quelle „Verbände“ — Implementierungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Verbände (je bandagierte Klaue, offen und entfernt) stehen im KPI-Builder als eigene Datenquelle „Verbände“ zur Verfügung — mit Status-, Überfällig-, Klauen-, Befund-, Klotz- und Kuh-Filter, Top-1 nach Kuh/Klaue/Befund, SQL im Expertenmodus und einem Drill-down auf `/Verband_Daten`, der dieselbe Menge zeigt wie die Kachel.

**Architecture:** Die Quelle ist eine weitere `KpiSourceInfo` in `KpiSourceRegistry`, ihre Zeilen kommen aus einer gemeinsamen Projektion `ClawTreatment.Bandages()` in `Meadow.Shared`. „Überfällig“ ist eine einzige Regel (`ClawTreatmentExtensions.BandageIsOverdue`) mit der Grenze aus der Einstellung `BandageRemovalReminderDays`; Registry, Hinweis/Push und die Verbände-Seite benutzen sie. `KpiSqlBuilder` liest die Quelle über eine abgeleitete `UNION ALL`-Tabelle, sodass Zählen und Ranking unverändert bleiben. Die Verbände-Seite bekommt ein Filterobjekt `BandageTableFilter`, auf das `KpiDrillDown.ApplyTo` den Link legt.

**Tech Stack:** .NET 8, Blazor WebAssembly (`Meadow.Client`) gehostet von `Meadow.Api` (Minimal API), MudBlazor 7.15, EF Core 8 mit Pomelo/MariaDB (`Meadow.Data`), xUnit mit plain `Assert` (`Meadow.Data.Tests`, referenziert `Meadow.Client`).

**Spec:** `docs/superpowers/specs/2026-12-07-kpi-quelle-verbaende-design.md` — bei jedem Zweifel gilt der Spec.

## Global Constraints

- **Ticket-Schnitt:** Jeder Task unten ist **ein Ticket** fürs Meadow-Board (MDW). Abhängigkeiten stehen unter „Abhängigkeiten der Tickets“.
- **Sprache:** sichtbare Texte Deutsch **mit** Umlauten; neue Codekommentare Deutsch **ohne** Umlaute (`ueberfaellig`), wie im restlichen Code. Testnamen englisch mit Unterstrichen.
- **Persistierte Werte sind Anzeigenamen:** Filterwerte in `KpiDefinition.Filters` und im Drill-down-Link sind Strings aus `KpiFlags` bzw. Befundnamen — nie IDs. Neue Enum-Member (`KpiSourceId.Bandage`, `KpiGroupBy.ClawPosition`) werden **hinten angehängt**.
- **Exakte Werte:** Quelle `Label = "Verbände"`, `Route = "Verband_Daten"`. Tag-Schlüssel `bandageStatus`, `bandageOverdue`, `block` (neu) sowie `clawPosition`, `clawFinding`, `cow` (vorhanden). Werte `Offen`/`Entfernt`, `Überfällig`/`Nicht überfällig`, `Mit Klotz`/`Ohne Klotz`, Klauen `LV`/`RV`/`LH`/`RH`. Gruppierungs-Beschriftung `Klaue`.
- **„Heute“ ist Parameter** in jeder Logik in `Meadow.Shared`; nur Aufrufer (Provider, Razor) lesen `DateTime.Today`. Vergleiche auf `.Date`.
- **Kuh-Schlüssel:** `ClawTreatment.EarTagNumber` enthält die `Cow_ID`, nicht die Ohrmarke.
- **CRLF:** Das Repo hat `core.autocrlf=true`. Mit Edit/Write-Werkzeug arbeiten; bei Shell-Edits (`sed`/`perl`) vorher `dos2unix`, nachher `unix2dos`.
- **Laufende App sperrt `bin/`:** scheitert `dotnet build` mit MSB3021/MSB3027, mit `-p:BaseOutputPath=<scratch>/` bauen. Port 5107 gehört Benjamins eigener Instanz — nie prozessweit `Meadow.Api`/`4Cows-FE` beenden, nur die eigene PID.
- **Tests:** `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~<Klasse>"`; vor Abschluss jedes Tasks `dotnet test Meadow.Data.Tests` komplett grün.
- **Dev-DB:** Container `4cows-dev-db` (MariaDB, root/admin, DB `4cows_v2`), Abfragen per `docker exec 4cows-dev-db mariadb -uroot -padmin 4cows_v2 -e "…"`.

---

## Dateiübersicht

| Datei | Rolle | Task |
| --- | --- | --- |
| `Meadow.Shared/Models/ClawTreatmentExtensions.cs` | `Bandages()`, `BandageIsOverdue(...)` | 1 |
| `Meadow.Shared/Lookups/SettingsLookups.cs` | Konstante `DefaultBandageRemovalReminderDays` | 1 |
| `Meadow.Shared/Models/KpiDefinition.cs` | `KpiGroupBy.ClawPosition` (1), `KpiSourceId.Bandage` (2) | 1, 2 |
| `Meadow.Shared/Kpi/KpiRow.cs` | neue Tag-Schlüssel und Flags, `ForGroupBy(ClawPosition)` | 1 |
| `Meadow.Shared/Kpi/KpiDefinitionSummary.cs` | Beschriftung „Klaue“ | 1 |
| `Meadow.Shared/Kpi/IKpiLookups.cs` | `Today`, `BandageReminderDays` | 1 |
| `Meadow.Shared/Kpi/KpiRowProvider.cs` | liest `ISettingsService` | 1 |
| `Meadow.Api/Endpoints/KpiEvaluationEndpoints.cs` | `/kpi/dashboard` wärmt Einstellungen | 1 |
| `Meadow.Shared/Kpi/KpiSourceRegistry.cs` | `DrillDownDefaults`, Quelle `Bandages()` | 2 |
| `Meadow.Shared/Kpi/KpiSqlBuilder.cs` | abgeleitete Tabelle, quellenabhängige Ausdrücke, kein `Cow`-Rückfall | 2 |
| `Meadow.Shared/Kpi/KpiDrillDownUrl.cs` | hängt `DrillDownDefaults` an | 2 |
| `Meadow.Client/Components/Ui/BandagedClaw.cs` | `IsRemoved`, `ProjectAll`, `IsOverdue(days, today)` | 3 |
| `Meadow.Client/Components/Ui/TableFilters.cs` | `FlagStates`-Paare, `BandageTableFilter` | 3 |
| `Meadow.Client/Components/Ui/KpiDrillDown.cs` | `ApplyTo(BandageTableFilter, …)` | 3 |
| `Meadow.Client/Components/Pages/Tables/Remove_Claw_Bandage_Table.razor` | Chip-Angleichung (3), Filter-Popover + entfernte Zeilen (4) | 3, 4 |
| `Meadow.Data.Tests/Kpi/KpiTestData.cs` | `FakeKpiLookups.Today/BandageReminderDays` | 1 |
| `Meadow.Data.Tests/Models/ClawTreatmentBandagesTests.cs` (neu) | Projektion | 1 |
| `Meadow.Data.Tests/Models/BandageOverdueRuleTests.cs` | gemeinsame Regel | 1 |
| `Meadow.Data.Tests/Lookups/SettingsLookupsTests.cs` | Vorgabe-Konstante | 1 |
| `Meadow.Data.Tests/Kpi/KpiTotalityTests.cs` | Beschriftung je Gruppierung (1), eigene Tabelle je Quelle (2) | 1, 2 |
| `Meadow.Data.Tests/Kpi/KpiBandageSourceTests.cs` (neu) | Registry + Evaluator der Quelle | 2 |
| `Meadow.Data.Tests/Kpi/KpiSqlBuilderTests.cs` | SQL der Quelle | 2 |
| `Meadow.Data.Tests/Kpi/KpiDrillDownUrlTests.cs` | Status immer im Link | 2 |
| `Meadow.Data.Tests/Tables/BandagedClawTests.cs` (neu) | Projektion der Seite | 3 |
| `Meadow.Data.Tests/Tables/BandageTableFilterTests.cs` (neu) | Filterobjekt | 3 |
| `Meadow.Data.Tests/Kpi/KpiDrillDownApplyTests.cs` | `ApplyTo` (3), Rundreise Kachel ↔ Seite (4) | 3, 4 |

## Abhängigkeiten der Tickets

```
Task 1 (Grundlage) ──┬──> Task 2 (Quelle + SQL + Link) ──┐
                     └──> Task 3 (Filterobjekt + ApplyTo) ┴──> Task 4 (Seite + Abnahme)
```

Task 2 und Task 3 berühren keine gemeinsamen Dateien und können parallel laufen.

---

## Task 1: Grundlage in Meadow.Shared — Projektion, Überfällig-Regel, Schlüssel, Gruppierung „Klaue“, Lookups

**Files:**
- Modify: `Meadow.Shared/Models/ClawTreatmentExtensions.cs` (um `OpenBandages`, Zeilen ~78-151)
- Modify: `Meadow.Shared/Lookups/SettingsLookups.cs:32-44`
- Modify: `Meadow.Shared/Models/KpiDefinition.cs:61-73` (`KpiGroupBy`)
- Modify: `Meadow.Shared/Kpi/KpiRow.cs` (`KpiTagKeys`, `KpiFlags`)
- Modify: `Meadow.Shared/Kpi/KpiDefinitionSummary.cs:155-164`
- Modify: `Meadow.Shared/Kpi/IKpiLookups.cs`
- Modify: `Meadow.Shared/Kpi/KpiRowProvider.cs`
- Modify: `Meadow.Api/Endpoints/KpiEvaluationEndpoints.cs:98-140`
- Modify: `Meadow.Data.Tests/Kpi/KpiTestData.cs` (`FakeKpiLookups`)
- Create: `Meadow.Data.Tests/Models/ClawTreatmentBandagesTests.cs`
- Test: `Meadow.Data.Tests/Models/BandageOverdueRuleTests.cs`, `Meadow.Data.Tests/Lookups/SettingsLookupsTests.cs`, `Meadow.Data.Tests/Kpi/KpiTotalityTests.cs`

**Interfaces:**
- Consumes: nichts Neues.
- Produces (für Task 2, 3, 4):
  - `public static IEnumerable<HoofPosition> Bandages(this ClawTreatment t)` — alle Klauen mit `Bandage_X = true`, Reihenfolge `HoofPositions.All` (LV, RV, LH, RH), unabhängig von `IsBandageRemoved`.
  - `public static bool BandageIsOverdue(DateTime treatmentDate, bool isBandageRemoved, int reminderDays, DateTime today)` in `ClawTreatmentExtensions`.
  - `SettingsLookups.DefaultBandageRemovalReminderDays` (`const int` = 14).
  - `KpiTagKeys.BandageStatus = "bandageStatus"`, `KpiTagKeys.BandageOverdue = "bandageOverdue"`, `KpiTagKeys.Block = "block"`.
  - `KpiFlags.BandageOpen = "Offen"`, `BandageRemoved = "Entfernt"`, `Overdue = "Überfällig"`, `NotOverdue = "Nicht überfällig"`, `WithBlock = "Mit Klotz"`, `WithoutBlock = "Ohne Klotz"`.
  - `KpiGroupBy.ClawPosition` (angehängt), `KpiTagKeys.ForGroupBy(KpiGroupBy.ClawPosition) == KpiTagKeys.ClawPosition`, `KpiDefinitionSummary.GroupBy(KpiGroupBy.ClawPosition) == "Klaue"`.
  - `IKpiLookups.Today` (`DateTime`), `IKpiLookups.BandageReminderDays` (`int`); `FakeKpiLookups` mit settable `Today` (Vorgabe `KpiTestData.Now`) und `BandageReminderDays` (Vorgabe 14).

- [ ] **Step 1: Failing Tests für die Projektion schreiben**

`Meadow.Data.Tests/Models/ClawTreatmentBandagesTests.cs`:

```csharp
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
```

An `Meadow.Data.Tests/Models/BandageOverdueRuleTests.cs` (innerhalb der Klasse, nutzt die vorhandenen `Today` und `ReminderDays = 14`) anhängen:

```csharp
    [Theory]
    [InlineData(13, false)]
    [InlineData(14, true)]
    [InlineData(40, true)]
    public void The_shared_rule_counts_from_the_treatment_day(int daysAgo, bool expected)
    {
        Assert.Equal(
            expected,
            ClawTreatmentExtensions.BandageIsOverdue(Today.AddDays(-daysAgo), false, ReminderDays, Today));
    }

    [Fact]
    public void The_shared_rule_never_flags_a_removed_bandage()
    {
        Assert.False(ClawTreatmentExtensions.BandageIsOverdue(Today.AddDays(-100), true, ReminderDays, Today));
    }
```

An `Meadow.Data.Tests/Lookups/SettingsLookupsTests.cs` (innerhalb der Klasse) anhängen:

```csharp
    [Fact]
    public void The_bandage_reminder_default_is_the_shared_constant()
    {
        Assert.Equal(14, SettingsLookups.DefaultBandageRemovalReminderDays);
        Assert.Equal(
            SettingsLookups.DefaultBandageRemovalReminderDays,
            SettingsLookups.BandageRemovalReminderDays(new Dictionary<string, string>()));
    }
```

An `Meadow.Data.Tests/Kpi/KpiTotalityTests.cs` (innerhalb der Klasse) anhängen:

```csharp
    [Fact]
    public void Every_grouping_but_none_has_a_label_of_its_own()
    {
        // KpiDefinitionSummary.GroupBy faellt fuer Unbekanntes auf "ohne Gruppierung" zurueck.
        // Dialog_labels_are_unique merkt das nicht, solange nur EIN Member fehlt - dann steht im
        // Dialog "Haeufigster Wert (ohne Gruppierung)" fuer eine Gruppierung, die es gibt.
        var none = KpiDefinitionSummary.GroupBy(KpiGroupBy.None);

        foreach (var groupBy in Enum.GetValues<KpiGroupBy>().Where(g => g != KpiGroupBy.None))
        {
            Assert.NotEqual(none, KpiDefinitionSummary.GroupBy(groupBy));
        }
    }

    [Fact]
    public void Grouping_by_claw_reads_the_claw_position_tag()
    {
        Assert.Equal(KpiTagKeys.ClawPosition, KpiTagKeys.ForGroupBy(KpiGroupBy.ClawPosition));
        Assert.Equal("Klaue", KpiDefinitionSummary.GroupBy(KpiGroupBy.ClawPosition));
    }
```

- [ ] **Step 2: Tests laufen lassen — sie scheitern**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~ClawTreatmentBandagesTests|FullyQualifiedName~BandageOverdueRuleTests|FullyQualifiedName~SettingsLookupsTests|FullyQualifiedName~KpiTotalityTests"`
Expected: Build-Fehler (`Bandages`, `BandageIsOverdue`, `DefaultBandageRemovalReminderDays`, `KpiGroupBy.ClawPosition` existieren nicht).

- [ ] **Step 3: Projektion und Regel in `ClawTreatmentExtensions` umsetzen**

In `Meadow.Shared/Models/ClawTreatmentExtensions.cs` die vorhandene Methode `OpenBandages` ersetzen und `IsBandageOverdue` umstellen:

```csharp
    /// <summary>
    /// Alle Klauen dieser Behandlung, an denen ein Verband angelegt wurde - auch wenn er
    /// inzwischen entfernt ist. Die eine Definition "bandagierte Klaue": KPI-Quelle "Verbaende"
    /// und Verbaende-Seite iterieren beide diese Methode, OpenBandages baut darauf auf.
    /// </summary>
    public static IEnumerable<HoofPosition> Bandages(this ClawTreatment t)
        => HoofPositions.All.Where(t.GetBandage);

    /// <summary>
    /// Die Klauen dieser Behandlung, an denen ein Verband noch LIEGT.
    ///
    /// IsBandageRemoved gilt behandlungsweit, nicht je Klaue - wer das
    /// vergisst, zaehlt abgenommene Verbaende mit. Steht deshalb hier und
    /// nicht ein viertes Mal verstreut ueber BandagedClaw.Project,
    /// ClawTreatmentService.GetClawTreatmentsWithBandage und den
    /// CowProfileBuilder: die Zahl auf der Kachel und die Zeilen in der
    /// Verbaende-Tabelle muessen dieselbe Menge sein.
    /// </summary>
    public static IEnumerable<HoofPosition> OpenBandages(this ClawTreatment t)
        => t.IsBandageRemoved
            ? Enumerable.Empty<HoofPosition>()
            : t.Bandages();
```

Direkt vor `IsBandageOverdue` einfügen und `IsBandageOverdue` darauf umstellen (Doku-Kommentar von `IsBandageOverdue` bleibt):

```csharp
    /// <summary>
    /// Die EINE ueberfaellig-Regel fuer einen Verband, auf Tagesebene: offen und
    /// Behandlungsdatum + reminderDays liegt heute oder frueher. Entfernte Verbaende sind nie
    /// ueberfaellig. Verbraucher: IsBandageOverdue (Hinweis + Push), die KPI-Quelle "Verbaende"
    /// und BandagedClaw.IsOverdue (Chip "Nur ueberfaellig" der Verbaende-Seite).
    /// </summary>
    public static bool BandageIsOverdue(
        DateTime treatmentDate, bool isBandageRemoved, int reminderDays, DateTime today)
        => !isBandageRemoved && treatmentDate.AddDays(reminderDays).Date <= today.Date;

    public static bool IsBandageOverdue(this ClawTreatment t, int reminderDays, DateTime today)
        => t.OpenBandages().Any()
           && BandageIsOverdue(t.TreatmentDate, t.IsBandageRemoved, reminderDays, today);
```

- [ ] **Step 4: Vorgabe-Konstante in `SettingsLookups`**

In `Meadow.Shared/Lookups/SettingsLookups.cs` über `BandageRemovalReminderDays` einfügen und die `14` im Rückgabeausdruck ersetzen:

```csharp
    /// <summary>
    /// Vorgabe fuer BandageRemovalReminderDays. Steht auch im generierten KPI-SQL
    /// (KpiSqlBuilder), deshalb als Konstante statt als Literal.
    /// </summary>
    public const int DefaultBandageRemovalReminderDays = 14;
```

```csharp
        return int.TryParse(raw, out var days) && days > 0 ? days : DefaultBandageRemovalReminderDays;
```

- [ ] **Step 5: Gruppierung „Klaue“, Tag-Schlüssel und Flags**

`Meadow.Shared/Models/KpiDefinition.cs`, Enum `KpiGroupBy` — hinter `WhereHow` anhängen:

```csharp
    Reason,
    WhereHow,

    /// <summary>Welche Klaue (LV/RV/LH/RH). Bisher nur von der Quelle "Verbaende" angeboten.</summary>
    ClawPosition
```

`Meadow.Shared/Kpi/KpiRow.cs`, in `KpiTagKeys` nach `Treated` einfügen:

```csharp
    /// <summary>
    /// Quelle "Verbaende": offen oder entfernt. Ein Paar wie Calf/Herd - jede Zeile traegt genau
    /// einen Wert, beide gewaehlt heisst "keine Einschraenkung".
    /// </summary>
    public const string BandageStatus = "bandageStatus";

    /// <summary>
    /// Quelle "Verbaende": ueberfaellig nach der Einstellung BandageRemovalReminderDays
    /// (ClawTreatmentExtensions.BandageIsOverdue). Paar.
    /// </summary>
    public const string BandageOverdue = "bandageOverdue";

    /// <summary>
    /// Quelle "Verbaende": liegt an DIESER Klaue ein Klotz. Paar - und bewusst nicht der Wert
    /// "Klotz" der Gruppe clawFinding, der behandlungsweit gilt.
    /// </summary>
    public const string Block = "block";
```

In `KpiTagKeys.ForGroupBy` vor `_ => null` einfügen:

```csharp
        KpiGroupBy.ClawPosition => ClawPosition,
```

In `KpiFlags` vor `NoReason` einfügen:

```csharp
    public const string BandageOpen = "Offen";
    public const string BandageRemoved = "Entfernt";

    public const string Overdue = "Überfällig";
    public const string NotOverdue = "Nicht überfällig";

    public const string WithBlock = "Mit Klotz";
    public const string WithoutBlock = "Ohne Klotz";
```

`Meadow.Shared/Kpi/KpiDefinitionSummary.cs`, in `GroupBy` vor `_ => "ohne Gruppierung"`:

```csharp
        KpiGroupBy.ClawPosition => "Klaue",
```

- [ ] **Step 6: Tests laufen lassen**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~ClawTreatmentBandagesTests|FullyQualifiedName~BandageOverdueRuleTests|FullyQualifiedName~SettingsLookupsTests|FullyQualifiedName~KpiTotalityTests"`
Expected: PASS. (Die Lookups kommen erst in Step 7; bis dahin ändert sich an `IKpiLookups` nichts.)

- [ ] **Step 7: `IKpiLookups` um Tag und Grenze erweitern**

`Meadow.Shared/Kpi/IKpiLookups.cs`, vor `IEnumerable<Cow> Cows { get; }`:

```csharp
    /// <summary>
    /// Der Tag, an dem die Zeilen gebaut werden. Die Quelle "Verbaende" markiert damit
    /// "ueberfaellig". Eine Eigenschaft statt DateTime.Today im Registry-Code, damit Tests den Tag
    /// festlegen koennen.
    /// </summary>
    DateTime Today { get; }

    /// <summary>Einstellung BandageRemovalReminderDays - die Grenze fuer "ueberfaellig".</summary>
    int BandageReminderDays { get; }
```

`Meadow.Shared/Kpi/KpiRowProvider.cs`: Feld `private readonly ISettingsService _settings;`, Konstruktor-Parameter `ISettingsService settings` hinten anhängen (`_settings = settings;`), und im Abschnitt `// ---- IKpiLookups` ergänzen:

```csharp
    // Die Uhr liest nur der Provider; die Registry bekommt den Tag gereicht.
    public DateTime Today => DateTime.Today;

    // Client: MeadowDataLoader.EnsureLookupsAsync laedt die Einstellungen. Server: siehe
    // /kpi/dashboard in KpiEvaluationEndpoints - dort muss der Cache eigens gewaermt werden.
    public int BandageReminderDays => _settings.BandageRemovalReminderDays;
```

(Beide `Program.cs` registrieren `ISettingsService` bereits als Singleton; DI löst den neuen Parameter selbst auf.)

`Meadow.Data.Tests/Kpi/KpiTestData.cs`, in `FakeKpiLookups` nach den Dictionaries:

```csharp
    /// <summary>Fest statt Uhr, damit "ueberfaellig" behauptbar ist.</summary>
    public DateTime Today { get; set; } = KpiTestData.Now;

    public int BandageReminderDays { get; set; } = 14;
```

`Meadow.Api/Endpoints/KpiEvaluationEndpoints.cs`, Endpunkt `/kpi/dashboard`: Parameter `ISettingsService settings,` nach `ITreatmentReasonService reasons,` einfügen und in `Task.WhenAll(...)` nach `reasons.GetAllDataAsync()` ergänzen:

```csharp
                reasons.GetAllDataAsync(),
                // Elfter Dienst, seit die Quelle "Verbaende" ueberfaellig markiert. Kalt liefert
                // er die Vorgabe 14 statt der eingestellten Grenze - die Kachel "Ueberfaellige
                // Verbaende" zeigte dann still eine andere Zahl als die Seite.
                settings.GetAllDataAsync());
```

(`using Meadow.Shared.Services;` ist dort für die anderen Dienste schon vorhanden; sonst ergänzen.)

- [ ] **Step 8: Alle Tests grün**

Run: `dotnet test Meadow.Data.Tests`
Expected: PASS, keine Fehlschläge. Zusätzlich `dotnet build Meadow.Api` ohne Fehler (bei gesperrtem `bin/` mit `-p:BaseOutputPath=<scratch>/`).

- [ ] **Step 9: Commit**

```bash
git add Meadow.Shared Meadow.Api/Endpoints/KpiEvaluationEndpoints.cs Meadow.Data.Tests
git commit -m "KPI-Grundlage Verbaende: Projektion, Ueberfaellig-Regel, Gruppierung Klaue, Lookups"
```

---

## Task 2: Quelle „Verbände“ — Registry, SQL-Generator, Drill-down-Link

**Files:**
- Modify: `Meadow.Shared/Models/KpiDefinition.cs:22-29` (`KpiSourceId`)
- Modify: `Meadow.Shared/Kpi/KpiSourceRegistry.cs`
- Modify: `Meadow.Shared/Kpi/KpiSqlBuilder.cs`
- Modify: `Meadow.Shared/Kpi/KpiDrillDownUrl.cs:49-104`
- Create: `Meadow.Data.Tests/Kpi/KpiBandageSourceTests.cs`
- Test: `Meadow.Data.Tests/Kpi/KpiSqlBuilderTests.cs`, `Meadow.Data.Tests/Kpi/KpiTotalityTests.cs`, `Meadow.Data.Tests/Kpi/KpiDrillDownUrlTests.cs`

**Interfaces:**
- Consumes (Task 1): `ClawTreatment.Bandages()`, `ClawTreatmentExtensions.BandageIsOverdue(...)`, `SettingsLookups.DefaultBandageRemovalReminderDays`, `KpiTagKeys.BandageStatus/BandageOverdue/Block`, `KpiFlags.BandageOpen/BandageRemoved/Overdue/NotOverdue/WithBlock/WithoutBlock`, `KpiGroupBy.ClawPosition`, `IKpiLookups.Today/BandageReminderDays`, `FakeKpiLookups.Today/BandageReminderDays`.
- Produces (für Task 4):
  - `KpiSourceId.Bandage` (angehängt), `KpiSourceRegistry.Find(KpiSourceId.Bandage)` mit `Route = "Verband_Daten"`.
  - `KpiSourceInfo.DrillDownDefaults` (`IReadOnlyDictionary<string, IReadOnlyList<string>>`, Vorgabe leer); für Verbände `{ bandageStatus: [Offen, Entfernt] }`.
  - `KpiDrillDownUrl.Build(...)` für Verbände: ohne Status-Filter immer `bandageStatus=Offen,Entfernt` im Link, z. B. `Verband_Daten?bandageStatus=Offen,Entfernt&range=30`.

- [ ] **Step 1: Failing Tests für Quelle und Evaluator schreiben**

`Meadow.Data.Tests/Kpi/KpiBandageSourceTests.cs`:

```csharp
using Meadow.Shared.Kpi;
using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Kpi;

/// <summary>
/// Die Quelle "Verbaende": eine Zeile je bandagierter Klaue, offen und entfernt. Jeder Fall hier
/// ist einer, bei dem ein Fehler eine plausible falsche Zahl ergaebe statt eines Absturzes.
/// </summary>
public class KpiBandageSourceTests
{
    private static readonly DateTime Today = KpiTestData.Now;

    private static ClawTreatment Claw(
        int id, string cow, DateTime date,
        bool lv = false, bool lh = false, bool rv = false, bool rh = false,
        int? lvFinding = null, bool rhBlock = false, bool removed = false)
        => new(id, cow, date,
            lvFinding, lv, false,
            null, lh, false,
            null, rv, false,
            null, rh, rhBlock,
            removed);

    /// <summary>
    /// Vier Verbaende: Behandlung 1 (Kuh 11, vor 20 Tagen, offen = ueberfaellig) an LV mit Befund
    /// Mortellaro und an RH mit Klotz; Behandlung 2 (Kuh 22, vor 3 Tagen) an RV; Behandlung 3
    /// (Kuh 11, vor 40 Tagen, entfernt) an LH. Behandlung 4 hat keinen Verband.
    /// </summary>
    private static FakeKpiLookups Farm()
    {
        var lookups = new FakeKpiLookups { Today = Today, BandageReminderDays = 14 };
        lookups.Collars["c1"] = "11";
        lookups.Collars["c2"] = "22";
        lookups.ClawFindings[1] = "Mortellaro";
        lookups.ClawTreatmentList.Add(Claw(1, "c1", Today.AddDays(-20), lv: true, rh: true, lvFinding: 1, rhBlock: true));
        lookups.ClawTreatmentList.Add(Claw(2, "c2", Today.AddDays(-3), rv: true));
        lookups.ClawTreatmentList.Add(Claw(3, "c1", Today.AddDays(-40), lh: true, removed: true));
        lookups.ClawTreatmentList.Add(Claw(4, "c2", Today.AddDays(-5)));
        return lookups;
    }

    private static KpiSourceInfo Source => KpiSourceRegistry.Find(KpiSourceId.Bandage)!;

    private static IReadOnlyList<KpiRow> Rows(FakeKpiLookups lookups) => Source.BuildRows(lookups);

    private static KpiRow At(IReadOnlyList<KpiRow> rows, string position)
        => rows.Single(r => r.TagValues(KpiTagKeys.ClawPosition).Contains(position));

    private static KpiResult Evaluate(KpiDefinition definition, FakeKpiLookups lookups)
        => KpiEvaluator.Evaluate(definition, Source, Rows(lookups), Today);

    private static KpiDefinition Count(params (string Key, string Value)[] filters)
    {
        var definition = new KpiDefinition { Source = KpiSourceId.Bandage, Measure = KpiMeasure.Count };
        foreach (var (key, value) in filters)
        {
            definition.Filters[key] = new List<string> { value };
        }

        return definition;
    }

    // ---- Deklaration ---------------------------------------------------

    [Fact]
    public void The_source_is_declared_like_a_recorded_treatment_source()
    {
        Assert.Equal("Verbände", Source.Label);
        Assert.Equal("Verband_Daten", Source.Route);
        Assert.False(Source.IsPlanned);
        Assert.True(Source.HasDate);
        Assert.False(Source.HasDosage);
        Assert.Equal(
            new[] { KpiMeasure.Count, KpiMeasure.CountDistinctCows, KpiMeasure.TopValue },
            Source.Measures);
        Assert.Equal(
            new[] { KpiGroupBy.Cow, KpiGroupBy.ClawPosition, KpiGroupBy.ClawFinding },
            Source.Groupings);
        Assert.Equal(
            new[]
            {
                KpiTagKeys.BandageStatus, KpiTagKeys.BandageOverdue, KpiTagKeys.ClawPosition,
                KpiTagKeys.ClawFinding, KpiTagKeys.Block, KpiTagKeys.Cow
            },
            Source.Tags.Select(t => t.Key));
    }

    // ---- Projektion ----------------------------------------------------

    [Fact]
    public void One_row_per_bandaged_claw_including_removed_ones()
    {
        Assert.Equal(4, Rows(Farm()).Count);
    }

    [Fact]
    public void Each_row_carries_its_claw_status_finding_block_and_cow()
    {
        var rows = Rows(Farm());

        var lv = At(rows, "LV");
        Assert.Equal("c1", lv.CowId);
        Assert.Equal("11", lv.CowLabel);
        Assert.Equal(Today.AddDays(-20), lv.Date);
        Assert.Null(lv.Dosage);
        Assert.Equal(new[] { KpiFlags.BandageOpen }, lv.TagValues(KpiTagKeys.BandageStatus));
        Assert.Equal(new[] { "Mortellaro" }, lv.TagValues(KpiTagKeys.ClawFinding));
        Assert.Equal(new[] { KpiFlags.WithoutBlock }, lv.TagValues(KpiTagKeys.Block));
        Assert.Equal(new[] { "11" }, lv.TagValues(KpiTagKeys.Cow));

        Assert.Equal(new[] { KpiFlags.BandageRemoved }, At(rows, "LH").TagValues(KpiTagKeys.BandageStatus));
    }

    [Fact]
    public void The_finding_belongs_to_that_claw_and_is_missing_when_none_was_recorded()
    {
        // RH sitzt an derselben Behandlung wie LV (Mortellaro), hat selbst aber keinen Befund.
        var rh = At(Rows(Farm()), "RH");

        Assert.Empty(rh.TagValues(KpiTagKeys.ClawFinding));
        Assert.Equal(new[] { KpiFlags.WithBlock }, rh.TagValues(KpiTagKeys.Block));
    }

    [Theory]
    [InlineData(13, KpiFlags.NotOverdue)]
    [InlineData(14, KpiFlags.Overdue)]
    public void Overdue_follows_the_reminder_setting(int daysAgo, string expected)
    {
        var lookups = new FakeKpiLookups { Today = Today, BandageReminderDays = 14 };
        lookups.ClawTreatmentList.Add(Claw(1, "c1", Today.AddDays(-daysAgo), lv: true));

        Assert.Equal(new[] { expected }, Assert.Single(Rows(lookups)).TagValues(KpiTagKeys.BandageOverdue));
    }

    [Fact]
    public void Overdue_reads_the_days_from_the_lookups_not_a_constant()
    {
        var lookups = new FakeKpiLookups { Today = Today, BandageReminderDays = 30 };
        lookups.ClawTreatmentList.Add(Claw(1, "c1", Today.AddDays(-20), lv: true));

        Assert.Equal(
            new[] { KpiFlags.NotOverdue },
            Assert.Single(Rows(lookups)).TagValues(KpiTagKeys.BandageOverdue));
    }

    [Fact]
    public void A_removed_bandage_is_never_overdue()
    {
        Assert.Equal(
            new[] { KpiFlags.NotOverdue },
            At(Rows(Farm()), "LH").TagValues(KpiTagKeys.BandageOverdue));
    }

    // ---- Auswertung ----------------------------------------------------

    [Fact]
    public void Counting_all_bandages_includes_removed_ones()
    {
        Assert.Equal(4d, Evaluate(Count(), Farm()).Number);
    }

    [Fact]
    public void Counting_open_bandages()
    {
        Assert.Equal(3d, Evaluate(Count((KpiTagKeys.BandageStatus, KpiFlags.BandageOpen)), Farm()).Number);
    }

    [Fact]
    public void Counting_overdue_bandages_counts_claws_not_treatments()
    {
        // Behandlung 1 ist ueberfaellig und traegt zwei Verbaende.
        Assert.Equal(2d, Evaluate(Count((KpiTagKeys.BandageOverdue, KpiFlags.Overdue)), Farm()).Number);
    }

    [Fact]
    public void Counting_cows_with_an_open_bandage()
    {
        var definition = Count((KpiTagKeys.BandageStatus, KpiFlags.BandageOpen));
        definition.Measure = KpiMeasure.CountDistinctCows;

        Assert.Equal(2d, Evaluate(definition, Farm()).Number);
    }

    [Theory]
    [InlineData(KpiTimeframe.Days7, 1d)]
    [InlineData(KpiTimeframe.Days30, 3d)]
    public void A_timeframe_counts_bandages_applied_in_the_window(KpiTimeframe timeframe, double expected)
    {
        var definition = Count();
        definition.Timeframe = timeframe;

        Assert.Equal(expected, Evaluate(definition, Farm()).Number);
    }

    [Fact]
    public void Top_claw_ranks_by_position()
    {
        var lookups = Farm();
        lookups.ClawTreatmentList.Add(Claw(5, "c2", Today.AddDays(-1), rh: true));

        var definition = new KpiDefinition
        {
            Source = KpiSourceId.Bandage, Measure = KpiMeasure.TopValue, GroupBy = KpiGroupBy.ClawPosition
        };

        Assert.Equal("RH", Evaluate(definition, lookups).Display);
    }

    [Fact]
    public void Top_finding_ranks_the_finding_on_the_bandaged_claw()
    {
        var definition = new KpiDefinition
        {
            Source = KpiSourceId.Bandage, Measure = KpiMeasure.TopValue, GroupBy = KpiGroupBy.ClawFinding
        };

        Assert.Equal("Mortellaro", Evaluate(definition, Farm()).Display);
    }
}
```

- [ ] **Step 2: Failing Tests für SQL, Totalität und Link schreiben**

An `Meadow.Data.Tests/Kpi/KpiSqlBuilderTests.cs` (innerhalb der Klasse) anhängen:

```csharp
    // ---- Quelle Verbaende ----------------------------------------------

    private static KpiDefinition Bandage(params (string Key, string[] Values)[] filters)
    {
        var definition = new KpiDefinition { Source = KpiSourceId.Bandage };
        foreach (var (key, values) in filters)
        {
            definition.Filters[key] = values.ToList();
        }

        return definition;
    }

    [Fact]
    public void Bandages_read_one_row_per_bandaged_claw()
    {
        var sql = Sql(Bandage());

        Assert.Equal(3, sql.Split("UNION ALL").Length - 1);
        Assert.Contains("FROM Claw_Treatment WHERE Bandage_LV", sql);
        Assert.Contains("'RH' AS Claw, Claw_Finding_RH_ID AS Claw_Finding_ID, Block_RH AS Block", sql);
        Assert.Contains(") t", sql);
        Assert.Contains("FORMAT(COUNT(*), 0, 'de_DE')", sql);
    }

    [Fact]
    public void Bandage_status_is_an_open_or_removed_pair()
    {
        var sql = Sql(Bandage((KpiTagKeys.BandageStatus, new[] { KpiFlags.BandageOpen })));

        Assert.Contains("CASE WHEN t.IsBandageRemoved THEN 'Entfernt' ELSE 'Offen' END = 'Offen'", sql);
    }

    [Fact]
    public void Bandage_overdue_reads_the_reminder_days_live_from_the_settings()
    {
        var sql = Sql(Bandage((KpiTagKeys.BandageOverdue, new[] { KpiFlags.Overdue })));

        Assert.Contains("NOT t.IsBandageRemoved AND DATEDIFF(CURDATE(), t.Treatment_Date) >= (SELECT", sql);
        Assert.Contains("FROM AppSetting s WHERE s.SettingKey = 'BandageRemovalReminderDays'", sql);
        Assert.Contains("), 14)", sql);
        Assert.Contains("END = 'Überfällig'", sql);
    }

    [Fact]
    public void Bandage_claw_and_finding_filters_use_the_one_claw_of_the_row()
    {
        var sql = Sql(Bandage(
            (KpiTagKeys.ClawPosition, new[] { "LV", "RH" }),
            (KpiTagKeys.ClawFinding, new[] { "Mortellaro" })));

        Assert.Contains("t.Claw IN ('LV', 'RH')", sql);
        Assert.Contains("LEFT JOIN Claw_Finding cf ON t.Claw_Finding_ID = cf.Claw_Finding_ID", sql);
        Assert.Contains("cf.Claw_Finding_Name = 'Mortellaro'", sql);
        // Nicht die Vier-Spalten-Logik der Klauenbehandlungen.
        Assert.DoesNotContain("cf_LV", sql);
        Assert.DoesNotContain("t.Claw_Finding_LV", sql);
    }

    [Fact]
    public void Bandage_block_is_a_pair_on_the_claw()
    {
        var sql = Sql(Bandage((KpiTagKeys.Block, new[] { KpiFlags.WithBlock })));

        Assert.Contains("CASE WHEN t.Block THEN 'Mit Klotz' ELSE 'Ohne Klotz' END = 'Mit Klotz'", sql);
    }

    [Theory]
    [InlineData(KpiGroupBy.ClawPosition, "SELECT t.Claw AS label")]
    [InlineData(KpiGroupBy.ClawFinding, "SELECT cf.Claw_Finding_Name AS label")]
    [InlineData(KpiGroupBy.Cow, "t.Ear_Tag_Number AS cow")]
    public void Bandage_rankings_group_the_projected_rows(KpiGroupBy groupBy, string expected)
    {
        var definition = Bandage();
        definition.Measure = KpiMeasure.TopValue;
        definition.GroupBy = groupBy;

        var sql = Sql(definition);

        Assert.Contains(expected, sql);
        Assert.DoesNotContain("cf_LV", sql);
    }
```

An `Meadow.Data.Tests/Kpi/KpiTotalityTests.cs` (innerhalb der Klasse) anhängen:

```csharp
    [Theory]
    [InlineData(KpiSourceId.CowTreatment, "FROM Cow_Treatment t")]
    [InlineData(KpiSourceId.ClawTreatment, "FROM Claw_Treatment t")]
    [InlineData(KpiSourceId.PlannedCowTreatment, "FROM Planned_Cow_Treatment t")]
    [InlineData(KpiSourceId.PlannedClawTreatment, "FROM Planned_Claw_Treatment t")]
    [InlineData(KpiSourceId.Cow, "FROM Cow t")]
    [InlineData(KpiSourceId.Bandage, "FROM (SELECT Claw_Treatment_ID")]
    public void Every_source_reads_its_own_table(KpiSourceId id, string from)
    {
        var script = KpiSqlBuilder.Build(new KpiDefinition { Source = id }, KpiSourceRegistry.Find(id)!);

        Assert.Contains(from, script.Sql);
    }

    [Fact]
    public void Every_source_id_is_covered_by_the_table_theory()
    {
        // Ergaenzt die Theorie oben: kommt eine Quelle hinzu, ohne dort zu stehen, wird das rot.
        Assert.Equal(6, Enum.GetValues<KpiSourceId>().Length);
    }

    [Fact]
    public void An_unknown_source_has_no_table_instead_of_silently_counting_cows()
    {
        // Table() fiel frueher mit "_ =>" auf die Tabelle Cow zurueck: eine neue Quelle ohne
        // SQL-Zweig haette still Kuehe gezaehlt.
        var unknown = new KpiSourceInfo
        {
            Id = (KpiSourceId)99,
            Label = "x",
            Route = "",
            IsPlanned = false,
            HasDate = false,
            HasDosage = false,
            Measures = new[] { KpiMeasure.Count },
            Groupings = Array.Empty<KpiGroupBy>(),
            Tags = Array.Empty<KpiTagInfo>(),
            BuildRows = _ => Array.Empty<KpiRow>()
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => KpiSqlBuilder.Build(new KpiDefinition(), unknown));
    }
```

An `Meadow.Data.Tests/Kpi/KpiDrillDownUrlTests.cs` (innerhalb der Klasse) anhängen:

```csharp
    [Fact]
    public void A_bandage_kpi_without_status_links_to_all_bandages()
    {
        // Die Seite zeigt ohne Filter nur OFFENE Verbaende, die Quelle zaehlt ohne Filter alle.
        // Deshalb steht der Status immer im Link.
        var url = KpiDrillDownUrl.Build(Tile(new KpiDefinition { Source = KpiSourceId.Bandage }));

        Assert.Equal("Verband_Daten?bandageStatus=Offen,Entfernt", url);
    }

    [Fact]
    public void A_bandage_kpi_with_a_status_keeps_its_own_choice()
    {
        var definition = new KpiDefinition
        {
            Source = KpiSourceId.Bandage,
            Timeframe = KpiTimeframe.Days30,
            Filters = { [KpiTagKeys.BandageStatus] = new List<string> { KpiFlags.BandageOpen } }
        };

        Assert.Equal("Verband_Daten?bandageStatus=Offen&range=30", KpiDrillDownUrl.Build(Tile(definition)));
    }

    [Fact]
    public void The_status_default_comes_before_the_range()
    {
        var definition = new KpiDefinition { Source = KpiSourceId.Bandage, Timeframe = KpiTimeframe.Days7 };

        Assert.Equal(
            "Verband_Daten?bandageStatus=Offen,Entfernt&range=7",
            KpiDrillDownUrl.Build(Tile(definition)));
    }
```

- [ ] **Step 3: Tests laufen lassen — sie scheitern**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~KpiBandageSourceTests|FullyQualifiedName~KpiSqlBuilderTests|FullyQualifiedName~KpiTotalityTests|FullyQualifiedName~KpiDrillDownUrlTests"`
Expected: Build-Fehler (`KpiSourceId.Bandage` existiert nicht).

- [ ] **Step 4: `KpiSourceId.Bandage` anhängen**

`Meadow.Shared/Models/KpiDefinition.cs`:

```csharp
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
```

- [ ] **Step 5: `DrillDownDefaults` und Quelle in der Registry**

`Meadow.Shared/Kpi/KpiSourceRegistry.cs`, in `KpiSourceInfo` nach `Tags`:

```csharp
    /// <summary>
    /// Werte, die der Drill-down-Link fuer eine Filtergruppe IMMER mitschickt, wenn die Definition
    /// sie offen laesst. Fuer Seiten, deren Vorgabe enger ist als "alles": die Verbaende-Seite
    /// zeigt ohne Filter nur offene Verbaende, die Quelle zaehlt ohne Filter alle - ohne diesen
    /// Eintrag oeffnete eine Kachel mit 40 Verbaenden eine Liste mit 12.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> DrillDownDefaults { get; init; }
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
```

`All` erweitern und die Doku „The five KPI sources“ auf „The KPI sources“ ändern:

```csharp
    public static IReadOnlyList<KpiSourceInfo> All { get; } = new[]
    {
        CowTreatments(),
        ClawTreatments(),
        PlannedCowTreatments(),
        PlannedClawTreatments(),
        Cows(),
        Bandages()
    };
```

Nach `Cows()` die neue Quelle:

```csharp
    private static KpiSourceInfo Bandages() => new()
    {
        Id = KpiSourceId.Bandage,
        Label = "Verbände",
        // Ein Literal wie bei den anderen - die Bibliothek kennt MeadowRoutes.Bandages nicht.
        Route = "Verband_Daten",
        // Datum ist das Behandlungsdatum = Tag des Anlegens. Ein Abnahmedatum gibt es nicht.
        IsPlanned = false,
        HasDate = true,
        HasDosage = false,
        Measures = new[] { KpiMeasure.Count, KpiMeasure.CountDistinctCows, KpiMeasure.TopValue },
        Groupings = new[] { KpiGroupBy.Cow, KpiGroupBy.ClawPosition, KpiGroupBy.ClawFinding },
        Tags = new[]
        {
            new KpiTagInfo(KpiTagKeys.BandageStatus, "Status"),
            new KpiTagInfo(KpiTagKeys.BandageOverdue, "Überfällig"),
            new KpiTagInfo(KpiTagKeys.ClawPosition, "Klaue"),
            new KpiTagInfo(KpiTagKeys.ClawFinding, "Befund"),
            new KpiTagInfo(KpiTagKeys.Block, "Klotz"),
            new KpiTagInfo(KpiTagKeys.Cow, "Kuh (Halsband)")
        },
        DrillDownDefaults = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [KpiTagKeys.BandageStatus] = new[] { KpiFlags.BandageOpen, KpiFlags.BandageRemoved }
        },
        // Eine Zeile je bandagierter Klaue - ueber Bandages(), dieselbe Projektion wie die
        // Verbaende-Seite (BandagedClaw.ProjectAll). IsBandageRemoved gilt behandlungsweit,
        // also tragen alle Klauen einer Behandlung denselben Status.
        BuildRows = l => l.ClawTreatments.SelectMany(t =>
        {
            var collar = l.CollarLabel(t.EarTagNumber);
            var overdue = ClawTreatmentExtensions.BandageIsOverdue(
                t.TreatmentDate, t.IsBandageRemoved, l.BandageReminderDays, l.Today);

            return t.Bandages().Select(p => new KpiRow
            {
                CowId = t.EarTagNumber,
                CowLabel = collar,
                Date = t.TreatmentDate,
                Tags = Tags(
                    (KpiTagKeys.BandageStatus,
                        One(t.IsBandageRemoved ? KpiFlags.BandageRemoved : KpiFlags.BandageOpen)),
                    (KpiTagKeys.BandageOverdue, One(overdue ? KpiFlags.Overdue : KpiFlags.NotOverdue)),
                    (KpiTagKeys.ClawPosition, One(p.ToString())),
                    // Der Befund an GENAU dieser Klaue. Ohne Befund kein Wert - die Zeile faellt
                    // dann aus der Rangliste, wie ein fehlendes Euterviertel.
                    (KpiTagKeys.ClawFinding, One(l.ClawFindingName(t.GetFindingId(p)))),
                    (KpiTagKeys.Block, One(t.GetBlock(p) ? KpiFlags.WithBlock : KpiFlags.WithoutBlock)),
                    (KpiTagKeys.Cow, One(collar)))
            });
        }).ToList()
    };
```

- [ ] **Step 6: SQL-Generator für die Quelle**

`Meadow.Shared/Kpi/KpiSqlBuilder.cs`:

a) In `Ranking(...)` die Bedingung für die Vier-Spalten-Rangliste auf die Klauen-Quelle beschränken:

```csharp
        if (definition.GroupBy == KpiGroupBy.ClawFinding && source.Id == KpiSourceId.ClawTreatment)
        {
            return ClawFindingRanking(table, joins, conditions);
        }
```

b) In `FilterCondition(...)` die beiden Sonderfälle an ihre Quelle binden:

```csharp
            case KpiTagKeys.ClawFinding when sourceId == KpiSourceId.ClawTreatment:
                return ClawFindingCondition(values, joins);

            case KpiTagKeys.ClawPosition when sourceId == KpiSourceId.PlannedClawTreatment:
            {
                // (Rumpf unveraendert)
            }
```

c) In `TagExpression(...)` vor `default:` ergänzen:

```csharp
            // Quelle Verbaende: die abgeleitete Tabelle (BandageRows) hat EINE Klaue je Zeile.
            case KpiTagKeys.ClawPosition when sourceId == KpiSourceId.Bandage:
                return $"{Alias}.Claw";

            case KpiTagKeys.ClawFinding when sourceId == KpiSourceId.Bandage:
                Join(joins, $"LEFT JOIN Claw_Finding cf ON {Alias}.Claw_Finding_ID = cf.Claw_Finding_ID");
                return "cf.Claw_Finding_Name";

            case KpiTagKeys.BandageStatus:
                return $"CASE WHEN {Alias}.IsBandageRemoved THEN {Literal(KpiFlags.BandageRemoved)} "
                       + $"ELSE {Literal(KpiFlags.BandageOpen)} END";

            case KpiTagKeys.BandageOverdue:
                // DATEDIFF vergleicht nur die Datumsteile - dieselbe Tagesebene wie
                // ClawTreatmentExtensions.BandageIsOverdue.
                return $"CASE WHEN NOT {Alias}.IsBandageRemoved "
                       + $"AND DATEDIFF(CURDATE(), {Alias}.Treatment_Date) >= {ReminderDays()} "
                       + $"THEN {Literal(KpiFlags.Overdue)} ELSE {Literal(KpiFlags.NotOverdue)} END";

            case KpiTagKeys.Block:
                return $"CASE WHEN {Alias}.Block THEN {Literal(KpiFlags.WithBlock)} "
                       + $"ELSE {Literal(KpiFlags.WithoutBlock)} END";
```

d) `Table(...)` ohne stillen Rückfall, plus abgeleitete Tabelle und Grenze:

```csharp
        KpiSourceId.Cow => new SourceTable("Cow", $"{Alias}.Cow_ID", $"{Alias}.Cow_ID", null, null),

        // Keine echte Tabelle: eine Zeile je bandagierter Klaue. IdColumn ist hier nicht eindeutig
        // (zwei Klauen derselben Behandlung) - gebraucht wird sie nur von ClawFindingRanking, und
        // das laeuft fuer diese Quelle nicht.
        KpiSourceId.Bandage => new SourceTable(
            BandageRows(), $"{Alias}.Claw_Treatment_ID", $"{Alias}.Ear_Tag_Number",
            $"{Alias}.Treatment_Date", null),

        // Frueher "_ => Cow": eine neue Quelle ohne eigenen Zweig haette still Kuehe gezaehlt.
        _ => throw new ArgumentOutOfRangeException(
            nameof(id), id, "Für diese KPI-Quelle gibt es keine Tabelle.")
    };

    /// <summary>
    /// Die Verbaende als Tabelle: UNION ALL ueber die vier Klauen, je Zweig nur die Zeilen mit
    /// Verband an dieser Klaue. Gleiche Menge wie ClawTreatment.Bandages(). Danach laufen
    /// Aggregate und Ranking unveraendert ueber den Alias t.
    /// </summary>
    private static string BandageRows()
    {
        var branches = HoofPositions.All.Select(p =>
            "SELECT Claw_Treatment_ID, Ear_Tag_Number, Treatment_Date, IsBandageRemoved, "
            + $"'{p}' AS Claw, Claw_Finding_{p}_ID AS Claw_Finding_ID, Block_{p} AS Block "
            + $"FROM Claw_Treatment WHERE Bandage_{p}");

        return "(" + string.Join($"{Environment.NewLine}        UNION ALL ", branches) + ")";
    }

    /// <summary>
    /// BandageRemovalReminderDays LIVE aus AppSetting, nicht beim Generieren eingebacken - sonst
    /// veraltete das Skript, sobald jemand die Einstellung aendert. Fehlend, leer, 0, negativ oder
    /// nicht numerisch ergibt wie SettingsLookups die Vorgabe. MAX macht aus "keine Zeile" NULL.
    /// </summary>
    private static string ReminderDays()
        => "(SELECT COALESCE(MAX(NULLIF(GREATEST(CAST(s.SettingValue AS SIGNED), 0), 0)), "
           + $"{SettingsLookups.DefaultBandageRemovalReminderDays}) "
           + $"FROM AppSetting s WHERE s.SettingKey = {Literal(AppSetting.BandageRemovalReminderDaysKey)})";
```

(Den bisherigen `_ => new SourceTable("Cow", …)`-Zweig ersetzen; `using Meadow.Shared.Lookups;` oben ergänzen.)

- [ ] **Step 7: Drill-down-Link hängt die Vorgaben an**

`Meadow.Shared/Kpi/KpiDrillDownUrl.cs`, in `Build(KpiTileModel tile)` direkt nach der `foreach`-Schleife über `definition.Filters` und vor dem Zeitraum:

```csharp
        // Gruppen, deren Seiten-Vorgabe enger ist als "alles" (KpiSourceInfo.DrillDownDefaults):
        // laesst die Definition sie offen, schreibt der Link "alle Werte" ausdruecklich hin.
        foreach (var (key, values) in source.DrillDownDefaults)
        {
            if (definition.Filters.TryGetValue(key, out var chosen) && chosen is { Count: > 0 })
            {
                continue;
            }

            parts.Add($"{key}={string.Join(",", values.Select(Uri.EscapeDataString))}");
        }
```

- [ ] **Step 8: Tests laufen lassen**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~KpiBandageSourceTests|FullyQualifiedName~KpiSqlBuilderTests|FullyQualifiedName~KpiTotalityTests|FullyQualifiedName~KpiDrillDownUrlTests|FullyQualifiedName~KpiSourceRegistryTests|FullyQualifiedName~KpiEvaluatorTests"`
Expected: PASS. Die vorhandenen generischen Tests (`Every_declared_grouping_produces_real_sql`, `Every_generated_script_survives_the_script_guard`, `Dialog_labels_are_unique`, `Every_source_is_declared_exactly_once`, `Every_source_has_a_page_to_drill_into`, `Every_declared_grouping_is_evaluable_on_its_source`) decken die neue Quelle automatisch mit ab.

- [ ] **Step 9: Generierte Skripte gegen die Dev-DB prüfen**

Vergleichswerte direkt aus der Tabelle:

```bash
docker exec 4cows-dev-db mariadb -uroot -padmin 4cows_v2 -e "SELECT SUM(Bandage_LV+Bandage_RV+Bandage_LH+Bandage_RH) AS alle, SUM(CASE WHEN NOT IsBandageRemoved THEN Bandage_LV+Bandage_RV+Bandage_LH+Bandage_RH ELSE 0 END) AS offen FROM Claw_Treatment;"
```

Temporären Test (NICHT committen) `Meadow.Data.Tests/Kpi/TempBandageSqlDump.cs` anlegen, der die Skripte in Dateien schreibt:

```csharp
using Meadow.Shared.Kpi;
using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Kpi;

public class TempBandageSqlDump
{
    [Fact]
    public void Dump()
    {
        var source = KpiSourceRegistry.Find(KpiSourceId.Bandage)!;
        var cases = new Dictionary<string, KpiDefinition>
        {
            ["alle"] = new() { Source = KpiSourceId.Bandage },
            ["offen"] = new() { Source = KpiSourceId.Bandage, Filters = { [KpiTagKeys.BandageStatus] = new() { KpiFlags.BandageOpen } } },
            ["ueberfaellig"] = new() { Source = KpiSourceId.Bandage, Filters = { [KpiTagKeys.BandageOverdue] = new() { KpiFlags.Overdue } } },
            ["top-klaue"] = new() { Source = KpiSourceId.Bandage, Measure = KpiMeasure.TopValue, GroupBy = KpiGroupBy.ClawPosition },
            ["top-befund"] = new() { Source = KpiSourceId.Bandage, Measure = KpiMeasure.TopValue, GroupBy = KpiGroupBy.ClawFinding },
            ["top-kuh-30"] = new() { Source = KpiSourceId.Bandage, Measure = KpiMeasure.TopValue, GroupBy = KpiGroupBy.Cow, Timeframe = KpiTimeframe.Days30 }
        };

        foreach (var (name, definition) in cases)
        {
            File.WriteAllText(
                Path.Combine(Path.GetTempPath(), $"bandage-kpi-{name}.sql"),
                KpiSqlBuilder.Build(definition, source).Annotated);
        }
    }
}
```

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~TempBandageSqlDump"`, dann je Datei (Git Bash):

```bash
for f in "$TEMP"/bandage-kpi-*.sql; do echo "== $f"; docker exec -i 4cows-dev-db mariadb --default-character-set=utf8mb4 -uroot -padmin 4cows_v2 < "$f"; done
```

Expected: jedes Skript liefert genau eine Zeile `value` ohne Fehler; „alle“ und „offen“ stimmen mit den Vergleichswerten überein (deutsch formatiert, z. B. `1.240`). Danach `TempBandageSqlDump.cs` löschen.

- [ ] **Step 10: Alle Tests grün**

Run: `dotnet test Meadow.Data.Tests`
Expected: PASS.

- [ ] **Step 11: Commit**

```bash
git add Meadow.Shared Meadow.Data.Tests
git commit -m "KPI-Quelle Verbaende: Registry, SQL-Generator und Drill-down-Link"
```

Hinweis fürs Ticket: Bis Task 4 gemergt ist, öffnet der Drill-down `/Verband_Daten` ohne Filterübernahme (die Seite liest den Link noch nicht). Das ist ein bewusster Zwischenstand.

---

## Task 3: Verbände-Seite — Zeilen mit Status, Filterobjekt, `ApplyTo`, Chip auf Einstellung

**Files:**
- Modify: `Meadow.Client/Components/Ui/BandagedClaw.cs`
- Modify: `Meadow.Client/Components/Ui/TableFilters.cs` (`FlagStates` ~Zeile 429; neue Klasse `BandageTableFilter` hinter `ClawTableFilter`)
- Modify: `Meadow.Client/Components/Ui/KpiDrillDown.cs`
- Modify: `Meadow.Client/Components/Pages/Tables/Remove_Claw_Bandage_Table.razor` (nur Chip-Angleichung)
- Create: `Meadow.Data.Tests/Tables/BandagedClawTests.cs`, `Meadow.Data.Tests/Tables/BandageTableFilterTests.cs`
- Test: `Meadow.Data.Tests/Kpi/KpiDrillDownApplyTests.cs`

**Interfaces:**
- Consumes (Task 1): `ClawTreatment.Bandages()`, `ClawTreatment.OpenBandages()`, `ClawTreatmentExtensions.BandageIsOverdue(...)`, `KpiTagKeys.BandageStatus/BandageOverdue/Block/ClawPosition/ClawFinding/Cow`, `KpiFlags.BandageOpen/BandageRemoved/Overdue/NotOverdue/WithBlock/WithoutBlock`. **Nicht** `KpiSourceId.Bandage` (kommt aus Task 2) — die Tests hier schreiben den Query-String von Hand.
- Produces (für Task 4):
  - `BandagedClaw(int TreatmentId, string CowId, HoofPosition Position, string Finding, bool HasBlock, DateTime Since, bool IsRemoved)`; `bool IsOverdue(int reminderDays, DateTime today)`; `static IReadOnlyList<BandagedClaw> ProjectAll(IEnumerable<ClawTreatment> treatments, Func<int?, string> findingName)`; `Project(...)` unverändert (nur offene).
  - `FlagStates.BandageStatusLabels`, `FlagStates.OverdueLabels`, `FlagStates.BlockLabels` (`string[]`, jeweils `{ "Alle", <ja>, <nein> }`).
  - `BandageTableFilter` mit `Search`, `Status` (Vorgabe `"Offen"`), `Overdue`, `Positions`, `Findings`, `Block`, `Cows`, `Range`, `OnlyOverdue`, `ActiveCount`, `HasAny`, `Reset()`, `bool Matches(BandagedClaw row, string collar, int reminderDays, DateTime today)`.
  - `KpiDrillDown.ApplyTo(BandageTableFilter filter, NavigationManager nav)`.

- [ ] **Step 1: Failing Tests für `BandagedClaw`**

`Meadow.Data.Tests/Tables/BandagedClawTests.cs`:

```csharp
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
```

- [ ] **Step 2: Failing Tests für `BandageTableFilter`**

`Meadow.Data.Tests/Tables/BandageTableFilterTests.cs`:

```csharp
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
```

An `Meadow.Data.Tests/Kpi/KpiDrillDownApplyTests.cs` (innerhalb der Klasse; nutzt die vorhandene `FakeNav(string query)`) anhängen:

```csharp
    // ---- Verbaende-Seite -----------------------------------------------

    [Fact]
    public void A_bandage_link_with_both_states_opens_all_bandages()
    {
        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav("?bandageStatus=Offen,Entfernt"));

        Assert.Equal(FlagStates.Any, filter.Status);
    }

    [Fact]
    public void A_bandage_link_with_one_state_opens_that_state()
    {
        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav("?bandageStatus=Entfernt"));

        Assert.Equal(KpiFlags.BandageRemoved, filter.Status);
    }

    [Fact]
    public void A_bandage_link_without_a_state_keeps_the_open_default()
    {
        // Ein Lesezeichen oder handgeschriebener Link ohne Status darf die Seite nicht auf "Alle"
        // umstellen - die Seite war immer eine Liste offener Verbaende.
        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav("?clawPosition=LV"));

        Assert.Equal(KpiFlags.BandageOpen, filter.Status);
        Assert.Equal(new[] { "LV" }, filter.Positions);
    }

    [Fact]
    public void A_bandage_link_carries_every_group_onto_the_page()
    {
        var query = "?bandageOverdue=" + Uri.EscapeDataString(KpiFlags.Overdue)
                    + "&clawFinding=Mortellaro"
                    + "&block=" + Uri.EscapeDataString(KpiFlags.WithBlock)
                    + "&cow=11"
                    + "&range=30";

        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNav(query));

        Assert.Equal(KpiFlags.Overdue, filter.Overdue);
        Assert.Equal(new[] { "Mortellaro" }, filter.Findings);
        Assert.Equal(KpiFlags.WithBlock, filter.Block);
        Assert.Equal(new[] { "11" }, filter.Cows);
        Assert.Equal(DateRange.Days30, filter.Range);
    }
```

- [ ] **Step 3: Tests laufen lassen — sie scheitern**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~BandagedClawTests|FullyQualifiedName~BandageTableFilterTests|FullyQualifiedName~KpiDrillDownApplyTests"`
Expected: Build-Fehler (`ProjectAll`, `IsRemoved`, `BandageTableFilter` fehlen).

- [ ] **Step 4: `BandagedClaw` erweitern**

`Meadow.Client/Components/Ui/BandagedClaw.cs` — Record, `IsOverdue` und Projektion ersetzen (Doku-Kommentare oben behalten):

```csharp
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
```

- [ ] **Step 5: `FlagStates`-Paare und `BandageTableFilter`**

`Meadow.Client/Components/Ui/TableFilters.cs`, in `FlagStates` nach `TreatedLabels`:

```csharp
    public static readonly string[] BandageStatusLabels = { Any, KpiFlags.BandageOpen, KpiFlags.BandageRemoved };
    public static readonly string[] OverdueLabels = { Any, KpiFlags.Overdue, KpiFlags.NotOverdue };
    public static readonly string[] BlockLabels = { Any, KpiFlags.WithBlock, KpiFlags.WithoutBlock };
```

Direkt nach der Klasse `ClawTableFilter`:

```csharp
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
```

- [ ] **Step 6: `KpiDrillDown.ApplyTo` für die Verbände-Seite**

`Meadow.Client/Components/Ui/KpiDrillDown.cs`, nach `ApplyTo(CowOverviewFilter …)`:

```csharp
    public static void ApplyTo(BandageTableFilter filter, NavigationManager nav)
    {
        var query = Parse(nav);

        // Nur wenn der Link sie nennt. Der Status besonders: ein Lesezeichen ohne Status behaelt
        // die Vorgabe "Offen". Eine KPI-Kachel nennt ihn immer (KpiSourceInfo.DrillDownDefaults),
        // mit beiden Werten heisst das "Alle".
        SetFlag(query, KpiTagKeys.BandageStatus, FlagStates.BandageStatusLabels, v => filter.Status = v);
        SetFlag(query, KpiTagKeys.BandageOverdue, FlagStates.OverdueLabels, v => filter.Overdue = v);
        SetFlag(query, KpiTagKeys.Block, FlagStates.BlockLabels, v => filter.Block = v);

        Fill(filter.Positions, query, KpiTagKeys.ClawPosition);
        Fill(filter.Findings, query, KpiTagKeys.ClawFinding);
        Fill(filter.Cows, query, KpiTagKeys.Cow);
        filter.Range = Range(query, filter.Range);
        ReadSearch(query, s => filter.Search = s);
    }
```

Bei den Hilfsfunktionen ergänzen:

```csharp
    private static void SetFlag(
        IReadOnlyDictionary<string, string[]> query, string key, string[] labels, Action<string> set)
    {
        if (KpiDrillDownUrl.Values(query, key) is { } values)
        {
            set(FlagStates.FromSelection(values, labels));
        }
    }
```

- [ ] **Step 7: Chip „Nur überfällig“ auf die Einstellung umstellen**

`Meadow.Client/Components/Pages/Tables/Remove_Claw_Bandage_Table.razor` — minimal, damit die Seite kompiliert und die Regel gilt:
- nach `@inject ICowService cowService` ergänzen: `@inject ISettingsService Settings`
- in `Apply()`: `query = query.Where(r => r.IsOverdue);` ersetzen durch
  ```csharp
              query = query.Where(r => r.IsOverdue(Settings.BandageRemovalReminderDays, DateTime.Today));
  ```
- beide `<MeadowDayChip Days="row.Days" />` (Mobilkarte und Spalte „Tage“) ersetzen durch
  ```razor
  <MeadowDayChip Days="row.Days" OverdueFrom="Settings.BandageRemovalReminderDays" />
  ```

(`Rebuild()` bleibt in diesem Task bei `BandagedClaw.Project(...)`; `BandagesPanel.razor` bleibt unverändert und kompiliert weiter, weil `Project` dieselbe Signatur hat.)

- [ ] **Step 8: Tests laufen lassen**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~BandagedClawTests|FullyQualifiedName~BandageTableFilterTests|FullyQualifiedName~KpiDrillDownApplyTests"`
Expected: PASS.

- [ ] **Step 9: Alle Tests grün und Client baut**

Run: `dotnet test Meadow.Data.Tests` und `dotnet build Meadow.Client`
Expected: PASS bzw. Build ohne Fehler.

- [ ] **Step 10: Commit**

```bash
git add Meadow.Client Meadow.Data.Tests
git commit -m "Verbaende-Seite: Filterobjekt, Drill-down-Uebernahme, Ueberfaellig nach Einstellung"
```

---

## Task 4: Verbände-Seite — Filter-Popover, entfernte Verbände, Rundreise-Test und Abnahme

**Files:**
- Modify: `Meadow.Client/Components/Pages/Tables/Remove_Claw_Bandage_Table.razor`
- Test: `Meadow.Data.Tests/Kpi/KpiDrillDownApplyTests.cs`

**Interfaces:**
- Consumes (Task 2): `KpiSourceId.Bandage`, `KpiSourceRegistry.Find(KpiSourceId.Bandage)`, `KpiDrillDownUrl.Build(KpiTileModel)` mit `bandageStatus`-Vorgabe.
- Consumes (Task 3): `BandagedClaw.ProjectAll`, `BandagedClaw.IsRemoved`, `BandagedClaw.IsOverdue(int, DateTime)`, `BandageTableFilter` (alle Member), `FlagStates.BandageStatusLabels/OverdueLabels/BlockLabels`, `KpiDrillDown.ApplyTo(BandageTableFilter, NavigationManager)`.
- Consumes (Task 1): `FakeKpiLookups.Today/BandageReminderDays`.
- Produces: nichts für spätere Tasks.

- [ ] **Step 1: Failing Rundreise-Test — Kachel und Seite zeigen dieselbe Menge**

An `Meadow.Data.Tests/Kpi/KpiDrillDownApplyTests.cs` (innerhalb der Klasse) anhängen:

```csharp
    // ---- Rundreise Verbaende: Kachel -> Link -> Seite ------------------

    private sealed class FakeNavAt : NavigationManager
    {
        public FakeNavAt(string href) => Initialize("http://localhost/", "http://localhost/" + href);
    }

    private static ClawTreatment BandageClaw(
        int id, string cow, DateTime date,
        bool lv = false, bool lh = false, bool rv = false, bool rh = false,
        int? lvFinding = null, bool rhBlock = false, bool removed = false)
        => new(id, cow, date,
            lvFinding, lv, false,
            null, lh, false,
            null, rv, false,
            null, rh, rhBlock,
            removed);

    public static TheoryData<string, KpiDefinition> BandageDefinitions()
    {
        KpiDefinition With(string key, string value, KpiTimeframe timeframe = KpiTimeframe.All)
            => new()
            {
                Source = KpiSourceId.Bandage,
                Timeframe = timeframe,
                Filters = { [key] = new List<string> { value } }
            };

        return new TheoryData<string, KpiDefinition>
        {
            { "alle", new KpiDefinition { Source = KpiSourceId.Bandage } },
            { "alle 7 Tage", new KpiDefinition { Source = KpiSourceId.Bandage, Timeframe = KpiTimeframe.Days7 } },
            { "offen", With(KpiTagKeys.BandageStatus, KpiFlags.BandageOpen) },
            { "entfernt", With(KpiTagKeys.BandageStatus, KpiFlags.BandageRemoved) },
            { "ueberfaellig", With(KpiTagKeys.BandageOverdue, KpiFlags.Overdue) },
            { "nicht ueberfaellig", With(KpiTagKeys.BandageOverdue, KpiFlags.NotOverdue) },
            { "klaue RH", With(KpiTagKeys.ClawPosition, "RH") },
            { "befund", With(KpiTagKeys.ClawFinding, "Mortellaro") },
            { "klotz", With(KpiTagKeys.Block, KpiFlags.WithBlock) },
            { "kuh 11 / 30 Tage", With(KpiTagKeys.Cow, "11", KpiTimeframe.Days30) }
        };
    }

    [Theory]
    [MemberData(nameof(BandageDefinitions))]
    public void The_bandage_tile_and_the_bandage_page_count_the_same_bandages(
        string name, KpiDefinition definition)
    {
        // DateRanges.Matches auf der Seite liest die Uhr selbst, also rechnet auch die Kachel
        // mit dem echten heute.
        var today = DateTime.Today;
        var lookups = new FakeKpiLookups { Today = today, BandageReminderDays = 14 };
        lookups.Collars["c1"] = "11";
        lookups.Collars["c2"] = "22";
        lookups.ClawFindings[1] = "Mortellaro";
        lookups.ClawTreatmentList.Add(BandageClaw(1, "c1", today.AddDays(-20), lv: true, rh: true, lvFinding: 1, rhBlock: true));
        lookups.ClawTreatmentList.Add(BandageClaw(2, "c2", today.AddDays(-3), rv: true));
        lookups.ClawTreatmentList.Add(BandageClaw(3, "c1", today.AddDays(-40), lh: true, removed: true));
        lookups.ClawTreatmentList.Add(BandageClaw(4, "c2", today.AddDays(-5)));

        var source = KpiSourceRegistry.Find(KpiSourceId.Bandage)!;
        var tile = KpiEvaluator.Evaluate(definition, source, source.BuildRows(lookups), today);

        var href = KpiDrillDownUrl.Build(new KpiTileModel
        {
            Kpi = new KPI { Kind = (int)KpiKind.Builder, Definition = KpiDefinition.Serialize(definition) },
            Result = tile
        });

        var filter = new BandageTableFilter();
        KpiDrillDown.ApplyTo(filter, new FakeNavAt(href));

        var shown = BandagedClaw.ProjectAll(lookups.ClawTreatmentList, lookups.ClawFindingName)
            .Count(r => filter.Matches(r, lookups.CollarLabel(r.CowId), lookups.BandageReminderDays, today));

        Assert.True(tile.Number.HasValue, name);
        Assert.Equal((int)tile.Number.Value, shown);
    }
```

- [ ] **Step 2: Test laufen lassen**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~The_bandage_tile_and_the_bandage_page_count_the_same_bandages"`
Expected: PASS, sobald Task 2 und 3 gemergt sind — der Test sichert den Vertrag zwischen beiden ab. Scheitert ein Fall, zuerst die Abweichung zwischen `KpiSourceRegistry.Bandages()` und `BandageTableFilter.Matches` beheben (die Seite ist dann falsch, nicht der Test).

- [ ] **Step 3: Seite — Injections, Filterzustand, Laden aller Verbände**

`Meadow.Client/Components/Pages/Tables/Remove_Claw_Bandage_Table.razor`:

Kopf: zu den vorhandenen `@using`-Zeilen `@using Meadow.Shared.Kpi` ergänzen (für `KpiFlags`; `Meadow.Shared.Services` und `Meadow.Shared.Models` kommen aus `_Imports.razor`). Nach den vorhandenen `@inject`-Zeilen sicherstellen, dass stehen (`Settings` steht seit Task 3 schon da):

```razor
@inject NavigationManager Nav
@inject ISettingsService Settings
```

Felder im `@code`-Block: `private string _search = "";` und `private bool _onlyOverdue;` und `OverdueLabel` **entfernen**, stattdessen:

```csharp
    private readonly BandageTableFilter _filter = new();
    private bool _filterOpen;

    private int ReminderDays => Settings.BandageRemovalReminderDays;
```

`OnInitializedAsync` — nach `_loaded = true;`:

```csharp
        // Eine KPI-Kachel verlinkt mit ihren Filtern hierher. ApplyTo mutiert _filter, also
        // leuchten Badge, Zuruecksetzen und Trefferzahl von selbst auf.
        KpiDrillDown.ApplyTo(_filter, Nav);
```

`Rebuild()` ersetzen:

```csharp
    private void Rebuild()
    {
        // ALLE Verbaende, auch entfernte - welche sichtbar sind, entscheidet _filter.Status
        // (Vorgabe "Offen"). Dieselbe Projektion wie die KPI-Quelle "Verbaende".
        _all = BandagedClaw.ProjectAll(
            clawTreatmentService.Treatments.Values,
            clawFindingService.GetNameById).ToList();

        // Nur offene sind auswaehlbar. Eine woanders entfernte oder bearbeitete Behandlung darf
        // nicht als Karteileiche in der Auswahl haengenbleiben.
        _selected.IntersectWith(_all.Where(r => !r.IsRemoved).Select(r => r.TreatmentId));

        Apply();
    }
```

- [ ] **Step 4: Seite — Toolbar mit Filter-Popover**

Den `<MeadowToolbar>`-Block ersetzen:

```razor
<MeadowToolbar>
    <Left>
        <MeadowSearchBox Value="@_filter.Search" ValueChanged="OnSearchChanged"
                         AriaLabel="Verbände durchsuchen" />
        <MeadowChip Label="Nur überfällig" Selected="_filter.OnlyOverdue" OnClick="ToggleOverdue" />
        @if (_filter.HasAny)
        {
            <span class="mw-result-count mw-only-desktop">@CountText</span>
        }
    </Left>
    <Right>
        <MeadowFilterPopover Open="_filterOpen" ShowReset="@(_filter.ActiveCount > 0)"
                             CountText="@($"{CountText} Verbände")"
                             OnClose="CloseFilter" OnReset="ResetFilter">
            <Trigger>
                <MeadowFilterButton ActiveCount="_filter.ActiveCount" Open="_filterOpen"
                                    OnClick="ToggleFilter" />
            </Trigger>
            <ChildContent>
                <MeadowSingleSelect Label="Status" Options="FlagStates.BandageStatusLabels"
                                    Value="@_filter.Status" ValueChanged="OnStatusChanged" />
                <MeadowSingleSelect Label="Überfällig" Options="FlagStates.OverdueLabels"
                                    Value="@_filter.Overdue" ValueChanged="OnOverdueChanged" />
                <MeadowMultiSelect Label="Klaue" Options="PositionOptions"
                                   Selected="_filter.Positions" SelectionChanged="Apply" />
                <MeadowMultiSelect Label="Befund" Options="FindingOptions"
                                   Selected="_filter.Findings" SelectionChanged="Apply" />
                <MeadowSingleSelect Label="Klotz" Options="FlagStates.BlockLabels"
                                    Value="@_filter.Block" ValueChanged="OnBlockChanged" />
                <MeadowMultiSelect Label="Kuh (Halsband)" Options="CowOptions"
                                   Selected="_filter.Cows" SelectionChanged="Apply" />
                <MeadowSingleSelect Label="Zeitraum" Options="DateRanges.Labels"
                                    Value="@DateRanges.ToLabel(_filter.Range)"
                                    ValueChanged="OnRangeChanged" />
            </ChildContent>
        </MeadowFilterPopover>

        <button type="button" class="mw-btn mw-btn--primary mw-only-desktop" @onclick="AddTreatment">
            <MeadowIcon Name="MeadowIconName.Plus" Size="20" />
            <span>Neue Behandlung</span>
        </button>
    </Right>
</MeadowToolbar>
```

Am `<MeadowTable …>` `EmptyText="Keine offenen Verbände gefunden."` ersetzen durch `EmptyText="@EmptyText"`.

- [ ] **Step 5: Seite — entfernte Zeilen in Karte und Spalten**

Mobilkarte (`<MobileCard>`): die Checkbox nur für offene Zeilen, Tage-Chip bzw. Marke, „Entfernen“ nur für offene:

```razor
    <MobileCard Context="row">
        <div class="@(IsSelected(row) ? "mw-row-card mw-row-card--selected" : "mw-row-card")">
            <div class="mw-row-card__top">
                @if (!row.IsRemoved)
                {
                    <input type="checkbox" class="mw-row-check" checked="@IsSelected(row)"
                           @onchange="() => ToggleRow(row)" aria-label="@SelectLabel(row)" />
                }
                <a class="mw-row-card__title mw-cell-link"
                   href="@MeadowRoutes.CowDetailFor(row.CowId)">Nr. @Collar(row)</a>
                @DaysCell(row)
            </div>
            <span class="mw-row-card__code">@EarTag(row)</span>
            <div class="mw-row-card__meta">
                <span>@row.HoofText</span>
                <span>seit @row.Since.ToString("dd.MM.yyyy")</span>
            </div>
            <div class="mw-row-card__actions">
                <button type="button" class="mw-btn mw-btn--ghost mw-btn--sm"
                        @onclick="() => OpenTreatment(row)">Öffnen</button>
                @if (!row.IsRemoved)
                {
                    <button type="button" class="mw-btn mw-btn--primary mw-btn--sm"
                            @onclick="() => RemoveBandage(row)">Entfernen</button>
                }
            </div>
        </div>
    </MobileCard>
```

In `BuildColumns()`:
- Checkbox-Spalte:
  ```csharp
            Template = row => @<text>@if (!row.IsRemoved)
                {
                    <input type="checkbox" class="mw-row-check" checked="@IsSelected(row)"
                           @onchange="() => ToggleRow(row)" aria-label="@SelectLabel(row)" />
                }</text>
  ```
- Spalte „Tage“:
  ```csharp
        new MeadowColumn<BandagedClaw>
        {
            Title = "Tage",
            Text = r => r.IsRemoved ? "entfernt" : $"{r.Days} Tage",
            // Entfernte ans Ende der absteigenden Vorgabesortierung.
            SortBy = r => r.IsRemoved ? -1 : r.Days,
            Template = row => DaysCell(row)
        },
  ```
- Aktionsspalte:
  ```csharp
            Template = row =>
                @<text>
                    <button type="button" class="mw-btn mw-btn--sm mw-btn--ghost"
                            @onclick="() => OpenTreatment(row)">Behandlung öffnen</button>
                    @if (!row.IsRemoved)
                    {
                        <button type="button" class="mw-btn mw-btn--sm mw-btn--primary"
                                @onclick="() => RemoveBandage(row)">Entfernen</button>
                    }
                </text>
  ```

Bei den Anzeige-Helfern ergänzen:

```csharp
    /// <summary>
    /// Offen: Tage seit dem Anlegen, rot ab der Erinnerungsgrenze. Entfernt: nur die Marke -
    /// wann der Verband abgenommen wurde, speichert die Datenbank nicht.
    /// </summary>
    private RenderFragment DaysCell(BandagedClaw row)
    {
        if (row.IsRemoved)
        {
            return @<span class="mw-tag mw-tag--removed">entfernt</span>;
        }

        return @<MeadowDayChip Days="row.Days" OverdueFrom="ReminderDays" />;
    }

    private string EmptyText => _filter.Status == KpiFlags.BandageOpen
        ? "Keine offenen Verbände gefunden."
        : "Keine Verbände gefunden.";
```

- [ ] **Step 6: Seite — Filtern, Optionen, Handler, Auswahl nur offene**

Abschnitt `// ---- Filter` ersetzen:

```csharp
    // ---- Filter -------------------------------------------------------

    private static readonly IReadOnlyList<string> PositionOptions
        = HoofPositions.All.Select(p => p.ToString()).ToList();

    private IReadOnlyList<string> FindingOptions => _all
        .Select(r => r.Finding)
        .Where(f => f.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(f => f, StringComparer.CurrentCulture)
        .ToList();

    /// <summary>Numerisch sortiert - alphabetisch stuende 104 vor 21.</summary>
    private IReadOnlyList<string> CowOptions => _all
        .Select(Collar)
        .Where(c => c != "–")
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(c => int.TryParse(c, out var number) ? number : int.MaxValue)
        .ToList();

    /// <summary>"3 von 12" - der Nenner ist die Menge im gewaehlten Status, sonst stuenden
    /// bei "Offen" alle entfernten Verbaende mit im Nenner.</summary>
    private string CountText
        => $"{_rows.Count} von {_all.Count(r => FlagStates.Matches(_filter.Status, r.IsRemoved, KpiFlags.BandageRemoved))}";

    private void Apply()
    {
        IEnumerable<BandagedClaw> query = _all;

        var search = _filter.Search.Trim();
        if (search.Length > 0)
        {
            query = query.Where(r => TableSearch.Matches(
                search, Collar(r), EarTag(r),
                $"{r.Position} {HoofPositions.SideLabel(r.Position)} {r.Finding}"));
        }

        // Dieselben Regeln wie die KPI-Quelle "Verbaende" - siehe BandageTableFilter.Matches.
        var today = DateTime.Today;
        query = query.Where(r => _filter.Matches(r, Collar(r), ReminderDays, today));

        _rows = query.ToList();

        // Gesucht wurde nach einem Tier: Plus-Knopf und FAB nehmen es mit in
        // den Dialog - auch wenn es (noch) keine Zeile hier hat.
        _prefill = AddPrefill.FromSearch(search, _rows.Select(r => r.CowId), cowService.Cows);
        Launcher.SetSearchPrefill(MeadowRoutes.Bandages, _prefill);
    }

    private void OnSearchChanged(string value)
    {
        _filter.Search = value;
        Apply();
    }

    private void ToggleOverdue()
    {
        _filter.Overdue = _filter.OnlyOverdue ? FlagStates.Any : KpiFlags.Overdue;
        Apply();
    }

    private void OnStatusChanged(string value)
    {
        _filter.Status = value;
        Apply();
    }

    private void OnOverdueChanged(string value)
    {
        _filter.Overdue = value;
        Apply();
    }

    private void OnBlockChanged(string value)
    {
        _filter.Block = value;
        Apply();
    }

    private void OnRangeChanged(string label)
    {
        _filter.Range = DateRanges.Parse(label);
        Apply();
    }

    private void ToggleFilter() => _filterOpen = !_filterOpen;

    private void CloseFilter() => _filterOpen = false;

    private void ResetFilter()
    {
        _filter.Reset();
        Apply();
    }
```

Im Abschnitt `// ---- Auswahl` anpassen:

```csharp
    private bool IsSelected(BandagedClaw row) => !row.IsRemoved && _selected.Contains(row.TreatmentId);
```

```csharp
    private void ToggleRow(BandagedClaw row)
    {
        // Entfernte Verbaende sind nicht auswaehlbar - es gibt nichts mehr zu entfernen.
        if (row.IsRemoved)
        {
            return;
        }

        if (!_selected.Remove(row.TreatmentId))
        {
            _selected.Add(row.TreatmentId);
        }
    }
```

```csharp
    private List<BandagedClaw> SelectedRows => _all.Where(IsSelected).ToList();

    private IEnumerable<BandagedClaw> SelectableRows => _rows.Where(r => !r.IsRemoved);

    private bool AllFilteredSelected => SelectableRows.Any() && SelectableRows.All(IsSelected);
```

```csharp
    private void SelectAllFiltered()
    {
        foreach (var row in SelectableRows)
        {
            _selected.Add(row.TreatmentId);
        }
    }
```

In der Auswahlleiste den Knopf „Alle … auswählen“ auf die auswählbaren Zeilen umstellen:

```razor
            @if (SelectableRows.Any() && !AllFilteredSelected)
            {
                <button type="button" class="mw-btn mw-btn--ghost mw-btn--sm"
                        @onclick="SelectAllFiltered">Alle @SelectableRows.Count() auswählen</button>
            }
```

`HiddenSelectedCount` bleibt (`SelectedRows.Count - _rows.Count(IsSelected)`). In `RemoveBandage(row)` als erste Zeile `if (row.IsRemoved) { return; }`.

Den Hinweis-Kommentar am `Dispose()` beibehalten; `Launcher.SetSearchPrefill(MeadowRoutes.Bandages, null);` bleibt.

- [ ] **Step 7: Bauen und alle Tests**

Run: `dotnet build Meadow.Client` und `dotnet test Meadow.Data.Tests`
Expected: Build ohne Fehler, alle Tests PASS.

- [ ] **Step 8: Abnahme im Browser**

App auf freiem Port starten (nie 5107; Binary statt `dotnet run`; bei gesperrtem `bin/` in Scratch bauen):

```bash
dotnet build Meadow.Api -o "$SCRATCH/app"
cd "$SCRATCH/app" && ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5199 ./Meadow.Api.exe
```

Vergleichswerte aus der Dev-DB:

```bash
docker exec 4cows-dev-db mariadb -uroot -padmin 4cows_v2 -e "SELECT SUM(Bandage_LV+Bandage_RV+Bandage_LH+Bandage_RH) AS alle, SUM(CASE WHEN NOT IsBandageRemoved THEN Bandage_LV+Bandage_RV+Bandage_LH+Bandage_RH ELSE 0 END) AS offen FROM Claw_Treatment;"
```

Im Browser (`http://localhost:5199`):
1. Einstellungen → KPIs → neue KPI, Quelle „Verbände“: „Offene Verbände“ (Anzahl, Status = Offen) anlegen. Kachelwert = `offen` aus der DB. Klick auf die Kachel → `/Verband_Daten?bandageStatus=Offen`, Zeilenzahl = Kachelwert.
2. „Alle Verbände“ (Anzahl, ohne Filter): Kachel = `alle`; Drill-down zeigt Status „Alle“, entfernte Zeilen mit Marke „entfernt“, ohne Häkchen und ohne „Entfernen“.
3. „Überfällige Verbände“ (Anzahl, Überfällig = Überfällig): Kachel = Zeilen im Drill-down; der Chip „Nur überfällig“ ist dort aktiv; die Grenze entspricht der Einstellung „Erinnerung Verband entfernen“.
4. „Verbände letzte 30 Tage“ mit Vergleich zum Vorzeitraum: Kachel zeigt Wert und Delta; Drill-down hat Zeitraum „Letzte 30 Tage“.
5. „Klaue mit den meisten Verbänden“ (Häufigster Wert, Klaue): Kachel zeigt `LV`/`RV`/`LH`/`RH`. Im Expertenmodus „Als SQL übernehmen“ speichern lässt sich, und die SQL-Kachel zeigt denselben Wert.
6. `/Verband_Daten` direkt aufrufen (ohne Query): nur offene Verbände, Filter-Badge leer; Status im Filter auf „Alle“ → entfernte erscheinen, Badge zeigt 1; „Zurücksetzen“ → wieder nur offene.
7. Einen offenen Verband entfernen: verschwindet bei Status „Offen“, erscheint bei „Alle“ als „entfernt“.

Danach die eigene App-Instanz beenden (nur die eigene PID).

- [ ] **Step 9: Commit**

```bash
git add Meadow.Client Meadow.Data.Tests
git commit -m "Verbaende-Seite: Filter wie die KPI-Quelle, entfernte Verbaende anzeigen"
```

---

## Folgekandidaten (nicht Teil dieses Plans)

- Quelle „Kühe“: eine KPI ohne Bestand-Filter zählt Abgänge, ihr Drill-down öffnet die Kuh-Übersicht mit der Vorgabe „Nur im Bestand“. `KpiSourceInfo.DrillDownDefaults` (Task 2) ist der Hebel: `herd = [Im Bestand, Abgang]` plus `CowStatusFilter.FromKpi`, das beide Werte als „Alle“ liest.
- Kuh-Detailseite: `BandagesPanel` färbt den Tage-Chip weiter ab 7 Tagen rot (`MeadowDayChip`-Vorgabe), die Verbände-Seite ab der Einstellung.
- Abnahmedatum für Verbände (Schemaänderung) → Tragedauer und „entfernt im Zeitraum“ als Kennzahlen.
