using Meadow.Client.Components.Services;

namespace Meadow.Data.Tests.Layout;

/// <summary>
/// Wem der Seitenkopf gehoert.
///
/// Hintergrund ist ein Fehler, der mobil auffiel: Kuh-Liste -> Karte antippen,
/// und im Kopf stand nur "Kuh" - ohne Halsbandnummer, ohne Ohrmarke. Beim
/// Betreten der Seite rendert Blazor die neue Seite noch INNERHALB der
/// Navigationsmeldung; sind die Caches warm, setzt sie ihren Kopf sofort. Wer
/// danach pauschal "Kopf leeren" ruft - MainLayout bei jeder Navigation, die
/// alte Seite in ihrem Dispose -, loescht den Kopf der neuen.
///
/// Deshalb traegt der Kopf einen Besitzer, und nur der darf ihn wegraeumen.
/// LayoutState haengt an keiner Browserumgebung und ist hier direkt
/// instanziierbar.
/// </summary>
public class LayoutStateHeadingTests
{
    private static readonly IReadOnlyList<PageTag> Gone = new[] { new PageTag("Abgang", PageTagTone.Removed) };

    [Fact]
    public void Die_alte_Seite_raeumt_den_Kopf_der_neuen_nicht_weg()
    {
        var layout = new LayoutState();
        var kpiPage = new object();
        var cowPage = new object();

        layout.SetPageHeading(kpiPage, "Behandlungen gesamt", "Summe", backHref: "Dashboard");
        // Reihenfolge wie im Renderer: die neue Seite setzt ihren Kopf, bevor
        // die alte entsorgt wird.
        layout.SetPageHeading(cowPage, "Kuh 1234", "DE 08 1234 5678", Gone, "Kuehe");
        layout.ClearPageHeading(kpiPage);

        Assert.Equal("Kuh 1234", layout.PageTitleOverride);
        Assert.Equal("DE 08 1234 5678", layout.PageSubtitle);
        Assert.Equal(Gone, layout.PageTags);
        Assert.Equal("Kuehe", layout.PageBackHref);
    }

    [Fact]
    public void Die_Seite_raeumt_ihren_eigenen_Kopf_weg()
    {
        var layout = new LayoutState();
        var cowPage = new object();
        layout.SetPageHeading(cowPage, "Kuh 1234", "DE 08 1234 5678", Gone, "Kuehe");

        layout.ClearPageHeading(cowPage);

        Assert.Null(layout.PageTitleOverride);
        Assert.Null(layout.PageSubtitle);
        Assert.Empty(layout.PageTags);
        Assert.Null(layout.PageBackHref);
    }

    [Fact]
    public void Fremdes_Aufraeumen_meldet_keine_Aenderung()
    {
        var layout = new LayoutState();
        var cowPage = new object();
        layout.SetPageHeading(cowPage, "Kuh 1234", "DE 08 1234 5678");
        var changes = 0;
        layout.Changed += () => changes++;

        layout.ClearPageHeading(new object());

        Assert.Equal(0, changes);
        Assert.Equal("Kuh 1234", layout.PageTitleOverride);
    }

    /// <summary>
    /// Zwei Instanzen derselben Seite zeigen denselben Kopf - etwa wenn man
    /// dieselbe Kuh wieder oeffnet. Der Wertvergleich in SetPageHeading darf
    /// dann zwar das Changed sparen, den Besitzerwechsel aber nicht: sonst
    /// loeschte das Dispose der alten Instanz den Kopf der neuen.
    /// </summary>
    [Fact]
    public void Gleicher_Kopf_einer_neuen_Instanz_wechselt_trotzdem_den_Besitzer()
    {
        var layout = new LayoutState();
        var oldPage = new object();
        var newPage = new object();
        layout.SetPageHeading(oldPage, "Kuh 1234", "DE 08 1234 5678");
        var changes = 0;
        layout.Changed += () => changes++;

        layout.SetPageHeading(newPage, "Kuh 1234", "DE 08 1234 5678");
        layout.ClearPageHeading(oldPage);

        Assert.Equal(0, changes);
        Assert.Equal("Kuh 1234", layout.PageTitleOverride);
        Assert.Equal("DE 08 1234 5678", layout.PageSubtitle);
    }

    [Fact]
    public void Derselbe_Kopf_meldet_nur_einmal()
    {
        var layout = new LayoutState();
        var cowPage = new object();
        var changes = 0;
        layout.Changed += () => changes++;

        layout.SetPageHeading(cowPage, "Kuh 1234", "DE 08 1234 5678", Gone, "Kuehe");
        layout.SetPageHeading(cowPage, "Kuh 1234", "DE 08 1234 5678",
            new[] { new PageTag("Abgang", PageTagTone.Removed) }, "Kuehe");

        Assert.Equal(1, changes);
    }
}
