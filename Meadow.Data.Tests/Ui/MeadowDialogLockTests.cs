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
