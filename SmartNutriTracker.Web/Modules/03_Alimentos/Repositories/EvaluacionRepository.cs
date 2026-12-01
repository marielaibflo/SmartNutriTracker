using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;

namespace SmartNutriTracker.Web.Modules.Alimentos.Repositories;

/// <summary>Repositorio especializado de evaluaciones nutricionales.</summary>
public interface IEvaluacionRepository : IRepository<EvaluacionNutricional>
{
    Task<EvaluacionNutricional?> ObtenerConEstudianteAsync(int id, bool tracking = false);
    Task<List<EvaluacionNutricional>> ListarPorEstudianteAsync(int perfilId);
    Task<Dictionary<int, EvaluacionNutricional>> UltimasPorEstudianteAsync(bool soloConfirmadas);
    Task<EvaluacionNutricional?> UltimaConfirmadaAsync(int perfilId);
    Task<PerfilEstudiante?> ObtenerPerfilAsync(int perfilId, bool tracking = false);
    Task<PerfilEstudiante?> ObtenerPerfilPorUsuarioAsync(int usuarioId);
    Task<List<PerfilEstudiante>> ListarPerfilesAsync(string? buscar);
    Task<Dictionary<int, int>> ContarMenusPorEstudianteAsync();
    void AgregarMedicion(MedicionAntropometrica medicion);
}

public class EvaluacionRepository : Repository<EvaluacionNutricional>, IEvaluacionRepository
{
    public EvaluacionRepository(AppDbContext context) : base(context) { }

    public async Task<EvaluacionNutricional?> ObtenerConEstudianteAsync(int id, bool tracking = false)
    {
        var q = _dbSet.Include(e => e.PerfilEstudiante).AsQueryable();
        if (!tracking) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task<List<EvaluacionNutricional>> ListarPorEstudianteAsync(int perfilId) =>
        await _dbSet.AsNoTracking()
            .Where(e => e.PerfilEstudianteId == perfilId)
            .OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id)
            .ToListAsync();

    /// <summary>Última evaluación de cada estudiante (clave: PerfilEstudianteId).</summary>
    public async Task<Dictionary<int, EvaluacionNutricional>> UltimasPorEstudianteAsync(bool soloConfirmadas)
    {
        var q = _dbSet.AsNoTracking();
        if (soloConfirmadas) q = q.Where(e => e.Estado == "Confirmado");
        var lista = await q.ToListAsync();
        return lista.GroupBy(e => e.PerfilEstudianteId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id).First());
    }

    public async Task<EvaluacionNutricional?> UltimaConfirmadaAsync(int perfilId) =>
        await _dbSet.AsNoTracking()
            .Where(e => e.PerfilEstudianteId == perfilId && e.Estado == "Confirmado")
            .OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id)
            .FirstOrDefaultAsync();

    public async Task<PerfilEstudiante?> ObtenerPerfilAsync(int perfilId, bool tracking = false)
    {
        var q = _context.PerfilesEstudiantes.AsQueryable();
        if (!tracking) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(p => p.Id == perfilId);
    }

    public async Task<PerfilEstudiante?> ObtenerPerfilPorUsuarioAsync(int usuarioId) =>
        await _context.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);

    public async Task<List<PerfilEstudiante>> ListarPerfilesAsync(string? buscar)
    {
        var q = _context.PerfilesEstudiantes.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var t = buscar.Trim().ToLower();
            q = q.Where(p => p.NombreCompleto.ToLower().Contains(t) || p.Curso.ToLower().Contains(t)
                          || (p.Documento != null && p.Documento.ToLower().Contains(t)));
        }
        return await q.OrderBy(p => p.Curso).ThenBy(p => p.NombreCompleto).ToListAsync();
    }

    public async Task<Dictionary<int, int>> ContarMenusPorEstudianteAsync() =>
        await _context.MenusDiarios.AsNoTracking()
            .Where(m => m.PerfilEstudianteId != null)
            .GroupBy(m => m.PerfilEstudianteId!.Value)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Total);

    /// <summary>Agrega una medición al historial del Equipo 2 (se confirma con CompletarAsync).</summary>
    public void AgregarMedicion(MedicionAntropometrica medicion) => _context.MedicionesAntropometricas.Add(medicion);
}
