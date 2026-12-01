using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Repositories;

/// <summary>Repositorio especializado de menús diarios (incluye detalles, alimentos y estudiante).</summary>
public interface IMenuRepository : IRepository<MenuDiario>
{
    Task<MenuDiario?> ObtenerConDetallesAsync(int id, bool tracking = false);
    Task<List<MenuDiario>> ListarAsync(string? tipoComida, string? buscar, int? estudianteId);
    Task<List<PerfilEstudiante>> ObtenerEstudiantesAsync();
    Task<bool> ExisteEstudianteAsync(int perfilId);
}

public class MenuRepository : Repository<MenuDiario>, IMenuRepository
{
    public MenuRepository(AppDbContext context) : base(context) { }

    public async Task<MenuDiario?> ObtenerConDetallesAsync(int id, bool tracking = false)
    {
        var query = _dbSet
            .Include(m => m.Estudiante)
            .Include(m => m.Detalles.OrderBy(d => d.Orden))
                .ThenInclude(d => d.Alimento)
            .AsQueryable();

        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(m => m.Id == id);
    }

    public async Task<List<MenuDiario>> ListarAsync(string? tipoComida, string? buscar, int? estudianteId)
    {
        var query = _dbSet
            .AsNoTracking()
            .Include(m => m.Estudiante)
            .Include(m => m.Detalles.OrderBy(d => d.Orden))
                .ThenInclude(d => d.Alimento)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(tipoComida))
            query = query.Where(m => m.TipoComida == tipoComida);

        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var texto = buscar.Trim().ToLower();
            query = query.Where(m => m.Nombre.ToLower().Contains(texto)
                                  || m.Detalles.Any(d => d.Alimento!.Nombre.ToLower().Contains(texto))
                                  || (m.Estudiante != null && m.Estudiante.NombreCompleto.ToLower().Contains(texto)));
        }

        if (estudianteId.HasValue)
            query = query.Where(m => m.PerfilEstudianteId == estudianteId);

        return await query
            .OrderByDescending(m => m.Fecha)
            .ThenByDescending(m => m.Id)
            .AsSplitQuery()
            .ToListAsync();
    }

    /// <summary>Fichas de estudiantes del Equipo 2 (incluye a los que todavía no tienen cuenta).</summary>
    public async Task<List<PerfilEstudiante>> ObtenerEstudiantesAsync() =>
        await _context.PerfilesEstudiantes.AsNoTracking()
            .OrderBy(p => p.NombreCompleto)
            .ToListAsync();

    public async Task<bool> ExisteEstudianteAsync(int perfilId) =>
        await _context.PerfilesEstudiantes.AnyAsync(p => p.Id == perfilId);
}
