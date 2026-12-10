using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Meadow.Shared.Models;

[Table("Medicine")]
public class Medicine
{
    /// <summary>
    /// Laengengrenze von <see cref="MedicineName"/>, von 64 auf 190 verbreitert.
    ///
    /// Handelsnamen tragen haeufig Staerke und Darreichungsform mit:
    /// "Ubrolexin 100 mg/ml Injektionssuspension fuer Rinder" ist schon 52
    /// Zeichen. Bei 64 waeren solche Namen genau dort abgeschnitten, wo sie
    /// sich unterscheiden, und die Liste haette optisch identische Zeilen.
    ///
    /// 190 und nicht 256: das ist die unter aelteren InnoDB-Zeilenformaten
    /// indexsichere Breite fuer utf8mb4 (767/4). Auf Medicine_Name liegt heute
    /// kein Index - geprueft, InitialCreate legt nur den Primaerschluessel an -
    /// aber ein spaeter hinzugefuegter waere damit moeglich, ohne die Spalte
    /// erneut anfassen zu muessen.
    /// </summary>
    public const int NameMaxLength = 190;

    [Key]
    [Column("Medicine_ID")]
    public int MedicineId { get; set; }

    [Required]
    [StringLength(NameMaxLength)]
    [Column("Medicine_Name")]
    public string MedicineName { get; set; }

    /// <summary>
    /// Einheit der Menge ("ml", "Stueck", "g"). <c>null</c> heisst "unbekannt",
    /// nicht "ml": die Tabellen fallen dann auf ihren bisherigen Anzeigewert
    /// zurueck, statt eine Tablette in Millilitern auszuweisen.
    /// </summary>
    [StringLength(16)]
    [Column("Dosage_Unit")]
    public string? DosageUnit { get; set; }

    /// <summary>
    /// Vorbelegung fuer "Wie / Wo" in den Behandlungsdialogen. Bewusst ohne
    /// Fremdschluessel - das Schema aus 20251223183944_InitialCreate legt
    /// nirgends welche an, aufgeloest wird ueber den WhereHowService-Cache.
    /// </summary>
    [Column("Default_WhereHow_ID")]
    public int? DefaultWhereHowId { get; set; }

    /// <summary>
    /// Standarddosierung: Vorbelegung fuer "Menge" in den Behandlungsdialogen,
    /// in der Einheit aus <see cref="DosageUnit"/>. <c>null</c> heisst "keine
    /// Vorgabe" - das Mengenfeld bleibt dann leer wie bisher. Gueltig sind nur
    /// Werte groesser 0 (<see cref="ValidateDefaultDosage"/>).
    /// </summary>
    [Column("Default_Dosage")]
    public float? DefaultDosage { get; set; }

    /// <summary>
    /// Behandlungsplan: Anzahl Gaben je Durchlauf. Alle drei Plan-Felder sind
    /// entweder gemeinsam gesetzt oder gemeinsam null - die Regel steht in
    /// <see cref="TreatmentPlanDefinition.Validate"/>.
    /// </summary>
    [Column("Plan_Dose_Count")]
    public int? PlanDoseCount { get; set; }

    [Column("Plan_Mode")]
    public TreatmentPlanMode? PlanMode { get; set; }

    [Column("Plan_Days")]
    public int? PlanDays { get; set; }

    /// <summary>
    /// Stichtag: Behandlungen davor zaehlen nicht zu Durchlaeufen. Setzt
    /// ausschliesslich der Server (<see cref="TreatmentPlanDefinition.ResolveValidFrom"/>),
    /// sonst erzeugte das Nachtragen eines Plans aus jeder alten Gabe einen
    /// "ueberfaelligen" Durchlauf.
    /// </summary>
    [Column("Plan_Valid_From")]
    public DateTime? PlanValidFrom { get; set; }

    /// <summary>
    /// <c>null</c> = gueltig. Keine Vorgabe ist gueltig; 0 und negative Werte
    /// nicht - der Behandlungsdialog nimmt eine Menge &lt;= 0 ohnehin nicht an.
    /// Bewusst ohne Obergrenze: Infusionen gehen in die Liter. Dialog (Client)
    /// und Endpunkt (Server) pruefen mit derselben Regel.
    /// </summary>
    public static string? ValidateDefaultDosage(float? dosage)
    {
        if (dosage is null)
        {
            return null;
        }

        return float.IsFinite(dosage.Value) && dosage > 0
            ? null
            : "Die Standarddosierung muss größer als 0 sein.";
    }

    public Medicine() : this(0, string.Empty) { }

    public Medicine(int medicineId, string medicineName)
    {
        MedicineId = medicineId;
        MedicineName = medicineName;
    }
}
