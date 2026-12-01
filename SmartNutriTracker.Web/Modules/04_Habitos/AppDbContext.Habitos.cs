using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Modules.Habitos.Models;

namespace SmartNutriTracker.Web.Core.Data;

/// <summary>
/// Extensión parcial de AppDbContext exclusiva para el Equipo 4 (Módulo 04: Registro de Hábitos).
/// </summary>
public partial class AppDbContext
{
    /// <summary>HU-20 / HU-22: registro diario de hábitos (uno por estudiante y día).</summary>
    public DbSet<RegistroHabito> RegistrosHabitos => Set<RegistroHabito>();

    /// <summary>HU-19: alimentos consumidos realmente en cada comida del día.</summary>
    public DbSet<ConsumoAlimento> ConsumosAlimentos => Set<ConsumoAlimento>();

    /// <summary>Metas diarias que el nutricionista asigna a cada estudiante.</summary>
    public DbSet<MetaHabitos> MetasHabitos => Set<MetaHabitos>();
}
