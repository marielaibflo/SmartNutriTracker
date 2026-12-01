using SmartNutriTracker.Web.Core.Data;

namespace SmartNutriTracker.Web.Modules.Alimentos.Repositories;

/// <summary>
/// Unidad de trabajo (Práctica 25): agrupa los repositorios del módulo y confirma
/// todos los cambios en una sola transacción con CompletarAsync().
/// </summary>
public interface IUnitOfWork : IDisposable
{
    IAlimentoRepository Alimentos { get; }
    IMenuRepository Menus { get; }
    IEvaluacionRepository Evaluaciones { get; }
    Task<int> CompletarAsync();
}

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public UnitOfWork(AppDbContext context, IAlimentoRepository alimentos, IMenuRepository menus, IEvaluacionRepository evaluaciones)
    {
        _context = context;
        Alimentos = alimentos;
        Menus = menus;
        Evaluaciones = evaluaciones;
    }

    public IAlimentoRepository Alimentos { get; }
    public IMenuRepository Menus { get; }
    public IEvaluacionRepository Evaluaciones { get; }

    public async Task<int> CompletarAsync() => await _context.SaveChangesAsync();

    // El AppDbContext lo libera el contenedor de dependencias (Scoped).
    public void Dispose() => GC.SuppressFinalize(this);
}
