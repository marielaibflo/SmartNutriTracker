using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.Recomendaciones.DTOs;

namespace SmartNutriTracker.Web.Modules.Recomendaciones.Services;

public interface IRecomendacionesService
{
    /// <summary>HU-26: calculadora con datos libres (no guarda nada).</summary>
    ResultadoServicio<RequerimientoDto> Calcular(PerfilCalculoDto perfil);

    /// <summary>HU-23: menú recomendado para la calculadora (datos libres).</summary>
    Task<ResultadoServicio<MenuRecomendadoDto>> RecomendarLibreAsync(PerfilCalculoDto perfil, int opcion);

    /// <summary>HU-23 / HU-24 / HU-25: menú recomendado con los datos reales del estudiante.</summary>
    Task<ResultadoServicio<MenuRecomendadoDto>> RecomendarEstudianteAsync(int perfilId, DateTime fecha, int opcion);

    /// <summary>El nutricionista guarda la recomendación como menús asignados (Equipo 3).</summary>
    Task<ResultadoServicio<int>> AsignarAsync(int perfilId, DateTime fecha, int opcion, string usuario);

    Task<int?> PerfilDeUsuarioAsync(int usuarioId);
    Task<List<EstudianteRecomendacionDto>> EstudiantesAsync();
}

public class RecomendacionesService : IRecomendacionesService
{
    private readonly AppDbContext _db;
    private readonly IMenuService _menus;

    public RecomendacionesService(AppDbContext db, IMenuService menus)
    {
        _db = db;
        _menus = menus;
    }

    public ResultadoServicio<RequerimientoDto> Calcular(PerfilCalculoDto perfil)
    {
        var error = Validar(perfil);
        return error ?? ResultadoServicio<RequerimientoDto>.Ok(MotorRecomendacion.CalcularRequerimiento(perfil));
    }

    public async Task<ResultadoServicio<MenuRecomendadoDto>> RecomendarLibreAsync(PerfilCalculoDto perfil, int opcion)
    {
        var error = Validar(perfil);
        if (error != null) return ResultadoServicio<MenuRecomendadoDto>.Invalido(error.Errores.Keys.First(), error.Mensaje);
        var req = MotorRecomendacion.CalcularRequerimiento(perfil);
        req.ObjetivoOrigen = "Elegido en la calculadora";
        return ResultadoServicio<MenuRecomendadoDto>.Ok(await ArmarAsync(req, null, null, DateTime.Today, opcion, null, false));
    }

    public async Task<ResultadoServicio<MenuRecomendadoDto>> RecomendarEstudianteAsync(int perfilId, DateTime fecha, int opcion)
    {
        var perfil = await _db.PerfilesEstudiantes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == perfilId);
        if (perfil == null) return ResultadoServicio<MenuRecomendadoDto>.NoEncontrado("El estudiante no existe.");

        // Se usa la última evaluación CONFIRMADA del nutricionista: medidas, actividad, objetivo (HU-25) y calorías.
        var eval = await _db.EvaluacionesNutricionales.AsNoTracking()
            .Where(e => e.PerfilEstudianteId == perfilId && e.Estado == "Confirmado")
            .OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id).FirstOrDefaultAsync();

        var datos = new PerfilCalculoDto
        {
            PesoKg = eval?.PesoKg ?? perfil.PesoKg,
            TallaCm = eval?.TallaCm ?? perfil.TallaCm,
            EdadMeses = DiagnosticoNutricional.EdadEnMeses(perfil.FechaNacimiento, DateTime.Today),
            EdadAnios = perfil.Edad,
            Sexo = perfil.Sexo,
            NivelActividad = eval?.NivelActividad ?? "Ligero"
        };
        var estadoSinObjetivo = MotorRecomendacion.CalcularRequerimiento(datos).EstadoNutricional;
        datos.Objetivo = eval != null ? MotorRecomendacion.NormalizarObjetivo(eval.ObjetivoNutricional) : MotorRecomendacion.ObjetivoSugerido(estadoSinObjetivo);

        var req = MotorRecomendacion.CalcularRequerimiento(datos, eval?.CaloriasObjetivo);
        req.ObjetivoOrigen = eval != null
            ? $"Asignado por el nutricionista (evaluación del {eval.Fecha:dd/MM/yyyy})"
            : "Sugerido según el IMC: el estudiante aún no tiene una evaluación confirmada";
        await AgregarConsejosDeHabitosAsync(req, perfilId);

        var dto = await ArmarAsync(req, perfilId, perfil.NombreCompleto, fecha.Date, opcion, eval?.AlergiasRestricciones, eval != null);
        return ResultadoServicio<MenuRecomendadoDto>.Ok(dto);
    }

    public async Task<ResultadoServicio<int>> AsignarAsync(int perfilId, DateTime fecha, int opcion, string usuario)
    {
        var r = await RecomendarEstudianteAsync(perfilId, fecha, opcion);
        if (!r.Exito) return ResultadoServicio<int>.NoEncontrado(r.Mensaje);
        var creados = 0;
        foreach (var c in r.Datos!.Comidas)
        {
            var resultado = await _menus.CrearAsync(new MenuCreateDto
            {
                Nombre = $"{c.TipoComida} recomendado",
                Fecha = fecha.Date,
                TipoComida = c.TipoComida,
                PerfilEstudianteId = perfilId,
                Observaciones = $"Generado por el motor de recomendaciones (Equipo 5): {c.Titulo}",
                Items = c.Items
            }, usuario);
            if (resultado.Exito) creados++;
        }
        return creados == 0
            ? ResultadoServicio<int>.Invalido("Menu", "No se pudo asignar el menú recomendado.")
            : ResultadoServicio<int>.Ok(creados, $"Se asignaron {creados} comidas para el {fecha:dd/MM/yyyy}.");
    }

    public async Task<int?> PerfilDeUsuarioAsync(int usuarioId) =>
        await _db.PerfilesEstudiantes.Where(p => p.UsuarioId == usuarioId).Select(p => (int?)p.Id).FirstOrDefaultAsync();

    public async Task<List<EstudianteRecomendacionDto>> EstudiantesAsync()
    {
        var perfiles = await _db.PerfilesEstudiantes.AsNoTracking().OrderBy(p => p.Curso).ThenBy(p => p.NombreCompleto).ToListAsync();
        var evals = await _db.EvaluacionesNutricionales.AsNoTracking().Where(e => e.Estado == "Confirmado")
            .OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id).ToListAsync();
        return perfiles.Select(p =>
        {
            var e = evals.FirstOrDefault(x => x.PerfilEstudianteId == p.Id);
            return new EstudianteRecomendacionDto
            {
                PerfilEstudianteId = p.Id, Nombre = p.NombreCompleto, Curso = p.Curso, TieneEvaluacion = e != null,
                Objetivo = e != null ? MotorRecomendacion.NormalizarObjetivo(e.ObjetivoNutricional) : "Sin evaluación"
            };
        }).ToList();
    }

    // ------------------------------------------------------------ ayudantes

    private async Task<MenuRecomendadoDto> ArmarAsync(RequerimientoDto req, int? perfilId, string? nombre, DateTime fecha,
        int opcion, string? alergias, bool conEvaluacion)
    {
        var catalogo = await _db.Alimentos.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
        var excluidos = MotorRecomendacion.Excluidos(catalogo, alergias);
        // La misma fecha y opción siempre dan el mismo menú; "otra opción" cambia la semilla.
        var semilla = HashCode.Combine(perfilId ?? 0, fecha.DayNumber(), opcion, (int)req.CaloriasDia);
        var comidas = MotorRecomendacion.GenerarMenu(req, catalogo, semilla, excluidos);
        return new MenuRecomendadoDto
        {
            PerfilEstudianteId = perfilId,
            Estudiante = nombre,
            Fecha = fecha,
            Opcion = opcion,
            Requerimiento = req,
            Comidas = comidas,
            CaloriasTotales = Math.Round(comidas.Sum(c => c.Resumen.Calorias.Valor)),
            ProteinasTotales = Math.Round(comidas.Sum(c => c.Resumen.Proteinas.Valor), 1),
            CarbohidratosTotales = Math.Round(comidas.Sum(c => c.Resumen.Carbohidratos.Valor), 1),
            GrasasTotales = Math.Round(comidas.Sum(c => c.Resumen.Grasas.Valor), 1),
            AlimentosExcluidos = catalogo.Where(a => excluidos.Contains(a.Id)).Select(a => a.Nombre).ToList(),
            Alergias = alergias,
            BasadoEnEvaluacion = conEvaluacion
        };
    }

    /// <summary>Integra el Módulo 04: consejos según los hábitos registrados en los últimos 7 días.</summary>
    private async Task AgregarConsejosDeHabitosAsync(RequerimientoDto req, int perfilId)
    {
        var desde = DateTime.Today.AddDays(-6);
        var registros = await _db.RegistrosHabitos.AsNoTracking()
            .Where(r => r.PerfilEstudianteId == perfilId && r.Fecha >= desde).ToListAsync();
        if (registros.Count == 0) return;
        double? Prom(Func<Habitos.Models.RegistroHabito, double?> f)
        {
            var v = registros.Select(f).Where(x => x.HasValue).Select(x => x!.Value).ToList();
            return v.Count == 0 ? null : v.Average();
        }
        if (Prom(r => r.VasosAgua) is double agua && agua < req.VasosAgua)
            req.Consejos.Insert(0, $"Esta semana tomaste {agua:0.#} vasos de agua al día en promedio: sube a {req.VasosAgua}.");
        if (Prom(r => r.PorcionesFrutasVerduras) is double fv && fv < 5)
            req.Consejos.Insert(0, $"Comes {fv:0.#} porciones de frutas y verduras al día: intenta llegar a 5.");
        if (Prom(r => r.MinutosActividad) is double act && act < 60)
            req.Consejos.Insert(0, $"Tu actividad física promedio es {act:0} min al día: la meta es 60.");
        if (registros.Count(r => r.Desayuno == false) >= 2)
            req.Consejos.Insert(0, "Varios días no desayunaste: el desayuno te da energía para concentrarte en clases.");
    }

    private static ResultadoServicio<RequerimientoDto>? Validar(PerfilCalculoDto p)
    {
        var resultados = new List<ValidationResult>();
        if (!Validator.TryValidateObject(p, new ValidationContext(p), resultados, true))
            return ResultadoServicio<RequerimientoDto>.Invalido(resultados[0].MemberNames.FirstOrDefault() ?? "Perfil", resultados[0].ErrorMessage!);
        if (!DiagnosticoNutricional.NivelesActividad.Contains(p.NivelActividad))
            return ResultadoServicio<RequerimientoDto>.Invalido(nameof(p.NivelActividad), "El nivel de actividad debe ser Sedentario, Ligero, Moderado o Intenso.");
        if (!MotorRecomendacion.Objetivos.Contains(MotorRecomendacion.NormalizarObjetivo(p.Objetivo)))
            return ResultadoServicio<RequerimientoDto>.Invalido(nameof(p.Objetivo), "El objetivo debe ser Ganar peso, Mantener peso o Bajar peso.");
        return null;
    }
}

internal static class FechaExt
{
    public static int DayNumber(this DateTime d) => (int)(d.Date - DateTime.UnixEpoch).TotalDays;
}
