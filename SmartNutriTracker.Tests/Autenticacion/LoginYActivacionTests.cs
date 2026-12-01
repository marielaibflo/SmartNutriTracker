using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Tests.Autenticacion;

/// <summary>Equipo 1 – login seguro (bloqueo por intentos) y activación de cuentas de estudiantes.</summary>
public class LoginYActivacionTests : IDisposable
{
    private const string Clave = "Quinua#Roja77";
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly LoginSeguroService _login;
    private readonly ActivacionCuentaService _activacion;
    private readonly Usuario _nutri;
    private readonly int _perfilId;

    public LoginYActivacionTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);
        _db.Database.EnsureCreated();
        _nutri = new Usuario { NombreCompleto = "Nutri", Email = "nutri@test.bo", PasswordHash = DbInitializer.HashPassword(Clave), Rol = "Nutricionista", EquipoAsignado = "E3" };
        var docente = new Usuario { NombreCompleto = "Doc", Email = "doc@test.bo", PasswordHash = "x", Rol = "Docente", EquipoAsignado = "E2" };
        _db.Usuarios.AddRange(_nutri, docente);
        _db.SaveChanges();
        var perfil = new PerfilEstudiante
        {
            NombreCompleto = "Lucía Prueba", Curso = "1ro A", Documento = "7654321", Sexo = "Femenino", Objetivo = "Mantener",
            FechaNacimiento = DateTime.Today.AddYears(-13), PesoKg = 45, TallaCm = 150, RegistradoPorId = docente.Id
        };
        _db.PerfilesEstudiantes.Add(perfil);
        _db.SaveChanges();
        _perfilId = perfil.Id;
        _login = new LoginSeguroService(_db, NullLogger<LoginSeguroService>.Instance);
        _activacion = new ActivacionCuentaService(_db, _login);
    }

    public void Dispose() { _db.Dispose(); _conexion.Dispose(); }

    [Fact]
    public async Task Login_correcto()
    {
        var r = await _login.ValidarAsync("NUTRI@test.bo ", Clave, "Pruebas");
        Assert.Equal(EstadoLogin.Exitoso, r.Estado);
        Assert.Equal(_nutri.Id, r.Usuario!.Id);
    }

    [Fact]
    public async Task Login_correoInexistente_mensajeGenerico() =>
        Assert.Equal(EstadoLogin.CredencialesInvalidas, (await _login.ValidarAsync("nadie@test.bo", Clave, "Pruebas")).Estado);

    [Fact]
    public async Task Login_bloqueaTrasCincoIntentos_inclusoConLaClaveCorrecta()
    {
        for (var i = 0; i < 4; i++)
            Assert.Equal(EstadoLogin.CredencialesInvalidas, (await _login.ValidarAsync(_nutri.Email, "Mala1234", "Pruebas")).Estado);
        Assert.Equal(EstadoLogin.Bloqueado, (await _login.ValidarAsync(_nutri.Email, "Mala1234", "Pruebas")).Estado);
        Assert.Equal(EstadoLogin.Bloqueado, (await _login.ValidarAsync(_nutri.Email, Clave, "Pruebas")).Estado);

        await _login.DesbloquearAsync(_nutri.Id);
        Assert.Equal(EstadoLogin.Exitoso, (await _login.ValidarAsync(_nutri.Email, Clave, "Pruebas")).Estado);
        Assert.True(await _db.AuditoriasAcceso.AnyAsync(a => a.Detalle.Contains("bloqueada")));
    }

    [Fact]
    public async Task CambiarPassword_exigeLaActualYLaPolitica()
    {
        Assert.NotNull(await _login.CambiarPasswordAsync(_nutri.Id, "Incorrecta1", "Nueva#Clave88"));
        Assert.NotNull(await _login.CambiarPasswordAsync(_nutri.Id, Clave, "corta"));
        Assert.Null(await _login.CambiarPasswordAsync(_nutri.Id, Clave, "Nueva#Clave88"));
        Assert.Equal(EstadoLogin.Exitoso, (await _login.ValidarAsync(_nutri.Email, "Nueva#Clave88", "Pruebas")).Estado);
    }

    [Fact]
    public async Task Activacion_conCodigoCorrecto_creaLaCuentaVinculada()
    {
        var (codigo, _, error) = await _activacion.GenerarAsync(_perfilId, _nutri.Id);
        Assert.Null(error);
        Assert.NotNull(codigo);

        var (malo, errorMalo) = await _activacion.ActivarAsync("7654321", "XXXX-XXXX", "lucia@test.bo", "Maracuya#2026");
        Assert.Null(malo);
        Assert.NotNull(errorMalo);

        var (usuario, errorOk) = await _activacion.ActivarAsync("7654321", codigo!, "lucia@test.bo", "Maracuya#2026");
        Assert.Null(errorOk);
        Assert.Equal("Estudiante", usuario!.Rol);
        Assert.Equal(usuario.Id, (await _db.PerfilesEstudiantes.FindAsync(_perfilId))!.UsuarioId);

        // El código ya se usó y el estudiante ya tiene cuenta.
        Assert.NotNull((await _activacion.ActivarAsync("7654321", codigo!, "otro@test.bo", "Maracuya#2026")).Error);
        Assert.NotNull((await _activacion.GenerarAsync(_perfilId, _nutri.Id)).Error);
    }

    [Fact]
    public async Task Activacion_nuevoCodigoAnulaElAnterior()
    {
        var (primero, _, _) = await _activacion.GenerarAsync(_perfilId, _nutri.Id);
        var (segundo, _, _) = await _activacion.GenerarAsync(_perfilId, _nutri.Id);
        Assert.NotNull((await _activacion.ActivarAsync("7654321", primero!, "lucia@test.bo", "Maracuya#2026")).Error);
        Assert.Null((await _activacion.ActivarAsync("7654321", segundo!, "lucia@test.bo", "Maracuya#2026")).Error);
    }
}
