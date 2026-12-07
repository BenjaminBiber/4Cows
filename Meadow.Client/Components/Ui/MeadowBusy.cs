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
