using Meadow.Shared.Lookups;
using Meadow.Shared.Models.Horizon;
using Meadow.Shared.Services;

namespace Meadow.Data.Services;

/// <summary>
/// Der Horizon-Abgleich: holt den Bestand ueber <see cref="IHorizonSource"/>, plant ueber den
/// <see cref="HorizonSyncPlanner"/> und schreibt ueber den <see cref="IHorizonCowStore"/>.
/// </summary>
public sealed class HorizonSyncService : ICowSyncService
{
    private readonly IHorizonSource _source;
    private readonly IHorizonCowStore _store;
    private readonly TimeProvider _time;

    // Zwei Abgleiche duerfen nicht gleichzeitig auf demselben Cache arbeiten.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public HorizonSyncService(IHorizonSource source, IHorizonCowStore store, TimeProvider time)
    {
        _source = source;
        _store = store;
        _time = time;
    }

    public CowSyncSource Source => CowSyncSource.Horizon;

    /// <summary>Zeitpunkt des letzten Abgleichs, null vor dem ersten Lauf.</summary>
    public DateTimeOffset? LastSyncUtc { get; private set; }

    public bool LastSyncSucceeded { get; private set; }

    /// <summary>Begruendung des letzten fehlgeschlagenen oder abgelehnten Abgleichs.</summary>
    public string? LastSyncError { get; private set; }

    public int? LastSnapshotAnimalCount { get; private set; }

    /// <summary>Auf dem Server nichts zu tun - die Felder stehen hier schon.</summary>
    public Task LoadStatusAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RefreshCowsAsync(CancellationToken cancellationToken = default) => SyncAsync(cancellationToken);

    /// <summary>
    /// Holen und uebernehmen. Wirft, wenn Horizon nicht lieferte oder die Schutzregel den
    /// Bestand abgelehnt hat; der Grund steht dann auch in <see cref="LastSyncError"/>.
    /// </summary>
    public async Task<HorizonSyncResult> SyncAsync(CancellationToken cancellationToken = default)
    {
        HorizonSnapshot snapshot;
        try
        {
            snapshot = await _source.ReadAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            LastSyncUtc = _time.GetUtcNow();
            LastSyncSucceeded = false;
            LastSyncError = ex.Message;
            throw;
        }

        var result = await ApplySnapshotAsync(snapshot, cancellationToken);
        return result.Accepted ? result : throw new HorizonSourceException(result.RejectedReason!);
    }

    /// <summary>Wirft nur bei technischen Fehlern; Schutzregel -> Result mit RejectedReason.</summary>
    public async Task<HorizonSyncResult> ApplySnapshotAsync(HorizonSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await ApplyCoreAsync(snapshot, cancellationToken);
        }
        catch (Exception ex)
        {
            // Wie im XLinkService: den Fehlschlag merken, dann weiterwerfen.
            LastSyncUtc = _time.GetUtcNow();
            LastSyncSucceeded = false;
            LastSyncError = ex.Message;
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<HorizonSyncResult> ApplyCoreAsync(HorizonSnapshot snapshot, CancellationToken cancellationToken)
    {
        await _store.GetAllDataAsync();
        var plan = HorizonSyncPlanner.Plan(_store.Cows.Values.ToList(), snapshot);

        var now = _time.GetUtcNow();

        if (plan.RejectedReason is not null)
        {
            // Abgelehnt heisst: kein einziger Schreibzugriff.
            LastSyncUtc = now;
            LastSyncSucceeded = false;
            LastSyncError = plan.RejectedReason;
            return new HorizonSyncResult { RejectedReason = plan.RejectedReason };
        }

        var result = new HorizonSyncResult
        {
            Unchanged = plan.Unchanged,
            SkippedGone = plan.SkippedGone,
            Warnings = plan.Warnings.ToList(),
        };

        var failed = 0;
        // Der erste Grund aus der Datenbank kommt mit in den Status - meist haben alle
        // Fehlschlaege dieselbe Ursache, und ohne ihn steht sie nur im Server-Log.
        string? firstFailure = null;

        foreach (var action in plan.Actions)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var animal = action.Animal;
            bool ok;

            switch (action.Kind)
            {
                case HorizonActionKind.Promote:
                    // Erst zur Kuh machen (Ohrmarke wird Cow_ID), dann die Horizon-Werte uebernehmen.
                    ok = await _store.PromoteCalfAsync(action.CowId, animal.EarTag!);
                    if (ok)
                        ok = await ApplyAsync(action.CowId, animal);
                    result.Promoted++;
                    break;

                case HorizonActionKind.Create:
                    ok = await _store.InsertDataAsync(action.NewCow!);
                    result.Created++;
                    break;

                case HorizonActionKind.Link:
                    ok = await ApplyAsync(action.CowId, animal);
                    result.Linked++;
                    break;

                default:
                    ok = await ApplyAsync(action.CowId, animal);
                    result.Updated++;
                    break;
            }

            if (!ok)
            {
                failed++;
                var reason = _store.LastWriteError;
                if (reason is null)
                {
                    result.Warnings.Add($"Kuh {action.CowId}: Schreiben fehlgeschlagen.");
                }
                else
                {
                    result.Warnings.Add($"Kuh {action.CowId}: Schreiben fehlgeschlagen ({reason}).");
                    firstFailure ??= $"Kuh {action.CowId}: {reason}";
                }
            }
        }

        LastSnapshotAnimalCount = snapshot.Animals?.Count ?? 0;
        LastSyncUtc = now;
        LastSyncSucceeded = failed == 0;
        LastSyncError = failed == 0
            ? null
            : $"{failed} Kühe konnten nicht geschrieben werden."
              + (firstFailure is null ? "" : $" Erster Fehler – {firstFailure}");

        return result;
    }

    private Task<bool> ApplyAsync(string cowId, HorizonAnimal animal)
        => _store.ApplyHorizonAsync(cowId, animal.AnimalId, animal.CollarNumber, animal.EarTag,
            animal.IsGone, animal.Location, animal.Group, animal.Description);
}
