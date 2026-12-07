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
