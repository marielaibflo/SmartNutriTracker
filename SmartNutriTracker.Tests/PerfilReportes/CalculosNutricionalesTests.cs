using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Tests.PerfilReportes;

/// <summary>Equipo 2 – cálculos del perfil (IMC, clasificación, riesgo, edad).</summary>
public class CalculosNutricionalesTests
{
    [Theory]
    [InlineData(50, 160, 19.5)]
    [InlineData(70, 175, 22.9)]
    [InlineData(0, 160, 0)]
    public void Imc(double peso, double talla, double esperado) => Assert.Equal(esperado, CalculosNutricionales.CalcularImc(peso, talla));

    [Theory]
    [InlineData(17.0, "Alto")]
    [InlineData(22.0, "Bajo")]
    [InlineData(27.0, "Medio")]
    [InlineData(32.0, "Alto")]
    public void Riesgo(double imc, string riesgo) =>
        Assert.Equal(riesgo, CalculosNutricionales.NivelRiesgo(CalculosNutricionales.Clasificar(imc)));

    [Fact]
    public void Edad_cuentaElCumpleanos()
    {
        Assert.Equal(14, CalculosNutricionales.CalcularEdad(DateTime.Today.AddYears(-14)));
        Assert.Equal(13, CalculosNutricionales.CalcularEdad(DateTime.Today.AddYears(-14).AddDays(1)));
    }

    [Fact]
    public void RangoPesoSaludable_corresponde18y25()
    {
        var (min, max) = CalculosNutricionales.RangoPesoSaludable(160);
        Assert.InRange(min, 47, 48);
        Assert.InRange(max, 63, 64.5);
    }
}
