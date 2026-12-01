using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Notificaciones.DTOs;
using SmartNutriTracker.Web.Modules.Notificaciones.Models;
using SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;
using SmartNutriTracker.Web.Modules.Recomendaciones.Services;

namespace SmartNutriTracker.Web.Modules.Notificaciones.Services;

/// <summary>Quién usa el servicio (sale de la sesión o del token JWT).</summary>
public record Usuario6(int Id, string Rol, string Nombre)
{
    public bool EsPersonal => Rol is "Nutricionista" or "Médico" or "Admin" or "Docente";
}

public interface INotificacionesService
{
    Task<List<NotificacionDto>> ListarAsync(int usuarioId, string? tipo = null, bool soloNoLeidas = false, int cantidad = 100);
    Task<ResumenNotificacionesDto> ResumenAsync(int usuarioId);
    Task<bool> MarcarLeidaAsync(int id, int usuarioId);
    Task<int> MarcarTodasLeidasAsync(int usuarioId);
    Task<ResultadoServicio<int>> CrearAsync(NotificacionCrearDto dto, Usuario6 remitente);
    Task<List<DestinoDto>> DestinosAsync(Usuario6 usuario);
    Task<int> GenerarAsync(DateTime ahora, CancellationToken ct = default);
    Task<List<LogDto>> LogsAsync(FiltroLogsDto filtro);

    /// <summary>Envía una notificación del sistema a varios usuarios (la usan otros módulos).</summary>
    Task<int> NotificarAsync(IEnumerable<int> usuarios, string tipo, string severidad, string titulo, string mensaje,
        string? enlace = null, int? perfilId = null, string origen = "Sistema");

    /// <summary>Ids de los usuarios activos con alguno de los roles.</summary>
    Task<List<int>> UsuariosConRolAsync(params string[] roles);
}

/// <summary>
/// Equipo 6 – HU-27 (alertas al docente y al personal de salud), HU-28 (recordatorios diarios dentro del sistema).
/// </summary>
public class NotificacionesService : INotificacionesService
{
    /// <summary>Hora desde la que se recuerda registrar los hábitos del día.</summary>
    public const int HoraRecordatorioHabitos = 8;

    private readonly AppDbContext _db;

    public NotificacionesService(AppDbContext db)
    {
        _db = db;
    }

    // ------------------------------------------------------------------ bandeja
    public async Task<List<NotificacionDto>> ListarAsync(int usuarioId, string? tipo = null, bool soloNoLeidas = false, int cantidad = 100)
    {
        var q = _db.Notificaciones.AsNoTracking().Where(n => n.UsuarioId == usuarioId);
        if (tipo is "Alerta" or "Recordatorio") q = q.Where(n => n.Tipo == tipo);
        if (soloNoLeidas) q = q.Where(n => !n.Leida);
        return await q.OrderBy(n => n.Leida).ThenByDescending(n => n.FechaCreacion).ThenByDescending(n => n.Id)
            .Take(Math.Clamp(cantidad, 1, 500))
            .Select(n => new NotificacionDto
            {
                Id = n.Id, Tipo = n.Tipo, Severidad = n.Severidad, Titulo = n.Titulo, Mensaje = n.Mensaje, Enlace = n.Enlace,
                PerfilEstudianteId = n.PerfilEstudianteId, Origen = n.Origen, Leida = n.Leida,
                FechaCreacion = n.FechaCreacion, FechaLectura = n.FechaLectura
            }).ToListAsync();
    }

    public async Task<ResumenNotificacionesDto> ResumenAsync(int usuarioId)
    {
        var datos = await _db.Notificaciones.AsNoTracking().Where(n => n.UsuarioId == usuarioId)
            .GroupBy(n => new { n.Tipo, n.Leida }).Select(g => new { g.Key.Tipo, g.Key.Leida, Total = g.Count() }).ToListAsync();
        return new ResumenNotificacionesDto
        {
            Total = datos.Sum(d => d.Total),
            NoLeidas = datos.Where(d => !d.Leida).Sum(d => d.Total),
            AlertasNoLeidas = datos.Where(d => !d.Leida && d.Tipo == "Alerta").Sum(d => d.Total),
            RecordatoriosNoLeidos = datos.Where(d => !d.Leida && d.Tipo == "Recordatorio").Sum(d => d.Total)
        };
    }

    public async Task<bool> MarcarLeidaAsync(int id, int usuarioId)
    {
        var n = await _db.Notificaciones.FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == usuarioId);
        if (n == null) return false;
        if (!n.Leida)
        {
            n.Leida = true;
            n.FechaLectura = DateTime.Now;
            await _db.SaveChangesAsync();
        }
        return true;
    }

    public async Task<int> MarcarTodasLeidasAsync(int usuarioId)
    {
        var pendientes = await _db.Notificaciones.Where(n => n.UsuarioId == usuarioId && !n.Leida).ToListAsync();
        foreach (var n in pendientes) { n.Leida = true; n.FechaLectura = DateTime.Now; }
        await _db.SaveChangesAsync();
        return pendientes.Count;
    }

    // ------------------------------------------------------------------ crear / simular
    public async Task<List<DestinoDto>> DestinosAsync(Usuario6 usuario)
    {
        var lista = new List<DestinoDto> { new() { Valor = "yo", Texto = "Para mí (simulación)" } };
        if (!usuario.EsPersonal) return lista;
        var estudiantes = await EstudiantesVisiblesAsync(usuario)
            .Where(p => p.UsuarioId != null).OrderBy(p => p.NombreCompleto)
            .Select(p => new { p.Id, p.NombreCompleto, p.Curso }).ToListAsync();
        if (estudiantes.Count > 1) lista.Add(new DestinoDto { Valor = "estudiantes", Texto = $"Todos mis estudiantes con cuenta ({estudiantes.Count})" });
        lista.AddRange(estudiantes.Select(e => new DestinoDto { Valor = e.Id.ToString(), Texto = $"{e.NombreCompleto} · {e.Curso}" }));
        return lista;
    }

    public async Task<ResultadoServicio<int>> CrearAsync(NotificacionCrearDto dto, Usuario6 remitente)
    {
        if (dto.Tipo is not ("Alerta" or "Recordatorio")) return ResultadoServicio<int>.Invalido(nameof(dto.Tipo), "El tipo debe ser Alerta o Recordatorio.");
        if (dto.Severidad is not ("Alta" or "Media" or "Info")) return ResultadoServicio<int>.Invalido(nameof(dto.Severidad), "La severidad debe ser Alta, Media o Info.");
        if (string.IsNullOrWhiteSpace(dto.Titulo) || dto.Titulo.Trim().Length < 3) return ResultadoServicio<int>.Invalido(nameof(dto.Titulo), "Escribe un título (mínimo 3 letras).");
        if (string.IsNullOrWhiteSpace(dto.Mensaje) || dto.Mensaje.Trim().Length < 3) return ResultadoServicio<int>.Invalido(nameof(dto.Mensaje), "Escribe el mensaje (mínimo 3 letras).");

        var destino = (dto.Destino ?? "yo").Trim();
        var destinatarios = new List<(int usuarioId, int? perfilId)>();
        if (destino == "yo")
        {
            destinatarios.Add((remitente.Id, null));
        }
        else
        {
            if (!remitente.EsPersonal) return ResultadoServicio<int>.Invalido(nameof(dto.Destino), "Solo el personal puede enviar notificaciones a estudiantes.");
            var q = EstudiantesVisiblesAsync(remitente).Where(p => p.UsuarioId != null);
            if (destino != "estudiantes")
            {
                if (!int.TryParse(destino, out var perfilId)) return ResultadoServicio<int>.Invalido(nameof(dto.Destino), "Destinatario no válido.");
                q = q.Where(p => p.Id == perfilId);
            }
            destinatarios = (await q.Select(p => new { p.UsuarioId, p.Id }).ToListAsync()).Select(x => (x.UsuarioId!.Value, (int?)x.Id)).ToList();
            if (destinatarios.Count == 0) return ResultadoServicio<int>.Invalido(nameof(dto.Destino), "El estudiante no existe o todavía no activó su cuenta.");
        }

        var origen = destino == "yo" ? "Simulación" : remitente.Nombre;
        foreach (var (usuarioId, perfilId) in destinatarios)
        {
            _db.Notificaciones.Add(new Notificacion
            {
                UsuarioId = usuarioId, Tipo = dto.Tipo, Severidad = dto.Severidad, Titulo = dto.Titulo.Trim(), Mensaje = dto.Mensaje.Trim(),
                PerfilEstudianteId = perfilId, Origen = Cortar(origen, 120),
                Enlace = destino == "yo" ? null : "/Modules/06_Notificaciones"
            });
        }
        await _db.SaveChangesAsync();
        return ResultadoServicio<int>.Ok(destinatarios.Count,
            destinatarios.Count == 1 ? "Notificación creada." : $"Notificación enviada a {destinatarios.Count} estudiantes.");
    }

    /// <summary>El docente solo ve a los estudiantes que registró; el personal de salud y el admin, a todos.</summary>
    private IQueryable<PerfilReportes.Models.PerfilEstudiante> EstudiantesVisiblesAsync(Usuario6 u) =>
        u.Rol == "Docente" ? _db.PerfilesEstudiantes.Where(p => p.RegistradoPorId == u.Id) : _db.PerfilesEstudiantes;

    // ------------------------------------------------------------------ HU-27 + HU-28: generación automática
    /// <summary>
    /// Revisa los hábitos y evaluaciones de cada estudiante y crea las alertas y recordatorios que falten.
    /// Es idempotente: cada notificación tiene una clave (regla + estudiante + día), así no se repite.
    /// </summary>
    public async Task<int> GenerarAsync(DateTime ahora, CancellationToken ct = default)
    {
        var hoy = ahora.Date;
        var nuevas = new List<Notificacion>();

        var personal = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Activo && (u.Rol == "Nutricionista" || u.Rol == "Médico"))
            .Select(u => new { u.Id, u.Rol }).ToListAsync(ct);
        var docentes = await _db.Usuarios.AsNoTracking().Where(u => u.Activo && u.Rol == "Docente").Select(u => u.Id).ToListAsync(ct);
        var medicos = personal.Where(p => p.Rol == "Médico").Select(p => p.Id).ToList();

        var perfiles = await _db.PerfilesEstudiantes.AsNoTracking().ToListAsync(ct);
        var desde = hoy.AddDays(-7);
        var registros = await _db.RegistrosHabitos.AsNoTracking()
            .Where(r => r.Fecha >= desde && r.Fecha <= hoy)
            .Include(r => r.Consumos).ThenInclude(c => c.Alimento)
            .ToListAsync(ct);
        var evaluaciones = (await _db.EvaluacionesNutricionales.AsNoTracking()
                .Where(e => e.Estado == "Confirmado").ToListAsync(ct))
            .GroupBy(e => e.PerfilEstudianteId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id).First());
        var conMenuHoy = (await _db.MenusDiarios.AsNoTracking().Where(m => m.Fecha == hoy && m.PerfilEstudianteId != null)
            .Select(m => m.PerfilEstudianteId!.Value).Distinct().ToListAsync(ct)).ToHashSet();

        foreach (var p in perfiles)
        {
            var nombre = p.NombreCompleto;
            var ficha = $"/Modules/03_Alimentos/Estudiantes/Ficha/{p.Id}";
            var habitos = $"/Modules/04_Habitos/Historial?perfilId={p.Id}";

            // Personal que recibe las alertas de este estudiante: su docente + nutricionistas y médicos.
            var receptores = personal.Select(x => x.Id).ToList();
            if (docentes.Contains(p.RegistradoPorId)) receptores.Add(p.RegistradoPorId);

            // ---- HU-27: límites de hábitos y consumo
            evaluaciones.TryGetValue(p.Id, out var eval);
            var meta = eval?.CaloriasObjetivo > 0 ? eval.CaloriasObjetivo : CaloriasEstimadas(p);
            var dias = registros.Where(r => r.PerfilEstudianteId == p.Id).Select(r => new DiaHabitos(
                r.Fecha, r.VasosAgua, r.HorasSueno, r.BebidasAzucaradas, r.ComidaRapida,
                r.Consumos.Where(c => c.Alimento != null).Sum(c => NutricionCalculadora.CalcularItem(c.Alimento!, c.Cantidad, c.Unidad).Calorias),
                r.Consumos.Count > 0)).ToList();

            foreach (var a in ReglasAlertas.Evaluar(dias, meta, hoy, nombre))
            {
                foreach (var r in receptores.Distinct())
                    nuevas.Add(Nueva(r, "Alerta", a.Severidad, a.Titulo, a.Mensaje, habitos, p.Id, $"{p.Id}:{a.Clave}"));
                // El estudiante recibe un aviso amable (sin severidad alta).
                if (p.UsuarioId is int est)
                    nuevas.Add(Nueva(est, "Recordatorio", "Info", "Cuida este hábito: " + a.Titulo.ToLowerInvariant(),
                        ParaEstudiante(a.Clave), "/Modules/04_Habitos/Historial", p.Id, $"yo:{a.Clave}"));
            }

            // ---- HU-27 + derivación médica: estado nutricional de riesgo en la última evaluación confirmada
            if (eval != null && eval.EstadoNutricional is "Obesidad" or "Delgadez severa")
            {
                var titulo = $"Derivación médica: {eval.EstadoNutricional.ToLowerInvariant()}";
                var mensaje = $"{nombre} tiene estado nutricional \"{eval.EstadoNutricional}\" (evaluación del {eval.Fecha:dd/MM/yyyy}). Requiere valoración del médico escolar.";
                foreach (var r in receptores.Concat(medicos).Distinct())
                    nuevas.Add(Nueva(r, "Alerta", "Alta", titulo, mensaje, ficha, p.Id, $"{p.Id}:riesgo:{eval.Id}"));
                if (p.UsuarioId is int est)
                    nuevas.Add(Nueva(est, "Recordatorio", "Info", "Consulta a tu médico",
                        "Tu nutricionista recomienda una consulta con el médico escolar para cuidar tu salud. Acércate a la enfermería del colegio.",
                        "/Modules/03_Alimentos/MiNutricion", p.Id, $"yo:riesgo:{eval.Id}"));
            }

            // ---- HU-28: recordatorios diarios para el estudiante
            if (p.UsuarioId is int usuarioEst)
            {
                var registroHoy = dias.FirstOrDefault(d => d.Fecha.Date == hoy);
                if (registroHoy == null && ahora.Hour >= HoraRecordatorioHabitos)
                    nuevas.Add(Nueva(usuarioEst, "Recordatorio", "Info", "Registra tus hábitos de hoy",
                        "Anota cuánta agua tomaste, cuánto dormiste, tu actividad física y lo que comiste.",
                        "/Modules/04_Habitos/Dia", p.Id, $"rec-habitos:{hoy:yyyyMMdd}"));
                if (conMenuHoy.Contains(p.Id))
                    nuevas.Add(Nueva(usuarioEst, "Recordatorio", "Info", "Tienes tu menú de hoy",
                        "Tu nutricionista te asignó el menú de hoy. Revísalo en \"Mis menús\".",
                        "/Modules/03_Alimentos/MiNutricion#menus", p.Id, $"rec-menu:{hoy:yyyyMMdd}"));
                // Sin ningún registro en la última semana (mientras otros sí registran): aviso al personal.
                if (dias.Count == 0 && registros.Count > 0 && ahora.Hour >= HoraRecordatorioHabitos)
                    foreach (var r in personal.Select(x => x.Id))
                        nuevas.Add(Nueva(r, "Recordatorio", "Info", "Estudiante sin registrar hábitos",
                            $"{nombre} no registró sus hábitos en los últimos 7 días.", habitos, p.Id, $"{p.Id}:sin-registro:{ReglasAlertas.InicioSemana(hoy):yyyyMMdd}"));
            }
        }

        // ---- HU-28: recordatorio diario del personal de salud (evaluaciones pendientes)
        var pendientes = perfiles.Count(p => !evaluaciones.ContainsKey(p.Id));
        if (pendientes > 0)
            foreach (var r in personal.Select(x => x.Id))
                nuevas.Add(Nueva(r, "Recordatorio", "Info", "Evaluaciones pendientes",
                    $"Hay {pendientes} estudiante(s) sin evaluación nutricional confirmada.",
                    "/Modules/03_Alimentos/Estudiantes?filtro=pendientes", null, $"rec-pendientes:{hoy:yyyyMMdd}"));

        return await GuardarNuevasAsync(nuevas, ct);
    }

    /// <summary>Guarda solo las que no existían (misma clave para el mismo usuario).</summary>
    private async Task<int> GuardarNuevasAsync(List<Notificacion> nuevas, CancellationToken ct)
    {
        if (nuevas.Count == 0) return 0;
        var usuarios = nuevas.Select(n => n.UsuarioId).Distinct().ToList();
        var claves = nuevas.Select(n => n.Clave!).Distinct().ToList();
        var existentes = (await _db.Notificaciones.AsNoTracking()
                .Where(n => usuarios.Contains(n.UsuarioId) && n.Clave != null && claves.Contains(n.Clave))
                .Select(n => new { n.UsuarioId, n.Clave }).ToListAsync(ct))
            .Select(x => (x.UsuarioId, x.Clave!)).ToHashSet();

        var aGuardar = nuevas.Where(n => existentes.Add((n.UsuarioId, n.Clave!))).ToList();
        if (aGuardar.Count == 0) return 0;
        _db.Notificaciones.AddRange(aGuardar);
        await _db.SaveChangesAsync(ct);
        return aGuardar.Count;
    }

    private static Notificacion Nueva(int usuarioId, string tipo, string severidad, string titulo, string mensaje, string? enlace, int? perfilId, string clave) => new()
    {
        UsuarioId = usuarioId, Tipo = tipo, Severidad = severidad, Titulo = Cortar(titulo, 120), Mensaje = Cortar(mensaje, 600),
        Enlace = enlace, PerfilEstudianteId = perfilId, Clave = Cortar(clave, 120), Origen = "Sistema"
    };

    private static string ParaEstudiante(string clave) => clave.Split(':')[0] switch
    {
        "kcal" => "Comiste más de lo que tu cuerpo necesita. Revisa tu menú recomendado y prefiere frutas y verduras.",
        "agua" => "Llevas varios días tomando poca agua. Lleva tu botella al colegio y toma al menos 6 vasos al día.",
        "sueno" => "Llevas varios días durmiendo poco. Intenta dormir 8 a 10 horas y deja el celular antes de dormir.",
        "bebidas" => "Tomaste muchas bebidas azucaradas. Cámbialas por agua o refresco natural sin azúcar.",
        "rapida" => "Esta semana comiste comida rápida varias veces. Prefiere comida casera.",
        _ => "Revisa tus hábitos de esta semana."
    };

    private static double CaloriasEstimadas(PerfilReportes.Models.PerfilEstudiante p)
    {
        if (p.PesoKg <= 0 || p.TallaCm <= 0) return 0;
        try
        {
            return MotorRecomendacion.CalcularRequerimiento(new PerfilCalculoDto
            {
                PesoKg = p.PesoKg, TallaCm = p.TallaCm, EdadAnios = Math.Clamp(p.Edad, 5, 25), Sexo = p.Sexo,
                NivelActividad = "Ligero", Objetivo = "Mantener peso"
            }).CaloriasDia;
        }
        catch { return 0; }
    }

    private static string Cortar(string texto, int max) => texto.Length <= max ? texto : texto[..max];

    public async Task<int> NotificarAsync(IEnumerable<int> usuarios, string tipo, string severidad, string titulo, string mensaje,
        string? enlace = null, int? perfilId = null, string origen = "Sistema")
    {
        var lista = usuarios.Where(u => u > 0).Distinct().ToList();
        foreach (var u in lista)
        {
            var n = Nueva(u, tipo, severidad, titulo, mensaje, enlace, perfilId, "x");
            n.Clave = null;
            n.Origen = Cortar(origen, 120);
            _db.Notificaciones.Add(n);
        }
        if (lista.Count > 0) await _db.SaveChangesAsync();
        return lista.Count;
    }

    public Task<List<int>> UsuariosConRolAsync(params string[] roles) =>
        _db.Usuarios.AsNoTracking().Where(u => u.Activo && roles.Contains(u.Rol)).Select(u => u.Id).ToListAsync();

    // ------------------------------------------------------------------ HU-29: consulta de logs
    public async Task<List<LogDto>> LogsAsync(FiltroLogsDto filtro)
    {
        var q = _db.LogsSistema.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(filtro.Nivel))
            q = filtro.Nivel == "Errores" ? q.Where(l => l.Nivel == "Error" || l.Nivel == "Critical") : q.Where(l => l.Nivel == filtro.Nivel);
        if (filtro.SoloApi) q = q.Where(l => l.Ruta != null && l.Ruta.StartsWith("/api"));
        if (!string.IsNullOrWhiteSpace(filtro.Texto))
        {
            var t = filtro.Texto.Trim();
            q = q.Where(l => l.Mensaje.Contains(t) || (l.Ruta != null && l.Ruta.Contains(t)) || (l.Usuario != null && l.Usuario.Contains(t)) || l.Categoria.Contains(t));
        }
        return await q.OrderByDescending(l => l.Id).Take(Math.Clamp(filtro.Cantidad, 1, 1000)).Select(l => new LogDto
        {
            Id = l.Id, Fecha = l.Fecha, Nivel = l.Nivel, Categoria = l.Categoria, Mensaje = l.Mensaje, Metodo = l.Metodo, Ruta = l.Ruta,
            CodigoEstado = l.CodigoEstado, DuracionMs = l.DuracionMs, Usuario = l.Usuario, TraceId = l.TraceId, Excepcion = l.Excepcion
        }).ToListAsync();
    }
}
