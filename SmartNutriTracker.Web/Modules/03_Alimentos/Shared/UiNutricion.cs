namespace SmartNutriTracker.Web.Modules.Alimentos;

/// <summary>Colores y textos comunes de las vistas de evaluación nutricional.</summary>
public static class UiNutricion
{
    public static string ClaseEstado(string? estado) => estado switch
    {
        "Delgadez severa" => "bg-red-100 text-red-700 border-red-200",
        "Delgadez" => "bg-sky-100 text-sky-800 border-sky-200",
        "Normal" => "bg-green-100 text-green-700 border-green-200",
        "Sobrepeso" => "bg-amber-100 text-amber-800 border-amber-200",
        "Obesidad" => "bg-red-100 text-red-700 border-red-200",
        _ => "bg-slate-100 text-slate-600 border-slate-200"
    };

    public static string ColorHabito(string estado) => estado switch
    {
        "Adecuado" => "#22c55e", "Mejorable" => "#f59e0b", _ => "#ef4444"
    };

    public static string ClaseHabito(string estado) => estado switch
    {
        "Adecuado" => "bg-green-100 text-green-700", "Mejorable" => "bg-amber-100 text-amber-800", _ => "bg-red-100 text-red-700"
    };

    public static string TextoZ(double? z) => z is double v ? $"z {(v >= 0 ? "+" : "")}{v.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("es-BO"))}" : "";

    /// <summary>Posición (0–100 %) del z-score en una barra de -3 a +3.</summary>
    public static double PosicionZ(double? z) => z is double v ? Math.Clamp((v + 3) / 6 * 100, 0, 100) : 50;
}
