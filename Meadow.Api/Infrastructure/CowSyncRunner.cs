using Meadow.Data.Services;
using Meadow.Shared.Services;

namespace Meadow.Api.Infrastructure;

/// <summary>
/// Startet den Kuh-Abgleich im Hintergrund und laesst genau einen davon
/// gleichzeitig zu - egal aus welcher Quelle und ob ihn der Takt
/// (CowSyncBackgroundService) oder ein Knopfdruck ausloest.
///
/// Warum ueberhaupt im Hintergrund: XLinkService.RefreshCowsAsync hat keine
/// obere Schranke, die einer Antwortzeit nahekommt. Es holt bis zu MaxPages =
/// 1000 Seiten NACHEINANDER ueber einen statischen HttpClient mit dem
/// Standard-Timeout von 100 Sekunden je Seite, und schreibt danach fuer jede
/// abgegangene und jede neue Kuh einzeln in die Datenbank. Im schlechtesten
/// Fall sind das ueber 27 Stunden allein fuer die Abrufe. Synchron beantwortet
/// haette dieser Endpunkt eine Zeit, die jeder Aufrufer vorher abbricht - und
/// der Lauf liefe trotzdem weiter, nur ohne dass noch jemand sein Ergebnis
/// erfaehrt.
///
/// Warum EIN Lauf: zwei gleichzeitige Abgleiche arbeiten auf demselben
/// Kuh-Cache. Der eine markiert Tiere als abgegangen, die der andere gerade
/// erst angelegt hat; SaveCowData liest den Cache am Anfang einmal und trifft
/// seine IsGone-Entscheidung darauf.
/// </summary>
public sealed class CowSyncRunner
{
    /// <summary>
    /// Obergrenze fuer einen Lauf. Ohne sie haengt ein Lauf an einem
    /// XLink-Host, der die Verbindung offen haelt, potenziell Stunden - und
    /// blockiert damit jeden weiteren Aufruf von TryStart, weil das
    /// running-Flag gesetzt bleibt. Zehn Minuten sind grosszuegig gegenueber
    /// dem beobachteten Fall (17 Seiten) und kurz genug, dass sich ein
    /// haengender Lauf von selbst aufloest.
    /// </summary>
    private static readonly TimeSpan MaxRunTime = TimeSpan.FromMinutes(10);

    private readonly ICowSyncService _sync;
    private readonly IDataVersion _version;

    /// <summary>
    /// Zuletzt protokollierter Fehlschlag. Ist der Horizon-PC uebers Wochenende
    /// aus, soll das einmal im Protokoll stehen und nicht alle 15 Minuten.
    /// </summary>
    private string? _lastLoggedError;

    /// <summary>
    /// 0 = frei, 1 = laeuft. Interlocked statt lock, weil der Endpunkt nur
    /// wissen will, ob er starten darf, und dafuer nicht warten soll: ein
    /// zweiter POST bekommt sofort seine 409 und nicht erst, wenn der erste
    /// Lauf fertig ist.
    /// </summary>
    private int _running;

    public CowSyncRunner(ICowSyncService sync, IDataVersion version)
    {
        _sync = sync;
        _version = version;
    }

    public bool IsRunning => Volatile.Read(ref _running) == 1;

    /// <summary>
    /// Startet einen Lauf, wenn keiner laeuft. Kehrt SOFORT zurueck; der
    /// Rueckgabewert sagt nur, ob gestartet wurde, nichts ueber das Ergebnis.
    /// Das steht danach in <see cref="ICowSyncService.LastSyncSucceeded"/>.
    /// </summary>
    public bool TryStart()
    {
        if (!TryEnter())
        {
            return false;
        }

        // Bewusst verworfen und NICHT erwartet - das ist der Sinn der Uebung.
        // RunAsync faengt deshalb restlos alles: eine Ausnahme aus einer Task,
        // die niemand erwartet, ginge sonst verloren.
        _ = Task.Run(() => RunAsync(CancellationToken.None));
        return true;
    }

    /// <summary>Fuer den Takt: laeuft gerade einer, wird diese Runde ausgelassen.</summary>
    public Task RunIfIdleAsync(CancellationToken stoppingToken)
        => TryEnter() ? RunAsync(stoppingToken) : Task.CompletedTask;

    private bool TryEnter() => Interlocked.CompareExchange(ref _running, 1, 0) == 0;

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            cts.CancelAfter(MaxRunTime);

            // Erst NACH dem erfolgreichen Lauf, und nicht schon beim 202: zu
            // diesem Zeitpunkt hat sich wirklich etwas an der Kuh-Tabelle
            // geaendert. Deshalb traegt /cowsync/refresh auch kein BumpsOnWrite -
            // der Filter sieht nur den Statuscode der Annahme.
            if (await SyncAsync(cts.Token))
            {
                _version.Bump(DataScope.Cows);
            }

            _lastLoggedError = null;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Der Server faehrt herunter.
        }
        catch (OperationCanceledException)
        {
            // Der eigene Zeitgeber. Der Fehlschlag steht bereits in
            // LastSyncError, /cowsync/status zeigt ihn an.
            LoggerService.LogWarning(typeof(CowSyncRunner),
                "Kuh-Abgleich nach {@Minutes} Minuten abgebrochen.", MaxRunTime.TotalMinutes);
        }
        catch (Exception e) when (e.Message == _lastLoggedError)
        {
            // Steht schon im Protokoll.
        }
        catch (HorizonSourceException e)
        {
            // Erwartbar: Horizon-PC aus, Schluessel falsch, Bestand unglaubwuerdig.
            _lastLoggedError = e.Message;
            LoggerService.LogWarning(typeof(CowSyncRunner), "Kuh-Abgleich nicht möglich: {@Message}", e.Message);
        }
        catch (Exception e)
        {
            _lastLoggedError = e.Message;
            LoggerService.LogError(typeof(CowSyncRunner), "Fehler beim Kuh-Abgleich: {@Message}", e, e.Message);
        }
        finally
        {
            Volatile.Write(ref _running, 0);
        }
    }

    /// <summary>
    /// true, wenn sich Kuehe geaendert haben. Horizon weiss das genau; ohne die
    /// Unterscheidung luede jeder offene Client alle 15 Minuten neu. XLink sagt
    /// es nicht, dort gilt jeder Lauf als Aenderung.
    /// </summary>
    private async Task<bool> SyncAsync(CancellationToken cancellationToken)
    {
        if (_sync is HorizonSyncService horizon)
        {
            return (await horizon.SyncAsync(cancellationToken)).HasChanges;
        }

        await _sync.RefreshCowsAsync(cancellationToken);
        return true;
    }
}
