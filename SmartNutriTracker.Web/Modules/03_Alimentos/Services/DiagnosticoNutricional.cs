using System.Globalization;
using SmartNutriTracker.Web.Modules.Alimentos.DTOs;

namespace SmartNutriTracker.Web.Modules.Alimentos.Services;

/// <summary>
/// Reglas para el diagnóstico que propone el sistema y confirma el nutricionista.
/// 1) Estado nutricional con IMC para la edad (OMS 2007, 5 a 19 años): Delgadez severa (z &lt; -3),
///    Delgadez (z &lt; -2), Normal, Sobrepeso (z &gt; +1) y Obesidad (z &gt; +2). Desde los 19 años, cortes de adulto.
/// 2) Evaluación de hábitos (cuestionario) con puntaje 0–100.
/// 3) Requerimiento energético estimado (ecuaciones FAO/OMS de Schofield × nivel de actividad),
///    con peso ajustado en sobrepeso/obesidad y un ajuste según el estado nutricional. Es una estimación de referencia que el nutricionista puede cambiar.
/// 4) Rangos por comida para armar menús adaptados al estudiante.
/// Clase estática y pura (sin base de datos) para poder probarla fácilmente.
/// </summary>
public static class DiagnosticoNutricional
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-BO");

    public static readonly string[] NivelesActividad = { "Sedentario", "Ligero", "Moderado", "Intenso" };
    public static readonly string[] FrecuenciasDesayuno = { "Siempre", "A veces", "Nunca" };
    public static readonly string[] Objetivos = { "Recuperar peso", "Mantener peso saludable", "Controlar peso" };

    /// <summary>Porcentaje de las calorías del día que corresponde a cada comida.</summary>
    public static readonly IReadOnlyDictionary<string, double> DistribucionComidas = new Dictionary<string, double>
    {
        ["Desayuno"] = 0.25, ["Almuerzo"] = 0.35, ["Merienda"] = 0.15, ["Cena"] = 0.25
    };

    // ==================================================================
    // 1. IMC para la edad
    // ==================================================================

    public static double CalcularImc(double pesoKg, double tallaCm)
    {
        if (pesoKg <= 0 || tallaCm <= 0) return 0;
        var m = tallaCm / 100.0;
        return Math.Round(pesoKg / (m * m), 1);
    }

    public static int EdadEnMeses(DateTime nacimiento, DateTime fecha)
    {
        var meses = (fecha.Year - nacimiento.Year) * 12 + fecha.Month - nacimiento.Month;
        if (fecha.Day < nacimiento.Day) meses--;
        return Math.Max(0, meses);
    }

    /// <summary>z-score de IMC para la edad con el método LMS de la OMS (incluye el ajuste para |z| &gt; 3).</summary>
    public static double? ZScoreImc(double imc, int edadMeses, string sexo)
    {
        if (imc <= 0 || edadMeses < 61 || edadMeses > 228) return null;
        var tabla = EsMasculino(sexo) ? TablasOms.ImcVarones : TablasOms.ImcMujeres;
        var fila = tabla[edadMeses - 61];
        double L = fila[1], M = fila[2], S = fila[3];

        double Sd(double z) => M * Math.Pow(1 + L * S * z, 1 / L);
        var zInd = (Math.Pow(imc / M, L) - 1) / (S * L);

        if (zInd > 3)
        {
            var sd3 = Sd(3);
            zInd = 3 + (imc - sd3) / (sd3 - Sd(2));
        }
        else if (zInd < -3)
        {
            var sd3n = Sd(-3);
            zInd = -3 + (imc - sd3n) / (Sd(-2) - sd3n);
        }
        return Math.Round(zInd, 2);
    }

    public static string ClasificarZ(double z) =>
        z < -3 ? "Delgadez severa" : z < -2 ? "Delgadez" : z <= 1 ? "Normal" : z <= 2 ? "Sobrepeso" : "Obesidad";

    public static string ClasificarAdulto(double imc) =>
        imc < 16 ? "Delgadez severa" : imc < 18.5 ? "Delgadez" : imc < 25 ? "Normal" : imc < 30 ? "Sobrepeso" : "Obesidad";

    public static (double Imc, int EdadMeses, double? Z, string Estado, string Referencia) EvaluarImc(
        double pesoKg, double tallaCm, DateTime nacimiento, string sexo, DateTime fecha)
    {
        var imc = CalcularImc(pesoKg, tallaCm);
        var meses = EdadEnMeses(nacimiento, fecha);
        var z = ZScoreImc(imc, meses, sexo);

        if (z is double zz) return (imc, meses, zz, ClasificarZ(zz), "IMC para la edad (OMS 2007, 5–19 años)");
        if (meses > 228) return (imc, meses, null, ClasificarAdulto(imc), "Cortes de IMC de adulto (19 años o más)");
        return (imc, meses, null, "Sin referencia", "Edad fuera del rango de la referencia OMS (menor de 5 años)");
    }

    public static bool EsMasculino(string? sexo) =>
        sexo is not null && (sexo.StartsWith("M", StringComparison.OrdinalIgnoreCase) || sexo.StartsWith("V", StringComparison.OrdinalIgnoreCase));

    // ==================================================================
    // 2. Hábitos
    // ==================================================================

    public static List<HabitoEvaluadoDto> EvaluarHabitos(EvaluacionInputDto e, int edadAnios)
    {
        var lista = new List<HabitoEvaluadoDto>();

        void Add(string nombre, string valor, string estado, string recomendacion) =>
            lista.Add(new HabitoEvaluadoDto { Habito = nombre, Valor = valor, Estado = estado, Recomendacion = recomendacion });

        // Comidas al día
        var c = e.ComidasPorDia;
        Add("Comidas al día", $"{c}",
            c is >= 4 and <= 5 ? "Adecuado" : c is 3 or 6 ? "Mejorable" : "Riesgo",
            c < 4 ? "Organizar 4 a 5 tiempos de comida (incluir merienda) para evitar ayunos largos."
                  : c > 5 ? "Evitar picoteos frecuentes; mantener horarios fijos." : "Mantener los horarios de comida.");

        // Desayuno
        Add("Desayuno", e.FrecuenciaDesayuno,
            e.FrecuenciaDesayuno == "Siempre" ? "Adecuado" : e.FrecuenciaDesayuno == "A veces" ? "Mejorable" : "Riesgo",
            e.FrecuenciaDesayuno == "Siempre" ? "Continuar desayunando antes de clases."
                : "Desayunar todos los días antes de clases (cereal integral + lácteo + fruta).");

        // Frutas y verduras (OMS: al menos 5 porciones al día entre ambas)
        var fv = e.PorcionesFrutasDia + e.PorcionesVerdurasDia;
        Add("Frutas y verduras", $"{e.PorcionesFrutasDia} fruta(s) + {e.PorcionesVerdurasDia} verdura(s) al día",
            fv >= 5 ? "Adecuado" : fv >= 3 ? "Mejorable" : "Riesgo",
            fv >= 5 ? "Mantener 5 porciones diarias de frutas y verduras." : $"Aumentar a 5 porciones diarias (faltan {5 - fv}).");

        // Agua
        var a = e.VasosAguaDia;
        Add("Agua", $"{a} vaso(s) al día", a >= 6 ? "Adecuado" : a >= 4 ? "Mejorable" : "Riesgo",
            a >= 6 ? "Mantener la hidratación." : "Tomar al menos 6 a 8 vasos de agua al día; llevar botella al colegio.");

        // Bebidas azucaradas
        var b = e.BebidasAzucaradasSemana;
        Add("Bebidas azucaradas", $"{b} por semana", b <= 2 ? "Adecuado" : b <= 6 ? "Mejorable" : "Riesgo",
            b <= 2 ? "Mantener el consumo bajo de gaseosas y jugos azucarados." : "Reemplazar gaseosas y jugos azucarados por agua o refrescos sin azúcar.");

        // Comida rápida
        var r = e.ComidaRapidaSemana;
        Add("Comida rápida", $"{r} vez/veces por semana", r <= 1 ? "Adecuado" : r <= 3 ? "Mejorable" : "Riesgo",
            r <= 1 ? "Mantener la comida rápida como algo ocasional." : "Limitar la comida rápida a una vez por semana como máximo.");

        // Actividad física (OMS 5-17 años: 60 min al día)
        var m = e.MinutosActividadDia;
        Add("Actividad física", $"{m} min al día", m >= 60 ? "Adecuado" : m >= 30 ? "Mejorable" : "Riesgo",
            m >= 60 ? "Mantener al menos 60 minutos diarios de actividad física." : "Llegar a 60 minutos diarios de actividad física moderada a intensa.");

        // Sueño (6-12 años: 9-12 h; 13-18 años: 8-10 h)
        var (smin, smax) = edadAnios <= 12 ? (9.0, 12.0) : (8.0, 10.0);
        var s = e.HorasSuenoDia;
        Add("Sueño", $"{s.ToString("0.#", Es)} h por noche",
            s >= smin && s <= smax ? "Adecuado" : s >= smin - 1 && s <= smax + 1 ? "Mejorable" : "Riesgo",
            s < smin ? $"Dormir entre {smin} y {smax} horas; acostarse más temprano y sin pantallas." :
            s > smax ? "Revisar el exceso de horas de sueño con la familia." : "Mantener el horario de sueño.");

        // Pantallas (uso recreativo)
        var p = e.HorasPantallaDia;
        Add("Pantallas (recreativo)", $"{p.ToString("0.#", Es)} h al día", p <= 2 ? "Adecuado" : p <= 4 ? "Mejorable" : "Riesgo",
            p <= 2 ? "Mantener el tiempo de pantalla recreativo en 2 horas o menos." : "Reducir el tiempo de pantalla recreativo a 2 horas al día.");

        return lista;
    }

    public static int PuntajeHabitos(IEnumerable<HabitoEvaluadoDto> habitos)
    {
        var lista = habitos.ToList();
        if (lista.Count == 0) return 0;
        var puntos = lista.Sum(h => h.Estado == "Adecuado" ? 2 : h.Estado == "Mejorable" ? 1 : 0);
        return (int)Math.Round(puntos * 100.0 / (lista.Count * 2));
    }

    // ==================================================================
    // 3. Requerimiento energético y objetivo
    // ==================================================================

    public static double FactorActividad(string nivel) => nivel switch
    {
        "Sedentario" => 1.40, "Moderado" => 1.75, "Intenso" => 1.95, _ => 1.55
    };

    /// <summary>Metabolismo basal con las ecuaciones de Schofield (FAO/OMS 1985) solo con peso.</summary>
    public static double MetabolismoBasal(double pesoKg, int edadAnios, string sexo)
    {
        var hombre = EsMasculino(sexo);
        return edadAnios switch
        {
            < 10 => hombre ? 22.7 * pesoKg + 495 : 22.5 * pesoKg + 499,
            < 18 => hombre ? 17.5 * pesoKg + 651 : 12.2 * pesoKg + 746,
            _ => hombre ? 15.3 * pesoKg + 679 : 14.7 * pesoKg + 496
        };
    }

    public static double AjustePorEstado(string estado) => estado switch
    {
        "Delgadez severa" => 1.15, "Delgadez" => 1.10, "Sobrepeso" => 0.95, "Obesidad" => 0.90, _ => 1.0
    };

    /// <summary>IMC mediano (z = 0) de la referencia OMS para la edad; desde los 19 años se usa 22.</summary>
    public static double ImcMediano(int edadMeses, string sexo)
    {
        if (edadMeses < 61 || edadMeses > 228) return 22;
        var tabla = EsMasculino(sexo) ? TablasOms.ImcVarones : TablasOms.ImcMujeres;
        return tabla[edadMeses - 61][2];
    }

    /// <summary>
    /// Peso que se usa en la ecuación. Con sobrepeso u obesidad se usa el peso ajustado
    /// (peso de referencia + 25 % del exceso), para no sobreestimar el requerimiento.
    /// </summary>
    public static double PesoParaCalculo(double pesoKg, double tallaCm, int edadMeses, string sexo, string estado)
    {
        if (estado is not ("Sobrepeso" or "Obesidad") || tallaCm <= 0) return pesoKg;
        var m = tallaCm / 100.0;
        var referencia = ImcMediano(edadMeses, sexo) * m * m;
        return pesoKg > referencia ? referencia + 0.25 * (pesoKg - referencia) : pesoKg;
    }

    public static double EstimarCalorias(double pesoKg, double tallaCm, int edadMeses, string sexo, string nivelActividad, string estado)
    {
        var peso = PesoParaCalculo(pesoKg, tallaCm, edadMeses, sexo, estado);
        var total = MetabolismoBasal(peso, edadMeses / 12, sexo) * FactorActividad(nivelActividad) * AjustePorEstado(estado);
        return Math.Round(total / 50) * 50; // redondeo a 50 kcal
    }

    public static string ObjetivoPara(string estado) => estado switch
    {
        "Delgadez severa" or "Delgadez" => "Recuperar peso",
        "Sobrepeso" or "Obesidad" => "Controlar peso",
        _ => "Mantener peso saludable"
    };

    /// <summary>Rangos de calorías y macronutrientes de una comida para un requerimiento diario dado.</summary>
    public static NutricionCalculadora.RangosComida RangosParaComida(double caloriasDia, string tipoComida)
    {
        var k = caloriasDia * (DistribucionComidas.TryGetValue(tipoComida, out var pct) ? pct : 0.25);
        static double R(double v) => Math.Round(v);
        return new NutricionCalculadora.RangosComida(
            new(R(k * 0.90), R(k * 1.10)),
            new(R(k * 0.12 / 4), R(k * 0.20 / 4)),
            new(R(k * 0.45 / 4), R(k * 0.60 / 4)),
            new(R(k * 0.25 / 9), R(k * 0.35 / 9)));
    }

    // ==================================================================
    // 4. Texto del diagnóstico sugerido
    // ==================================================================

    public static string RedactarDiagnostico(string estado, double imc, double? z, string referencia,
        int puntaje, List<HabitoEvaluadoDto> habitos, string objetivo, double calorias)
    {
        var zTxt = z is double zz ? $"; z = {(zz >= 0 ? "+" : "")}{zz.ToString("0.00", Es)}" : "";
        var riesgo = habitos.Where(h => h.Estado == "Riesgo").Select(h => h.Habito.ToLower()).ToList();
        var mejorables = habitos.Where(h => h.Estado == "Mejorable").Select(h => h.Habito.ToLower()).ToList();

        var texto = $"Estado nutricional: {estado} según {referencia} (IMC {imc.ToString("0.0", Es)} kg/m²{zTxt}). " +
                    $"Hábitos: {puntaje}/100";
        if (riesgo.Count > 0) texto += $"; en riesgo: {string.Join(", ", riesgo)}";
        if (mejorables.Count > 0) texto += $"; mejorables: {string.Join(", ", mejorables)}";
        texto += $". Objetivo: {objetivo.ToLower()} con un aporte aproximado de {calorias.ToString("#,0", Es)} kcal/día.";
        return texto;
    }

    public static string RedactarIndicaciones(List<HabitoEvaluadoDto> habitos) =>
        string.Join("\n", habitos.Where(h => h.Estado != "Adecuado")
                                 .OrderBy(h => h.Estado == "Riesgo" ? 0 : 1)
                                 .Select(h => "• " + h.Recomendacion));
}
