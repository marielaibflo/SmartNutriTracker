using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Tests.Alimentos;

/// <summary>Equipo 3 – diagnóstico OMS, requerimiento calórico, porciones y semáforo.</summary>
public class NutricionTests
{
    private static readonly Alimento Arroz = new() { Nombre = "Arroz", Categoria = "Cereales", Calorias = 130, Proteinas = 2.7, Carbohidratos = 28, Grasas = 0.3, PorcionSugerida = 150, UnidadPorcion = "g" };
    private static readonly Alimento Huevo = new() { Nombre = "Huevo", Categoria = "Otros", Calorias = 155, Proteinas = 13, Carbohidratos = 1.1, Grasas = 11, PorcionSugerida = 1, UnidadPorcion = "unid", PesoUnidadGramos = 50 };

    [Fact]
    public void EvaluarImc_usaZScoreOmsEnEscolares()
    {
        var hoy = new DateTime(2026, 11, 28);
        var normal = DiagnosticoNutricional.EvaluarImc(50, 158, hoy.AddYears(-14), "Femenino", hoy);
        Assert.Equal("Normal", normal.Estado);
        Assert.NotNull(normal.Z);
        Assert.Equal("Obesidad", DiagnosticoNutricional.EvaluarImc(95, 155, hoy.AddYears(-14), "Femenino", hoy).Estado);
        Assert.StartsWith("Delgadez", DiagnosticoNutricional.EvaluarImc(32, 158, hoy.AddYears(-14), "Femenino", hoy).Estado);
    }

    [Fact]
    public void Calorias_masActividad_masEnergia()
    {
        var sedentario = DiagnosticoNutricional.EstimarCalorias(50, 158, 168, "Femenino", "Sedentario", "Normal");
        var intenso = DiagnosticoNutricional.EstimarCalorias(50, 158, 168, "Femenino", "Intenso", "Normal");
        Assert.True(intenso > sedentario);
        Assert.InRange(sedentario, 1200, 3000);
    }

    [Fact]
    public void Distribucion_de_comidas_suma100()
    {
        Assert.Equal(1.0, DiagnosticoNutricional.DistribucionComidas.Values.Sum(), 3);
    }

    [Fact]
    public void CalcularItem_convierteUnidades()
    {
        var arroz = NutricionCalculadora.CalcularItem(Arroz, 200, "g");
        Assert.Equal(260, arroz.Calorias, 0);
        var huevos = NutricionCalculadora.CalcularItem(Huevo, 2, "unid");
        Assert.Equal(100, huevos.Gramos, 0);
        Assert.Equal(155, huevos.Calorias, 0);
    }

    [Theory]
    [InlineData(100, 2, "Verde")]
    [InlineData(500, 5, "Rojo")]
    [InlineData(100, 30, "Rojo")]
    public void SemaforoAlimento(double kcal, double grasas, string esperado) =>
        Assert.Equal(esperado, NutricionCalculadora.SemaforoAlimento(kcal, grasas));

    [Fact]
    public void Resumen_vacio_esRojo()
    {
        var r = NutricionCalculadora.CalcularResumen("Almuerzo", Array.Empty<SmartNutriTracker.Web.Modules.Alimentos.DTOs.MenuItemReadDto>());
        Assert.Equal("Rojo", r.Semaforo);
    }

    [Fact]
    public void EstadoPorcion()
    {
        Assert.Equal("Porción baja", NutricionCalculadora.EstadoPorcion(Arroz, 50));
        Assert.Equal("Adecuado", NutricionCalculadora.EstadoPorcion(Arroz, 150));
        Assert.Equal("Porción alta", NutricionCalculadora.EstadoPorcion(Arroz, 400));
    }
}
