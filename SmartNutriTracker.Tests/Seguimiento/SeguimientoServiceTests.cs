using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Repositories;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Notificaciones.Services;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

namespace SmartNutriTracker.Tests.Seguimiento;

/// <summary>Comentarios, derivación médica y plan semanal (Equipo 3) con SQLite en memoria.</summary>
public class SeguimientoServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly SeguimientoService _servicio;
    private readonly NotificacionesService _notificaciones;
    private readonly Usuario _nutri, _medico, _est, _otroEst;
    private readonly int _perfilId;

    public SeguimientoServiceTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);
        _db.Database.EnsureCreated();
        Usuario U(string rol, string email) => new() { NombreCompleto = rol, Email = email, PasswordHash = "x", Rol = rol, EquipoAsignado = "E" };
        var docente = U("Docente", "d@t.bo");
        _nutri = U("Nutricionista", "n@t.bo"); _medico = U("Médico", "m@t.bo"); _est = U("Estudiante", "e@t.bo"); _otroEst = U("Estudiante", "e2@t.bo");
        _db.Usuarios.AddRange(docente, _nutri, _medico, _est, _otroEst);
        _db.SaveChanges();
        var perfil = new PerfilEstudiante
        {
            NombreCompleto = "Ana Prueba", Curso = "2do A", Documento = "1", Sexo = "Femenino", Objetivo = "Mantener",
            FechaNacimiento = DateTime.Today.AddYears(-14), PesoKg = 50, TallaCm = 158, RegistradoPorId = docente.Id, UsuarioId = _est.Id
        };
        _db.PerfilesEstudiantes.Add(perfil);
        _db.Alimentos.AddRange(AlimentosSemilla.Crear());
        _db.SaveChanges();
        _perfilId = perfil.Id;
        _notificaciones = new NotificacionesService(_db);
        var menus = new MenuService(new UnitOfWork(_db, new AlimentoRepository(_db), new MenuRepository(_db), new EvaluacionRepository(_db)), NullLogger<MenuService>.Instance);
        _servicio = new SeguimientoService(_db, _notificaciones, new RecomendacionesService(_db, menus));
    }

    public void Dispose() { _db.Dispose(); _conexion.Dispose(); }

    private ActorSeguimiento Est => new(_est.Id, "Estudiante", "Ana");
    private ActorSeguimiento Nutri => new(_nutri.Id, "Nutricionista", "Lic. Sofía");
    private ActorSeguimiento Medico => new(_medico.Id, "Médico", "Dr. Quispe");

    [Fact]
    public async Task Estudiante_comenta_y_avisaAlPersonal()
    {
        var r = await _servicio.ComentarAsync(_perfilId, Est, "No me gusta el pescado", consultaMedica: true);
        Assert.True(r.Exito);
        Assert.Equal("Consulta médica", (await _servicio.ComentariosAsync(_perfilId)).Single().Tema);
        Assert.Contains(await _notificaciones.ListarAsync(_nutri.Id), n => n.Titulo.Contains("consulta médica"));
        Assert.Contains(await _notificaciones.ListarAsync(_medico.Id), n => n.Severidad == "Alta");
    }

    [Fact]
    public async Task OtroEstudiante_noPuedeComentarEnFichaAjena()
    {
        var r = await _servicio.ComentarAsync(_perfilId, new ActorSeguimiento(_otroEst.Id, "Estudiante", "Otro"), "Hola", false);
        Assert.False(r.Exito);
        Assert.Empty(await _servicio.ComentariosAsync(_perfilId));
    }

    [Fact]
    public async Task Comentario_vacio_oLargo_esInvalido()
    {
        Assert.False((await _servicio.ComentarAsync(_perfilId, Est, "  ", false)).Exito);
        Assert.False((await _servicio.ComentarAsync(_perfilId, Est, new string('a', 501), false)).Exito);
    }

    [Fact]
    public async Task Respuesta_delNutricionista_notificaAlEstudiante()
    {
        await _servicio.ComentarAsync(_perfilId, Nutri, "Lo cambiamos por pollo", false);
        Assert.Contains(await _notificaciones.ListarAsync(_est.Id), n => n.Titulo.Contains("respondió"));
    }

    [Fact]
    public async Task Derivacion_flujoCompleto()
    {
        Assert.False((await _servicio.DerivarAsync(_perfilId, Est, "Quiero ir", "Alta")).Exito); // el estudiante no deriva
        var r = await _servicio.DerivarAsync(_perfilId, Nutri, "IMC en obesidad, revisar", "Alta");
        Assert.True(r.Exito);
        Assert.Equal(409, (await _servicio.DerivarAsync(_perfilId, Nutri, "Otra vez lo mismo", "Media")).Codigo); // una pendiente a la vez
        Assert.Contains(await _notificaciones.ListarAsync(_medico.Id), n => n.Titulo.StartsWith("Derivación médica"));
        Assert.Contains(await _notificaciones.ListarAsync(_est.Id), n => n.Titulo == "Consulta a tu médico");
        Assert.Equal(1, await _servicio.DerivacionesPendientesAsync());

        Assert.True((await _servicio.AtenderAsync(r.Datos, Medico, "Control en 3 meses")).Exito);
        Assert.Equal(0, await _servicio.DerivacionesPendientesAsync());
        Assert.Equal(409, (await _servicio.AtenderAsync(r.Datos, Medico, "De nuevo")).Codigo);
        Assert.Contains(await _notificaciones.ListarAsync(_nutri.Id), n => n.Titulo.Contains("atendió"));
    }

    [Fact]
    public async Task PlanSemanal_seCompletaUnaSolaVez()
    {
        var lunes = SeguimientoService.Lunes(new DateTime(2026, 12, 3));
        Assert.Equal(new DateTime(2026, 11, 30), lunes);
        Assert.False((await _servicio.GenerarSemanaAsync(_perfilId, lunes, Est)).Exito);

        var r = await _servicio.GenerarSemanaAsync(_perfilId, lunes, Nutri);
        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(7, r.Datos);
        var plan = await _servicio.PlanSemanalAsync(_perfilId, lunes);
        Assert.All(plan, d => Assert.Equal(4, d.Comidas.Count));
        Assert.All(plan, d => Assert.True(d.Calorias > 1000));

        Assert.Equal(0, (await _servicio.GenerarSemanaAsync(_perfilId, lunes, Nutri)).Datos);
        Assert.Contains(await _notificaciones.ListarAsync(_est.Id), n => n.Titulo == "Tienes un nuevo plan semanal");
    }
}
