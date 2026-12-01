namespace SmartNutriTracker.Web.Modules.Alimentos.Repositories;

/// <summary>
/// Repositorio genérico (Práctica 23). Los cambios se confirman con IUnitOfWork.CompletarAsync() (Práctica 25).
/// </summary>
public interface IRepository<T> where T : class
{
    Task<IEnumerable<T>> ObtenerTodosAsync();
    Task<T?> ObtenerPorIdAsync(int id);
    Task<PagedList<T>> ObtenerPaginadoAsync(int pageNumber, int pageSize);
    Task AgregarAsync(T entidad);
    void Actualizar(T entidad);
    void Eliminar(T entidad);
}
