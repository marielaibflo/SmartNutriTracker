namespace SmartNutriTracker.Web.Modules.Autenticacion.Services;

/// <summary>
/// Política de contraseñas del sistema (Equipo 1): mínimo 8 caracteres, con mayúscula, minúscula y número.
/// Se usa al activar la cuenta, al cambiar la contraseña y al crear cuentas desde Usuarios.
/// </summary>
public static class PoliticaPassword
{
    public const int LongitudMinima = 8;

    public const string Descripcion = "Mínimo 8 caracteres, con al menos una mayúscula, una minúscula y un número.";

    private static readonly string[] Comunes =
    {
        "password", "contraseña", "12345678", "123456789", "qwerty123", "innovare", "colegio", "estudiante"
    };

    /// <summary>Devuelve null si la contraseña cumple; si no, el motivo para mostrar al usuario.</summary>
    public static string? Validar(string? password, string? email = null)
    {
        if (string.IsNullOrEmpty(password) || password.Length < LongitudMinima)
            return $"La contraseña debe tener al menos {LongitudMinima} caracteres.";
        if (password.Length > 128) return "La contraseña es demasiado larga.";
        if (!password.Any(char.IsUpper)) return "La contraseña debe tener al menos una letra mayúscula.";
        if (!password.Any(char.IsLower)) return "La contraseña debe tener al menos una letra minúscula.";
        if (!password.Any(char.IsDigit)) return "La contraseña debe tener al menos un número.";

        var minus = password.ToLowerInvariant();
        if (Comunes.Any(c => minus.Contains(c) && minus.Length <= c.Length + 4))
            return "La contraseña es demasiado fácil de adivinar.";

        var usuarioCorreo = email?.Split('@')[0].ToLowerInvariant();
        if (!string.IsNullOrEmpty(usuarioCorreo) && usuarioCorreo.Length >= 4 && minus.Contains(usuarioCorreo))
            return "La contraseña no debe contener tu correo.";

        return null;
    }
}
