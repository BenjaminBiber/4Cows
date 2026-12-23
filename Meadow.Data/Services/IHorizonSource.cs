using Meadow.Shared.Models.Horizon;

namespace Meadow.Data.Services;

/// <summary>Liefert den ganzen Bestand aus Horizon oder wirft <see cref="HorizonSourceException"/>.</summary>
public interface IHorizonSource
{
    Task<HorizonSnapshot> ReadAsync(CancellationToken cancellationToken);
}

/// <summary>Der Abgleich ging nicht, aus einem benennbaren Grund. Die Meldung ist fuer die Oberflaeche.</summary>
public sealed class HorizonSourceException(string message, Exception? inner = null) : Exception(message, inner);
