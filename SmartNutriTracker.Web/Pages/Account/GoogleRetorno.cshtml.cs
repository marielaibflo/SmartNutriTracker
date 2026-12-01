using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Security;
using SmartNutriTracker.Web.Modules.Autenticacion;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Pages.Account;

/// <summary>
/// Google devuelve aquí a la persona (después de /signin-google). Solo entra si su correo verificado
/// ya tiene una cuenta: Google NO crea cuentas nuevas.
/// </summary>
[AllowAnonymous]
public class GoogleRetornoModel : PageModel
{
    private readonly ILoginSeguroService _login;
    private readonly IJwtTokenService _jwt;

    public GoogleRetornoModel(ILoginSeguroService login, IJwtTokenService jwt)
    {
        _login = login;
        _jwt = jwt;
    }

    public async Task<IActionResult> OnGetAsync(string? returnUrl)
    {
        var externo = await HttpContext.AuthenticateAsync(SeguridadModulo.EsquemaExterno);
        await HttpContext.SignOutAsync(SeguridadModulo.EsquemaExterno);
        if (!externo.Succeeded || externo.Principal == null) return Redirect("/Account/Login?error=google");

        var p = externo.Principal;
        var googleId = p.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = p.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrEmpty(googleId) || string.IsNullOrEmpty(email)) return Redirect("/Account/Login?error=google");
        if (!string.Equals(p.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase))
            return Redirect("/Account/Login?error=google-no-verificado");

        var r = await _login.ValidarGoogleAsync(email, googleId, "Google (OAuth)");
        if (r.Estado == EstadoLogin.Bloqueado) return Redirect("/Account/Login?error=bloqueado");
        if (r.Estado != EstadoLogin.Exitoso) return Redirect("/Account/Login?error=google-sin-cuenta");

        var usuario = r.Usuario!;
        var (token, _) = _jwt.GenerarToken(usuario);
        await SesionWeb.IniciarAsync(HttpContext, usuario, token, recordarme: true, debeCambiar: false, metodo: "Google");
        return Redirect(SesionWeb.DestinoSeguro(returnUrl, usuario.Rol));
    }
}
