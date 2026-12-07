# Buttons warten auf die API – Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Buttons, die einen API-Schreibaufruf auslösen, sperren sich (und im Dialog den ganzen Dialog), bis die Antwort da ist, zeigen nach 300 ms einen Spinner und geben danach – auch im Fehlerfall – alles wieder frei.

**Architecture:** Eine reine Klasse `MeadowBusy` hält den Zustand „hier läuft eine Aktion“. `MeadowButton` (neu) und `MeadowIconButton` führen ihren `OnClick` über `MeadowBusy.RunAsync` aus. `MeadowDialog` und `MeadowBusyScope` geben eine gemeinsame Instanz per Cascading an alle Buttons darunter weiter. `MeadowDialog` sperrt dazu Body, X, Escape und Backdrop. Die Aufrufstellen tauschen nur das Tag.

**Tech Stack:** Blazor WebAssembly (.NET 8), MudBlazor 7.15.0, xUnit (`Meadow.Data.Tests`, referenziert `Meadow.Client`), CSS in `Meadow.Client/wwwroot/css/meadow-components.css`.

Spec: `docs/superpowers/specs/2026-12-07-buttons-wartezustand-design.md`

## Global Constraints

- Spinner erst nach **300 ms**; der Button ist ab dem Klick gesperrt.
- Im Dialog sperrt **der ganze Dialog** (Felder, alle Buttons, X, Escape, Backdrop). Außerhalb von Dialogen nur der geklickte Button, außer in den zwei Gruppen KPI-Tabelle (Einstellungen) und Verbände-Tabelle.
- Reine Dialog-Öffner bekommen `ShowSpinner="false"`.
- Unverändert bleiben: `MeadowActionButton`, `MeadowSplitButton`, `MeadowFilterButton`, FAB, `MeadowAddMenu`, `MeadowSyncBand`, Snackbar-„Rückgängig“, `GenericDialog`, `CancelTreatmentPlanDialog`, `BaseDataCow._isRefreshing`, `Settings._pushBusy`, `KPIDialog._checking`.
- Die Handler der Aufrufstellen bleiben unverändert (außer dem Wegfall von `_saving` im Bulk-Dialog).
- Das Repo nutzt `core.autocrlf=true` (Arbeitskopie CRLF). Mit Shell-Werkzeugen nur über `dos2unix`/`unix2dos` editieren; am Ende `git diff --ignore-cr-at-eol --stat` prüfen.
- Kommentare im Code auf Deutsch, Umlaute im Code-Kommentar als ae/oe/ue (Stil der Datei), sichtbare Texte mit echten Umlauten.
- Lokal testen: nie Port 5107 (Benjamins Instanz), nie prozessweit `Meadow.Api.exe` beenden – nur die eigene PID.
- Zeilenangaben beziehen sich auf Commit df558cd. Ersetzt wird per Textsuche nach dem gezeigten Markup, nicht blind nach Zeilennummer – sie verschieben sich, sobald eine frühere Ersetzung in derselben Datei Zeilen hinzufügt.

---

### Task 1: Fundament – MeadowBusy, Buttons, Dialog-Sperre, CSS, Pilot

**Files:**
- Create: `Meadow.Client/Components/Ui/MeadowBusy.cs`
- Create: `Meadow.Client/Components/Ui/MeadowDialogLock.cs`
- Create: `Meadow.Client/Components/Ui/MeadowButtonStyle.cs` (Enums `MeadowButtonVariant`, `MeadowButtonSize`, Klasse `MeadowButtonClasses`)
- Create: `Meadow.Client/Components/Ui/MeadowBusyButtonBase.cs`
- Create: `Meadow.Client/Components/Ui/MeadowButton.razor`
- Create: `Meadow.Client/Components/Ui/MeadowBusyScope.razor`
- Modify: `Meadow.Client/Components/Ui/MeadowIconButton.razor` (ganze Datei)
- Modify: `Meadow.Client/Components/Ui/MeadowDialog.razor`
- Modify: `Meadow.Client/wwwroot/css/meadow-components.css:2194-2211` (`.mw-tiny-btn`-Block) und neuer Block direkt dahinter
- Modify: `Meadow.Client/Components/Cows/Dialogs/Add_Planned_Claw_Treatment_Dialog.razor:47-55` (Pilot)
- Test: `Meadow.Data.Tests/Ui/MeadowBusyTests.cs`, `Meadow.Data.Tests/Ui/MeadowDialogLockTests.cs`, `Meadow.Data.Tests/Ui/MeadowButtonClassesTests.cs`

**Interfaces:**
- Consumes: nichts.
- Produces (für Task 2–4):
  - `<MeadowButton Variant="MeadowButtonVariant.X" Size="MeadowButtonSize.Y" Icon="MeadowIconName?" IconSize="int" Disabled="bool" ShowSpinner="bool" Title="string?" Class="string?" OnClick="EventCallback">Beschriftung</MeadowButton>`
    - `MeadowButtonVariant`: `Default`, `Primary`, `Ghost`, `Plain`, `Danger`, `Warning`, `Success`
    - `MeadowButtonSize`: `Normal`, `Wide`, `Small`, `Block`
  - `<MeadowIconButton … ShowSpinner="bool" />` – alle bisherigen Parameter bleiben (`Icon`, `Title`, `Danger`, `Disabled`, `Size`, `Class`, `OnClick`).
  - `<MeadowBusyScope>…</MeadowBusyScope>` – gemeinsamer Wartezustand für alle Meadow-Buttons darin.
  - `MeadowDialog` sperrt sich selbst; Dialoge müssen dafür nichts tun außer `MeadowButton`/`MeadowIconButton` zu verwenden.

- [ ] **Step 1: Failing tests für MeadowBusy schreiben**

`Meadow.Data.Tests/Ui/MeadowBusyTests.cs`:

```csharp
using Meadow.Client.Components.Ui;

namespace Meadow.Data.Tests.Ui;

/// <summary>
/// Der Wartezustand hinter MeadowButton und MeadowIconButton.
///
/// Der Fehler, gegen den er gebaut ist: ein zweiter Klick waehrend einer
/// langsamen API-Antwort legte denselben Datensatz zweimal an. Die Tests
/// halten fest, dass der zweite Klick verworfen wird und dass der Zustand
/// in JEDEM Fall wieder freigegeben wird - sonst bliebe ein Dialog nach
/// einem Fehler fuer immer gesperrt.
/// </summary>
public class MeadowBusyTests
{
    [Fact]
    public async Task A_second_run_while_the_first_is_pending_is_dropped()
    {
        var busy = new MeadowBusy();
        var gate = new TaskCompletionSource();
        var calls = 0;

        var first = busy.RunAsync(async () => { calls++; await gate.Task; });
        var second = await busy.RunAsync(() => { calls++; return Task.CompletedTask; });

        Assert.False(second);
        Assert.Equal(1, calls);

        gate.SetResult();
        Assert.True(await first);
    }

    [Fact]
    public async Task IsBusy_and_owner_are_set_while_running_and_cleared_afterwards()
    {
        var busy = new MeadowBusy();
        var gate = new TaskCompletionSource();
        var owner = new object();
        bool busyInside = false;
        object? ownerInside = null;

        var run = busy.RunAsync(async () =>
        {
            busyInside = busy.IsBusy;
            ownerInside = busy.Owner;
            await gate.Task;
        }, owner);

        Assert.True(busyInside);
        Assert.Same(owner, ownerInside);
        Assert.True(busy.IsBusy);

        gate.SetResult();
        await run;

        Assert.False(busy.IsBusy);
        Assert.Null(busy.Owner);
    }

    [Fact]
    public async Task An_async_failure_releases_the_state_and_reaches_the_caller()
    {
        var busy = new MeadowBusy();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => busy.RunAsync(async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("API weg");
        }));

        Assert.Equal("API weg", ex.Message);
        Assert.False(busy.IsBusy);
        Assert.Null(busy.Owner);
    }

    [Fact]
    public async Task A_synchronous_failure_releases_the_state_and_reaches_the_caller()
    {
        var busy = new MeadowBusy();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => busy.RunAsync(() => throw new InvalidOperationException()));

        Assert.False(busy.IsBusy);
    }

    [Fact]
    public async Task An_async_action_raises_changed_once_at_start_and_once_at_the_end()
    {
        var busy = new MeadowBusy();
        var seen = new List<bool>();
        busy.Changed += () => seen.Add(busy.IsBusy);

        await busy.RunAsync(async () => await Task.Yield());

        Assert.Equal(new[] { true, false }, seen);
    }

    [Fact]
    public async Task A_synchronously_completing_action_raises_no_changed()
    {
        // Lokale Aktionen wie "Tier entfernen" im Dialog: kein Neurendern, kein Flackern.
        var busy = new MeadowBusy();
        var raised = 0;
        busy.Changed += () => raised++;

        var ran = await busy.RunAsync(() => Task.CompletedTask);

        Assert.True(ran);
        Assert.Equal(0, raised);
        Assert.False(busy.IsBusy);
    }

    [Fact]
    public async Task A_null_task_counts_as_done()
    {
        var busy = new MeadowBusy();

        Assert.True(await busy.RunAsync(() => null!));
        Assert.False(busy.IsBusy);
    }

    [Fact]
    public async Task After_the_end_a_new_run_is_accepted()
    {
        var busy = new MeadowBusy();
        await busy.RunAsync(async () => await Task.Yield());

        var calls = 0;
        Assert.True(await busy.RunAsync(() => { calls++; return Task.CompletedTask; }));
        Assert.Equal(1, calls);
    }
}
```

- [ ] **Step 2: MeadowBusy-Tests ausführen, müssen scheitern**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~Meadow.Data.Tests.Ui.MeadowBusyTests"`
Expected: Build-Fehler CS0246 „MeadowBusy“ nicht gefunden.

- [ ] **Step 3: MeadowBusy implementieren**

`Meadow.Client/Components/Ui/MeadowBusy.cs`:

```csharp
namespace Meadow.Client.Components.Ui;

/// <summary>
/// "Hier laeuft gerade eine Aktion" - der Zustand hinter MeadowButton und
/// MeadowIconButton. Ein Dialog (MeadowDialog) oder eine Gruppe
/// (MeadowBusyScope) teilt EINE Instanz mit allen Buttons darunter; ohne
/// beides hat jeder Button seine eigene.
///
/// Gebaut gegen den Doppelklick bei langsamer API: waehrend die erste Aktion
/// laeuft, wird jede weitere verworfen, nicht eingereiht.
/// </summary>
public sealed class MeadowBusy
{
    public bool IsBusy { get; private set; }

    /// <summary>Wer die laufende Aktion ausgeloest hat - der Button, der den Spinner zeigt.</summary>
    public object? Owner { get; private set; }

    /// <summary>
    /// Feuert beim Start und beim Ende einer Aktion, die nicht synchron fertig
    /// wird. Eine synchron fertige Aktion (lokales Umschalten, Zeile entfernen)
    /// feuert gar nicht - sonst flackerte jeder Klick einmal durch den
    /// gesperrten Zustand.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Fuehrt <paramref name="action"/> aus, sofern nicht schon eine Aktion
    /// laeuft. <c>false</c> heisst: verworfen, <paramref name="action"/> wurde
    /// NICHT aufgerufen.
    ///
    /// Der Zustand wird in jedem Fall zurueckgesetzt - auch wenn die Aktion
    /// wirft. Die Ausnahme kommt danach unveraendert beim Aufrufer an.
    /// </summary>
    public async Task<bool> RunAsync(Func<Task> action, object? owner = null)
    {
        if (IsBusy)
        {
            return false;
        }

        // VOR dem Aufruf setzen: der synchrone Teil der Aktion laeuft schon
        // als "busy", und ein Render, der an ihrem ersten await passiert,
        // zeigt den Button bereits gesperrt.
        IsBusy = true;
        Owner = owner;

        Task running;
        try
        {
            running = action() ?? Task.CompletedTask;
        }
        catch
        {
            Reset();
            throw;
        }

        if (running.IsCompleted)
        {
            Reset();
            await running;
            return true;
        }

        Changed?.Invoke();
        try
        {
            await running;
        }
        finally
        {
            Reset();
            Changed?.Invoke();
        }

        return true;
    }

    private void Reset()
    {
        IsBusy = false;
        Owner = null;
    }
}
```

- [ ] **Step 4: MeadowBusy-Tests ausführen, müssen bestehen**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~Meadow.Data.Tests.Ui.MeadowBusyTests"`
Expected: 8 bestanden.

- [ ] **Step 5: Failing tests für MeadowDialogLock und MeadowButtonClasses**

`Meadow.Data.Tests/Ui/MeadowDialogLockTests.cs`:

```csharp
using System.Reflection;
using Meadow.Client.Components.Ui;
using MudBlazor;

namespace Meadow.Data.Tests.Ui;

/// <summary>
/// Waehrend ein Dialog speichert, darf ihn weder Escape noch ein Klick daneben
/// schliessen. Die Sperre baut NEUE Optionen: MeadowDialogLauncher.AddOptions
/// ist eine statische Instanz aller Hinzufuegen-Dialoge - ein Setzen in sie
/// hinein machte jeden spaeteren Dialog unschliessbar.
/// </summary>
public class MeadowDialogLockTests
{
    private static readonly string[] Locked =
        [nameof(DialogOptions.BackdropClick), nameof(DialogOptions.CloseOnEscapeKey)];

    private static DialogOptions Filled() => new()
    {
        BackdropClick = true,
        CloseOnEscapeKey = true,
        CloseButton = true,
        FullScreen = true,
        FullWidth = true,
        MaxWidth = MaxWidth.Medium,
        NoHeader = true,
        Position = DialogPosition.TopCenter,
        BackgroundClass = "mw-test"
    };

    private static IEnumerable<PropertyInfo> Properties()
        => typeof(DialogOptions).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.CanRead && p.CanWrite);

    [Fact]
    public void The_test_data_sets_every_property()
    {
        // Schlaegt fehl, sobald MudBlazor eine Eigenschaft dazubekommt: dann
        // muss Filled() sie setzen und Lock sie kopieren.
        var filled = Filled();
        Assert.All(Properties(), p => Assert.NotNull(p.GetValue(filled)));
    }

    [Fact]
    public void Lock_switches_off_escape_and_backdrop()
    {
        var locked = MeadowDialogLock.Lock(Filled());

        Assert.False(locked.BackdropClick);
        Assert.False(locked.CloseOnEscapeKey);
    }

    [Fact]
    public void Lock_keeps_every_other_option()
    {
        var original = Filled();
        var locked = MeadowDialogLock.Lock(original);

        foreach (var p in Properties().Where(p => !Locked.Contains(p.Name)))
        {
            Assert.Equal(p.GetValue(original), p.GetValue(locked));
        }
    }

    [Fact]
    public void Lock_does_not_touch_the_input()
    {
        var original = Filled();
        var locked = MeadowDialogLock.Lock(original);

        Assert.NotSame(original, locked);
        Assert.True(original.BackdropClick);
        Assert.True(original.CloseOnEscapeKey);
    }

    [Fact]
    public void Lock_of_null_gives_locked_defaults()
    {
        var locked = MeadowDialogLock.Lock(null);

        Assert.False(locked.BackdropClick);
        Assert.False(locked.CloseOnEscapeKey);
        Assert.Null(locked.MaxWidth);
    }
}
```

`Meadow.Data.Tests/Ui/MeadowButtonClassesTests.cs`:

```csharp
using Meadow.Client.Components.Ui;

namespace Meadow.Data.Tests.Ui;

public class MeadowButtonClassesTests
{
    [Theory]
    [InlineData(MeadowButtonVariant.Default, MeadowButtonSize.Normal, null, false, "mw-btn")]
    [InlineData(MeadowButtonVariant.Primary, MeadowButtonSize.Wide, null, false, "mw-btn mw-btn--primary mw-btn--wide")]
    [InlineData(MeadowButtonVariant.Plain, MeadowButtonSize.Wide, null, false, "mw-btn mw-btn--plain mw-btn--wide")]
    [InlineData(MeadowButtonVariant.Ghost, MeadowButtonSize.Small, null, false, "mw-btn mw-btn--ghost mw-btn--sm")]
    [InlineData(MeadowButtonVariant.Danger, MeadowButtonSize.Small, null, false, "mw-btn mw-btn--danger mw-btn--sm")]
    [InlineData(MeadowButtonVariant.Warning, MeadowButtonSize.Block, null, false, "mw-btn mw-btn--warning mw-btn--block")]
    [InlineData(MeadowButtonVariant.Success, MeadowButtonSize.Normal, "mw-btn--spaced", false, "mw-btn mw-btn--success mw-btn--spaced")]
    [InlineData(MeadowButtonVariant.Primary, MeadowButtonSize.Normal, null, true, "mw-btn mw-btn--primary is-busy")]
    public void For_builds_the_class_list(
        MeadowButtonVariant variant, MeadowButtonSize size, string? extra, bool busy, string expected)
        => Assert.Equal(expected, MeadowButtonClasses.For(variant, size, extra, busy));

    [Fact]
    public void Join_drops_empty_parts()
        => Assert.Equal("a b", MeadowButtonClasses.Join("a", null, "", "  ", "b"));
}
```

- [ ] **Step 6: Lock- und Klassen-Tests ausführen, müssen scheitern**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~Meadow.Data.Tests.Ui"`
Expected: Build-Fehler, `MeadowDialogLock`/`MeadowButtonClasses`/`MeadowButtonVariant` nicht gefunden.

- [ ] **Step 7: MeadowDialogLock und MeadowButtonStyle implementieren**

`Meadow.Client/Components/Ui/MeadowDialogLock.cs`:

```csharp
using MudBlazor;

namespace Meadow.Client.Components.Ui;

/// <summary>
/// Die Dialog-Optionen, solange ein Dialog speichert: Escape und der Klick
/// neben den Dialog schliessen ihn nicht.
///
/// Noetig, weil MudDialogProvider (MainLayout: CloseOnEscapeKey, BackdropClick)
/// Escape global abfaengt und den Dialog abbricht, BEVOR MeadowDialog.OnKeyDown
/// gefragt wird.
///
/// Immer eine NEUE Instanz: MeadowDialogLauncher.AddOptions ist statisch und
/// wird von allen Hinzufuegen-Dialogen geteilt. DialogOptions ist in
/// MudBlazor 7.15 eine Klasse mit setzbaren Eigenschaften, kein Record - ein
/// "with" gibt es nicht, also wird jede Eigenschaft einzeln kopiert
/// (MeadowDialogLockTests faellt auf, wenn eine dazukommt).
/// </summary>
public static class MeadowDialogLock
{
    public static DialogOptions Lock(DialogOptions? current) => new()
    {
        BackdropClick = false,
        CloseOnEscapeKey = false,
        BackgroundClass = current?.BackgroundClass,
        CloseButton = current?.CloseButton,
        FullScreen = current?.FullScreen,
        FullWidth = current?.FullWidth,
        MaxWidth = current?.MaxWidth,
        NoHeader = current?.NoHeader,
        Position = current?.Position
    };
}
```

`Meadow.Client/Components/Ui/MeadowButtonStyle.cs`:

```csharp
namespace Meadow.Client.Components.Ui;

/// <summary>Die Farbvarianten von .mw-btn (st.primaryBtn / ghostBtn / …).</summary>
public enum MeadowButtonVariant
{
    /// <summary>Nur .mw-btn, ohne Variante.</summary>
    Default,
    Primary,
    Ghost,
    Plain,
    Danger,
    Warning,
    Success
}

/// <summary>Die Groessen von .mw-btn.</summary>
public enum MeadowButtonSize
{
    Normal,
    /// <summary>.mw-btn--wide - die Dialog-Fuesse.</summary>
    Wide,
    /// <summary>.mw-btn--sm - Tabellenzeilen und Mobilkarten.</summary>
    Small,
    /// <summary>.mw-btn--block - volle Breite.</summary>
    Block
}

public static class MeadowButtonClasses
{
    public static string For(MeadowButtonVariant variant, MeadowButtonSize size, string? extra, bool busy)
        => Join(
            "mw-btn",
            variant switch
            {
                MeadowButtonVariant.Primary => "mw-btn--primary",
                MeadowButtonVariant.Ghost => "mw-btn--ghost",
                MeadowButtonVariant.Plain => "mw-btn--plain",
                MeadowButtonVariant.Danger => "mw-btn--danger",
                MeadowButtonVariant.Warning => "mw-btn--warning",
                MeadowButtonVariant.Success => "mw-btn--success",
                _ => null
            },
            size switch
            {
                MeadowButtonSize.Wide => "mw-btn--wide",
                MeadowButtonSize.Small => "mw-btn--sm",
                MeadowButtonSize.Block => "mw-btn--block",
                _ => null
            },
            extra,
            busy ? "is-busy" : null);

    /// <summary>Klassen mit genau einem Leerzeichen dazwischen; leere Teile fallen weg.</summary>
    public static string Join(params string?[] parts)
        => string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
}
```

- [ ] **Step 8: Alle Ui-Tests ausführen, müssen bestehen**

Run: `dotnet test Meadow.Data.Tests --filter "FullyQualifiedName~Meadow.Data.Tests.Ui"`
Expected: alle bestanden (8 + 5 + 9).

- [ ] **Step 9: Logik committen**

```bash
git add Meadow.Client/Components/Ui/MeadowBusy.cs Meadow.Client/Components/Ui/MeadowDialogLock.cs Meadow.Client/Components/Ui/MeadowButtonStyle.cs Meadow.Data.Tests/Ui/
git commit -m "Wartezustand: MeadowBusy, Dialog-Sperre und Button-Klassen"
```

- [ ] **Step 10: Basisklasse, MeadowButton, MeadowIconButton, MeadowBusyScope**

`Meadow.Client/Components/Ui/MeadowBusyButtonBase.cs`:

```csharp
using Microsoft.AspNetCore.Components;

namespace Meadow.Client.Components.Ui;

/// <summary>
/// Was MeadowButton und MeadowIconButton gemeinsam haben: sie warten auf ihren
/// OnClick. Waehrend er laeuft, sind sie gesperrt - und mit ihnen alle Buttons,
/// die dieselbe MeadowBusy teilen (Dialog, MeadowBusyScope).
///
/// OnClick bleibt ein EventCallback und wird hier ge-awaited: die
/// Elternkomponente rendert nach der Aktion wie bisher neu, und an den
/// Aufrufstellen aendert sich nur das Tag.
/// </summary>
public abstract class MeadowBusyButtonBase : ComponentBase, IDisposable
{
    private readonly MeadowBusy _own = new();
    private MeadowBusy? _subscribed;
    private bool _disposed;

    /// <summary>Vom Dialog oder von MeadowBusyScope; ohne beides die eigene Instanz.</summary>
    [CascadingParameter] public MeadowBusy? SharedBusy { get; set; }

    /// <summary>Fachlich gesperrt ("nichts ausgewaehlt") - unabhaengig vom Wartezustand.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>
    /// false fuer reine Dialog-Oeffner: gesperrt, solange ihr Dialog offen ist,
    /// aber ohne Spinner - der drehte sonst hinter dem Backdrop, waehrend der
    /// Nutzer selbst gerade die Arbeit macht.
    /// </summary>
    [Parameter] public bool ShowSpinner { get; set; } = true;

    [Parameter] public EventCallback OnClick { get; set; }

    protected MeadowBusy Busy => SharedBusy ?? _own;

    protected bool IsDisabled => Disabled || Busy.IsBusy;

    protected bool IsSpinning => ShowSpinner && Busy.IsBusy && ReferenceEquals(Busy.Owner, this);

    protected string? AriaBusy => IsSpinning ? "true" : null;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_subscribed, Busy))
        {
            return;
        }

        if (_subscribed is not null)
        {
            _subscribed.Changed -= OnBusyChanged;
        }

        _subscribed = Busy;
        _subscribed.Changed += OnBusyChanged;
    }

    protected Task HandleClick() => Busy.RunAsync(() => OnClick.InvokeAsync(), this);

    // Jeder Button rendert sich selbst neu: MeadowDialog laesst seine Kinder
    // wegen der ShouldRender-Bremse nicht automatisch mitrendern.
    private void OnBusyChanged()
    {
        if (!_disposed)
        {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        if (_subscribed is not null)
        {
            _subscribed.Changed -= OnBusyChanged;
        }
    }
}
```

`Meadow.Client/Components/Ui/MeadowButton.razor`:

```razor
@inherits MeadowBusyButtonBase
@*
    .mw-btn mit Wartezustand: gesperrt, solange OnClick laeuft, nach 300 ms
    Spinner statt Beschriftung. Fuer jeden Button, der die API aufruft -
    und fuer die Abbrechen-Knoepfe daneben, damit sie im selben Dialog
    mitsperren. Reine Oeffner duerfen rohe <button class="mw-btn"> bleiben.
*@
<button type="button" class="@CssClass" title="@Title" disabled="@IsDisabled"
        aria-busy="@AriaBusy" @onclick="HandleClick">
    <span class="mw-busy__content">
        @if (Icon is { } icon)
        {
            <MeadowIcon Name="icon" Size="@IconSize" />
        }
        @ChildContent
    </span>
    @if (IsSpinning)
    {
        <span class="mw-busy__ring" aria-hidden="true"></span>
    }
</button>

@code {
    [Parameter] public MeadowButtonVariant Variant { get; set; } = MeadowButtonVariant.Default;
    [Parameter] public MeadowButtonSize Size { get; set; } = MeadowButtonSize.Normal;
    [Parameter] public MeadowIconName? Icon { get; set; }
    [Parameter] public int IconSize { get; set; } = 20;
    [Parameter] public string? Title { get; set; }
    [Parameter] public string? Class { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string CssClass => MeadowButtonClasses.For(Variant, Size, Class, IsSpinning);
}
```

`Meadow.Client/Components/Ui/MeadowIconButton.razor` (ganze Datei ersetzen; Parameter `Disabled` und `OnClick` kommen jetzt aus der Basisklasse, die Aufrufstellen bleiben gültig):

```razor
@inherits MeadowBusyButtonBase
@* st.tinyBtn / st.tinyBtnDanger — die Icon-Aktionen in Tabellenzeilen.
   Wartet auf OnClick (MeadowBusyButtonBase): gesperrt, solange er laeuft,
   nach 300 ms Spinner statt Icon. Reine Oeffner setzen ShowSpinner="false". *@
<button type="button" class="@CssClass" title="@Title" aria-label="@Title"
        disabled="@IsDisabled" aria-busy="@AriaBusy" @onclick="HandleClick">
    <span class="mw-busy__content"><MeadowIcon Name="Icon" Size="@Size" /></span>
    @if (IsSpinning)
    {
        <span class="mw-busy__ring" aria-hidden="true"></span>
    }
</button>

@code {
    [Parameter, EditorRequired] public MeadowIconName Icon { get; set; }
    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter] public bool Danger { get; set; }
    [Parameter] public int Size { get; set; } = 15;
    [Parameter] public string? Class { get; set; }

    private string CssClass => MeadowButtonClasses.Join(
        "mw-tiny-btn",
        Danger ? "mw-tiny-btn--danger" : null,
        Class,
        IsSpinning ? "is-busy" : null);
}
```

`Meadow.Client/Components/Ui/MeadowBusyScope.razor`:

```razor
@*
    Ein gemeinsamer Wartezustand fuer eine Gruppe von Buttons AUSSERHALB eines
    Dialogs (im Dialog macht das MeadowDialog selbst). Laeuft die Aktion eines
    Buttons darin, sind alle anderen gesperrt.

    Nur dort einsetzen, wo zwei Aktionen sich wirklich in die Quere kommen:
    die KPI-Tabelle (Hoch/Runter schreibt die Position ALLER KPIs neu) und die
    Verbaende-Tabelle (Sammel- und Einzel-Entfernen). Sonst sperrt nur der
    geklickte Button.
*@
<CascadingValue Value="_busy" IsFixed="true">
    @ChildContent
</CascadingValue>

@code {
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private readonly MeadowBusy _busy = new();
}
```

- [ ] **Step 11: MeadowDialog sperren**

In `Meadow.Client/Components/Ui/MeadowDialog.razor`:

a) Erste Zeile nach dem Kopfkommentar (vor `<MudDialog …>`) einfügen:

```razor
@implements IDisposable
```

b) Den ganzen Block von `<MudDialog Class="@CssClass" ContentClass="mw-dlg-content">` bis `</MudDialog>` ersetzen durch:

```razor
<MudDialog Class="@CssClass" ContentClass="mw-dlg-content">
    <DialogContent>
        @* Ein Wartezustand fuer den ganzen Dialog: jeder MeadowButton und
           MeadowIconButton darin - Fuss UND Inhalt - teilt ihn. Speichert einer,
           sind alle gesperrt. *@
        <CascadingValue Value="_busy" IsFixed="true">
            <div class="mw-dlg-shell" role="dialog" aria-modal="true" aria-labelledby="@_titleId"
                 aria-busy="@(_busy.IsBusy ? "true" : null)"
                 tabindex="-1" @ref="_root" @onkeydown="OnKeyDown">

                @* Nur mobil sichtbar (Bottom-Sheet-Griff) *@
                <div class="mw-sheet-grab" aria-hidden="true"></div>

                <div class="mw-dlg-head">
                    <span class="mw-dlg-title" id="@_titleId">@(TitleContent ?? DefaultTitle)</span>
                    @if (ShowClose)
                    {
                        <button type="button" class="mw-dlg-close" title="Schließen"
                                aria-label="Schließen" disabled="@_busy.IsBusy" @onclick="CloseAsync">
                            <MeadowIcon Name="MeadowIconName.Close" Size="18" />
                        </button>
                    }
                </div>

                @if (Meta is not null)
                {
                    <div class="mw-dlg-meta" inert="@_busy.IsBusy">@Meta</div>
                }

                @* inert: Felder, Picker und Selects sind waehrend des Speicherns
                   nicht bedienbar - auch nicht per Tastatur. *@
                <div class="@BodyCssClass" inert="@_busy.IsBusy">
                    @ChildContent
                </div>

                @if (Footer is not null)
                {
                    <div class="mw-dlg-footer">@Footer</div>
                }
            </div>
        </CascadingValue>
    </DialogContent>
</MudDialog>
```

c) Im `@code`-Block direkt unter `private ElementReference _root;` einfügen:

```csharp
    private readonly MeadowBusy _busy = new();

    /// <summary>
    /// Die Optionen von vor dem Speichern. Waehrend _busy laeuft, stehen in der
    /// Instanz die gesperrten (MeadowDialogLock) - danach kommen diese zurueck.
    /// </summary>
    private DialogOptions? _unlockedOptions;

    private bool _focusAfterRender;
    private bool _disposed;

    protected override void OnInitialized() => _busy.Changed += OnBusyChanged;

    /// <summary>
    /// Start und Ende einer Aktion: Optionen sperren bzw. zurueckgeben und die
    /// ShouldRender-Bremse fuer genau diesen einen Render loesen (inert, X,
    /// aria-busy). Der Render zeichnet auch @ChildContent neu; das ist hier
    /// unschaedlich, weil der Klick auf den Button das Feld vorher verlassen
    /// hat und sein change schon gebunden ist.
    ///
    /// Nach einem erfolgreichen Speichern ist der Dialog meist schon zu, bevor
    /// das Ende hier ankommt - dann passiert nichts mehr.
    /// </summary>
    private void OnBusyChanged()
    {
        if (_disposed)
        {
            return;
        }

        if (_busy.IsBusy)
        {
            if (Instance is not null)
            {
                _unlockedOptions = Instance.Options;
                Instance.SetOptions(MeadowDialogLock.Lock(_unlockedOptions));
            }
        }
        else
        {
            if (Instance is not null && _unlockedOptions is not null)
            {
                Instance.SetOptions(_unlockedOptions);
            }

            _unlockedOptions = null;

            // inert und disabled haben dem geklickten Element den Fokus
            // genommen. Ohne Fokus im Dialog erreicht Escape OnKeyDown nicht.
            _focusAfterRender = true;
        }

        _renderRequested = true;
        StateHasChanged();
    }

    public void Dispose()
    {
        _disposed = true;
        _busy.Changed -= OnBusyChanged;
    }
```

d) `OnAfterRenderAsync` ersetzen durch:

```csharp
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender && !_focusAfterRender)
        {
            return;
        }

        _focusAfterRender = false;

        // MudDialog brachte DefaultFocus mit; das ersetzt der
        // tabindex="-1"-Wurzelknoten. Nach einer Aktion kommt der Fokus
        // hierher zurueck.
        try
        {
            await _root.FocusAsync();
        }
        catch (Exception)
        {
            // Element schon weg (Dialog sofort geschlossen) - unkritisch.
        }
    }
```

e) In `OnKeyDown` die erste Abfrage ersetzen:

```csharp
        if (e.Key != "Escape" || _busy.IsBusy)
        {
            return;
        }
```

f) In `CloseAsync` als erste Anweisung einfügen:

```csharp
        if (_busy.IsBusy)
        {
            return;
        }
```

- [ ] **Step 12: CSS**

In `Meadow.Client/wwwroot/css/meadow-components.css` den bestehenden Hover-Block der `.mw-tiny-btn` (direkt nach `.mw-tiny-btn--danger { … }`)

```css
@media (hover: hover) {
  .mw-tiny-btn:hover { filter: brightness(.95); }
}
```

ersetzen durch:

```css
.mw-tiny-btn:disabled { opacity: .45; cursor: default; }
@media (hover: hover) {
  .mw-tiny-btn:not(:disabled):hover { filter: brightness(.95); }
}

/* ── Wartezustand (MeadowButton, MeadowIconButton) ──────────────
   Der Button ist ab dem Klick gesperrt; sichtbar wird der Ring erst
   nach 300 ms. Eine schnelle API zeigt also nichts - dieselbe Haltung
   wie der verzoegerte Splash-Ring in meadow-base.css: ein Aufblitzen
   liest sich als Fehler.

   Der Inhalt bleibt im Fluss und wird nur unsichtbar, damit der
   Button seine Breite behaelt. Der ausloesende Button behaelt seine
   Farbe (er arbeitet, er ist nicht "nicht verfuegbar"); die
   mitgesperrten Nachbarn sehen aus wie jeder disabled-Button.

   Bewegung reduzieren: die globale Regel in meadow-tokens.css haelt
   die Drehung an, der Ring steht dann still. Die Verzoegerung bleibt,
   weil jene Regel animation-delay nicht anfasst. */
.mw-busy__content {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: inherit;
}
.is-busy { position: relative; cursor: progress; }
.is-busy > .mw-busy__content { animation: mwBusyHide 0s linear .3s forwards; }
.mw-busy__ring {
  position: absolute;
  inset: 0;
  margin: auto;
  width: 16px;
  height: 16px;
  border: 2px solid currentColor;
  border-right-color: transparent;
  border-radius: 50%;
  opacity: 0;
  animation: mwBusyShow 0s linear .3s forwards, mwBusySpin .7s linear .3s infinite;
}
.mw-tiny-btn .mw-busy__ring { width: 14px; height: 14px; }
.mw-btn.is-busy:disabled,
.mw-tiny-btn.is-busy:disabled { opacity: 1; cursor: progress; }

@keyframes mwBusyHide { to { visibility: hidden; } }
@keyframes mwBusyShow { to { opacity: 1; } }
@keyframes mwBusySpin { to { transform: rotate(360deg); } }
```

- [ ] **Step 13: Pilot – Add_Planned_Claw_Treatment_Dialog**

In `Meadow.Client/Components/Cows/Dialogs/Add_Planned_Claw_Treatment_Dialog.razor` den `<Footer>`-Block ersetzen durch:

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide" OnClick="Save">
            Planen
        </MeadowButton>
    </Footer>
```

- [ ] **Step 14: Build und alle Tests**

Run: `dotnet build Meadow.sln` – Expected: 0 Fehler, keine neuen Warnungen in den geänderten Dateien.
Run: `dotnet test Meadow.Data.Tests` – Expected: alles grün.
Ist `bin/` gesperrt (MSB3021/MSB3027): `dotnet build Meadow.Api -o "<scratch>/app"`.

- [ ] **Step 15: Komponenten und Pilot committen**

```bash
git add Meadow.Client/Components/Ui/ Meadow.Client/wwwroot/css/meadow-components.css Meadow.Client/Components/Cows/Dialogs/Add_Planned_Claw_Treatment_Dialog.razor
git commit -m "Wartezustand: MeadowButton, Dialog-Sperre und Spinner; Pilot Klauen-Planung"
```

- [ ] **Step 16: Im Browser verifizieren**

1. Dev-DB: `docker ps` – läuft `4cows-dev-db` nicht: `docker compose -f docker-compose.dev.yml up -d`.
2. Freien Port wählen (nicht 5107), z. B. 5191: `netstat -ano | findstr :5191` muss leer sein.
3. Bauen und starten (Binary, nicht `dotnet run`):
   `dotnet build Meadow.Api -o "<scratch>/app"`, dann aus `<scratch>/app`:
   `ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5191 ./Meadow.Api.exe` (im Hintergrund, PID merken).
4. `http://localhost:5191/app` öffnen, zu „Geplante Klauenbehandlungen“, Dialog „Planen“ öffnen, Halsbandnummer einer vorhandenen Kuh und eine Beschreibung eintragen.
5. Schreibrequests verzögern und zählen (Browser-Konsole bzw. `javascript_tool`):

```js
window.__origFetch ??= window.fetch;
window.__writes = 0; window.__delayMs = 3000; window.__fail = false;
window.fetch = async (input, init) => {
  const method = (init?.method ?? (input instanceof Request ? input.method : 'GET')).toUpperCase();
  if (method !== 'GET') {
    window.__writes++;
    await new Promise(r => setTimeout(r, window.__delayMs));
    if (window.__fail) {
      return new Response('{"title":"Test"}', { status: 500, headers: { 'Content-Type': 'application/problem+json' } });
    }
  }
  return window.__origFetch(input, init);
};
```

6. Doppelklick auf „Planen“. Prüfen:
   - `window.__writes` ist **1** (nicht 2).
   - Während der 3 s: Ring im Planen-Button sichtbar (ab ~300 ms), Abbrechen und X gesperrt, Felder nicht anklickbar, Escape und Klick neben den Dialog schließen ihn nicht.
   - Danach schließt der Dialog, Snackbar „Behandlung geplant.“.
7. Fehlerfall: `window.__fail = true; window.__writes = 0;`, Dialog erneut öffnen, Planen klicken. Erwartet: nach 3 s Snackbar „Speichern fehlgeschlagen!“ (eine 500 ist eine Serverantwort und geht nicht in die Outbox – nur ein Netzabbruch täte das). Der Dialog bleibt offen, Felder und Buttons sind wieder bedienbar, Escape schließt ihn.
8. Ein eingetipptes Beschreibungsfeld bleibt nach Fehler/Busy-Wechsel unverändert.
9. Eigene Instanz beenden (nur die eigene PID).

---

### Task 2: Dialoge migrieren

**Files:** (alle unter `Meadow.Client/Components/`)
- Modify: `Cows/Dialogs/Add_Calf_Dialog.razor:22-29`, `Cows/Dialogs/Assign_EarTag_Dialog.razor:23-30`, `Cows/Dialogs/Add_Cow_Treatment_Dialog.razor:91-98`, `Cows/Dialogs/BaseData/EditClawFindingDialog.razor:26-33`, `Cows/Dialogs/BaseData/EditMedicineDialog.razor:96-103`, `Cows/Dialogs/BaseData/EditTreatmentReasonDialog.razor:25-32`, `Cows/Dialogs/BaseData/EditWhereHowDialog.razor:28-35` (Footer A)
- Modify: `Cows/Dialogs/Add_Claw_Treatment_Dialog.razor:58-65` (Footer B)
- Modify: `Cows/Dialogs/Add_Planned_Cow_Treatment_Dialog.razor:91-98` (Footer C)
- Modify: `Cows/Dialogs/Edit_Cow_Treatment_Dialog.razor:78-85` (Footer D)
- Modify: `Cows/Dialogs/BaseData/MergeClawFindingDialog.razor:40-48`, `MergeMedicineDialog.razor:54-62`, `MergeWhereHowDialog.razor:54-62` (Footer E)
- Modify: `Cows/Dialogs/UdderDialog.razor:22-33` (Footer F)
- Modify: `Cows/Dialogs/KPIDialog.razor:217-233` (Footer G)
- Modify: `Cows/Dialogs/Bulk_Planned_Claw_Treatment_Dialog.razor:52-61, 73, 123, 149` (Footer H, `_saving` raus)
- Modify: `Ui/MeadowMedicationRows.razor:103-105` (Euter-Öffner)

**Interfaces:**
- Consumes (Task 1): `MeadowButton` mit `Variant`, `Size`, `Disabled`, `OnClick`; `MeadowIconButton.ShowSpinner`; `MeadowDialog` sperrt selbst.
- Produces: nichts Neues.

Die Zeilennummern beziehen sich auf Commit df558cd; vor dem Ersetzen den `<Footer>`-Block der Datei ansehen.

- [ ] **Step 1: Footer A (Abbrechen + „Speichern“)** – in den sieben Dateien der ersten Zeile den `<Footer>`-Block ersetzen durch:

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide" OnClick="Save">
            Speichern
        </MeadowButton>
    </Footer>
```

- [ ] **Step 2: Footer B** – `Add_Claw_Treatment_Dialog.razor`:

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide" OnClick="Save">
            @(IsEdit ? "Änderungen speichern" : "Speichern")
        </MeadowButton>
    </Footer>
```

- [ ] **Step 3: Footer C** – `Add_Planned_Cow_Treatment_Dialog.razor`:

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide" OnClick="Save">
            Planen
        </MeadowButton>
    </Footer>
```

- [ ] **Step 4: Footer D** – `Edit_Cow_Treatment_Dialog.razor`:

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide" OnClick="Save">
            Änderungen speichern
        </MeadowButton>
    </Footer>
```

- [ ] **Step 5: Footer E** – die drei `Merge*Dialog.razor`:

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide"
                      Disabled="@(_target is null)" OnClick="Merge">
            Zusammenführen
        </MeadowButton>
    </Footer>
```

- [ ] **Step 6: Footer F** – `UdderDialog.razor` (Kommentar bleibt):

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        @* Gesperrt statt Fehlermeldung nach dem Klick - der Hinweis darueber
           sagt, warum. Save prueft trotzdem noch: disabled ist Anzeige,
           keine Zusicherung. *@
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide"
                      Disabled="@(!HasAnyQuarter)" OnClick="Save">
            Speichern
        </MeadowButton>
    </Footer>
```

- [ ] **Step 7: Footer G** – `KPIDialog.razor` (der Knopf „Skript prüfen“ oben im Dialog bleibt unverändert):

```razor
    <Footer>
        @if (ShowTemplates)
        {
            <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="TryCancelAsync">
                Abbrechen
            </MeadowButton>
        }
        else
        {
            <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="TryCancelAsync">
                Abbrechen
            </MeadowButton>
            <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide" OnClick="SaveKPI">
                Speichern
            </MeadowButton>
        }
    </Footer>
```

- [ ] **Step 8: Footer H** – `Bulk_Planned_Claw_Treatment_Dialog.razor`: `<Footer>` ersetzen durch

```razor
    <Footer>
        <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Wide" OnClick="Cancel">
            Abbrechen
        </MeadowButton>
        <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Wide"
                      Disabled="@(_selection.Count == 0)" OnClick="Save">
            @($"{_selection.Count} planen")
        </MeadowButton>
    </Footer>
```

und im `@code` die drei Zeilen `private bool _saving;`, `_saving = true;` (vor `var created = 0;`) und `_saving = false;` (nach der `foreach`-Schleife) löschen.

- [ ] **Step 9: Euter-Öffner** – `Ui/MeadowMedicationRows.razor:103-105`:

```razor
                        <MeadowIconButton Icon="MeadowIconName.Cow" Title="@UdderButtonTitle(entry)"
                                          Danger="@(!UdderService.HasAnyQuarter(entry.UdderId))"
                                          Size="16" ShowSpinner="false"
                                          OnClick="() => OpenUdderDialog(entry)" />
```

- [ ] **Step 10: Kontrolle, dass kein schreibender roher Button übrig ist**

Run: `grep -n "<button" Meadow.Client/Components/Cows/Dialogs/*.razor Meadow.Client/Components/Cows/Dialogs/BaseData/*.razor`
Expected: nur noch `GenericDialog.razor`, `CancelTreatmentPlanDialog.razor`, `Show_*`-Dialoge, `Chart*Dialog.razor`, `DatabaseInfoDialog.razor` sowie in `KPIDialog.razor` „Skript prüfen“, „Zum Formular/Expertenmodus“ und Vorlagen-Buttons – keine Footer-Speichern-Buttons der oben genannten Dateien.

- [ ] **Step 11: Build und Tests**

Run: `dotnet build Meadow.sln` – Expected: 0 Fehler.
Run: `dotnet test Meadow.Data.Tests` – Expected: grün.

- [ ] **Step 12: Commit**

```bash
git add Meadow.Client/Components/Cows/Dialogs Meadow.Client/Components/Ui/MeadowMedicationRows.razor
git commit -m "Wartezustand: alle Speichern-Dialoge sperren waehrend des Speicherns"
```

- [ ] **Step 13: Im Browser verifizieren** (Start und `fetch`-Patch wie in Task 1, Step 16)
  - „Kuh Behandlung hinzufügen“ (Add_Cow_Treatment_Dialog): Doppelklick auf Speichern → `__writes` zählt nur die Schreibrequests EINES Speicherns (bei unbekanntem Grund/Wie-Wo mehrere POSTs nacheinander, aber kein zweiter Durchlauf); Dialog gesperrt bis zum Ende.
  - Stammdaten → Medikamente → „Hinzufügen“ (EditMedicineDialog): Doppelklick auf Speichern, Bestätigung „Anlegen“ bestätigen → in der DB genau ein neues Medikament: `docker exec 4cows-dev-db mariadb -uroot -padmin 4cows_v2 -e "SELECT COUNT(*) FROM Medicine WHERE Medicine_Name='Wartetest'"` (Tabellen-/Spaltennamen vorher mit `SHOW COLUMNS FROM Medicine` prüfen) ergibt 1.
  - Im Behandlungsdialog „Wie / Wo speichern“ (Plus): während des Speicherns ist der ganze Dialog gesperrt; der Euter-Knopf öffnet den Euter-Dialog ohne Spinner.
  - Bulk-Planen: Button „n planen“ zeigt den Ring, Dialog gesperrt; bei 0 Treffern bleibt er gesperrt.

---

### Task 3: Tabellen und Kuh-Seite migrieren

**Files:** (alle unter `Meadow.Client/Components/`)
- Modify: `Pages/Tables/Planned_Claw_Table.razor:112-113, 251-252`
- Modify: `Pages/Tables/Planned_Cow_Table.razor:110-113, 266-267`
- Modify: `Pages/Tables/Remove_Claw_Bandage_Table.razor:36-98, 251-252`
- Modify: `Cows/CowDetail/BandagesPanel.razor:45-46, 108-109`
- Modify: `Cows/CowDetail/PlannedClawPanel.razor:40-41, 94-95`
- Modify: `Cows/CowDetail/PlannedCowPanel.razor:46-47, 113-114`
- Modify: `Cows/CowDetail/TreatmentPlansPanel.razor:77-78, 84-85`

**Interfaces:**
- Consumes (Task 1): `MeadowButton` (`Variant`, `Size`, `OnClick`), `MeadowBusyScope`. Die Trash-Icons (`MeadowIconButton`) sind seit Task 1 automatisch dabei.
- Produces: nichts Neues.

Unverändert bleiben die „Öffnen“-/„Behandlung öffnen“-Buttons und „Gabe erfassen“ (reine Dialog-Öffner).

- [ ] **Step 1: Planned_Claw_Table** – mobil (:112-113) und Desktop (:251-252) jeweils

```razor
<button type="button" class="mw-btn mw-btn--sm mw-btn--primary"
        @onclick="() => Complete(row)">Abschließen</button>
```

ersetzen durch

```razor
<MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
              OnClick="() => Complete(row)">Abschließen</MeadowButton>
```

(Einrückung der Umgebung beibehalten.)

- [ ] **Step 2: Planned_Cow_Table** – mobil :110-113:

```razor
                <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
                              OnClick="() => Complete(row)">Abschließen</MeadowButton>
                <MeadowButton Variant="MeadowButtonVariant.Ghost" Size="MeadowButtonSize.Small"
                              OnClick="() => Remove(row)">Entfernen</MeadowButton>
```

Desktop :266-267:

```razor
                    <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
                                  OnClick="() => Complete(row)">Behandlung abschließen</MeadowButton>
```

- [ ] **Step 3: Remove_Claw_Bandage_Table** – Auswahlleiste (:34-63, beginnt mit dem Kommentar `@* Erscheint erst mit der ersten Auswahl …`) und Tabelle (:65-98, `<MeadowTable …>` bis `</MeadowTable>`) gemeinsam in einen Scope legen. Direkt VOR dem Kommentar in :34 einfügen:

```razor
@* Ein Wartezustand fuer Sammel- und Einzel-Entfernen: solange einer laeuft,
   kann der andere denselben Verband nicht ein zweites Mal entfernen. *@
<MeadowBusyScope>
```

und direkt NACH `</MeadowTable>` (:98) einfügen:

```razor
</MeadowBusyScope>
```

Alles dazwischen um 4 Leerzeichen einrücken. Die Spalten-Templates aus `BuildColumns` rendern innerhalb der Tabelle und hängen damit ebenfalls am Scope.

Darin ersetzen – Sammel-Entfernen (:59-60):

```razor
            <MeadowButton Variant="MeadowButtonVariant.Danger" Size="MeadowButtonSize.Small"
                          OnClick="RemoveSelected">Verbände entfernen</MeadowButton>
```

mobil (:93-94) und Desktop (:251-252, in `BuildColumns`; rendert innerhalb der Tabelle und damit im Scope):

```razor
<MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
              OnClick="() => RemoveBandage(row)">Entfernen</MeadowButton>
```

- [ ] **Step 4: BandagesPanel** – mobil (:45-46) und Desktop (:108-109):

```razor
<MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
              OnClick="() => RemoveBandage(row)">Entfernen</MeadowButton>
```

- [ ] **Step 5: PlannedClawPanel** – mobil (:40-41) und Desktop (:94-95):

```razor
<MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
              OnClick="() => Complete(row)">Abschließen</MeadowButton>
```

- [ ] **Step 6: PlannedCowPanel** – mobil (:46-47):

```razor
                <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
                              OnClick="() => Complete(row)">Abschließen</MeadowButton>
```

Desktop (:113-114):

```razor
                <MeadowButton Variant="MeadowButtonVariant.Primary" Size="MeadowButtonSize.Small"
                              OnClick="() => Complete(row)">Behandlung abschließen</MeadowButton>
```

- [ ] **Step 7: TreatmentPlansPanel** – :77-78:

```razor
                    <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Small"
                                  OnClick="() => Cancel(run)">Abbrechen</MeadowButton>
```

:84-85:

```razor
                    <MeadowButton Variant="MeadowButtonVariant.Plain" Size="MeadowButtonSize.Small"
                                  OnClick="() => Revoke(run)">Abbruch zurücknehmen</MeadowButton>
```

- [ ] **Step 8: Build und Tests**

Run: `dotnet build Meadow.sln` – Expected: 0 Fehler.
Run: `dotnet test Meadow.Data.Tests` – Expected: grün.

- [ ] **Step 9: Commit**

```bash
git add Meadow.Client/Components/Pages/Tables Meadow.Client/Components/Cows/CowDetail
git commit -m "Wartezustand: Zeilenaktionen in Tabellen und auf der Kuh-Seite"
```

- [ ] **Step 10: Im Browser verifizieren** (Start und `fetch`-Patch wie in Task 1, Step 16)
  - Verbände: Einzel-„Entfernen“ bestätigen → Ring im Button; während der 3 s sind Sammel-Entfernen und die anderen Entfernen-Buttons gesperrt; danach frei.
  - Geplante Kuhbehandlungen: Trash-Icon einer Zeile → Ring im Icon, andere Zeilen bleiben klickbar; `__writes` nach Doppelklick 1.
  - Kuh-Seite, Lasche Behandlungspläne: „Abbrechen“ eines Plans → Ring, danach frei.

---

### Task 4: Einstellungen, Transfers, Stammdaten-Seiten

**Files:** (alle unter `Meadow.Client/Components/`)
- Modify: `Pages/Settings.razor:39-45` (Scope um KPI-Tabelle), `:232-234`, `:253-255`, `:561-564` (Öffner)
- Modify: `Pages/Transfers.razor:67-76`
- Modify: `Cows/BaseData/BaseDataClawFinding.razor:116-120`, `BaseDataClawTreatment.razor:73-74`, `BaseDataCow.razor:139-140`, `BaseDataCowTreatment.razor:95-96`, `BaseDataMedicine.razor:145-149`, `BaseDataTreatmentReason.razor:117-118`, `BaseDataWhereHow.razor:125-129` (Öffner `ShowSpinner="false"`)

**Interfaces:**
- Consumes (Task 1): `MeadowButton`, `MeadowBusyScope`, `MeadowIconButton.ShowSpinner`. Trash-, „Verlassen“-, Hoch/Runter-Icons sind seit Task 1 automatisch dabei.
- Produces: nichts Neues.

Unverändert bleiben: Sync-Button in `BaseDataCow` (`_isRefreshing`), Push an/aus in `Settings` (`_pushBusy`), „KPI hinzufügen“ und alle „Hinzufügen“-Buttons (Öffner), Snackbar-„Rückgängig“.

- [ ] **Step 1: Settings – KPI-Tabelle in einen Scope** (:39-45):

```razor
    @* Ein Wartezustand fuer alle Zeilenaktionen der KPI-Liste: Hoch/Runter
       schreibt die Position ALLER KPIs neu, jede andere Aktion dazwischen
       verdirbt die Reihenfolge. *@
    <MeadowBusyScope>
        <MeadowTable TItem="KPI" Items="FilteredKpis" Columns="_kpiColumns"
                     RowKey="@(k => k.KPIId)"
                     DefaultSortTitle="Sortierung"
                     ShowMobileCards="false"
                     IsLoading="@(!_kpisLoaded)"
                     PagerLabel="KPIs pro Seite"
                     EmptyText="@KpiEmptyText" />
    </MeadowBusyScope>
```

- [ ] **Step 2: Settings – Öffner-Icons** (:561-564):

```razor
                    <MeadowIconButton Icon="MeadowIconName.Plus" Title="KPI duplizieren"
                                      ShowSpinner="false" OnClick="() => DuplicateKpi(kpi)" />
                    <MeadowIconButton Icon="MeadowIconName.Edit" Title="KPI bearbeiten"
                                      ShowSpinner="false" OnClick="() => OpenKpiDialog(kpi)" />
```

- [ ] **Step 3: Settings – Speichern der Standardwerte** (:232-234):

```razor
            <MeadowButton Variant="MeadowButtonVariant.Primary" OnClick="SaveFallback">
                Speichern
            </MeadowButton>
```

(:253-255):

```razor
            <MeadowButton Variant="MeadowButtonVariant.Primary" OnClick="SaveBandageReminderDays">
                Speichern
            </MeadowButton>
```

- [ ] **Step 4: Transfers** (:67-76):

```razor
                    <div class="mw-transfer__actions">
                        @* Ein Wartezustand je Eintrag: nicht gleichzeitig
                           wiederholen und verwerfen. *@
                        <MeadowBusyScope>
                            <MeadowButton Variant="MeadowButtonVariant.Primary"
                                          OnClick="@(() => WiederholenAsync(entry.Seq))">
                                Erneut versuchen
                            </MeadowButton>
                            <MeadowButton Variant="MeadowButtonVariant.Plain"
                                          OnClick="@(() => VerwerfenAsync(entry.Seq))">
                                Verwerfen
                            </MeadowButton>
                        </MeadowBusyScope>
                    </div>
```

- [ ] **Step 5: Stammdaten – Öffner-Icons bekommen `ShowSpinner="false"`**

`BaseDataClawFinding.razor:116-120`:

```razor
                    <MeadowIconButton Icon="MeadowIconName.Edit" Title="Klauenbefund ändern"
                                      ShowSpinner="false" OnClick="() => OpenEditDialog(row)" />
                    <MeadowIconButton Icon="MeadowIconName.ArrowRight"
                                      Title="Mit einem anderen Klauenbefund zusammenführen"
                                      ShowSpinner="false" OnClick="() => OpenMergeDialog(row)" />
```

`BaseDataClawTreatment.razor:73-74`:

```razor
                    <MeadowIconButton Icon="MeadowIconName.Edit" Title="Behandlung bearbeiten"
                                      ShowSpinner="false" OnClick="() => Edit(row)" />
```

`BaseDataCow.razor:139-140`:

```razor
                        <MeadowIconButton Icon="MeadowIconName.Edit" Title="Ohrenmarke zuweisen"
                                          ShowSpinner="false" OnClick="() => OpenAssignEarTagDialog(cow)" />
```

`BaseDataCowTreatment.razor:95-96`:

```razor
                    <MeadowIconButton Icon="MeadowIconName.Edit" Title="Behandlung bearbeiten"
                                      ShowSpinner="false" OnClick="() => Edit(row)" />
```

`BaseDataMedicine.razor:145-149`:

```razor
                    <MeadowIconButton Icon="MeadowIconName.Edit" Title="Medikament ändern"
                                      ShowSpinner="false" OnClick="() => OpenEditDialog(row)" />
                    <MeadowIconButton Icon="MeadowIconName.ArrowRight"
                                      Title="Mit einem anderen Medikament zusammenführen"
                                      ShowSpinner="false" OnClick="() => OpenMergeDialog(row)" />
```

`BaseDataTreatmentReason.razor:117-118`:

```razor
                    <MeadowIconButton Icon="MeadowIconName.Edit" Title="Behandlungsgrund ändern"
                                      ShowSpinner="false" OnClick="() => OpenEditDialog(row)" />
```

`BaseDataWhereHow.razor:125-129`:

```razor
                    <MeadowIconButton Icon="MeadowIconName.Edit" Title="Wie / Wo ändern"
                                      ShowSpinner="false" OnClick="() => OpenEditDialog(row)" />
                    <MeadowIconButton Icon="MeadowIconName.ArrowRight"
                                      Title="Mit einem anderen Wie / Wo zusammenführen"
                                      ShowSpinner="false" OnClick="() => OpenMergeDialog(row)" />
```

- [ ] **Step 6: Build und Tests**

Run: `dotnet build Meadow.sln` – Expected: 0 Fehler.
Run: `dotnet test Meadow.Data.Tests` – Expected: grün.

- [ ] **Step 7: Commit**

```bash
git add Meadow.Client/Components/Pages/Settings.razor Meadow.Client/Components/Pages/Transfers.razor Meadow.Client/Components/Cows/BaseData
git commit -m "Wartezustand: Einstellungen, Transfers und Stammdaten"
```

- [ ] **Step 8: Im Browser verifizieren** (Start und `fetch`-Patch wie in Task 1, Step 16)
  - Einstellungen: KPI „nach unten“ → Ring im Pfeil; alle anderen Pfeile/Icons der Liste gesperrt, bis die Neuordnung durch ist; Reihenfolge danach korrekt.
  - Einstellungen: „Speichern“ der Verband-Erinnerung → Ring, danach frei; Doppelklick → `__writes` = 1.
  - Stammdaten → Medikamente: Bearbeiten-Icon öffnet den Dialog ohne Spinner; Trash (nur bei unbenutzten) → Ring nach Bestätigung.
