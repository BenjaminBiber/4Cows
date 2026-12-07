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
