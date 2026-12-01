using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Habitos.DTOs;
using SmartNutriTracker.Web.Modules.Habitos.Services;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Tests.Habitos;

/// <summary>
/// Pruebas de integración del servicio del Módulo 04 con una base SQLite en memoria
/// (las mismas tablas y relaciones reales del sistema).
/// </summary>
public class HabitosServiceTests : IDisposable
{
    private static readonly DateTime Hoy = new(2026, 11, 28);
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly HabitosService _servicio;
    private readonly int _perfilId;
    private readonly int _arrozId;
    private readonly int _panId;

    private static readonly Actor Estudiante = new(10, "Estudiante", "Valeria");
    private static readonly Actor Nutricionista = new(20, "Nutricionista", "Lic. Sofía");

    public HabitosServiceTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);
        _db.Database.EnsureCreated();

        var docente = new Usuario { NombreCompleto = "Docente", Email = "doc@test.bo", PasswordHash = "x", Rol = "Docente", EquipoAsignado = "E2" };
        _db.Usuarios.Add(docente);
        _db.SaveChanges();
        var perfil = new PerfilEstudiante
        {
            NombreCompleto = "Valeria Prueba", Curso = "4to A", Documento = "123", Sexo = "Femenino", Objetivo = "Mantener",
            FechaNacimiento = Hoy.AddYears(-14), PesoKg = 50, TallaCm = 155, RegistradoPorId = docente.Id
        };
        var arroz = new Alimento { Nombre = "Arroz", Categoria = "Cereales", Calorias = 130, Proteinas = 2.7, Carbohidratos = 28, Grasas = 0.3, PorcionSugerida = 150, UnidadPorcion = "g" };
        var pan = new Alimento { Nombre = "Pan", Categoria = "Cereales", Calorias = 270, Proteinas = 9, Carbohidratos = 50, Grasas = 3, PorcionSugerida = 1, UnidadPorcion = "unid", PesoUnidadGramos = 60 };
        _db.AddRange(perfil, arroz, pan);
        _db.SaveChanges();
        _perfilId = perfil.Id;
        _arrozId = arroz.Id;
        _panId = pan.Id;
        _servicio = new HabitosService(_db, () => Hoy);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }

    [Fact]
    public async Task Guardar_CreaElRegistroDelDia_YCalculaPuntaje()
    {
        var r = await _servicio.GuardarHabitosAsync(_perfilId, Hoy, new HabitosDiaInputDto { VasosAgua = 8, HorasSueno = 9 }, Estudiante);
        Assert.True(r.Exito);
        Assert.True(r.Datos!.Existe);
        Assert.Equal(100, r.Datos.Puntaje);
        Assert.Equal("Estudiante", r.Datos.RegistradoPor);
    }

    [Fact]
    public async Task GuardarDosVeces_ActualizaSinDuplicar()   // HU-22
    {
        await _servicio.GuardarHabitosAsync(_perfilId, Hoy, new HabitosDiaInputDto { VasosAgua = 3 }, Estudiante);
        var r = await _servicio.GuardarHabitosAsync(_perfilId, Hoy, new HabitosDiaInputDto { VasosAgua = 8 }, Estudiante);
        Assert.Equal(8, r.Datos!.Habitos.VasosAgua);
        Assert.Equal(1, await _db.RegistrosHabitos.CountAsync());
    }

    [Fact]
    public async Task NoSePuedeRegistrarElFuturo()
    {
        var r = await _servicio.GuardarHabitosAsync(_perfilId, Hoy.AddDays(1), new HabitosDiaInputDto { VasosAgua = 5 }, Estudiante);
        Assert.False(r.Exito);
        Assert.Equal(400, r.Codigo);
    }

    [Fact]
    public async Task Estudiante_NoCorrigeDiasDeMasDeUnaSemana_PeroElNutricionistaSi()
    {
        var viejo = Hoy.AddDays(-10);
        Assert.False((await _servicio.GuardarHabitosAsync(_perfilId, viejo, new HabitosDiaInputDto { VasosAgua = 5 }, Estudiante)).Exito);
        var r = await _servicio.GuardarHabitosAsync(_perfilId, viejo, new HabitosDiaInputDto { VasosAgua = 5 }, Nutricionista);
        Assert.True(r.Exito);
        Assert.Equal("Nutricionista", r.Datos!.RegistradoPor);
    }

    [Theory]
    [InlineData(31, null, null)]
    [InlineData(null, 17.0, null)]
    [InlineData(null, 14.0, 12.0)]  // 26 h en total
    public async Task ValoresFueraDeRango_SonRechazados(int? agua, double? sueno, double? pantalla)
    {
        var r = await _servicio.GuardarHabitosAsync(_perfilId, Hoy, new HabitosDiaInputDto { VasosAgua = agua, HorasSueno = sueno, HorasPantalla = pantalla }, Estudiante);
        Assert.False(r.Exito);
        Assert.Equal(0, await _db.RegistrosHabitos.CountAsync());
    }

    [Fact]
    public async Task Consumo_CalculaCaloriasPorGramos()   // HU-19
    {
        var r = await _servicio.AgregarConsumoAsync(_perfilId, Hoy, new ConsumoInputDto { AlimentoId = _arrozId, TipoComida = "Almuerzo", Cantidad = 200, Unidad = "g" }, Estudiante);
        Assert.True(r.Exito);
        Assert.Equal(260, r.Datos!.CaloriasConsumidas);   // 130 kcal/100 g × 200 g
        Assert.Single(r.Datos.PorComida);
    }

    [Fact]
    public async Task Consumo_EnUnidades_UsaElPesoPorUnidad()
    {
        var r = await _servicio.AgregarConsumoAsync(_perfilId, Hoy, new ConsumoInputDto { AlimentoId = _panId, TipoComida = "desayuno", Cantidad = 2 }, Estudiante);
        Assert.True(r.Exito);
        var c = Assert.Single(r.Datos!.Consumos);
        Assert.Equal(120, c.Gramos);                       // 2 unidades × 60 g
        Assert.Equal(324, r.Datos.CaloriasConsumidas);     // 270 × 1,2
        Assert.Equal("Desayuno", c.TipoComida);
    }

    [Fact]
    public async Task Consumo_AlimentoInexistenteOComidaInvalida_SonRechazados()
    {
        Assert.False((await _servicio.AgregarConsumoAsync(_perfilId, Hoy, new ConsumoInputDto { AlimentoId = 999, TipoComida = "Cena", Cantidad = 1 }, Estudiante)).Exito);
        Assert.False((await _servicio.AgregarConsumoAsync(_perfilId, Hoy, new ConsumoInputDto { AlimentoId = _arrozId, TipoComida = "Brunch", Cantidad = 1 }, Estudiante)).Exito);
    }

    [Fact]
    public async Task EliminarConsumo_QuitaSoloEseAlimento()
    {
        await _servicio.AgregarConsumoAsync(_perfilId, Hoy, new ConsumoInputDto { AlimentoId = _arrozId, TipoComida = "Almuerzo", Cantidad = 100 }, Estudiante);
        var r = await _servicio.AgregarConsumoAsync(_perfilId, Hoy, new ConsumoInputDto { AlimentoId = _panId, TipoComida = "Cena", Cantidad = 1 }, Estudiante);
        var arroz = r.Datos!.Consumos.Single(c => c.AlimentoId == _arrozId);
        var despues = await _servicio.EliminarConsumoAsync(_perfilId, arroz.Id, Estudiante);
        Assert.Single(despues.Datos!.Consumos);
        Assert.Equal(_panId, despues.Datos.Consumos[0].AlimentoId);
    }

    [Fact]
    public async Task CopiarMenuAsignado_NoDuplicaSiSeRepite()
    {
        var menu = new MenuDiario { Nombre = "Almuerzo escolar", Fecha = Hoy, TipoComida = "Almuerzo", PerfilEstudianteId = _perfilId };
        menu.Detalles.Add(new MenuDetalle { AlimentoId = _arrozId, Cantidad = 150, Unidad = "g", Gramos = 150 });
        menu.Detalles.Add(new MenuDetalle { AlimentoId = _panId, Cantidad = 1, Unidad = "unid", Gramos = 60, Orden = 1 });
        _db.MenusDiarios.Add(menu);
        await _db.SaveChangesAsync();

        Assert.Contains("Almuerzo", (await _servicio.ObtenerDiaAsync(_perfilId, Hoy, Estudiante)).Datos!.MenusDisponibles);
        await _servicio.CopiarMenuAsignadoAsync(_perfilId, Hoy, "Almuerzo", Estudiante);
        var r = await _servicio.CopiarMenuAsignadoAsync(_perfilId, Hoy, "Almuerzo", Estudiante);
        Assert.Equal(2, r.Datos!.Consumos.Count);
        Assert.All(r.Datos.Consumos, c => Assert.True(c.DelMenuAsignado));
    }

    [Fact]
    public async Task CopiarMenu_SinMenuAsignado_Devuelve404()
    {
        var r = await _servicio.CopiarMenuAsignadoAsync(_perfilId, Hoy, "Cena", Estudiante);
        Assert.Equal(404, r.Codigo);
    }

    [Fact]
    public async Task Historial_DetectaMejora()   // HU-21
    {
        // Semana anterior: solo cumple 1 de 2 metas (50). Última semana: cumple 2 de 2 (100).
        for (var i = 7; i <= 13; i++)
            await _servicio.GuardarHabitosAsync(_perfilId, Hoy.AddDays(-i), new HabitosDiaInputDto { VasosAgua = 8, HorasSueno = 6 }, Nutricionista);
        for (var i = 0; i <= 6; i++)
            await _servicio.GuardarHabitosAsync(_perfilId, Hoy.AddDays(-i), new HabitosDiaInputDto { VasosAgua = 8, HorasSueno = 9 }, Estudiante);

        var h = (await _servicio.HistorialAsync(_perfilId, 30)).Datos!;
        Assert.Equal(30, h.Registros.Count);
        Assert.Equal(14, h.DiasRegistrados);
        Assert.Equal(14, h.RachaActual);
        Assert.Equal("Mejorando", h.TendenciaGeneral);
        Assert.Equal(100, h.PuntajePromedio);
        Assert.Equal("Mejorando", h.Tendencias.Single(t => t.Indicador == "Sueño").Estado);
        Assert.Equal("Estable", h.Tendencias.Single(t => t.Indicador == "Agua").Estado);
    }

    [Fact]
    public async Task Metas_LasAsignaElNutricionista_YSeAplican()
    {
        await _servicio.GuardarHabitosAsync(_perfilId, Hoy, new HabitosDiaInputDto { VasosAgua = 8 }, Estudiante);
        var metas = new MetasInputDto { HorasSuenoMin = 9, VasosAguaMin = 10, MinutosActividadMin = 60, PorcionesFrutasVerdurasMin = 5, HorasPantallaMax = 2, BebidasAzucaradasMax = 1, Indicaciones = "Más agua" };

        Assert.False((await _servicio.GuardarMetasAsync(_perfilId, metas, Estudiante)).Exito);   // el estudiante no puede
        var r = await _servicio.GuardarMetasAsync(_perfilId, metas, Nutricionista);
        Assert.True(r.Exito);
        Assert.True(r.Datos!.Personalizadas);

        var dia = (await _servicio.ObtenerDiaAsync(_perfilId, Hoy, Estudiante)).Datos!;
        Assert.Equal(0, dia.Puntaje);                     // 8 vasos ya no alcanza la meta de 10
        Assert.Equal("Más agua", dia.Metas.Indicaciones);

        await _servicio.RestablecerMetasAsync(_perfilId);
        Assert.Equal(100, (await _servicio.ObtenerDiaAsync(_perfilId, Hoy, Estudiante)).Datos!.Puntaje);
    }

    [Fact]
    public async Task Metas_FueraDeRango_SonRechazadas()
    {
        var r = await _servicio.GuardarMetasAsync(_perfilId, new MetasInputDto { HorasSuenoMin = 2, VasosAguaMin = 8, MinutosActividadMin = 60, PorcionesFrutasVerdurasMin = 5, HorasPantallaMax = 2, BebidasAzucaradasMax = 1 }, Nutricionista);
        Assert.Equal(400, r.Codigo);
    }

    [Fact]
    public async Task ListaDelNutricionista_MuestraConstancia()
    {
        for (var i = 0; i < 4; i++)
            await _servicio.GuardarHabitosAsync(_perfilId, Hoy.AddDays(-i), new HabitosDiaInputDto { VasosAgua = 8 }, Estudiante);
        var fila = Assert.Single(await _servicio.ListarEstudiantesAsync(null));
        Assert.Equal(4, fila.DiasRegistrados7);
        Assert.Equal(Hoy, fila.UltimoRegistro);
        Assert.Empty(await _servicio.ListarEstudiantesAsync("no existe"));
    }
}
