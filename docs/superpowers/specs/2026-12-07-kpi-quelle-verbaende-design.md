# KPI-Quelle „Verbände“

Datum: 2026-12-07
Status: Design freigegeben (Benjamin, 2026-12-07)

## Problem

KPIs lassen sich heute über fünf Quellen bauen: Kuh Behandlungen, Klauen Behandlungen, Geplante
Kuh Behandlungen, Geplante Klauen Behandlungen, Kühe. Verbände fehlen. Die Klauen-Quelle kann
zwar auf den synthetischen Befund „Verband“ filtern, zählt dann aber **Behandlungen** mit
offenem Verband, nicht Verbände, und kennt weder die Klaue noch „überfällig“ oder entfernte
Verbände. Gewünschte Kennzahlen wie „Offene Verbände“, „Überfällige Verbände“, „Verbände
angelegt in den letzten 30 Tagen (im Vergleich zum Vorzeitraum)“ oder „Klaue mit den meisten
Verbänden“ sind so nicht baubar.

## Randbedingung: ein Verband ist keine Zeile in der Datenbank

Verbände sind vier Flags an der Klauenbehandlung (`Bandage_LV`, `Bandage_RV`, `Bandage_LH`,
`Bandage_RH`) plus **ein** gemeinsames `IsBandageRemoved` je Behandlung. Es gibt **kein
Abnahmedatum**. Daraus folgt:

- Eine Verbands-Zeile ist eine Projektion „Behandlung × Klaue mit Verband“ — genau wie
  `BandagedClaw` auf der Seite `/Verband_Daten` (`Remove_Claw_Bandage_Table.razor`).
- Für entfernte Verbände ist die Tragedauer unbekannt. Eine Kennzahl „durchschnittliche
  Tragedauer“ oder „entfernt im Zeitraum X“ ist ohne Schemaänderung nicht möglich und **nicht
  Teil dieses Entwurfs**.

## Entscheidungen

1. **Eine neue Quelle `KpiSourceId.Bandage`, Label „Verbände“, Route `Verband_Daten`.**
   Eine Zeile je bandagierter Klaue — **offene und entfernte**. Datum ist das Behandlungsdatum
   (Anlagedatum). Die Quelle ist rückblickend wie die erfassten Behandlungen (`IsPlanned =
   false`, `HasDate = true`, `HasDosage = false`): Zeitraum, Vergleich zum Vorzeitraum und
   Verlauf funktionieren ohne Sonderfall.
   Verworfen: Verbands-Filter an die bestehende Quelle „Klauen Behandlungen“ hängen — die zählt
   Behandlungen statt Verbände und kann nicht nach Klaue gruppieren. Verworfen: zwei Quellen
   (Historie und Momentaufnahme) — doppelte Pflege; „offen“ ist hier ein Filter.

2. **Kennzahlen:** Anzahl, Anzahl Kühe, Häufigster Wert. Keine Summe/Durchschnitt (kein
   Mengenfeld).

3. **Häufigster Wert gruppierbar nach Kuh, Klaue, Befund.**
   - Kuh: wie bei den Behandlungsquellen (gruppiert nach Tier, zeigt Halsband).
   - Klaue: **neue Gruppierung `KpiGroupBy.ClawPosition`** (hinten an das Enum angehängt),
     Beschriftung „Klaue“, liest den vorhandenen Tag-Schlüssel `clawPosition`, Werte `LV`, `RV`,
     `LH`, `RH` (`HoofPosition.ToString()`, wie bei „Geplante Klauen Behandlungen“). Nur die
     Verbände-Quelle deklariert sie.
   - Befund: der Befund **an genau dieser Klaue** (`GetFindingId(position)`), ohne die
     synthetischen Zustände „Verband“/„Klotz“. Klauen ohne Befund tragen keinen Wert und fallen
     aus der Rangliste — dieselbe Regel wie beim fehlenden Euterviertel.

4. **Filtergruppen der Quelle** (Tag-Schlüssel → Werte, Beschriftung im Dialog):

   | Schlüssel (`KpiTagKeys`) | Werte (`KpiFlags` bzw. Daten) | Beschriftung |
   |---|---|---|
   | `bandageStatus` (neu) | `Offen` / `Entfernt` | Status |
   | `bandageOverdue` (neu) | `Überfällig` / `Nicht überfällig` | Überfällig |
   | `clawPosition` (vorhanden) | `LV`, `RV`, `LH`, `RH` | Klaue |
   | `clawFinding` (vorhanden) | Befundnamen | Befund |
   | `block` (neu) | `Mit Klotz` / `Ohne Klotz` | Klotz |
   | `cow` (vorhanden) | Halsbandnummer | Kuh (Halsband) |

   Wortwahl „Entfernt“ statt „Abgenommen“: die App sagt überall „Verband entfernen“ / „als
   entfernt markiert“. Die Paare folgen dem bestehenden Muster (`Calf`/`Herd`/`Found`/
   `Treated`): jede Zeile trägt genau einen Wert je Paar, beide gewählt heißt „keine
   Einschränkung“.

5. **Eine einzige Überfällig-Regel, Grenze aus der Einstellung.**
   Überfällig ⇔ Verband offen **und** `Behandlungsdatum + N Tage <= heute` (Tagesebene),
   N = Einstellung `BandageRemovalReminderDays` (Vorgabe 14, `SettingsLookups`). Entfernte
   Verbände sind nie überfällig. Die Regel wird als **eine** Funktion in `Meadow.Shared`
   herausgezogen (aus `ClawTreatmentExtensions.IsBandageOverdue`) und von allen Verbrauchern
   benutzt: KPI-Quelle, In-App-Hinweis, Push (wie bisher) **und** der Chip „Nur überfällig“ der
   Verbände-Seite, der bisher fest `Days >= 7` rechnete (`BandagedClaw.IsOverdue`). Das ist eine
   bewusste Verhaltensänderung des Chips: 7 Tage → Einstellungswert.

6. **Eine Projektion „bandagierte Klauen“ in `Meadow.Shared`.**
   `ClawTreatmentExtensions.Bandages(this ClawTreatment t)` liefert alle Klauen mit
   `Bandage_X = true`, unabhängig von `IsBandageRemoved`. `OpenBandages()` baut darauf auf
   (`IsBandageRemoved ? leer : Bandages()`). KPI-Registry und Verbände-Seite iterieren dieselbe
   Funktion — Kachel und Tabelle können nicht auseinanderlaufen.

7. **`IKpiLookups` bekommt `DateTime Today` und `int BandageReminderDays`.**
   Die Überfällig-Markierung ist eine Eigenschaft der Zeile „am heutigen Tag“; `BuildRows` hat
   keinen `now`-Parameter, deshalb kommt der Tag über die Lookups (testbar über
   `FakeKpiLookups`). `KpiRowProvider` bekommt `ISettingsService` injiziert
   (`BandageReminderDays => _settings.BandageRemovalReminderDays`, `Today => DateTime.Today`).
   Der Client lädt die Einstellungen bereits in `MeadowDataLoader.EnsureLookupsAsync`; der
   Server-Endpunkt `/kpi/dashboard` (`KpiEvaluationEndpoints`) muss `settings.GetAllDataAsync()`
   in seine Aufwärmliste aufnehmen — sonst rechnet er mit der Vorgabe 14 statt dem
   eingestellten Wert.

8. **SQL im Expertenmodus über eine abgeleitete Tabelle.**
   `KpiSqlBuilder.Table(KpiSourceId.Bandage)` ist keine echte Tabelle, sondern ein
   `UNION ALL` der vier Klauen, aliasiert als `t`:

   ```sql
   (SELECT Claw_Treatment_ID, Ear_Tag_Number, Treatment_Date, IsBandageRemoved,
           'LV' AS Claw, Claw_Finding_LV_ID AS Claw_Finding_ID, Block_LV AS Block
      FROM Claw_Treatment WHERE Bandage_LV
    UNION ALL ... 'RV' ... UNION ALL ... 'LH' ... UNION ALL ... 'RH' ...) t
   ```

   Damit laufen `Aggregate` und `Ranking` unverändert. Quellenabhängig werden:
   - `bandageStatus` → `CASE WHEN t.IsBandageRemoved THEN 'Entfernt' ELSE 'Offen' END`
   - `bandageOverdue` → `CASE WHEN NOT t.IsBandageRemoved AND DATEDIFF(CURDATE(),
     t.Treatment_Date) >= <N> THEN 'Überfällig' ELSE 'Nicht überfällig' END`, mit
     `<N> = (SELECT COALESCE(MAX(NULLIF(GREATEST(CAST(s.SettingValue AS SIGNED), 0), 0)), 14)
     FROM AppSetting s WHERE s.SettingKey = 'BandageRemovalReminderDays')` — die Grenze wird
     **live** gelesen, das Skript veraltet nicht, wenn jemand die Einstellung ändert. Fehlend,
     leer, `0`, negativ oder nicht numerisch ergibt in beiden Welten 14. (Akzeptierte Kante: ein
     Wert mit Zahl am Anfang wie `20abc` ergibt in MySQL 20, in C# die Vorgabe 14.)
   - `clawPosition` → `t.Claw` (für `Planned_Claw_Treatment` bleibt die Bool-Spalten-Logik).
   - `clawFinding` → `LEFT JOIN Claw_Finding cf ON t.Claw_Finding_ID = cf.Claw_Finding_ID`,
     `cf.Claw_Finding_Name`. Die Vier-Spalten-Logik (`ClawFindingCondition`,
     `ClawFindingRanking`) gilt nur noch für `KpiSourceId.ClawTreatment`.
   - `block` → `CASE WHEN t.Block THEN 'Mit Klotz' ELSE 'Ohne Klotz' END`
   - `cow` → vorhandener Join über `t.Ear_Tag_Number`.

   Nebenbefund, mitbehoben: `Table()` fällt heute für jede unbekannte Quelle still auf `Cow`
   zurück (`_ => new SourceTable("Cow", …)`). Das wird ein expliziter `KpiSourceId.Cow`-Zweig
   plus `throw` für Unbekanntes, abgesichert durch einen Totalitäts-Test.

9. **Drill-down auf `/Verband_Daten` mit vollständigem Filterobjekt.**
   - Neues `BandageTableFilter` in `Meadow.Client/Components/Ui/TableFilters.cs`: `Search`,
     `Status` (Vorgabe `Offen`; `Offen` | `Entfernt` | `Alle`), `Overdue` (`Alle` |
     `Überfällig` | `Nicht überfällig`), `Positions`, `Findings`, `Block` (`Alle` |
     `Mit Klotz` | `Ohne Klotz`), `Cows`, `Range` (`DateRange`, rückblickend). `ActiveCount`
     zählt den Status nur, wenn er von der Vorgabe `Offen` abweicht — die Seite war schon
     immer eine Liste offener Verbände. `Reset()` stellt `Offen` wieder her. Die Zeilenprüfung
     ist eine reine Funktion am Filter (testbar ohne Blazor).
   - `KpiDrillDown.ApplyTo(BandageTableFilter, NavigationManager)` legt die Query-Werte auf den
     Filter. `bandageStatus` wird **nur gesetzt, wenn der Schlüssel im Link steht** (ein
     Lesezeichen ohne Status behält `Offen`); ein Wert → dieser, beide → `Alle`.
   - **Status wird im Link immer explizit mitgegeben.** Die Seite zeigt ohne Filter nur offene
     Verbände, die Quelle zählt ohne Filter alle. Damit eine KPI ohne Status-Filter nicht auf
     eine kleinere Menge zeigt, bekommt `KpiSourceInfo` eine generische Angabe
     `DrillDownDefaults` (Tag-Schlüssel → Werte, die gesendet werden, wenn die Definition die
     Gruppe offen lässt). Für Verbände: `bandageStatus = [Offen, Entfernt]`.
     `KpiDrillDownUrl.Build` hängt sie an. Beispiel: KPI „Alle Verbände“ →
     `Verband_Daten?bandageStatus=Offen,Entfernt` → Seite „Alle“.
   - Häufigster Wert nach Kuh verlinkt wie heute mit `cow=<Gewinner>`; nach Klaue/Befund ohne
     Zusatzfilter (wie Medikament/Euterviertel heute).

10. **Verbände-Seite zeigt auf Wunsch entfernte Verbände.**
    - `BandagedClaw` bekommt `IsRemoved`; neue `BandagedClaw.ProjectAll(treatments,
      findingName)` über `Bandages()`. `Project` (nur offen) bleibt für `BandagesPanel` auf der
      Kuh-Detailseite unverändert.
    - `IsOverdue` wird zur Methode `IsOverdue(int reminderDays, DateTime today)` über die
      gemeinsame Regel (Entscheidung 5).
    - Filter-Popover wie auf `Claw_Table.razor` (`MeadowFilterPopover` + `MeadowMultiSelect` /
      `MeadowSingleSelect`): Status, Überfällig, Klaue, Befund, Klotz, Kuh (Halsband),
      Zeitraum. Der Chip „Nur überfällig“ bleibt als Abkürzung und schaltet `Overdue` zwischen
      `Alle` und `Überfällig`.
    - Entfernte Zeilen: kein Auswahl-Häkchen, kein „Entfernen“, nicht in „Alle N auswählen“;
      statt des Tage-Chips der Text „entfernt“ (die Tragedauer ist unbekannt). „Behandlung
      öffnen“ bleibt.
    - Leertext abhängig vom Status („Keine offenen Verbände gefunden.“ / „Keine Verbände
      gefunden.“).
    - `KpiDrillDown.ApplyTo(_filter, Nav)` in `OnInitializedAsync`, wie auf den anderen
      Tabellenseiten.

11. **Keine Standard-KPI.** `KpiSeeds.Default` bleibt bei sieben Einträgen.

## Bewusst nicht enthalten

- Abnahmedatum, Tragedauer, „entfernt im Zeitraum“ — bräuchte eine Schemaänderung.
- Standard-KPI für Verbände.
- Drill-down-Zusatzfilter für Häufigster Wert nach Klaue/Befund.
- Der vorhandene Abstand bei der Quelle „Kühe“: eine KPI ohne Bestand-Filter zählt Abgänge
  mit, ihr Drill-down öffnet aber die Kuh-Übersicht mit der Vorgabe „Nur im Bestand“.
  `DrillDownDefaults` (Entscheidung 9) wäre der Hebel dafür — eigenes Folgeticket.

## Verträglichkeit

- `KpiSourceId.Bandage` und `KpiGroupBy.ClawPosition` werden **angehängt** und als String
  persistiert. Ein älterer Build kann eine Definition mit `"Bandage"` nicht lesen und zeigt die
  Kachel als Fehler — derselbe akzeptierte Fall wie bei `Days90`; Downgrades gibt es nicht.
- Bestehende KPIs, Seeds und Tabellenseiten außer `/Verband_Daten` ändern ihr Verhalten nicht.
  Die einzige sichtbare Änderung für Bestandsnutzer: der Chip „Nur überfällig“ rechnet mit der
  Einstellung statt mit 7 Tagen.

## Tests

Alle in `Meadow.Data.Tests` (referenziert `Meadow.Client`, Client-Logik ist dort testbar).

- **Überfällig-Regel** (`Models/BandageOverdueRuleTests`): Grenztag N-1 / N, entfernt nie
  überfällig, Verbraucher-Methoden delegieren an die eine Regel.
- **Projektion**: `Bandages()` liefert entfernte mit, `OpenBandages()` nicht; ein Verband an
  zwei Klauen ergibt zwei Positionen.
- **Registry** (`Kpi/KpiSourceRegistryTests`): Verbände-Zeilen je Klaue inkl. entfernter;
  Status-, Überfällig-, Klotz-, Klauen-, Befund- (je Klaue), Kuh-Tags; Klaue ohne Befund ohne
  Befund-Tag; deklarierte Kennzahlen/Gruppierungen/Tags.
- **Evaluator** (`Kpi/KpiEvaluatorTests`): Anzahl mit Status=Offen, Überfällig=Überfällig,
  Häufigster Wert nach Klaue und Befund, Zeitraum, Vergleich.
- **SQL** (`Kpi/KpiSqlBuilderTests`): abgeleitete Tabelle, je Filter der erwartete Ausdruck,
  Ranking nach Klaue/Befund ohne `cf_LV`-Vier-Spalten-Logik, Klauen-Quelle unverändert.
  Totalität: jede Quelle hat eine eigene Tabelle (kein stiller `Cow`-Rückfall); die
  vorhandenen Totalitäts-Tests (Gruppierungen, Script-Guard, Beschriftungen) decken die neue
  Quelle automatisch ab. Zusätzlich je ein generiertes Skript gegen die Dev-DB
  (`4cows-dev-db`) ausführen und mit dem Evaluator-Ergebnis vergleichen.
- **Drill-down** (`Kpi/KpiDrillDownUrlTests`, `Kpi/KpiDrillDownApplyTests`): Link ohne
  Status-Filter enthält `bandageStatus=Offen,Entfernt`, mit Filter nur den gewählten Wert;
  `ApplyTo` je Schlüssel; Status fehlt → bleibt `Offen`; beide → `Alle`; Rundreise Link →
  Filter → dieselbe Zeilenmenge wie der Evaluator.
- **Browser** (Abnahme): KPIs „Offene Verbände“, „Überfällige Verbände“, „Verbände letzte 30
  Tage mit Vergleich“, „Klaue mit den meisten Verbänden“ anlegen; Kachelwert = Zeilenzahl im
  Drill-down; Seite ohne Query zeigt weiterhin nur offene; entfernte Zeilen ohne Häkchen und
  ohne „Entfernen“.
