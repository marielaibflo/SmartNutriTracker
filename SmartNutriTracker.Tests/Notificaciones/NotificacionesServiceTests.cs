using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Habitos.Models;
using SmartNutriTracker.Web.Modules.Notificaciones.DTOs;
using SmartNutriTracker.Web.Modules.Notificaciones.Services;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Tests.Notificaciones;

/// <summary>Pruebas de integración del Módulo 06 (HU-27, HU-28) con SQLite en memoria.</summary>
public class NotificacionesServiceTests : IDisposable
{
    private static readonly DateTime Ahora = new(2026, 11, 28, 10, 0, 0);
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly NotificacionesService _servicio;
    private readonly Usuario _docente, _nutri, _estudiante, _otroDocente;
    private readonly int _perfilId;

    public NotificacionesServiceTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);
        _db.Database.EnsureCreated();
        _docente = Usuario("Docente", "doc@test.bo");
        _otroDocente = Usuario("Docente", "doc2@test.bo");
        _nutri = Usuario("Nutricionista", "nutri@test.bo");
        _estudiante = Usuario("Estudiante", "est@test.bo");
        _db.Usuarios.AddRange(_docente, _otroDocente, _nutri, _estudiante);
        _db.SaveChanges();
        var perfil = new PerfilEstudiante
        {
            NombreCompleto = "Ana Prueba", Curso = "2do A", Documento = "1", Sexo = "Femenino", Objetivo = "Mantener",
            FechaNacimiento = Ahora.AddYears(-13), PesoKg = 45, TallaCm = 152, RegistradoPorId = _docente.Id, UsuarioId = _estudiante.Id
        };
        _db.PerfilesEstudiantes.Add(perfil);
        _db.SaveChanges();
        _perfilId = perfil.Id;
        _servicio = new NotificacionesService(_db);
    }

    private static Usuario Usuario(string rol, string email) =>
        new() { NombreCompleto = rol + " " + email, Email = email, PasswordHash = "x", Rol = rol, EquipoAsignado = "E" };

    public void Dispose() { _db.Dispose(); _conexion.Dispose(); }

    private void Habito(int haceDias, int agua, int bebidas = 0)
    {
        _db.RegistrosHabitos.Add(new RegistroHabito
        {
            PerfilEstudianteId = _perfilId, Fecha = Ahora.Date.AddDays(-haceDias), VasosAgua = agua, BebidasAzucaradas = bebidas,
            HorasSueno = 9, ComidaRapida = false, RegistradoPorUsuarioId = _estudiante.Id
        });
        _db.SaveChanges();
    }

    [Fact]
    public async Task Alertas_lleganAlDocenteDelEstudianteYAlNutricionista_noAOtroDocente()
    {
        Habito(0, 2); Habito(1, 2); Habito(2, 1);
        await _servicio.GenerarAsync(Ahora);
        Assert.Contains(await _servicio.ListarAsync(_docente.Id), n => n.Titulo == "Consumo de agua bajo" && n.Tipo == "Alerta");
        Assert.Contains(await _servicio.ListarAsync(_nutri.Id), n => n.Titulo == "Consumo de agua bajo");
        Assert.DoesNotContain(await _servicio.ListarAsync(_otroDocente.Id), n => n.Titulo == "Consumo de agua bajo");
        // El estudiante recibe un recordatorio amable, no la alerta.
        Assert.Contains(await _servicio.ListarAsync(_estudiante.Id), n => n.Tipo == "Recordatorio" && n.Titulo.Contains("agua"));
    }

    [Fact]
    public async Task Generar_esIdempotente()
    {
        Habito(0, 8, bebidas: 6);
        var primera = await _servicio.GenerarAsync(Ahora);
        var segunda = await _servicio.GenerarAsync(Ahora.AddMinutes(30));
        Assert.True(primera > 0);
        Assert.Equal(0, segunda);
    }

    [Fact]
    public async Task RecordatorioDiario_siNoRegistroHabitosHoy()
    {
        await _servicio.GenerarAsync(new DateTime(2026, 11, 28, 6, 0, 0)); // muy temprano: todavía no
        Assert.DoesNotContain(await _servicio.ListarAsync(_estudiante.Id), n => n.Titulo == "Registra tus hábitos de hoy");
        await _servicio.GenerarAsync(Ahora);
        Assert.Contains(await _servicio.ListarAsync(_estudiante.Id), n => n.Titulo == "Registra tus hábitos de hoy");
        Habito(-1, 8); // mañana ya registró → al día siguiente hay un nuevo recordatorio solo si falta
        await _servicio.GenerarAsync(Ahora.AddDays(1));
        Assert.Single(await _servicio.ListarAsync(_estudiante.Id), n => n.Titulo == "Registra tus hábitos de hoy");
    }

    [Fact]
    public async Task MarcarLeida_soloLasPropias()
    {
        await _servicio.CrearAsync(new NotificacionCrearDto { Tipo = "Alerta", Severidad = "Alta", Titulo = "Prueba", Mensaje = "Simulada" },
            new Usuario6(_nutri.Id, "Nutricionista", "Nutri"));
        var n = (await _servicio.ListarAsync(_nutri.Id)).Single();
        Assert.False(await _servicio.MarcarLeidaAsync(n.Id, _estudiante.Id));
        Assert.True(await _servicio.MarcarLeidaAsync(n.Id, _nutri.Id));
        Assert.Equal(0, (await _servicio.ResumenAsync(_nutri.Id)).NoLeidas);
    }

    [Fact]
    public async Task Crear_validaYRespetaPermisos()
    {
        var est = new Usuario6(_estudiante.Id, "Estudiante", "Ana");
        Assert.False((await _servicio.CrearAsync(new NotificacionCrearDto { Tipo = "Otro", Severidad = "Alta", Titulo = "abc", Mensaje = "abc" }, est)).Exito);
        Assert.False((await _servicio.CrearAsync(new NotificacionCrearDto { Tipo = "Alerta", Severidad = "Alta", Titulo = "abc", Mensaje = "abc", Destino = "estudiantes" }, est)).Exito);

        // El otro docente no ve a este estudiante; su docente sí puede escribirle.
        var dto = new NotificacionCrearDto { Tipo = "Recordatorio", Severidad = "Info", Titulo = "Tarea", Mensaje = "Trae fruta", Destino = _perfilId.ToString() };
        Assert.False((await _servicio.CrearAsync(dto, new Usuario6(_otroDocente.Id, "Docente", "Otro"))).Exito);
        Assert.True((await _servicio.CrearAsync(dto, new Usuario6(_docente.Id, "Docente", "Prof"))).Exito);
        Assert.Contains(await _servicio.ListarAsync(_estudiante.Id), n => n.Titulo == "Tarea" && n.Origen == "Prof");
    }

    [Fact]
    public async Task Listar_filtraPorTipo()
    {
        var yo = new Usuario6(_nutri.Id, "Nutricionista", "Nutri");
        await _servicio.CrearAsync(new NotificacionCrearDto { Tipo = "Alerta", Severidad = "Media", Titulo = "Alerta uno", Mensaje = "mensaje" }, yo);
        await _servicio.CrearAsync(new NotificacionCrearDto { Tipo = "Recordatorio", Severidad = "Info", Titulo = "Recordatorio uno", Mensaje = "mensaje" }, yo);
        Assert.Equal("Alerta uno", (await _servicio.ListarAsync(_nutri.Id, "Alerta")).Single().Titulo);
        Assert.Equal("Recordatorio uno", (await _servicio.ListarAsync(_nutri.Id, "Recordatorio")).Single().Titulo);
        Assert.Equal(2, (await _servicio.ResumenAsync(_nutri.Id)).NoLeidas);
    }
}
