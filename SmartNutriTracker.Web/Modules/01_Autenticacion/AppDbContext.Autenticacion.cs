using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>
/// Extensión parcial de AppDbContext perteneciente exclusivamente al Equipo 1 (Módulo 01: Autenticación y Seguridad).
/// Permite agregar tablas del módulo sin editar Core/Data/AppDbContext.cs.
/// </summary>
public partial class AppDbContext
{
    public DbSet<AuditoriaAcceso> AuditoriasAcceso => Set<AuditoriaAcceso>();

    /// <summary>Catálogo de roles (Admin, Docente, Nutricionista, Estudiante, Médico, ...).</summary>
    public DbSet<RolSistema> RolesSistema => Set<RolSistema>();

    /// <summary>Bloqueos, cambio obligatorio de contraseña y vínculo con Google.</summary>
    public DbSet<SeguridadCuenta> SeguridadCuentas => Set<SeguridadCuenta>();

    /// <summary>Códigos de activación de cuenta para estudiantes.</summary>
    public DbSet<CodigoActivacion> CodigosActivacion => Set<CodigoActivacion>();

    /// <summary>Fotos de perfil de todos los usuarios.</summary>
    public DbSet<FotoPerfil> FotosPerfil => Set<FotoPerfil>();
}
