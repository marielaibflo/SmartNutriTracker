using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Security;
using SmartNutriTracker.Web.Modules.Autenticacion;
using SmartNutriTracker.Web.Modules.Autenticacion.DTOs;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Pages.Account;

/// <summary>
/// HU-02 Inicio de sesión (Equipo 1). Seguridad:
/// - Mensaje genérico ante cualquier error (no revela si el correo existe).
/// - Bloqueo de la cuenta 15 min tras 5 intentos fallidos + límite de peticiones por IP.
/// - Cambio obligatorio de la contraseña temporal asignada por otra persona.
/// - Inicio de sesión con Google solo para correos que ya tienen cuenta.
/// - Token antifalsificación en el formulario y redirección solo a direcciones locales.
/// La creación de roles se movió a Administración → Usuarios (antes estaba en esta pantalla pública).
/// </summary>
[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly ILoginSeguroService _login;
    private readonly IJwtTokenService _jwt;
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;

    public LoginModel(ILoginSeguroService login, IJwtTokenService jwt, IConfiguration config, IWebHostEnvironment env)
    {
        _login = login;
        _jwt = jwt;
        _config = config;
        _env = env;
    }

    [BindProperty]
    public LoginRequestDto Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? MensajeError { get; set; }
    public string? MensajeInfo { get; set; }

    public bool GoogleDisponible => SeguridadModulo.GoogleConfigurado(_config);
    public bool MostrarCuentasDemo => _config.GetValue<bool>("Seguridad:MostrarCuentasDemo");

    /// <summary>Cuentas de prueba (solo se muestran si Seguridad:MostrarCuentasDemo = true).</summary>
    public static readonly (string Rol, string Email, string Descripcion)[] CuentasDemo =
    {
        ("Admin", "equipo1.admin@innovare.edu.bo", "Usuarios, roles y auditoría"),
        ("Nutricionista", "equipo3.nutri@innovare.edu.bo", "Alimentos, evaluaciones y menús"),
        ("Estudiante", "equipo2.est@innovare.edu.bo", "Mi nutrición (solo lectura)"),
        ("Docente", "equipo2.docente@innovare.edu.bo", "Registro de fichas"),
        ("Médico", "medico.demo@innovare.edu.bo", "Mismas funciones que el nutricionista"),
    };

    public IActionResult OnGet(string? error, string? info)
    {
        if (User.Identity?.IsAuthenticated == true)
            return Redirect(SesionWeb.Inicio(User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? ""));

        MensajeError = error switch
        {
            "google" => "No se pudo completar el inicio de sesión con Google. Intenta de nuevo.",
            "google-sin-cuenta" => "Ese correo de Google no tiene una cuenta en SmartNutriTracker. Si eres estudiante, primero activa tu cuenta con tu CI y el código que te dio el colegio.",
            "google-no-verificado" => "Tu correo de Google no está verificado.",
            "bloqueado" => "Tu cuenta está bloqueada temporalmente por varios intentos fallidos.",
            _ => null
        };
        MensajeInfo = info switch
        {
            "salida" => "Cerraste sesión correctamente.",
            "clave" => "Tu contraseña se actualizó. Ya puedes usar el sistema.",
            _ => null
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            MensajeError = "Escribe tu correo y tu contraseña.";
            return Page();
        }

        var r = await _login.ValidarAsync(Input.Email, Input.Password, "Web Razor (Cookie)");
        switch (r.Estado)
        {
            case EstadoLogin.Bloqueado:
                MensajeError = $"Por seguridad tu cuenta está bloqueada {r.MinutosRestantes} min por varios intentos fallidos. Si olvidaste tu contraseña, pide al administrador que la restablezca.";
                Input.Password = string.Empty;
                return Page();
            case EstadoLogin.CredencialesInvalidas:
                MensajeError = "Correo o contraseña incorrectos.";
                Input.Password = string.Empty;
                return Page();
        }

        var usuario = r.Usuario!;
        var (token, _) = _jwt.GenerarToken(usuario);
        await SesionWeb.IniciarAsync(HttpContext, usuario, token, Input.Recordarme, r.DebeCambiarPassword, "Contraseña");

        if (r.DebeCambiarPassword) return Redirect("/Account/CambiarPassword");
        return Redirect(SesionWeb.DestinoSeguro(ReturnUrl, usuario.Rol));
    }

    /// <summary>Botón "Continuar con Google": redirige a Google.</summary>
    public IActionResult OnPostGoogle()
    {
        if (!GoogleDisponible) return RedirectToPage(new { error = "google" });
        var destino = "/Account/GoogleRetorno" + (string.IsNullOrEmpty(ReturnUrl) ? "" : "?returnUrl=" + Uri.EscapeDataString(ReturnUrl));
        return Challenge(new AuthenticationProperties { RedirectUri = destino }, SeguridadModulo.EsquemaGoogle);
    }
}
