using SmartNutriTracker.Web.Modules.Alimentos.DTOs;
using SmartNutriTracker.Web.Modules.Alimentos.Models;
using SmartNutriTracker.Web.Modules.PerfilReportes.Models;
using SmartNutriTracker.Web.Modules.Alimentos.Services;

namespace SmartNutriTracker.Web.Modules.Alimentos.Data;

/// <summary>
/// Catálogo inicial (valores aproximados por 100 g / 100 ml) y menús de demostración.
/// </summary>
public static class AlimentosSemilla
{
    private static Alimento A(string nombre, string categoria, string icono, double kcal, double prot, double carb, double grasa,
        double porcion, string unidad = "g", double? pesoUnidad = null) => new()
    {
        Nombre = nombre,
        Categoria = categoria,
        Icono = icono,
        Calorias = kcal,
        Proteinas = prot,
        Carbohidratos = carb,
        Grasas = grasa,
        PorcionSugerida = porcion,
        UnidadPorcion = unidad,
        PesoUnidadGramos = pesoUnidad,
        FechaRegistro = DateTime.Now,
        RegistradoPor = "semilla@innovare.edu.bo"
    };

    public static List<Alimento> Crear() => new()
    {
        // Carnes
        A("Pechuga de Pollo", "Carnes", "🍗", 165, 31, 0, 3.6, 120),
        A("Carne de Res Magra", "Carnes", "🥩", 250, 26, 0, 15, 100),
        A("Salmón", "Carnes", "🐟", 208, 20, 0, 13, 120),
        A("Trucha", "Carnes", "🐟", 141, 20, 0, 6.2, 120),
        A("Atún en Agua", "Carnes", "🐟", 116, 26, 0, 1, 80),
        // Cereales
        A("Arroz Integral", "Cereales", "🍚", 216, 5, 45, 1.8, 80),
        A("Avena en Hojuelas", "Cereales", "🥣", 389, 17, 66, 7, 40),
        A("Quinua Cocida", "Cereales", "🌾", 120, 4.4, 21, 1.9, 150),
        A("Pan Integral", "Cereales", "🍞", 247, 13, 41, 3.4, 2, "unid", 30),
        A("Fideo Cocido", "Cereales", "🍝", 158, 5.8, 31, 0.9, 150),
        A("Choclo", "Cereales", "🌽", 96, 3.4, 21, 1.5, 100),
        // Frutas
        A("Manzana", "Frutas", "🍎", 52, 0.3, 14, 0.2, 1, "unid", 150),
        A("Plátano", "Frutas", "🍌", 89, 1.1, 23, 0.3, 1, "unid", 120),
        A("Naranja", "Frutas", "🍊", 47, 0.9, 12, 0.1, 1, "unid", 180),
        A("Mandarina", "Frutas", "🍊", 53, 0.8, 13, 0.3, 1, "unid", 90),
        A("Papaya", "Frutas", "🍈", 43, 0.5, 11, 0.3, 150),
        A("Frutilla", "Frutas", "🍓", 32, 0.7, 7.7, 0.3, 150),
        // Verduras
        A("Brócoli", "Verduras", "🥦", 34, 2.8, 7, 0.4, 100),
        A("Espinaca", "Verduras", "🥬", 23, 2.9, 3.6, 0.4, 80),
        A("Zanahoria", "Verduras", "🥕", 41, 0.9, 10, 0.2, 80),
        A("Tomate", "Verduras", "🍅", 18, 0.9, 3.9, 0.2, 1, "unid", 120),
        A("Lechuga", "Verduras", "🥬", 15, 1.4, 2.9, 0.2, 50),
        A("Papa Cocida", "Verduras", "🥔", 87, 1.9, 20, 0.1, 150),
        // Lácteos
        A("Yogurt Natural", "Lácteos", "🥛", 59, 10, 3.6, 0.4, 150),
        A("Leche Descremada", "Lácteos", "🥛", 34, 3.4, 5, 0.1, 250, "ml"),
        A("Leche Entera", "Lácteos", "🥛", 61, 3.2, 4.8, 3.3, 250, "ml"),
        A("Queso Fresco", "Lácteos", "🧀", 264, 18, 3, 20, 40),
        // Legumbres
        A("Lentejas Cocidas", "Legumbres", "🫘", 116, 9, 20, 0.4, 150),
        A("Frijoles Cocidos", "Legumbres", "🫘", 127, 8.7, 23, 0.5, 150),
        A("Garbanzos Cocidos", "Legumbres", "🫘", 164, 8.9, 27, 2.6, 150),
        // Grasas saludables
        A("Palta", "Grasas saludables", "🥑", 160, 2, 9, 15, 50),
        A("Almendras", "Grasas saludables", "🌰", 579, 21, 22, 50, 25),
        A("Maní", "Grasas saludables", "🥜", 567, 26, 16, 49, 25),
        A("Aceite de Oliva", "Grasas saludables", "🫒", 884, 0, 0, 100, 10, "ml"),
        // Bebidas
        A("Jugo de Naranja Natural", "Bebidas", "🧃", 45, 0.7, 10, 0.2, 200, "ml"),
        A("Agua", "Bebidas", "💧", 0, 0, 0, 0, 250, "ml"),
        // Otros
        A("Huevo", "Otros", "🥚", 155, 13, 1.1, 11, 1, "unid", 50),
        A("Galleta de Agua", "Otros", "🍘", 430, 9, 70, 12, 30),
        A("Miel", "Otros", "🍯", 304, 0.3, 82, 0, 15),
    };

    public static List<MenuDiario> MenusDemo(List<Alimento> alimentos, int? perfilEstudianteId, string? creadoPor)
    {
        Alimento Buscar(string nombre) => alimentos.First(a => a.Nombre == nombre);
        var hoy = DateTime.Today;

        MenuDiario Menu(string nombre, string tipo, DateTime fecha, string? obs, params (string Alimento, double Cantidad, string Unidad)[] items) => new()
        {
            Nombre = nombre,
            TipoComida = tipo,
            Fecha = fecha,
            PerfilEstudianteId = perfilEstudianteId,
            Observaciones = obs,
            CreadoPor = creadoPor ?? "semilla@innovare.edu.bo",
            FechaCreacion = DateTime.Now.AddDays(-3),
            Detalles = items.Select((x, i) =>
            {
                var a = Buscar(x.Alimento);
                return new MenuDetalle
                {
                    AlimentoId = a.Id,
                    Cantidad = x.Cantidad,
                    Unidad = x.Unidad,
                    Gramos = NutricionCalculadora.ConvertirAGramos(a, x.Cantidad, x.Unidad),
                    Orden = i
                };
            }).ToList()
        };

        // Porciones pensadas para la estudiante de ejemplo (≈ 2450 kcal/día, diagnóstico Normal):
        // cada menú queda dentro de sus rangos personalizados (semáforo verde).
        var cena = Menu("Cena Saludable", "Cena", hoy.AddDays(1), "Cena ligera con proteína magra.",
            ("Pechuga de Pollo", 60, "g"), ("Papa Cocida", 250, "g"), ("Zanahoria", 80, "g"), ("Brócoli", 80, "g"),
            ("Aceite de Oliva", 14, "ml"), ("Pan Integral", 1, "unid"));
        cena.FechaCreacion = DateTime.Now; // aparece como "Nuevo"

        return new List<MenuDiario>
        {
            Menu("Desayuno Energético", "Desayuno", hoy, "Ideal antes de educación física.",
                ("Avena en Hojuelas", 60, "g"), ("Yogurt Natural", 120, "g"), ("Plátano", 1, "unid"), ("Almendras", 25, "g")),
            Menu("Almuerzo Completo", "Almuerzo", hoy.AddDays(-1), null,
                ("Salmón", 110, "g"), ("Quinua Cocida", 250, "g"), ("Papa Cocida", 200, "g"), ("Brócoli", 100, "g"),
                ("Espinaca", 50, "g"), ("Aceite de Oliva", 5, "ml")),
            Menu("Merienda Ligera", "Merienda", hoy.AddDays(-2), null,
                ("Yogurt Natural", 120, "g"), ("Manzana", 1, "unid"), ("Almendras", 15, "g"), ("Miel", 15, "g"), ("Galleta de Agua", 15, "g")),
            cena
        };
    }

    /// <summary>
    /// Evaluaciones de ejemplo sobre los estudiantes de prueba del Equipo 2 (documento SEED-E2-*),
    /// para mostrar diagnósticos confirmados, un borrador pendiente y menús con rangos personalizados.
    /// </summary>
    public static List<EvaluacionNutricional> EvaluacionesDemo(List<PerfilEstudiante> perfiles, string? nutricionista)
    {
        var lista = new List<EvaluacionNutricional>();

        void Crear(string documento, bool confirmar, string actividad, int comidas, string desayuno, int frutas, int verduras,
            int agua, int azucaradas, int rapida, int minutos, double sueno, double pantalla, string? alergias, string? obs)
        {
            var perfil = perfiles.FirstOrDefault(p => p.Documento == documento);
            if (perfil is null) return;
            var dto = new EvaluacionInputDto
            {
                PerfilEstudianteId = perfil.Id, Fecha = DateTime.Today.AddDays(-3), PesoKg = perfil.PesoKg, TallaCm = perfil.TallaCm,
                NivelActividad = actividad, ComidasPorDia = comidas, FrecuenciaDesayuno = desayuno, PorcionesFrutasDia = frutas,
                PorcionesVerdurasDia = verduras, VasosAguaDia = agua, BebidasAzucaradasSemana = azucaradas, ComidaRapidaSemana = rapida,
                MinutosActividadDia = minutos, HorasSuenoDia = sueno, HorasPantallaDia = pantalla,
                AlergiasRestricciones = alergias, ObservacionesHabitos = obs, Confirmar = confirmar, ActualizarFicha = false
            };
            var e = new EvaluacionNutricional
            {
                PerfilEstudianteId = perfil.Id,
                RegistradoPor = nutricionista ?? "semilla@innovare.edu.bo",
                FechaRegistro = DateTime.Now.AddDays(-3)
            };
            Services.EvaluacionService.Aplicar(e, dto, perfil);
            if (confirmar) e.FechaConfirmacion = DateTime.Now.AddDays(-3);
            lista.Add(e);
        }

        Crear("SEED-E2-01", true, "Moderado", 4, "Siempre", 2, 2, 6, 2, 1, 45, 8, 3, null, "Buena disposición; lleva lonchera de casa.");
        Crear("SEED-E2-02", true, "Sedentario", 3, "A veces", 1, 1, 3, 10, 4, 20, 7, 5, null, "Consume gaseosa en el recreo casi todos los días.");
        Crear("SEED-E2-03", true, "Moderado", 3, "Nunca", 1, 1, 4, 3, 1, 60, 7, 4, "Intolerancia a la lactosa", "Pérdida de peso en el último mes; vigilar.");
        Crear("SEED-E2-05", false, "Ligero", 3, "A veces", 1, 0, 4, 8, 3, 25, 7.5, 4, null, "Pendiente de confirmar con la familia.");
        return lista;
    }
}
