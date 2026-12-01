using SmartNutriTracker.Web.Modules.Habitos.Models;
using SmartNutriTracker.Web.Modules.Habitos.Services;

namespace SmartNutriTracker.Tests.Habitos;

/// <summary>Pruebas unitarias de las reglas del Módulo 04 (sin base de datos).</summary>
public class HabitosCalculadoraTests
{
    private static RegistroHabito RegistroPerfecto() => new()
    {
        VasosAgua = 8, HorasSueno = 9, MinutosActividad = 60, PorcionesFrutasVerduras = 5,
        Desayuno = true, HorasPantalla = 2, BebidasAzucaradas = 0, ComidaRapida = false
    };

    [Theory]
    [InlineData(10, 9, 6)]
    [InlineData(12, 9, 6)]
    [InlineData(13, 8, 6)]
    [InlineData(15, 8, 8)]
    public void MetasPorDefecto_DependenDeLaEdad(int edad, double sueno, int agua)
    {
        var m = HabitosCalculadora.MetasPorDefecto(edad);
        Assert.Equal(sueno, m.HorasSuenoMin);
        Assert.Equal(agua, m.VasosAguaMin);
        Assert.Equal(60, m.MinutosActividadMin);
        Assert.Equal(2, m.HorasPantallaMax);
    }

    [Fact]
    public void SinRegistro_NoHayPuntaje()
    {
        var metas = HabitosCalculadora.EvaluarMetas(null, HabitosCalculadora.MetasPorDefecto(14));
        Assert.Equal(8, metas.Count);
        Assert.All(metas, m => Assert.Null(m.Cumplida));
        Assert.Null(HabitosCalculadora.Puntaje(metas));
    }

    [Fact]
    public void TodasLasMetasCumplidas_Puntaje100()
    {
        var metas = HabitosCalculadora.EvaluarMetas(RegistroPerfecto(), HabitosCalculadora.MetasPorDefecto(14));
        Assert.Equal(100, HabitosCalculadora.Puntaje(metas));
    }

    [Fact]
    public void SoloSeEvaluanLosDatosRegistrados()
    {
        // 1 de 2 metas con dato: agua cumple, sueño no → 50.
        var r = new RegistroHabito { VasosAgua = 8, HorasSueno = 6 };
        var metas = HabitosCalculadora.EvaluarMetas(r, HabitosCalculadora.MetasPorDefecto(14));
        Assert.Equal(2, metas.Count(m => m.Cumplida != null));
        Assert.Equal(50, HabitosCalculadora.Puntaje(metas));
    }

    [Theory]
    [InlineData(2.0, true)]
    [InlineData(2.5, false)]
    public void Pantalla_EsUnMaximo(double horas, bool cumple)
    {
        var r = new RegistroHabito { HorasPantalla = horas };
        var meta = HabitosCalculadora.EvaluarMetas(r, HabitosCalculadora.MetasPorDefecto(14)).Single(m => m.Clave == "pantalla");
        Assert.Equal(cumple, meta.Cumplida);
    }

    [Fact]
    public void ComidaRapida_CumpleCuandoNoComio()
    {
        var metas = HabitosCalculadora.EvaluarMetas(new RegistroHabito { ComidaRapida = true }, HabitosCalculadora.MetasPorDefecto(14));
        Assert.False(metas.Single(m => m.Clave == "comidaRapida").Cumplida);
    }

    [Fact]
    public void MetasPersonalizadas_CambianElResultado()
    {
        var r = new RegistroHabito { VasosAgua = 6 };
        var estricta = new MetaHabitos { VasosAguaMin = 10 };
        Assert.False(HabitosCalculadora.EvaluarMetas(r, estricta).Single(m => m.Clave == "agua").Cumplida);
    }

    [Theory]
    [InlineData(80.0, 60.0, true, "Mejorando")]
    [InlineData(60.0, 80.0, true, "Retroceso")]
    [InlineData(62.0, 60.0, true, "Estable")]
    [InlineData(1.0, 3.0, false, "Mejorando")]   // pantalla: menos es mejor
    public void Tendencia_ComparaSemanas(double actual, double anterior, bool masEsMejor, string esperado)
    {
        Assert.Equal(esperado, HabitosCalculadora.Tendencia(actual, anterior, masEsMejor, masEsMejor ? 5 : 0.5));
    }

    [Fact]
    public void Tendencia_SinDatosDeAmbasSemanas()
    {
        Assert.Equal("Sin datos", HabitosCalculadora.Tendencia(70, null));
    }

    [Fact]
    public void Racha_CuentaDiasSeguidos()
    {
        var hoy = new DateTime(2026, 11, 28);
        var fechas = new[] { hoy.AddDays(-1), hoy.AddDays(-2), hoy.AddDays(-3), hoy.AddDays(-5) };
        Assert.Equal(3, HabitosCalculadora.Racha(fechas, hoy));           // hoy aún no registra: cuenta desde ayer
        Assert.Equal(4, HabitosCalculadora.Racha(fechas.Append(hoy), hoy));
        Assert.Equal(0, HabitosCalculadora.Racha(Array.Empty<DateTime>(), hoy));
    }

    [Theory]
    [InlineData(1, false, false)]    // mañana: nadie
    [InlineData(0, false, true)]     // hoy
    [InlineData(-7, false, true)]    // hace 7 días: el estudiante todavía puede
    [InlineData(-8, false, false)]   // hace 8 días: el estudiante ya no
    [InlineData(-30, true, true)]    // el nutricionista sí puede corregir días antiguos
    public void PuedeEditar_ReglasDeFechas(int dias, bool personalSalud, bool esperado)
    {
        var hoy = new DateTime(2026, 11, 28);
        Assert.Equal(esperado, HabitosCalculadora.PuedeEditar(hoy.AddDays(dias), hoy, personalSalud).Puede);
    }

    [Theory]
    [InlineData("almuerzo", "Almuerzo")]
    [InlineData(" CENA ", "Cena")]
    [InlineData("otro", "Snack")]
    [InlineData("brunch", "")]
    public void NormalizarComida(string entrada, string esperado) =>
        Assert.Equal(esperado, HabitosCalculadora.Normalizar(entrada));
}
