using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using System.Text.RegularExpressions;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Services;

/// <summary>
/// EnsureCreated no agrega tablas nuevas a una base SQLite que ya existe.
/// Este asegurador crea la tabla RolesSistema si falta y siembra los 4 roles base,
/// sin tocar Program.cs ni Core/ (mismo patrón que PerfilReportesSchema).
/// </summary>
public static class RolesSchema
{
    private static readonly SemaphoreSlim Candado = new(1, 1);
    private static bool _listo;

    private static readonly (string Nombre, string Icono, string Descripcion)[] RolesBase =
    {
        ("Estudiante", "👩‍🎓", "Registra sus hábitos y consulta su perfil."),
        ("Docente", "👨‍🏫", "Registra estudiantes y revisa reportes."),
        ("Nutricionista", "🥗", "Gestiona alimentos y recomendaciones."),
        ("Médico", "🩺", "Atiende la salud de los estudiantes."),
        ("Admin", "🛡️", "Administra usuarios y seguridad.")
    };

    public static async Task AsegurarAsync(AppDbContext db)
    {
        if (_listo) return;

        await Candado.WaitAsync();
        try
        {
            if (_listo) return;

            if (db.Database.IsSqlite())
            {
                await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS ""RolesSistema"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_RolesSistema"" PRIMARY KEY AUTOINCREMENT,
                    ""Nombre"" TEXT NOT NULL,
                    ""Descripcion"" TEXT NULL,
                    ""Icono"" TEXT NOT NULL,
                    ""EsBase"" INTEGER NOT NULL,
                    ""FechaCreacion"" TEXT NOT NULL
                )");
                await db.Database.ExecuteSqlRawAsync(
                    @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_RolesSistema_Nombre"" ON ""RolesSistema"" (""Nombre"")");
            }

            // Comparar sin tildes ni mayúsculas: si ya existe "Medico" no se duplica como "Médico".
            var existentes = await db.RolesSistema.ToListAsync();
            foreach (var (nombre, icono, descripcion) in RolesBase)
            {
                var previo = existentes.FirstOrDefault(r => Normalizar(r.Nombre) == Normalizar(nombre));
                if (previo != null)
                {
                    previo.EsBase = true;
                    if (string.IsNullOrWhiteSpace(previo.Descripcion)) previo.Descripcion = descripcion;
                }
                else
                {
                    db.RolesSistema.Add(new RolSistema
                    {
                        Nombre = nombre,
                        Icono = icono,
                        Descripcion = descripcion,
                        EsBase = true,
                        FechaCreacion = DateTime.UtcNow
                    });
                }
            }
            await db.SaveChangesAsync();

            // Cuenta de prueba del rol Médico (contraseña semilla), solo si no hay ningún médico.
            var rolMedico = (await db.RolesSistema.ToListAsync()).First(r => Normalizar(r.Nombre) == "medico").Nombre;
            var hayMedico = await db.Usuarios.AnyAsync(u => u.Rol == rolMedico);
            if (!hayMedico && !await db.Usuarios.AnyAsync(u => u.Email == "medico@innovare.edu.bo"))
            {
                db.Usuarios.Add(new SmartNutriTracker.Web.Core.Models.Usuario
                {
                    NombreCompleto = "Dr. Andrés Rocha (Médico escolar)",
                    Email = "medico@innovare.edu.bo",
                    PasswordHash = DbInitializer.HashPassword(DbInitializer.DefaultSeedPassword),
                    Rol = rolMedico,
                    EquipoAsignado = "Enfermería / Salud",
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }

            _listo = true;
        }
        finally
        {
            Candado.Release();
        }
    }

    /// <summary>
    /// Registra en el catálogo cualquier rol que ya usen los usuarios pero que falte en la tabla
    /// (ej. una cuenta "Médico" creada antes de que existiera el catálogo). Se llama en cada carga.
    /// </summary>
    public static async Task SincronizarAsync(AppDbContext db)
    {
        await AsegurarAsync(db);
        var enCatalogo = (await db.RolesSistema.Select(r => r.Nombre).ToListAsync())
            .Select(Normalizar).ToHashSet();
        var usados = await db.Usuarios.Select(u => u.Rol).Distinct().ToListAsync();
        var faltan = usados.Where(r => !string.IsNullOrWhiteSpace(r) && enCatalogo.Add(Normalizar(r))).ToList();
        if (faltan.Count == 0) return;

        foreach (var nombre in faltan)
        {
            db.RolesSistema.Add(new RolSistema
            {
                Nombre = nombre,
                Icono = nombre.ToLower().StartsWith("m") && nombre.ToLower().Contains("dico") ? "🩺" : "👤",
                EsBase = false,
                FechaCreacion = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Minúsculas y sin tildes, para comparar nombres de rol ("Médico" == "medico").</summary>
    public static string Normalizar(string texto)
    {
        var d = texto.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder();
        foreach (var c in d)
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString();
    }

    /// <summary>Normaliza el nombre y devuelve un error si no es válido.</summary>
    public static (string Nombre, string? Error) ValidarNombre(string? entrada)
    {
        var nombre = Regex.Replace((entrada ?? string.Empty).Trim(), @"\s+", " ");
        if (nombre.Length == 0) return (nombre, "Escribe el nombre del rol (ej. Médico).");
        if (nombre.Length < 3 || nombre.Length > 40) return (nombre, "El nombre del rol debe tener entre 3 y 40 caracteres.");
        if (!Regex.IsMatch(nombre, @"^[A-Za-zÁÉÍÓÚÜÑáéíóúüñ ]+$"))
            return (nombre, "El nombre del rol solo puede tener letras y espacios (ej. Médico).");
        if (nombre.Contains(','))
            return (nombre, "El nombre del rol no puede tener comas.");
        return (nombre, null);
    }

    /// <summary>
    /// Devuelve el rol con ese nombre (sin importar mayúsculas) o lo crea si no existe.
    /// No guarda cambios: el llamador hace SaveChanges.
    /// </summary>
    public static async Task<(RolSistema? Rol, bool Creado, string? Error)> ObtenerOCrearAsync(
        AppDbContext db, string? nombreEntrada, string? icono, string? descripcion)
    {
        await AsegurarAsync(db);
        var (nombre, error) = ValidarNombre(nombreEntrada);
        if (error != null) return (null, false, error);

        var clave = Normalizar(nombre);
        var existente = (await db.RolesSistema.ToListAsync()).FirstOrDefault(r => Normalizar(r.Nombre) == clave);
        if (existente != null) return (existente, false, null);

        var rol = new RolSistema
        {
            Nombre = nombre,
            Icono = string.IsNullOrWhiteSpace(icono) ? "👤" : icono.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            EsBase = false,
            FechaCreacion = DateTime.UtcNow
        };
        db.RolesSistema.Add(rol);
        return (rol, true, null);
    }
}
