# Buttons warten auf die API

Datum: 2026-12-07
Status: Entwurf freigegeben, Umsetzung offen (Plan: `docs/superpowers/plans/2026-12-07-buttons-wartezustand.md`)

## Problem

Buttons, die einen Schreibaufruf an die API auslösen, sind während des Requests weiter klickbar.
Antwortet die API langsam (Stall-WLAN), tippt man ein zweites Mal – und legt dieselbe Behandlung,
dasselbe Medikament oder dieselbe KPI doppelt an. Gesucht: Während der Request läuft, zeigt der
geklickte Button einen Spinner und ist gesperrt, ebenso alles, womit man dieselbe Aktion noch
einmal auslösen könnte. Danach – auch im Fehlerfall – ist alles wieder frei.

Serverseitig fängt nur das ClientId-Upsert der vier Behandlungsarten ein doppeltes Absenden
*desselben* Objekts ab. Stammdaten, KPIs, Kälber, Merges und Löschungen haben keinen solchen
Schutz. Der Schutz muss also in der Oberfläche sitzen.

## Bestandsaufnahme (Stand df558cd)

- 61 Auslöser schreiben direkt: 40 rohe `<button class="mw-btn …">`, 19 `MeadowIconButton`,
  1 Sync-Band-Button, 1 Snackbar-Aktion.
- Nur vier Stellen sind geschützt, jede auf ihre eigene Art: `BaseDataCow._isRefreshing`,
  `Bulk_Planned_Claw_Treatment_Dialog._saving` (ohne `try/finally`), `Settings._pushBusy`,
  `KPIDialog._checking`.
- Es gibt kein Enter-Submit (kein `<form>`, kein `EditForm`, keine Enter-Handler), keine
  Inline-Edits und keine Switches, die sofort speichern. Enter/Leertaste auf einem fokussierten
  Button sind ein normaler Klick und damit durch das Sperren des Buttons abgedeckt.
- Bestätigungen (`GenericDialog`, `CancelTreatmentPlanDialog`) schließen sich, BEVOR der
  Aufrufer schreibt. Gewartet werden muss also am auslösenden Button, nicht im Bestätigungsdialog.
- `MeadowActionButton` (Dashboard), die Hauptaktion von `MeadowSplitButton`, der FAB und
  `MeadowAddMenu` öffnen nur Dialoge; geschrieben wird im Dialog.

Die vollständige Liste mit Datei:Zeile steht im Anhang.

## Entscheidungen

1. **Im Dialog sperrt der ganze Dialog.** Während ein Button im Dialog auf seine Aktion wartet,
   sind alle Felder und Buttons gesperrt – auch Abbrechen, das X, Escape und der Klick neben den
   Dialog. Der auslösende Button zeigt den Spinner. Danach ist alles wieder frei; schlägt das
   Speichern fehl, bleibt der Dialog offen und bedienbar.
2. **Spinner verzögert, statt der Beschriftung.** Der Button ist sofort gesperrt. Erst wenn die
   Aktion länger als 300 ms dauert, ersetzt ein Ring die Beschriftung bzw. das Icon. Die Breite
   bleibt gleich. Eine schnelle API zeigt also nichts aufblitzen – dieselbe Haltung wie beim
   verzögerten Splash-Ring (`meadow-base.css`).
3. **Außerhalb von Dialogen sperrt nur der geklickte Button.** Andere Zeilen bleiben bedienbar.
   Zwei Ausnahmen sperren als Gruppe:
   - die KPI-Liste in den Einstellungen (Hoch/Runter schreibt die Position ALLER KPIs neu; jede
     andere Aktion der Liste dazwischen verdirbt die Reihenfolge),
   - die Verbände-Tabelle (`Remove_Claw_Bandage_Table`): Sammel-Entfernen und Einzel-Entfernen.
4. **Zentral in den Meadow-Komponenten (Ansatz A).** Ein gemeinsamer Busy-Zustand, den
   Buttons, Dialograhmen und Gruppen teilen. Die Aufrufstellen tauschen nur das Tag; ihre
   Handler bleiben, wie sie sind.

   Verworfen:
   - **B: globaler HTTP-Handler**, der laufende Schreibrequests zählt und die App sperrt. Kein
     Spinner im geklickten Button möglich, und Hintergrundschreiber (Outbox, Push) würden die App
     sperren.
   - **C: `_saving`-Flags je Seite.** 33 Dateien mit je eigener Logik – genau die Streuung, die
     heute schon zu vier verschiedenen Schutzarten (eine davon ohne `finally`) geführt hat.
5. **Dialog-Öffner sperren, drehen aber nicht.** Icon-Buttons, die nur einen Dialog öffnen
   (Bearbeiten, Zusammenführen, Duplizieren, Ohrenmarke, Euter), sind gesperrt, solange ihr Dialog
   offen ist – ohne Spinner (`ShowSpinner="false"`). Ein Spinner hinter dem Dialog-Backdrop würde
   Arbeit vortäuschen, die der Nutzer gerade selbst erledigt.
6. **Unverändert bleiben:** `MeadowActionButton`, `MeadowSplitButton`, `MeadowFilterButton`, FAB,
   `MeadowAddMenu`, die rohen Hinzufügen-Buttons der Tabellen und Stammdaten (alle nur Öffner),
   `MeadowSyncBand` (nur sichtbar, solange nicht übertragen wird; Gate im `OutboxProcessor`), die
   Snackbar-Aktion „Rückgängig“ (setzt `_lastDeleted = null` vor dem Await) und
   `GenericDialog`/`CancelTreatmentPlanDialog` (schließen sofort).

## Bausteine

Alle neuen Dateien liegen in `Meadow.Client/Components/Ui/`.

### `MeadowBusy` (reine C#-Klasse)

Der Zustand „hier läuft gerade eine Aktion“.

```csharp
public sealed class MeadowBusy
{
    public bool IsBusy { get; }
    public object? Owner { get; }       // wer die laufende Aktion ausgelöst hat
    public event Action? Changed;

    /// false: es lief schon eine Aktion, diese wurde NICHT gestartet.
    public Task<bool> RunAsync(Func<Task> action, object? owner = null);
}
```

Regeln:

- Läuft schon eine Aktion, gibt `RunAsync` sofort `false` zurück und ruft `action` nicht auf.
- `IsBusy` und `Owner` sind gesetzt, BEVOR `action` aufgerufen wird.
- Schließt `action` synchron ab (lokale Aktionen wie „Tier entfernen“), feuert `Changed` gar nicht –
  kein Neurendern, kein Flackern. Eine synchron geworfene Exception setzt den Zustand zurück und
  wird weitergeworfen.
- Sonst: `Changed` beim Start, Warten, im `finally` zurücksetzen und `Changed` erneut. Eine
  Exception aus `action` wird nach dem Zurücksetzen weitergeworfen.

### `MeadowButton` (neu) und `MeadowIconButton` (erweitert)

`MeadowButton` ersetzt die rohen `<button class="mw-btn …">`, die schreiben, sowie die
Abbrechen-Buttons in denselben Dialog-Footern:

```razor
<MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide" OnClick="Save">
    Planen
</MeadowButton>
```

| Parameter | Bedeutung |
|---|---|
| `Variant` | `MeadowButtonVariant`: `Default` (nur `mw-btn`), `Primary`, `Ghost`, `Plain`, `Danger`, `Warning`, `Success` |
| `Size` | `MeadowButtonSize`: `Normal`, `Wide` (`mw-btn--wide`), `Small` (`mw-btn--sm`), `Block` (`mw-btn--block`) |
| `Icon` | optional `MeadowIconName?`, vor der Beschriftung |
| `ChildContent` | Beschriftung |
| `Disabled` | fachliches Sperren (z. B. „nichts ausgewählt“), unabhängig vom Busy-Zustand |
| `ShowSpinner` | Standard `true`; `false` für reine Öffner |
| `Title`, `Class` | wie gehabt; `Class` hängt zusätzliche Klassen an (z. B. `mw-btn--spaced`) |
| `OnClick` | `EventCallback` – bleibt einer, damit die Elternkomponente nach der Aktion wie bisher neu rendert |

Die Klassenliste baut die reine Funktion
`MeadowButtonClasses.For(variant, size, extraClass, busy)`; sie wird unit-getestet.

`MeadowIconButton` behält seine Parameter und bekommt `ShowSpinner` dazu. Die gemeinsame Logik
beider Buttons (Cascading-Parameter, Abo, Klick, `IsDisabled`/`IsSpinning`) steckt in einer
Basisklasse `MeadowBusyButtonBase`.

Verhalten beider Komponenten:

- Klick → `Busy.RunAsync(() => OnClick.InvokeAsync(), this)`.
- `Busy` kommt als `[CascadingParameter]` von einem Dialog oder einer Gruppe. Fehlt er, hat
  jeder Button seine eigene Instanz.
- Gerendert wird `disabled`, wenn `Disabled` oder `Busy.IsBusy`. Ist der Button selbst `Owner`
  und `ShowSpinner` an: zusätzlich Klasse `is-busy`, `aria-busy="true"` und der Spinner.
- Jeder Button abonniert `Busy.Changed` (und meldet sich in `Dispose` ab), weil der Dialog seine
  Kinder wegen der `ShouldRender`-Bremse nicht neu rendert.
- Immer `type="button"`.

### Spinner (CSS, `meadow-components.css`)

- Markup im Button: Inhalt in `<span class="mw-busy__content">`, dahinter
  `<span class="mw-busy__ring" aria-hidden="true"></span>`, nur solange `is-busy`.
- `.is-busy`: `position: relative; cursor: progress`. Der Inhalt bekommt nach 300 ms
  `visibility: hidden`, der Ring wird nach 300 ms sichtbar und dreht sich. Beides über
  `animation-delay`; die Breite bleibt die des Inhalts.
- Der auslösende Button behält seine Farbe: `.mw-btn.is-busy:disabled` und
  `.mw-tiny-btn.is-busy:disabled` heben das Ausgrauen auf. Die übrigen gesperrten Buttons sehen
  aus wie bisher bei `disabled`.
- `.mw-tiny-btn:disabled` bekommt erstmals einen Stil (gedimmt, `cursor: default`, kein Hover).
- Ring: `currentColor`, 2 px, eine Seite transparent, 16 px (bei `mw-tiny-btn` 14 px).
- „Bewegung reduzieren“: Die globale Regel in `meadow-tokens.css` hält die Drehung an. Der Ring
  steht dann still; Sperre und `aria-busy` bleiben. Die Verzögerung greift weiter, weil die
  globale Regel `animation-delay` nicht anfasst.

### `MeadowDialog` (erweitert)

- Hält eine eigene `MeadowBusy` und gibt sie per
  `<CascadingValue Value="_busy" IsFixed="true">` an Body UND Footer weiter. Damit hängen auch
  Buttons im Body daran, z. B. das Plus „Wie / Wo speichern“ in `MeadowMedicationRows`.
- Während `_busy.IsBusy`:
  - `.mw-dlg-body` (und `.mw-dlg-meta`) tragen `inert` – Felder, Picker und Selects sind nicht
    bedienbar;
  - `.mw-dlg-shell` trägt `aria-busy="true"`;
  - das Schließen-X ist `disabled`;
  - `OnKeyDown` ignoriert Escape, `CloseAsync` tut nichts;
  - `Instance.SetOptions(MeadowDialogLock.Lock(original))` schaltet `CloseOnEscapeKey` und
    `BackdropClick` ab. Nötig, weil `MudDialogProvider` (MainLayout: `CloseOnEscapeKey="true"
    BackdropClick="true"`) Escape global abfängt und den Dialog abbricht, bevor `OnKeyDown`
    gefragt wird.
- Danach: die Optionen von vorher zurück – aber nur, wenn der Dialog noch offen ist. Ein
  erfolgreiches Speichern schließt ihn schon im Handler; nach `Dispose` passiert nichts mehr.
- Die `ShouldRender`-Bremse bleibt. Ein Busy-Wechsel setzt `_renderRequested = true` und ruft
  `StateHasChanged`. Das rendert `@ChildContent` neu. Das ist hier unschädlich: Der Klick auf den
  Button hat das Feld vorher verlassen, sein `change` ist also schon gebunden. Im Browser wird es
  trotzdem geprüft (siehe Test).

`MeadowDialogLock.Lock(DialogOptions? current)` ist eine reine statische Funktion. Sie gibt neue
Optionen mit allen Werten von `current` zurück, nur `CloseOnEscapeKey = false` und
`BackdropClick = false`, und verändert `current` nicht. `null` ergibt neue Optionen mit den beiden
Sperren. Dass die Eingabe unverändert bleibt, ist Pflicht: `MeadowDialogLauncher.AddOptions` ist
eine statische Instanz, die sich alle Hinzufügen-Dialoge teilen. Ein Setzen in sie hinein würde
jeden später geöffneten Dialog unschließbar machen. (`DialogOptions` ist in MudBlazor 7.15 eine
Klasse mit setzbaren `Nullable`-Eigenschaften, kein Record.)

Nach dem Ende einer Aktion bekommt `.mw-dlg-shell` den Fokus zurück. `inert` und `disabled`
nehmen dem geklickten Element den Fokus, und ohne Fokus im Dialog erreicht Escape `OnKeyDown`
nicht mehr.

### `MeadowBusyScope` (neu)

Eine Komponente ohne eigenes Markup, nur
`<CascadingValue Value="_busy" IsFixed="true">@ChildContent</CascadingValue>`. Sie wird nur für
die beiden Gruppen aus Entscheidung 3 eingesetzt.

## Migration der Aufrufstellen

Die Handler bleiben unverändert; getauscht wird nur das Tag. Von den vier vorhandenen
Busy-Flags fällt nur eines weg:

- `Bulk_Planned_Claw_Treatment_Dialog._saving` samt Beschriftung „Wird angelegt…“ → Spinner.
  Das Flag hat kein `finally`, und der Dialog soll wie alle anderen ganz sperren. `disabled`
  bleibt nur für „nichts ausgewählt“.

Bleiben, weil sie korrekt sind und mehr sagen als ein Spinner:

- `BaseDataCow._isRefreshing`: Die Beschriftung „Warte auf Horizon-Agent…“ erklärt, warum der
  Abgleich bis zu einer Minute dauert.
- `Settings._pushBusy`: hat `try/finally`; der Knopf wechselt danach seine Bedeutung.
- `KPIDialog._checking` („Skript prüfen“): liest nur, schreibt nicht.

Gruppen:

- **Dialoge (17 Dateien):** Speichern- und Abbrechen-Buttons im Footer → `MeadowButton`. Dazu
  `ShowSpinner="false"` am Euter-Icon in `MeadowMedicationRows` (öffnet den UdderDialog).
- **Tabellen und Kuh-Seite:** „Abschließen“/„Entfernen“ (roh) → `MeadowButton Size="Small"`; die
  Trash-Icons sind über `MeadowIconButton` automatisch dabei. `Remove_Claw_Bandage_Table` legt
  Auswahlleiste und Zeilen in einen `MeadowBusyScope`.
- **Einstellungen, Transfers, Stammdaten-Seiten:** die beiden Speichern-Buttons der
  Standardwerte und „Erneut versuchen“/„Verwerfen“ → `MeadowButton`. Die beiden Knöpfe eines
  Transfer-Eintrags teilen sich einen `MeadowBusyScope`, damit nicht gleichzeitig wiederholt und
  verworfen wird. Die KPI-Tabelle kommt in einen `MeadowBusyScope`. Öffner-Icons bekommen
  `ShowSpinner="false"`. Die Trash- und „Verlassen“-Icons der Stammdaten sind über
  `MeadowIconButton` automatisch dabei.

## Fehlerfall

- Die Dienste werfen nicht; sie geben `false`/`null` zurück, und der Handler zeigt seine
  Fehler-Snackbar. Danach ist der Button wieder frei, der Dialog bleibt offen.
- Wirft ein Handler doch (JS-Interop, Bug), setzt `MeadowBusy` im `finally` zurück, und die
  Exception läuft wie bisher in Blazors Fehlerbehandlung.
- Offline: Die vier Behandlungsdienste legen den Vorgang in die Outbox und geben `true` zurück.
  Der Button wartet nur so lange, bis die Outbox geschrieben ist.
- Läuft ein Request ins Leere, wartet der Button bis zum `HttpClient`-Timeout (100 s) und ist dann
  wieder frei. Ein eigener Timeout ist nicht Teil dieses CR.

## Tests

- `Meadow.Data.Tests/Ui/MeadowBusyTests.cs` (das Testprojekt referenziert `Meadow.Client`):
  - Ein zweiter `RunAsync`-Aufruf während einer laufenden Aktion gibt `false` zurück und ruft
    seine Aktion nicht auf.
  - `IsBusy` und `Owner` sind während der Aktion gesetzt und danach zurückgesetzt – nach Erfolg,
    nach einer asynchron geworfenen und nach einer synchron geworfenen Exception. Die Exception
    kommt beim Aufrufer an.
  - Eine asynchrone Aktion feuert `Changed` genau zweimal; eine synchron abschließende gar nicht.
  - Nach dem Ende ist ein neuer Aufruf wieder möglich.
- `Meadow.Data.Tests/Ui/MeadowDialogLockTests.cs`: `Lock` setzt die beiden Werte auf `false`,
  übernimmt alle anderen, verändert die Eingabe nicht und kommt mit `null` zurecht.
- `MeadowButtonClasses.For` (Variante/Größe → CSS-Klassen) bekommt einen eigenen kleinen Test.
- Kein bUnit: Das Repo hat keine Komponententests. Die Komponenten werden im Browser geprüft:
  App lokal starten (eigener Port, nicht 5107). Verzögert wird mit einem `fetch`-Patch im
  Browser, der jeden Nicht-GET-Request um 3 s verzögert und mitzählt; ein Mensch kann
  stattdessen DevTools-Throttling nehmen. Dann:
  - Ein Doppelklick auf „Planen“/„Speichern“ schickt genau einen Schreibrequest. Gezählt wird
    der Request, nicht die Datenbankzeile: Die Behandlungs-Inserts sind serverseitig per
    ClientId idempotent und würden einen Doppelklick in der Datenbank verbergen.
  - Während des Wartens sind Felder, Abbrechen, X, Escape und Backdrop wirkungslos, und nach
    300 ms erscheint der Ring.
  - Nach einem Fehler (API gestoppt) ist der Dialog wieder bedienbar.
  - Eingaben in Textfeldern gehen durch den Busy-Wechsel nicht verloren.

## Nicht Teil dieses CR

- Serverseitige Idempotenz für Stammdaten, KPIs, Kälber und Merges.
- Ignorierte Rückgabewerte: `RemoveByIDAsync` in `PlannedClawPanel`, `PlannedCowPanel` und
  `Planned_*_Table`; `DeleteDataAsync` in `BaseDataClaw/CowTreatment`; `UpdateDataAsync` in
  `Settings.MoveAsync`. Ein Fehlschlag meldet dort keinen Fehler.
- Doppeltes Öffnen von Dialogen über FAB oder Dashboard-Kacheln.

## Anhang: Auslöser (Pfade relativ zu `Meadow.Client/Components/`)

Dialoge (Footer, schließen bei Erfolg):
`Cows/Dialogs/Add_Calf_Dialog.razor:26`, `Assign_EarTag_Dialog.razor:27`,
`Add_Claw_Treatment_Dialog.razor:62`, `Add_Cow_Treatment_Dialog.razor:95`,
`Add_Planned_Claw_Treatment_Dialog.razor:52`, `Add_Planned_Cow_Treatment_Dialog.razor:95`,
`Edit_Cow_Treatment_Dialog.razor:82`, `Bulk_Planned_Claw_Treatment_Dialog.razor:57`,
`UdderDialog.razor:29`, `KPIDialog.razor:229` (dazu „Skript prüfen“ :68),
`Cows/Dialogs/BaseData/EditClawFindingDialog.razor:30`, `EditMedicineDialog.razor:100`,
`EditTreatmentReasonDialog.razor:29`, `EditWhereHowDialog.razor:32`,
`MergeClawFindingDialog.razor:44`, `MergeMedicineDialog.razor:58`, `MergeWhereHowDialog.razor:58`;
`Ui/MeadowMedicationRows.razor:95` (Plus „Wie / Wo speichern“, IconButton), :103 (Euter, Öffner).

Tabellen und Kuh-Seite (jeweils mobil + Desktop):
`Pages/Tables/Planned_Claw_Table.razor:112/251` Abschließen, `:116/253` Trash;
`Pages/Tables/Planned_Cow_Table.razor:110/266` Abschließen, `:112` „Entfernen“ (ghost), `:268` Trash;
`Pages/Tables/Remove_Claw_Bandage_Table.razor:93/251` Entfernen, `:59` Sammel-Entfernen;
`Cows/CowDetail/BandagesPanel.razor:45/108`; `PlannedClawPanel.razor:40/94` Abschließen,
`:42/96` Trash; `PlannedCowPanel.razor:46/113` Abschließen, `:48/115` Trash;
`TreatmentPlansPanel.razor:77` „Abbrechen“, `:84` „Abbruch zurücknehmen“.

Stammdaten-Seiten (`Cows/BaseData/`): Trash in `BaseDataClawFinding:121`,
`BaseDataClawTreatment:75`, `BaseDataCowTreatment:97`, `BaseDataMedicine:150`,
`BaseDataTreatmentReason:119`, `BaseDataWhereHow:130`, `BaseDataCow:148`; „Verlassen“
`BaseDataCow:144`; Sync `BaseDataCow:19` (roh). Öffner-Icons: `BaseDataClawFinding:116/118`,
`BaseDataClawTreatment:73`, `BaseDataCow:139`, `BaseDataCowTreatment:95`,
`BaseDataMedicine:145/147`, `BaseDataTreatmentReason:117`, `BaseDataWhereHow:125/127`.

Einstellungen und Transfers: `Pages/Settings.razor:554/558` Hoch/Runter, `:561` Duplizieren
(Öffner), `:563` Bearbeiten (Öffner), `:565` Trash, `:232` und `:253` Speichern (roh),
`:277/:283` Push aus/an (roh); `Pages/Transfers.razor:68` „Erneut versuchen“, `:72` „Verwerfen“.
