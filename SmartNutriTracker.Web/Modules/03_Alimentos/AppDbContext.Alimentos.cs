using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>
/// Extensión parcial de AppDbContext exclusiva para el Equipo 3 (Módulo 03: Gestión de Alimentos).
/// Las relaciones y restricciones se configuran con Data Annotations dentro de Models/
/// para no ocupar OnModelCreatingPartial (que es único y compartido entre los 6 equipos).
/// </summary>
public partial class AppDbContext
{
    public DbSet<Alimento> Alimentos => Set<Alimento>();
    public DbSet<MenuDiario> MenusDiarios => Set<MenuDiario>();
    public DbSet<MenuDetalle> MenuDetalles => Set<MenuDetalle>();
    public DbSet<EvaluacionNutricional> EvaluacionesNutricionales => Set<EvaluacionNutricional>();
    public DbSet<ComentarioEstudiante> ComentariosEstudiantes => Set<ComentarioEstudiante>();
    public DbSet<DerivacionMedica> DerivacionesMedicas => Set<DerivacionMedica>();
}
