using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>
/// Extensión parcial de AppDbContext exclusiva para el Equipo 2 (Módulo 02: Perfil y Reportes).
/// Declara las tablas del módulo sin modificar Core/Data/AppDbContext.cs.
/// </summary>
public partial class AppDbContext
{
    public DbSet<PerfilEstudiante> PerfilesEstudiantes => Set<PerfilEstudiante>();
    public DbSet<MedicionAntropometrica> MedicionesAntropometricas => Set<MedicionAntropometrica>();
}
