namespace SmartNutriTracker.Web.Modules.Alimentos.Models;

/// <summary>
/// Listas fijas que usa el módulo (categorías, tipos de comida y unidades).
/// </summary>
public static class Catalogos
{
    public static readonly IReadOnlyList<string> Categorias = new[]
    {
        "Lácteos", "Carnes", "Cereales", "Frutas", "Verduras", "Legumbres", "Grasas saludables", "Bebidas", "Otros"
    };

    public static readonly IReadOnlyList<string> TiposComida = new[] { "Desayuno", "Almuerzo", "Merienda", "Cena" };

    public static readonly IReadOnlyList<string> Unidades = new[] { "g", "ml", "unid" };

    public static string IconoPorCategoria(string categoria) => categoria switch
    {
        "Lácteos" => "🥛",
        "Carnes" => "🍗",
        "Cereales" => "🌾",
        "Frutas" => "🍎",
        "Verduras" => "🥦",
        "Legumbres" => "🫘",
        "Grasas saludables" => "🥑",
        "Bebidas" => "🥤",
        _ => "🍽️"
    };

    public static string IconoTipoComida(string tipo) => tipo switch
    {
        "Desayuno" => "🌅",
        "Almuerzo" => "🍽️",
        "Merienda" => "🍎",
        "Cena" => "🌙",
        _ => "🍴"
    };

    /// <summary>Busca la categoría ignorando mayúsculas/tildes simples para validar entradas.</summary>
    public static string? NormalizarCategoria(string? valor) =>
        Categorias.FirstOrDefault(c => string.Equals(c, valor?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string? NormalizarTipoComida(string? valor) =>
        TiposComida.FirstOrDefault(t => string.Equals(t, valor?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string? NormalizarUnidad(string? valor) =>
        Unidades.FirstOrDefault(u => string.Equals(u, valor?.Trim(), StringComparison.OrdinalIgnoreCase));
}
