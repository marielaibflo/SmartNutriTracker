using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Repositories;

/// <summary>Repositorio especializado de alimentos (Práctica 25): consultas LINQ propias del catálogo.</summary>
public interface IAlimentoRepository : IRepository<Alimento>
{
    Task<PagedList<Alimento>> BuscarAsync(AlimentoFiltroDto filtro);
    Task<bool> ExisteNombreAsync(string nombre, int? excluirId = null);
    Task<int> ContarUsoEnMenusAsync(int alimentoId);
    Task<List<Alimento>> ObtenerPorIdsAsync(IEnumerable<int> ids);
    Task<List<Alimento>> ObtenerParaSelectorAsync();
    Task<int> ContarAsync();
}

public class AlimentoRepository : Repository<Alimento>, IAlimentoRepository
{
    public AlimentoRepository(AppDbContext context) : base(context) { }

    public async Task<PagedList<Alimento>> BuscarAsync(AlimentoFiltroDto filtro)
    {
        var query = _dbSet.AsNoTracking().AsQueryable();

        // 1. Búsqueda por nombre o categoría
        if (!string.IsNullOrWhiteSpace(filtro.Buscar))
        {
            var texto = filtro.Buscar.Trim().ToLower();
            query = query.Where(a => a.Nombre.ToLower().Contains(texto) || a.Categoria.ToLower().Contains(texto));
        }

        // 2. Chips de categoría, saludables y favoritos
        if (!string.IsNullOrWhiteSpace(filtro.Categoria))
            query = query.Where(a => a.Categoria == filtro.Categoria);

        if (filtro.Favoritos)
            query = query.Where(a => a.EsFavorito);

        if (filtro.Saludables)
            query = query.Where(a => a.Calorias <= NutricionCalculadora.SaludableMaxCalorias
                                  && a.Grasas <= NutricionCalculadora.SaludableMaxGrasas);

        // 3. Filtros avanzados
        if (filtro.CaloriasMin.HasValue) query = query.Where(a => a.Calorias >= filtro.CaloriasMin.Value);
        if (filtro.CaloriasMax.HasValue) query = query.Where(a => a.Calorias <= filtro.CaloriasMax.Value);
        if (filtro.ProteinasMin.HasValue) query = query.Where(a => a.Proteinas >= filtro.ProteinasMin.Value);

        // 4. Orden
        query = filtro.Orden switch
        {
            "calorias_asc" => query.OrderBy(a => a.Calorias).ThenBy(a => a.Nombre),
            "calorias_desc" => query.OrderByDescending(a => a.Calorias).ThenBy(a => a.Nombre),
            "proteinas_desc" => query.OrderByDescending(a => a.Proteinas).ThenBy(a => a.Nombre),
            "recientes" => query.OrderByDescending(a => a.Id),
            _ => query.OrderBy(a => a.Nombre)
        };

        // 5. Paginación (Skip / Take)
        return await PagedList<Alimento>.CreateAsync(query, filtro.Pagina, filtro.TamanoPagina);
    }

    public async Task<bool> ExisteNombreAsync(string nombre, int? excluirId = null)
    {
        var n = nombre.Trim().ToLower();
        return await _dbSet.AnyAsync(a => a.Nombre.ToLower() == n && (excluirId == null || a.Id != excluirId));
    }

    public async Task<int> ContarUsoEnMenusAsync(int alimentoId) =>
        await _context.MenuDetalles.CountAsync(d => d.AlimentoId == alimentoId);

    public async Task<List<Alimento>> ObtenerPorIdsAsync(IEnumerable<int> ids)
    {
        var lista = ids.Distinct().ToList();
        return await _dbSet.AsNoTracking().Where(a => lista.Contains(a.Id)).ToListAsync();
    }

    public async Task<List<Alimento>> ObtenerParaSelectorAsync() =>
        await _dbSet.AsNoTracking().OrderBy(a => a.Nombre).ToListAsync();

    public async Task<int> ContarAsync() => await _dbSet.CountAsync();
}
