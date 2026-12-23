namespace Meadow.Shared.Models.Horizon;

/// <summary>Ein Tier aus Horizon, wie Meadow.Horizon es liefert.</summary>
public sealed class HorizonAnimal
{
    public string AnimalId { get; set; } = "";
    public int CollarNumber { get; set; }
    public string? EarTag { get; set; }
    public bool IsGone { get; set; }
    public string? Location { get; set; }
    public string? Group { get; set; }
    public string? Description { get; set; }
}

/// <summary>Der ganze Bestand zu einem Zeitpunkt. Was darin fehlt, gibt es in Horizon nicht.</summary>
public sealed class HorizonSnapshot
{
    public List<HorizonAnimal> Animals { get; set; } = new();
}

/// <summary>Was ein Abgleich geaendert hat.</summary>
public sealed class HorizonSyncResult
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Linked { get; set; }
    public int Promoted { get; set; }
    public int Unchanged { get; set; }
    public int SkippedGone { get; set; }
    public List<string> Warnings { get; set; } = new();
    /// <summary>Gesetzt, wenn die Schutzregel den Snapshot abgelehnt hat; dann wurde nichts geschrieben.</summary>
    public string? RejectedReason { get; set; }
    public bool Accepted => RejectedReason is null;
    public bool HasChanges => Created + Updated + Linked + Promoted > 0;
}
