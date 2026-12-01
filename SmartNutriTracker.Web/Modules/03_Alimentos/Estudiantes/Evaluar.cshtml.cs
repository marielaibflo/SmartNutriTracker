using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Services;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Estudiantes;

/// <summary>
/// Formulario de evaluación nutricional (lo llena el nutricionista cuando atiende al estudiante).
/// ?perfilId= nueva evaluación · ?id= continuar un borrador.
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AlimentosModulo.RolesEscritura)]
public class EvaluarModel : PageModel
{
    private readonly IEvaluacionService _service;

    public EvaluarModel(IEvaluacionService service)
    {
        _service = service;
    }

    public PerfilEstudiante Perfil { get; private set; } = new();
    public int Edad { get; private set; }
    public int? EvaluacionId { get; private set; }
    public object Inicial { get; private set; } = new();
    public bool TieneAnterior { get; private set; }

    public async Task<IActionResult> OnGetAsync(int? perfilId, int? id)
    {
        EvaluacionReadDto? borrador = null;
        if (id is int idEval)
        {
            borrador = await _service.ObtenerAsync(idEval);
            if (borrador is null) return NotFound();
            if (borrador.Estado == "Confirmado") return Redirect($"/Modules/03_Alimentos/Estudiantes/Ficha/{borrador.PerfilEstudianteId}");
            perfilId = borrador.PerfilEstudianteId;
            EvaluacionId = idEval;
        }
        if (perfilId is not int pid) return Redirect("/Modules/03_Alimentos/Estudiantes");

        var perfil = await _service.ObtenerPerfilAsync(pid);
        if (perfil is null) return NotFound();
        Perfil = perfil;
        Edad = CalculosNutricionales.CalcularEdad(perfil.FechaNacimiento);

        // Base del formulario: el borrador, o la última evaluación confirmada (hábitos de seguimiento), o valores por defecto.
        var anterior = borrador ?? await _service.UltimaConfirmadaAsync(pid);
        TieneAnterior = borrador is null && anterior is not null;

        Inicial = new
        {
            perfilEstudianteId = pid,
            fecha = (borrador?.Fecha ?? DateTime.Today).ToString("yyyy-MM-dd"),
            pesoKg = borrador?.PesoKg ?? perfil.PesoKg,
            tallaCm = borrador?.TallaCm ?? perfil.TallaCm,
            cinturaCm = borrador?.CinturaCm ?? anterior?.CinturaCm,
            nivelActividad = anterior?.NivelActividad ?? "Ligero",
            comidasPorDia = anterior?.ComidasPorDia ?? 4,
            frecuenciaDesayuno = anterior?.FrecuenciaDesayuno ?? "Siempre",
            porcionesFrutasDia = anterior?.PorcionesFrutasDia ?? 1,
            porcionesVerdurasDia = anterior?.PorcionesVerdurasDia ?? 1,
            vasosAguaDia = anterior?.VasosAguaDia ?? 4,
            bebidasAzucaradasSemana = anterior?.BebidasAzucaradasSemana ?? 0,
            comidaRapidaSemana = anterior?.ComidaRapidaSemana ?? 0,
            minutosActividadDia = anterior?.MinutosActividadDia ?? 30,
            horasSuenoDia = anterior?.HorasSuenoDia ?? 8,
            horasPantallaDia = anterior?.HorasPantallaDia ?? 2,
            alergiasRestricciones = anterior?.AlergiasRestricciones ?? "",
            observacionesHabitos = borrador?.ObservacionesHabitos ?? "",
            // Diagnóstico: solo se precarga si es un borrador (si no, lo sugiere el sistema en vivo)
            objetivoNutricional = borrador?.ObjetivoNutricional,
            caloriasObjetivo = borrador?.CaloriasObjetivo,
            diagnostico = borrador?.Diagnostico,
            indicaciones = borrador?.Indicaciones
        };
        return Page();
    }
}
