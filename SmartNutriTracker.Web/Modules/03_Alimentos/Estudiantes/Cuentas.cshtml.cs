using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Estudiantes;

/// <summary>
/// Cuentas de estudiantes (solo Admin: el administrador da de alta a los estudiantes): genera y muestra en pantalla los códigos de activación (uno o varios a la vez)
/// para que cada estudiante cree su cuenta en /Account/Activar con su CI + código.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Admin")]
public class CuentasModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IActivacionCuentaService _activacion;

    public CuentasModel(AppDbContext db, IActivacionCuentaService activacion)
    {
        _db = db;
        _activacion = activacion;
    }

    public record Fila(int PerfilId, string Nombre, string Curso, string? Documento, string? EmailCuenta, DateTime? CodigoVigenteHasta);
    public record CodigoGenerado(int PerfilId, string Nombre, string Curso, string Documento, string Codigo, DateTime ExpiraUtc);

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public string? Ver { get; set; } // sin-cuenta | con-cuenta

    public List<Fila> Filas { get; private set; } = new();
    public List<CodigoGenerado> Generados { get; private set; } = new();
    public List<string> Errores { get; private set; } = new();
    public int TotalSinCuenta { get; private set; }
    public int TotalConCuenta { get; private set; }

    public async Task OnGetAsync() => await CargarAsync();

    public async Task<IActionResult> OnPostGenerarAsync(int perfilId)
    {
        await GenerarAsync(new[] { perfilId });
        await CargarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostGenerarTodosAsync()
    {
        var ids = await _db.PerfilesEstudiantes
            .Where(p => p.UsuarioId == null && p.Documento != null && p.Documento != "")
            .OrderBy(p => p.Curso).ThenBy(p => p.NombreCompleto)
            .Select(p => p.Id).ToListAsync();
        await GenerarAsync(ids);
        await CargarAsync();
        return Page();
    }

    private async Task GenerarAsync(IEnumerable<int> ids)
    {
        var yo = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
        foreach (var perfilId in ids)
        {
            var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == perfilId);
            if (perfil == null) continue;
            var (codigo, expira, error) = await _activacion.GenerarAsync(perfilId, yo);
            if (codigo != null && expira != null)
                Generados.Add(new CodigoGenerado(perfil.Id, perfil.NombreCompleto, perfil.Curso, perfil.Documento!, codigo, expira.Value));
            else if (error != null)
                Errores.Add($"{perfil.NombreCompleto}: {error}");
        }
    }

    private async Task CargarAsync()
    {
        var ahora = DateTime.UtcNow;
        var perfiles = await _db.PerfilesEstudiantes.AsNoTracking()
            .OrderBy(p => p.Curso).ThenBy(p => p.NombreCompleto)
            .Select(p => new { p.Id, p.NombreCompleto, p.Curso, p.Documento, p.UsuarioId })
            .ToListAsync();
        var usuarioIds = perfiles.Where(p => p.UsuarioId != null).Select(p => p.UsuarioId!.Value).ToList();
        var correos = await _db.Usuarios.AsNoTracking().Where(u => usuarioIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Email);
        var vigentes = await _db.CodigosActivacion.AsNoTracking()
            .Where(c => c.UsadoUtc == null && c.ExpiraUtc > ahora)
            .GroupBy(c => c.PerfilEstudianteId)
            .Select(g => new { PerfilId = g.Key, Hasta = g.Max(c => c.ExpiraUtc) })
            .ToDictionaryAsync(x => x.PerfilId, x => x.Hasta);

        var todas = perfiles.Select(p => new Fila(p.Id, p.NombreCompleto, p.Curso, p.Documento,
            p.UsuarioId is int uid && correos.TryGetValue(uid, out var mail) ? mail : null,
            vigentes.TryGetValue(p.Id, out var hasta) ? hasta : null)).ToList();

        TotalConCuenta = todas.Count(f => f.EmailCuenta != null);
        TotalSinCuenta = todas.Count - TotalConCuenta;

        IEnumerable<Fila> q = todas;
        if (Ver == "sin-cuenta") q = q.Where(f => f.EmailCuenta == null);
        else if (Ver == "con-cuenta") q = q.Where(f => f.EmailCuenta != null);
        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            var t = Buscar.Trim().ToLowerInvariant();
            q = q.Where(f => f.Nombre.ToLowerInvariant().Contains(t) || f.Curso.ToLowerInvariant().Contains(t)
                             || (f.Documento ?? "").ToLowerInvariant().Contains(t));
        }
        Filas = q.ToList();
    }
}
