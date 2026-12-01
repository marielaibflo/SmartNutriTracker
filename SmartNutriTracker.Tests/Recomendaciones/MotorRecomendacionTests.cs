using SmartNutriTracker.Web.Modules.Alimentos.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

namespace SmartNutriTracker.Tests.Recomendaciones;

/// <summary>Pruebas unitarias del motor de recomendaciones (HU-23 a HU-26).</summary>
public class MotorRecomendacionTests
{
    private static readonly List<Alimento> Catalogo = Numerar(AlimentosSemilla.Crear());

    private static List<Alimento> Numerar(List<Alimento> lista)
    {
        for (var i = 0; i < lista.Count; i++) lista[i].Id = i + 1;
        return lista;
    }

    private static PerfilCalculoDto Perfil(double peso, double talla, int edad = 14, string objetivo = "Mantener peso", string sexo = "Femenino") =>
        new() { PesoKg = peso, TallaCm = talla, EdadAnios = edad, Sexo = sexo, NivelActividad = "Ligero", Objetivo = objetivo };

    [Theory]
    [InlineData("Recuperar peso", "Ganar peso")]
    [InlineData("Controlar peso", "Bajar peso")]
    [InlineData("Mantener peso saludable", "Mantener peso")]
    [InlineData(null, "Mantener peso")]
    public void NormalizarObjetivo_aceptaLosNombresDelModulo3(string? entrada, string esperado) =>
        Assert.Equal(esperado, MotorRecomendacion.NormalizarObjetivo(entrada));

    [Fact]
    public void Requerimiento_macrosSumanLasCaloriasDelDia()
    {
        var r = MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158));
        var kcalMacros = r.Proteinas.Gramos * 4 + r.Carbohidratos.Gramos * 4 + r.Grasas.Gramos * 9;
        Assert.InRange(kcalMacros, r.CaloriasDia * 0.95, r.CaloriasDia * 1.05);
        Assert.Equal(100, r.Proteinas.Porcentaje + r.Carbohidratos.Porcentaje + r.Grasas.Porcentaje);
        Assert.InRange(r.CaloriasPorComida.Values.Sum(), r.CaloriasDia * 0.99, r.CaloriasDia * 1.01);
    }

    [Fact]
    public void Requerimiento_objetivoCambiaLasCalorias()
    {
        // Peso normal: ganar > mantener. Sobrepeso: mantener > bajar.
        Assert.True(MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158, objetivo: "Ganar peso")).CaloriasDia
                  > MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158)).CaloriasDia);
        Assert.True(MotorRecomendacion.CalcularRequerimiento(Perfil(68, 155)).CaloriasDia
                  > MotorRecomendacion.CalcularRequerimiento(Perfil(68, 155, objetivo: "Bajar peso")).CaloriasDia);
    }

    [Fact]
    public void Requerimiento_noIndicaDietaConPesoNormal()
    {
        var r = MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158, objetivo: "Bajar peso"));
        Assert.Equal("Mantener peso", r.Objetivo);
        Assert.NotEmpty(r.Advertencias);
    }

    [Fact]
    public void Requerimiento_noPermiteBajarDePesoConDelgadez()
    {
        // IMC ≈ 13 a los 14 años: delgadez. Bajar de peso sería peligroso → el motor lo corrige.
        var r = MotorRecomendacion.CalcularRequerimiento(Perfil(32, 158, objetivo: "Bajar peso"));
        Assert.StartsWith("Delgadez", r.EstadoNutricional);
        Assert.NotEqual("Bajar peso", r.Objetivo);
        Assert.NotEmpty(r.Advertencias);
    }

    [Fact]
    public void Requerimiento_obesidadDerivaAlMedico()
    {
        var r = MotorRecomendacion.CalcularRequerimiento(Perfil(95, 155));
        Assert.Equal("Obesidad", r.EstadoNutricional);
        Assert.True(r.RequiereMedico);
        Assert.Contains(r.Advertencias, a => a.Contains("médico"));
    }

    [Fact]
    public void Menu_tieneLasCuatroComidasCercaDeLaMeta()
    {
        var req = MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158));
        var menu = MotorRecomendacion.GenerarMenu(req, Catalogo, 1);
        Assert.Equal(new[] { "Desayuno", "Almuerzo", "Merienda", "Cena" }, menu.Select(c => c.TipoComida));
        var total = menu.Sum(c => c.Resumen.Calorias.Valor);
        Assert.InRange(total, req.CaloriasDia * 0.8, req.CaloriasDia * 1.2);
        Assert.All(menu, c => Assert.NotEqual("Rojo", c.Resumen.Semaforo));
    }

    [Fact]
    public void Menu_noRepiteAlimentosEnElDia()
    {
        var req = MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158));
        var ids = MotorRecomendacion.GenerarMenu(req, Catalogo, 7).SelectMany(c => c.Items).Select(i => i.AlimentoId).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Menu_otraOpcionDaOtroMenuYLaMismaSemillaElMismo()
    {
        var req = MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158));
        string Firma(int s) => string.Join(",", MotorRecomendacion.GenerarMenu(req, Catalogo, s).SelectMany(c => c.Items).Select(i => i.AlimentoId));
        Assert.Equal(Firma(3), Firma(3));
        Assert.NotEqual(Firma(3), Firma(4));
    }

    [Fact]
    public void Menu_respetaAlergias()
    {
        var excluidos = MotorRecomendacion.Excluidos(Catalogo, "Intolerancia a la lactosa, alergia al maní");
        Assert.Contains(Catalogo, a => a.Categoria == "Lácteos" && excluidos.Contains(a.Id));
        var req = MotorRecomendacion.CalcularRequerimiento(Perfil(50, 158));
        for (var s = 1; s <= 5; s++)
        {
            var usados = MotorRecomendacion.GenerarMenu(req, Catalogo, s, excluidos).SelectMany(c => c.Items).Select(i => i.AlimentoId);
            Assert.DoesNotContain(usados, excluidos.Contains);
        }
    }

    [Fact]
    public void Porcion_quedaEntreMediaYDosYMediaPorciones()
    {
        var arroz = Catalogo.First(a => a.UnidadPorcion == "g");
        var poco = MotorRecomendacion.Porcion(arroz, 1);
        var mucho = MotorRecomendacion.Porcion(arroz, 100000);
        Assert.True(poco.Cantidad >= arroz.PorcionSugerida * 0.5 - 5);
        Assert.True(mucho.Cantidad <= arroz.PorcionSugerida * 2.5 + 10);
    }
}
