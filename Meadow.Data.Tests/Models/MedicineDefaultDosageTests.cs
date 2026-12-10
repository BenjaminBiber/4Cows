using Meadow.Shared.Models;

namespace Meadow.Data.Tests.Models;

/// <summary>
/// Die Pruefregel der Standarddosierung - dieselbe fuer den Basisdaten-Dialog,
/// den Endpunkt und die MCP-Werkzeuge.
/// </summary>
public class MedicineDefaultDosageTests
{
    [Fact]
    public void No_default_dosage_is_valid()
        => Assert.Null(Medicine.ValidateDefaultDosage(null));

    [Theory]
    [InlineData(0.5f)]
    [InlineData(20f)]
    [InlineData(5000f)]
    public void Positive_default_dosage_is_valid(float dosage)
        => Assert.Null(Medicine.ValidateDefaultDosage(dosage));

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Zero_negative_or_non_finite_default_dosage_is_rejected(float dosage)
        => Assert.NotNull(Medicine.ValidateDefaultDosage(dosage));
}
