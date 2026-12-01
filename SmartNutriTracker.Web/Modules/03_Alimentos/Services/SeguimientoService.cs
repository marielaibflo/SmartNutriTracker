using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.Notificaciones.Services;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>Quién realiza la acción (de la sesión).</summary>
public record ActorSeguimiento(int UsuarioId, string Rol, string Nombre)
{
    public bool EsPersonal => Rol is "Nutricionista" or "Médico" or "Admin";
}

public class ComentarioDto
{
    public int Id { get; set; }
    public string Autor { get; set; } = string.Empty;
    public int AutorUsuarioId { get; set; }
    public string RolAutor { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
    public string Tema { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
}

public class DerivacionDto
{
    public int Id { get; set; }
    public int PerfilEstudianteId { get; set; }
    public string Estudiante { get; set; } = string.Empty;
    public string Curso { get; set; } = string.Empty;
    public int? UsuarioEstudianteId { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public string Prioridad { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string CreadoPor { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public string? NotaMedico { get; set; }
    public string? AtendidoPor { get; set; }
    public DateTime? FechaAtencion { get; set; }
}

public class ComidaPlanDto
{
    public int MenuId { get; set; }
    public string TipoComida { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public double Calorias { get; set; }
    public List<string> Alimentos { get; set; } = new();
}

public class DiaPlanDto
{
    public DateTime Fecha { get; set; }
    public List<ComidaPlanDto> Comidas { get; set; } = new();
    public double Calorias => Math.Round(Comidas.Sum(c => c.Calorias));
}

/// <summary>Datos de la sección "Comentarios y consulta médica" de la ficha.</summary>
public class SeguimientoVistaDto
{
    public int PerfilEstudianteId { get; set; }
    public bool EsEstudiante { get; set; }
    public int UsuarioActualId { get; set; }
    public List<ComentarioDto> Comentarios { get; set; } = new();
    public List<DerivacionDto> Derivaciones { get; set; } = new();
    public DerivacionDto? Pendiente => Derivaciones.FirstOrDefault(d => d.Estado == "Pendiente");
}

public interface ISeguimientoService
{
    Task<List<ComentarioDto>> ComentariosAsync(int perfilId);
    Task<SeguimientoVistaDto> VistaAsync(int perfilId, ActorSeguimiento actor);
    Task<ResultadoServicio<int>> ComentarAsync(int perfilId, ActorSeguimiento actor, string? texto, bool consultaMedica);
    Task<ResultadoServicio<int>> DerivarAsync(int perfilId, ActorSeguimiento actor, string? motivo, string prioridad);
    Task<List<DerivacionDto>> DerivacionesAsync(string? estado = null, int? perfilId = null);
    Task<ResultadoServicio<int>> AtenderAsync(int derivacionId, ActorSeguimiento actor, string? nota);
    Task<int> DerivacionesPendientesAsync();
    Task<List<DiaPlanDto>> PlanSemanalAsync(int perfilId, DateTime lunes);
    Task<ResultadoServicio<int>> GenerarSemanaAsync(int perfilId, DateTime lunes, ActorSeguimiento actor);
}

/// <summary>
/// Equipo 3 – seguimiento del estudiante: comentarios con el nutricionista, derivación al médico
/// ("consulta a tu médico") y plan semanal de menús.
/// </summary>
public class SeguimientoService : ISeguimientoService
{
    private static readonly string[] OrdenComidas = { "Desayuno", "Almuerzo", "Merienda", "Cena" };
    private readonly AppDbContext _db;
    private readonly INotificacionesService _notificaciones;
    private readonly IRecomendacionesService _recomendaciones;

    public SeguimientoService(AppDbContext db, INotificacionesService notificaciones, IRecomendacionesService recomendaciones)
    {
        _db = db;
        _notificaciones = notificaciones;
        _recomendaciones = recomendaciones;
    }

    public static DateTime Lunes(DateTime fecha) => fecha.Date.AddDays(-(((int)fecha.DayOfWeek + 6) % 7));

    public async Task<SeguimientoVistaDto> VistaAsync(int perfilId, ActorSeguimiento actor) => new()
    {
        PerfilEstudianteId = perfilId, EsEstudiante = actor.Rol == "Estudiante", UsuarioActualId = actor.UsuarioId,
        Comentarios = await ComentariosAsync(perfilId), Derivaciones = await DerivacionesAsync(null, perfilId)
    };

    // ------------------------------------------------------------------ comentarios
    public Task<List<ComentarioDto>> ComentariosAsync(int perfilId) =>
        _db.ComentariosEstudiantes.AsNoTracking().Where(c => c.PerfilEstudianteId == perfilId)
            .OrderBy(c => c.Fecha).ThenBy(c => c.Id)
            .Select(c => new ComentarioDto
            {
                Id = c.Id, Autor = c.Autor, AutorUsuarioId = c.AutorUsuarioId, RolAutor = c.RolAutor, Texto = c.Texto, Tema = c.Tema, Fecha = c.Fecha
            }).ToListAsync();

    public async Task<ResultadoServicio<int>> ComentarAsync(int perfilId, ActorSeguimiento actor, string? texto, bool consultaMedica)
    {
        texto = texto?.Trim();
        if (string.IsNullOrEmpty(texto) || texto.Length < 2) return ResultadoServicio<int>.Invalido("Texto", "Escribe tu comentario.");
        if (texto.Length > 500) return ResultadoServicio<int>.Invalido("Texto", "El comentario puede tener hasta 500 caracteres.");
        var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == perfilId);
        if (perfil == null) return ResultadoServicio<int>.NoEncontrado("El estudiante no existe.");
        var esEstudiante = actor.Rol == "Estudiante";
        if (esEstudiante && perfil.UsuarioId != actor.UsuarioId) return ResultadoServicio<int>.Invalido("Perfil", "Solo puedes comentar en tu propia ficha.");
        if (!esEstudiante && !actor.EsPersonal) return ResultadoServicio<int>.Invalido("Rol", "No tienes permiso para comentar.");

        var c = new ComentarioEstudiante
        {
            PerfilEstudianteId = perfilId, AutorUsuarioId = actor.UsuarioId, Autor = Cortar(actor.Nombre, 120), RolAutor = actor.Rol,
            Texto = texto, Tema = consultaMedica ? "Consulta médica" : "General"
        };
        _db.ComentariosEstudiantes.Add(c);
        await _db.SaveChangesAsync();

        if (esEstudiante)
        {
            var destinatarios = await _notificaciones.UsuariosConRolAsync("Nutricionista", "Médico");
            await _notificaciones.NotificarAsync(destinatarios, "Alerta", consultaMedica ? "Alta" : "Info",
                consultaMedica ? $"{perfil.NombreCompleto} pide una consulta médica" : $"Nuevo comentario de {perfil.NombreCompleto}",
                Cortar(texto, 300), $"/Modules/03_Alimentos/Estudiantes/Ficha/{perfilId}#comentarios", perfilId, perfil.NombreCompleto);
        }
        else if (perfil.UsuarioId is int est)
        {
            await _notificaciones.NotificarAsync(new[] { est }, "Recordatorio", "Info", $"{actor.Nombre} respondió tu comentario",
                Cortar(texto, 300), "/Modules/03_Alimentos/MiNutricion#comentarios", perfilId, actor.Nombre);
        }
        return ResultadoServicio<int>.Ok(c.Id, "Comentario enviado.");
    }

    // ------------------------------------------------------------------ derivación médica
    public async Task<ResultadoServicio<int>> DerivarAsync(int perfilId, ActorSeguimiento actor, string? motivo, string prioridad)
    {
        if (!actor.EsPersonal) return ResultadoServicio<int>.Invalido("Rol", "Solo el personal de salud puede derivar al médico.");
        motivo = motivo?.Trim();
        if (string.IsNullOrEmpty(motivo) || motivo.Length < 5) return ResultadoServicio<int>.Invalido("Motivo", "Escribe el motivo de la derivación (mínimo 5 letras).");
        if (motivo.Length > 500) motivo = motivo[..500];
        prioridad = prioridad == "Alta" ? "Alta" : "Media";
        var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == perfilId);
        if (perfil == null) return ResultadoServicio<int>.NoEncontrado("El estudiante no existe.");
        if (await _db.DerivacionesMedicas.AnyAsync(d => d.PerfilEstudianteId == perfilId && d.Estado == "Pendiente"))
            return ResultadoServicio<int>.Conflicto("El estudiante ya tiene una derivación pendiente con el médico.");

        var d = new DerivacionMedica
        {
            PerfilEstudianteId = perfilId, Motivo = motivo, Prioridad = prioridad, CreadoPorUsuarioId = actor.UsuarioId, CreadoPor = Cortar(actor.Nombre, 120)
        };
        _db.DerivacionesMedicas.Add(d);
        await _db.SaveChangesAsync();

        var medicos = await _notificaciones.UsuariosConRolAsync("Médico");
        await _notificaciones.NotificarAsync(medicos, "Alerta", prioridad, $"Derivación médica: {perfil.NombreCompleto}", motivo,
            "/Modules/03_Alimentos/Derivaciones", perfilId, actor.Nombre);
        if (perfil.UsuarioId is int est)
            await _notificaciones.NotificarAsync(new[] { est }, "Recordatorio", "Media", "Consulta a tu médico",
                "Tu nutricionista te derivó al médico escolar. Acércate a la enfermería del colegio para tu consulta.",
                "/Modules/03_Alimentos/MiNutricion", perfilId, actor.Nombre);
        return ResultadoServicio<int>.Ok(d.Id, "Estudiante derivado al médico escolar.");
    }

    public async Task<List<DerivacionDto>> DerivacionesAsync(string? estado = null, int? perfilId = null)
    {
        var q = _db.DerivacionesMedicas.AsNoTracking().Include(d => d.Estudiante).AsQueryable();
        if (estado is "Pendiente" or "Atendida") q = q.Where(d => d.Estado == estado);
        if (perfilId != null) q = q.Where(d => d.PerfilEstudianteId == perfilId);
        var lista = await q.ToListAsync();
        return lista.OrderBy(d => d.Estado == "Pendiente" ? 0 : 1).ThenBy(d => d.Prioridad == "Alta" ? 0 : 1).ThenByDescending(d => d.Fecha)
            .Select(d => new DerivacionDto
            {
                Id = d.Id, PerfilEstudianteId = d.PerfilEstudianteId, Estudiante = d.Estudiante?.NombreCompleto ?? "", Curso = d.Estudiante?.Curso ?? "",
                UsuarioEstudianteId = d.Estudiante?.UsuarioId, Motivo = d.Motivo, Prioridad = d.Prioridad, Estado = d.Estado, CreadoPor = d.CreadoPor,
                Fecha = d.Fecha, NotaMedico = d.NotaMedico, AtendidoPor = d.AtendidoPor, FechaAtencion = d.FechaAtencion
            }).ToList();
    }

    public async Task<ResultadoServicio<int>> AtenderAsync(int derivacionId, ActorSeguimiento actor, string? nota)
    {
        if (!actor.EsPersonal) return ResultadoServicio<int>.Invalido("Rol", "Solo el personal de salud puede registrar la atención.");
        nota = nota?.Trim();
        if (string.IsNullOrEmpty(nota) || nota.Length < 3) return ResultadoServicio<int>.Invalido("Nota", "Escribe la nota de la consulta.");
        var d = await _db.DerivacionesMedicas.Include(x => x.Estudiante).FirstOrDefaultAsync(x => x.Id == derivacionId);
        if (d == null) return ResultadoServicio<int>.NoEncontrado("La derivación no existe.");
        if (d.Estado == "Atendida") return ResultadoServicio<int>.Conflicto("La derivación ya fue atendida.");
        d.Estado = "Atendida";
        d.NotaMedico = nota.Length > 800 ? nota[..800] : nota;
        d.AtendidoPor = Cortar(actor.Nombre, 120);
        d.FechaAtencion = DateTime.Now;
        await _db.SaveChangesAsync();
        await _notificaciones.NotificarAsync(new[] { d.CreadoPorUsuarioId }, "Recordatorio", "Info",
            $"El médico atendió a {d.Estudiante?.NombreCompleto}", d.NotaMedico, $"/Modules/03_Alimentos/Estudiantes/Ficha/{d.PerfilEstudianteId}#comentarios",
            d.PerfilEstudianteId, actor.Nombre);
        return ResultadoServicio<int>.Ok(d.Id, "Consulta registrada.");
    }

    public Task<int> DerivacionesPendientesAsync() => _db.DerivacionesMedicas.CountAsync(d => d.Estado == "Pendiente");

    // ------------------------------------------------------------------ plan semanal
    public async Task<List<DiaPlanDto>> PlanSemanalAsync(int perfilId, DateTime lunes)
    {
        lunes = Lunes(lunes);
        var fin = lunes.AddDays(7);
        var menus = await _db.MenusDiarios.AsNoTracking()
            .Where(m => m.PerfilEstudianteId == perfilId && m.Fecha >= lunes && m.Fecha < fin)
            .Include(m => m.Detalles).ThenInclude(d => d.Alimento)
            .ToListAsync();
        return Enumerable.Range(0, 7).Select(i =>
        {
            var dia = lunes.AddDays(i);
            return new DiaPlanDto
            {
                Fecha = dia,
                Comidas = menus.Where(m => m.Fecha.Date == dia)
                    .OrderBy(m => Array.IndexOf(OrdenComidas, m.TipoComida) is var x && x < 0 ? 9 : x).ThenBy(m => m.Id)
                    .Select(m => new ComidaPlanDto
                    {
                        MenuId = m.Id, TipoComida = m.TipoComida, Nombre = m.Nombre,
                        Calorias = Math.Round(m.Detalles.Where(d => d.Alimento != null).Sum(d => NutricionCalculadora.CalcularItem(d.Alimento!, d.Cantidad, d.Unidad).Calorias)),
                        Alimentos = m.Detalles.Where(d => d.Alimento != null).Select(d => d.Alimento!.Nombre).ToList()
                    }).ToList()
            };
        }).ToList();
    }

    /// <summary>Completa con el motor de recomendaciones (Equipo 5) los días de la semana que no tienen menú.</summary>
    public async Task<ResultadoServicio<int>> GenerarSemanaAsync(int perfilId, DateTime lunes, ActorSeguimiento actor)
    {
        if (!actor.EsPersonal) return ResultadoServicio<int>.Invalido("Rol", "Solo el personal de salud asigna menús.");
        lunes = Lunes(lunes);
        var plan = await PlanSemanalAsync(perfilId, lunes);
        var dias = 0;
        foreach (var dia in plan.Where(d => d.Comidas.Count == 0))
        {
            var r = await _recomendaciones.AsignarAsync(perfilId, dia.Fecha, dia.Fecha.DayOfYear + perfilId, actor.Nombre);
            if (!r.Exito) return dias == 0 ? ResultadoServicio<int>.Invalido("Plan", r.Mensaje) : ResultadoServicio<int>.Ok(dias, $"Se completaron {dias} días.");
            dias++;
        }
        if (dias == 0) return ResultadoServicio<int>.Ok(0, "La semana ya tenía menús todos los días.");

        var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstAsync(p => p.Id == perfilId);
        if (perfil.UsuarioId is int est)
            await _notificaciones.NotificarAsync(new[] { est }, "Recordatorio", "Info", "Tienes un nuevo plan semanal",
                $"Tu nutricionista asignó tus menús de la semana del {lunes:dd/MM} al {lunes.AddDays(6):dd/MM}.",
                $"/Modules/03_Alimentos/Menus/PlanSemanal?semana={lunes:yyyy-MM-dd}", perfilId, actor.Nombre);
        return ResultadoServicio<int>.Ok(dias, $"Plan semanal listo: se asignaron menús a {dias} día(s).");
    }

    private static string Cortar(string t, int max) => t.Length <= max ? t : t[..max];
}
