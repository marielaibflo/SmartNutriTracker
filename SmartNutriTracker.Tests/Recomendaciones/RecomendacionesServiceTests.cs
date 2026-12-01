using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Alimentos.Repositories;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

namespace SmartNutriTracker.Tests.Recomendaciones;

/// <summary>Pruebas de integración del Módulo 05 con SQLite en memoria y el catálogo real.</summary>
public class RecomendacionesServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly RecomendacionesService _servicio;
    private readonly int _perfilId;

    public RecomendacionesServiceTests()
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
            NombreCompleto = "Lucía Prueba", Curso = "3ro A", Documento = "1", Sexo = "Femenino", Objetivo = "Mantener",
            FechaNacimiento = DateTime.Today.AddYears(-14), PesoKg = 50, TallaCm = 158, RegistradoPorId = docente.Id
        };
        _db.PerfilesEstudiantes.Add(perfil);
        _db.Alimentos.AddRange(AlimentosSemilla.Crear());
        _db.SaveChanges();
        _perfilId = perfil.Id;
        _servicio = new RecomendacionesService(_db, new MenuService(new UnitOfWork(_db, new AlimentoRepository(_db), new MenuRepository(_db), new EvaluacionRepository(_db)), NullLogger<MenuService>.Instance));
    }

    public void Dispose() { _db.Dispose(); _conexion.Dispose(); }

    [Fact]
    public void Calcular_rechazaDatosFueraDeRango()
    {
        var r = _servicio.Calcular(new PerfilCalculoDto { PesoKg = 5, TallaCm = 160, EdadAnios = 14, Sexo = "Femenino", NivelActividad = "Ligero", Objetivo = "Mantener peso" });
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task Estudiante_sinEvaluacion_usaObjetivoSugeridoPorImc()
    {
        var r = await _servicio.RecomendarEstudianteAsync(_perfilId, DateTime.Today, 1);
        Assert.True(r.Exito);
        Assert.Equal(4, r.Datos!.Comidas.Count);
        Assert.Contains("Sugerido", r.Datos.Requerimiento.ObjetivoOrigen);
    }

    [Fact]
    public async Task Estudiante_inexistente_noEncontrado()
    {
        var r = await _servicio.RecomendarEstudianteAsync(9999, DateTime.Today, 1);
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task Asignar_creaLosCuatroMenusDelDia()
    {
        var r = await _servicio.AsignarAsync(_perfilId, DateTime.Today, 2, "nutri@test.bo");
        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(4, _db.MenusDiarios.Count(m => m.PerfilEstudianteId == _perfilId && m.Fecha == DateTime.Today));
    }
}
