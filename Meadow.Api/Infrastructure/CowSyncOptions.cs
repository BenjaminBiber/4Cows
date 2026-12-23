using Meadow.Shared.Services;

namespace Meadow.Api.Infrastructure;

/// <summary>
/// Welche Quelle den Kuh-Abgleich liefert und wie oft. Wie DemoOptions beim Start einmal
/// aus der Konfiguration gelesen und danach unveraenderlich: Endpunkte sollen
/// erfahren, was GILT, und nicht den Rohwert noch einmal selbst auslegen.
/// </summary>
public sealed record CowSyncOptions(CowSyncSource Source, TimeSpan Interval)
{
    /// <summary>Horizon wird direkt gelesen, das kostet fast nichts - deshalb oft.</summary>
    public static readonly TimeSpan HorizonInterval = TimeSpan.FromMinutes(15);

    /// <summary>
    /// null, wenn der Wert unbekannt ist. "HorizonAgent" hiess der Weg, als noch ein
    /// Windows-Dienst den Bestand schickte; bestehende .env-Dateien sollen weiter gelten.
    /// </summary>
    public static CowSyncSource? ParseSource(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        null or "" or "horizon" or "horizonagent" => CowSyncSource.Horizon,
        "xlink" => CowSyncSource.XLink,
        _ => null,
    };
}
