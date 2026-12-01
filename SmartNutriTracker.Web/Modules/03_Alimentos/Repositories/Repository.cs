using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;

namespace SmartNutriTracker.Web.Modules.Alimentos.Repositories;

/// <summary>
/// Implementación del repositorio genérico con Entity Framework Core (Práctica 23).
/// </summary>
public class Repository<T> : IRepository<T> where T : class
{
    protected readonly AppDbContext _context;
    protected readonly DbSet<T> _dbSet;

    public Repository(AppDbContext context)
    {
        _context = context;
        _dbSet = _context.Set<T>();
    }

    public async Task<IEnumerable<T>> ObtenerTodosAsync() => await _dbSet.AsNoTracking().ToListAsync();

    public async Task<T?> ObtenerPorIdAsync(int id) => await _dbSet.FindAsync(id);

    public async Task<PagedList<T>> ObtenerPaginadoAsync(int pageNumber, int pageSize) =>
        await PagedList<T>.CreateAsync(_dbSet.AsNoTracking(), pageNumber, pageSize);

    public async Task AgregarAsync(T entidad) => await _dbSet.AddAsync(entidad);

    public void Actualizar(T entidad) => _dbSet.Update(entidad);

    public void Eliminar(T entidad) => _dbSet.Remove(entidad);
}
