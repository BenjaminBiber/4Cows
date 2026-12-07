namespace Meadow.Shared.Lookups;

/// <summary>
/// Die Ziffernregel der Kuh-Suche - eine Kopie fuer Tabellen, Basisdaten und
/// den Plus-Knopf, damit die drei nicht wieder auseinanderlaufen.
///
/// Eine reine Ziffernsuche ist an Halsband und Ohrmarke mehrdeutig: "52" ist
/// eine Halsbandnummer, steckt als Teilstring aber in fast jeder Ohrmarke.
/// Deshalb trifft eine Zahl mit weniger als <see cref="PartialMinDigits"/>
/// Ziffern nur die ganze Halsbandnummer. Ab drei Ziffern werden Halsband UND
/// Ohrmarke als Teilstring durchsucht: Horizon liefert Halsbandnummern auch
/// siebenstellig (2026201), die fruehere Annahme "Halsbandnummern sind
/// hoechstens dreistellig" galt nur fuer die Demo-Daten. Welche Treffer oben
/// stehen, entscheidet <see cref="MatchesCollar"/>: Halsband vor Ohrmarke.
/// </summary>
public static class CowNumberSearch
{
    /// <summary>Ab so vielen Ziffern trifft eine Zahl auch einen TEIL von Halsband oder Ohrmarke.</summary>
    public const int PartialMinDigits = 3;

    /// <summary>Rein numerisch (mind. eine Ziffer, nur Ziffern)?</summary>
    public static bool IsNumeric(string search)
        => search.Length > 0 && search.All(char.IsDigit);

    /// <summary>Lang genug, um auch als Teil einer Nummer zu zaehlen?</summary>
    public static bool IsLongEnough(string search)
        => search.Length >= PartialMinDigits;

    /// <summary>
    /// Trifft die Suche die Halsbandnummer? Nur reine Ziffernsuchen: die ganze
    /// Nummer immer (als Zahl verglichen, "086" findet 86), ein Teil davon erst
    /// ab drei Ziffern ("6201" findet 2026201, "20" nicht).
    /// </summary>
    public static bool MatchesCollar(string search, string collar)
    {
        if (!IsNumeric(search))
        {
            return false;
        }

        return IsSameNumber(collar, search)
               || (IsLongEnough(search) && collar.Contains(search, StringComparison.Ordinal));
    }

    // long statt int: eine lange Ziffernsuche (Teil einer Ohrmarke) laeuft
    // sonst ueber und darf trotzdem nichts falsch treffen.
    private static bool IsSameNumber(string collar, string search)
        => long.TryParse(collar, out var c) && long.TryParse(search, out var s) && c == s;
}
