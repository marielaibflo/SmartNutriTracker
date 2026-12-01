using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.Notificaciones.Models;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>Extensión parcial de AppDbContext para el Equipo 6 (Notificaciones y logs).</summary>
public partial class AppDbContext
{
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<LogSistema> LogsSistema => Set<LogSistema>();
}
