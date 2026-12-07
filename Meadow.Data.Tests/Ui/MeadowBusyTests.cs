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
