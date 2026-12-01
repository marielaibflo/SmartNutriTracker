using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Security;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Pages.Account;

/// <summary>Cambio de contraseña. Es obligatorio cuando la contraseña la asignó otra persona (temporal).</summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class CambiarPasswordModel : PageModel
{
    private readonly ILoginSeguroService _login;
    private readonly AppDbContext _context;
    private readonly IJwtTokenService _jwt;

    public CambiarPasswordModel(ILoginSeguroService login, AppDbContext context, IJwtTokenService jwt)
    {
        _login = login;
        _context = context;
        _jwt = jwt;
    }

    [BindProperty] public CambiarPasswordInput Input { get; set; } = new();

    public bool Obligatorio => User.HasClaim(SesionWeb.ClaimDebeCambiar, "1");
    public string? MensajeError { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) { MensajeError = "Completa los tres campos."; return Page(); }
        if (Input.Nueva != Input.Confirmar)
        {
            ModelState.AddModelError("Input.Confirmar", "Las contraseñas no coinciden.");
            MensajeError = "Las contraseñas nuevas no coinciden.";
            return Page();
        }

        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var error = await _login.CambiarPasswordAsync(id, Input.Actual, Input.Nueva);
        if (error != null)
        {
            MensajeError = error;
            return Page();
        }

        // Se renueva la sesión sin la marca de "debe cambiar".
        var usuario = (await _context.Usuarios.FindAsync(id))!;
        var (token, _) = _jwt.GenerarToken(usuario);
        await SesionWeb.IniciarAsync(HttpContext, usuario, token, recordarme: false, debeCambiar: false,
            metodo: User.FindFirstValue(SesionWeb.ClaimMetodo) ?? "Contraseña");
        TempData["MensajeGlobal"] = "Tu contraseña se actualizó correctamente.";
        return Redirect(SesionWeb.Inicio(usuario.Rol));
    }
}

public class CambiarPasswordInput
{
    [Required] public string Actual { get; set; } = string.Empty;
    [Required] public string Nueva { get; set; } = string.Empty;
    [Required] public string Confirmar { get; set; } = string.Empty;
}
