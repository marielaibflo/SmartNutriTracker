using System.Security.Cryptography;
using System.Text;

namespace SmartNutriTracker.Web.Core.Security;

/// <summary>
/// Clave de firma de los tokens JWT. NO se guarda en el repositorio público:
/// se lee de JwtSettings:SecretKey desde "user-secrets" o de la variable de entorno JwtSettings__SecretKey.
/// Si no está configurada, se genera una clave aleatoria al iniciar (los tokens dejan de valer al reiniciar la app).
/// </summary>
public static class ClaveJwt
{
    // La clave que antes estaba publicada en GitHub: ya no se acepta.
    private const string ClavePublicadaAntes = "ClaveSecretaSuperSegura_SmartNutriTracker_ColegioInnovare_2026_Min32Bytes!";

    private static byte[]? _clave;
    public static bool EsAleatoria { get; private set; }

    public static byte[] Obtener(IConfiguration configuration)
    {
        if (_clave != null) return _clave;
        var configurada = configuration["JwtSettings:SecretKey"];
        if (!string.IsNullOrWhiteSpace(configurada) && configurada.Length >= 32 && configurada != ClavePublicadaAntes)
        {
            _clave = Encoding.UTF8.GetBytes(configurada);
        }
        else
        {
            _clave = RandomNumberGenerator.GetBytes(64);
            EsAleatoria = true;
        }
        return _clave;
    }
}
