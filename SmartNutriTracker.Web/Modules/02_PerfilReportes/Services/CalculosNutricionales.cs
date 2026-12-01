using System.Security.Claims;

namespace SmartNutriTracker.Web.Modules.PerfilReportes.Services;

/// <summary>Cálculo de IMC, clasificación, edad y estilos de presentación.</summary>
public static class CalculosNutricionales
{
    public const string BajoPeso = "Bajo peso";
    public const string Normal = "Normal";
    public const string Sobrepeso = "Sobrepeso";
    public const string Obesidad = "Obesidad";

    public static double CalcularImc(double pesoKg, double tallaCm)
    {
        if (pesoKg <= 0 || tallaCm <= 0) return 0;
        var metros = tallaCm / 100.0;
        return Math.Round(pesoKg / (metros * metros), 1);
    }

    /// <summary>Clasificación con los cortes estándar de IMC (OMS adultos).</summary>
    public static string Clasificar(double imc)
    {
        if (imc <= 0) return "Sin datos";
        if (imc < 18.5) return BajoPeso;
        if (imc < 25.0) return Normal;
        if (imc < 30.0) return Sobrepeso;
        return Obesidad;
    }

    public static string NivelRiesgo(string clasificacion) => clasificacion switch
    {
        BajoPeso or Obesidad => "Alto",
        Sobrepeso => "Medio",
        Normal => "Bajo",
        _ => "Sin datos"
    };

    public static int CalcularEdad(DateTime nacimiento)
    {
        var hoy = DateTime.Today;
        var edad = hoy.Year - nacimiento.Year;
        if (nacimiento.Date > hoy.AddYears(-edad)) edad--;
        return edad;
    }

    /// <summary>Rango de peso (kg) con IMC normal (18.5 – 24.9) para una talla dada.</summary>
    public static (double Min, double Max) RangoPesoSaludable(double tallaCm)
    {
        var m = tallaCm / 100.0;
        return (Math.Round(18.5 * m * m, 1), Math.Round(24.9 * m * m, 1));
    }

    public static string ClasesClasificacion(string clasificacion) => clasificacion switch
    {
        Normal => "bg-emerald-100 text-emerald-800 border-emerald-200",
        Sobrepeso => "bg-amber-100 text-amber-800 border-amber-200",
        Obesidad => "bg-red-100 text-red-800 border-red-200",
        BajoPeso => "bg-sky-100 text-sky-800 border-sky-200",
        _ => "bg-slate-100 text-slate-700 border-slate-200"
    };

    public static string ClasesRiesgo(string nivel) => nivel switch
    {
        "Alto" => "bg-red-100 text-red-800",
        "Medio" => "bg-amber-100 text-amber-800",
        "Bajo" => "bg-emerald-100 text-emerald-800",
        _ => "bg-slate-100 text-slate-700"
    };

    public static string ClasesEstado(string estado) => estado switch
    {
        "Riesgo" => "bg-red-100 text-red-800",
        "Cambio brusco" => "bg-orange-100 text-orange-800",
        "Sin medición" => "bg-slate-200 text-slate-700",
        "Atención" => "bg-amber-100 text-amber-800",
        _ => "bg-emerald-100 text-emerald-800"
    };
}

/// <summary>Atajos para leer el usuario autenticado (cookie o JWT).</summary>
public static class UsuarioActualExtensions
{
    public static int ObtenerUsuarioId(this ClaimsPrincipal usuario) =>
        int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public static string ObtenerRol(this ClaimsPrincipal usuario) =>
        usuario.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
}
