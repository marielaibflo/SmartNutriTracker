using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Services;

/// <summary>
/// Siembra de datos del Equipo 2 (HU-08 a HU-12). Es idempotente: se puede ejecutar en cada arranque
/// y solo crea lo que falta, también sobre una base SmartNutriTracker.db que ya existía.
///
/// Cuentas por rol (contraseña: Innovare2026*):
///   Docente        equipo2.docente@innovare.edu.bo   -> HU-08 Registro, HU-12 Dashboard, HU-11 Reporte
///   Estudiante     equipo2.est@innovare.edu.bo       -> HU-09 Ver perfil, HU-10 Editar perfil
///   Nutricionista  equipo2.nutri@innovare.edu.bo     -> HU-11 Reporte semanal (y ver perfiles)
/// </summary>
public static class PerfilReportesSeed
{
    public const string EmailDocente = "equipo2.docente@innovare.edu.bo";
    public const string EmailEstudiante = "equipo2.est@innovare.edu.bo";
    public const string EmailNutricionista = "equipo2.nutri@innovare.edu.bo";
    private const string Equipo = "Equipo 2 - Perfil y Reportes";

    private record EstudianteDemo(
        string Documento, string Nombre, string Curso, int Edad, string Sexo,
        double Talla, string Objetivo, double[] PesosSemanales, int DiasDesdeUltima, string? Email);

    // Pesos semanales de la más antigua a la más reciente (una medición por semana).
    private static readonly EstudianteDemo[] Demo =
    {
        new("SEED-E2-01", "Valeria Choque Mamani", "4to Secundaria A", 15, "Femenino", 158, "Mejorar hábitos alimenticios",
            new[] { 52.0, 52.4, 52.1, 52.8 }, 2, EmailEstudiante),
        new("SEED-E2-02", "Diego Alarcón Rojas", "4to Secundaria A", 15, "Masculino", 165, "Bajar de peso",
            new[] { 74.0, 74.6, 75.3, 76.1 }, 3, null),
        new("SEED-E2-03", "Camila Gutiérrez Paz", "4to Secundaria A", 16, "Femenino", 160, "Subir de peso",
            new[] { 46.0, 45.6, 45.2, 43.5 }, 1, null),
        new("SEED-E2-04", "Joaquín Mendoza Ticona", "5to Secundaria B", 17, "Masculino", 172, "Aumentar actividad física",
            new[] { 66.0, 66.2, 65.9 }, 4, null),
        new("SEED-E2-05", "Luciana Flores Quispe", "5to Secundaria B", 16, "Femenino", 155, "Bajar de peso",
            new[] { 80.0, 80.5, 81.2 }, 5, null),
        new("SEED-E2-06", "Sebastián Vargas Limachi", "5to Secundaria B", 17, "Masculino", 175, "Mantener peso saludable",
            new[] { 68.0, 68.3 }, 45, null) // medición desactualizada (> 30 días) para probar alertas
    };

    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("PerfilReportesSeed");

        try
        {
            await PerfilReportesSchema.AsegurarAsync(db);

            var docente = await AsegurarUsuarioAsync(db, EmailDocente, "Prof. Roberto Mendoza (Líder Equipo 2)", "Docente");
            var estudiante = await AsegurarUsuarioAsync(db, EmailEstudiante, "Valeria Choque Mamani", "Estudiante");
            await AsegurarUsuarioAsync(db, EmailNutricionista, "Lic. Andrea Paz Salinas (Equipo 2)", "Nutricionista");

            var hoy = DateTime.Now;
            var creados = 0;

            foreach (var e in Demo)
            {
                if (await db.PerfilesEstudiantes.AnyAsync(p => p.Documento == e.Documento))
                    continue;

                int? usuarioId = e.Email == EmailEstudiante ? estudiante.Id : null;
                if (usuarioId != null && await db.PerfilesEstudiantes.AnyAsync(p => p.UsuarioId == usuarioId))
                    usuarioId = null; // esa cuenta ya tiene ficha propia

                var ultimaFecha = hoy.AddDays(-e.DiasDesdeUltima);
                var primeraFecha = ultimaFecha.AddDays(-7 * (e.PesosSemanales.Length - 1));
                var pesoActual = e.PesosSemanales[^1];

                var perfil = new PerfilEstudiante
                {
                    UsuarioId = usuarioId,
                    NombreCompleto = e.Nombre,
                    Documento = e.Documento,
                    Curso = e.Curso,
                    FechaNacimiento = hoy.Date.AddYears(-e.Edad).AddMonths(-3),
                    Sexo = e.Sexo,
                    PesoKg = pesoActual,
                    TallaCm = e.Talla,
                    Objetivo = e.Objetivo,
                    Observaciones = "Registro de prueba (seed Equipo 2)",
                    RegistradoPorId = docente.Id,
                    FechaRegistro = primeraFecha,
                    FechaActualizacion = ultimaFecha
                };

                for (int i = 0; i < e.PesosSemanales.Length; i++)
                {
                    var peso = e.PesosSemanales[i];
                    var imc = CalculosNutricionales.CalcularImc(peso, e.Talla);
                    perfil.Mediciones.Add(new MedicionAntropometrica
                    {
                        FechaMedicion = primeraFecha.AddDays(7 * i),
                        PesoKg = peso,
                        TallaCm = e.Talla,
                        Imc = imc,
                        Clasificacion = CalculosNutricionales.Clasificar(imc),
                        Nota = i == 0 ? "Medición inicial al registrar al estudiante" : "Control semanal",
                        RegistradoPorId = docente.Id
                    });
                }

                db.PerfilesEstudiantes.Add(perfil);
                creados++;
            }

            await db.SaveChangesAsync();
            logger.LogInformation("[SEED Equipo 2] Cuentas Docente/Estudiante/Nutricionista verificadas. Estudiantes demo creados: {Creados}.", creados);
        }
        catch (Exception ex)
        {
            // No detiene la aplicación: el resto de módulos sigue funcionando.
            logger.LogError(ex, "[SEED Equipo 2] No se pudieron sembrar los datos del módulo Perfil y Reportes.");
        }
    }

    private static async Task<Usuario> AsegurarUsuarioAsync(AppDbContext db, string email, string nombre, string rol)
    {
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email);
        if (usuario != null) return usuario;

        usuario = new Usuario
        {
            NombreCompleto = nombre,
            Email = email,
            PasswordHash = DbInitializer.HashPassword(DbInitializer.DefaultSeedPassword),
            Rol = rol,
            EquipoAsignado = Equipo,
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }
}
