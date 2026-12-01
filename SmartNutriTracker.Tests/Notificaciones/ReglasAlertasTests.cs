using SmartNutriTracker.Web.Modules.Notificaciones.Services;

namespace SmartNutriTracker.Tests.Notificaciones;

/// <summary>Pruebas unitarias de las reglas de alertas (HU-27).</summary>
public class ReglasAlertasTests
{
    private static readonly DateTime Hoy = new(2026, 11, 28);

    private static DiaHabitos Dia(int haceDias, int? agua = 7, double? sueno = 9, int? bebidas = 0, bool? rapida = false, double kcal = 0) =>
        new(Hoy.AddDays(-haceDias), agua, sueno, bebidas, rapida, kcal, kcal > 0);

    [Fact]
    public void SinProblemas_noHayAlertas() =>
        Assert.Empty(ReglasAlertas.Evaluar(new[] { Dia(0), Dia(1), Dia(2) }, 2000, Hoy, "Ana"));

    [Theory]
    [InlineData(2300, null)]      // 115 %: dentro del margen
    [InlineData(2500, "Media")]   // 125 %
    [InlineData(2900, "Alta")]    // 145 %
    public void ExcesoDeCalorias(double kcal, string? severidad)
    {
        var a = ReglasAlertas.Evaluar(new[] { Dia(0, kcal: kcal) }, 2000, Hoy, "Ana").SingleOrDefault(x => x.Clave.StartsWith("kcal"));
        Assert.Equal(severidad, a?.Severidad);
    }

    [Fact]
    public void AguaBaja_soloConTresDiasSeguidos()
    {
        Assert.DoesNotContain(ReglasAlertas.Evaluar(new[] { Dia(0, agua: 2), Dia(1, agua: 2), Dia(2, agua: 8) }, 2000, Hoy, "Ana"), a => a.Clave.StartsWith("agua"));
        Assert.DoesNotContain(ReglasAlertas.Evaluar(new[] { Dia(0, agua: 2), Dia(1, agua: 2), Dia(3, agua: 2) }, 2000, Hoy, "Ana"), a => a.Clave.StartsWith("agua")); // con un día sin registro en medio
        var alerta = ReglasAlertas.Evaluar(new[] { Dia(0, agua: 2), Dia(1, agua: 3), Dia(2, agua: 1) }, 2000, Hoy, "Ana").Single(a => a.Clave.StartsWith("agua"));
        Assert.Equal("agua:20261128", alerta.Clave);
        Assert.Contains("3 días", alerta.Mensaje);
    }

    [Fact]
    public void Sueno_bebidas_y_comidaRapida()
    {
        var alertas = ReglasAlertas.Evaluar(new[]
        {
            Dia(0, sueno: 6, bebidas: 5, rapida: true), Dia(1, sueno: 5, rapida: true), Dia(2, sueno: 6, rapida: true)
        }, 2000, Hoy, "Ana");
        Assert.Contains(alertas, a => a.Clave.StartsWith("sueno"));
        Assert.Contains(alertas, a => a.Clave == "bebidas:20261128" && a.Severidad == "Alta");
        Assert.Contains(alertas, a => a.Clave.StartsWith("rapida:"));
    }

    [Fact]
    public void IgnoraDiasViejosYFuturos()
    {
        var alertas = ReglasAlertas.Evaluar(new[] { Dia(10, bebidas: 9), Dia(-1, bebidas: 9), Dia(3, kcal: 9000) }, 2000, Hoy, "Ana");
        Assert.Empty(alertas);
    }

    [Fact]
    public void InicioSemana_esLunes()
    {
        Assert.Equal(new DateTime(2026, 11, 23), ReglasAlertas.InicioSemana(new DateTime(2026, 11, 28))); // sábado
        Assert.Equal(new DateTime(2026, 11, 23), ReglasAlertas.InicioSemana(new DateTime(2026, 11, 23))); // lunes
        Assert.Equal(new DateTime(2026, 11, 23), ReglasAlertas.InicioSemana(new DateTime(2026, 11, 29))); // domingo
    }
}
