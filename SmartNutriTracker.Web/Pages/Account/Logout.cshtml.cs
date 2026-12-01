using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Pages.Account;

public class LogoutModel : PageModel
{
    private readonly ILoginSeguroService _login;

    public LogoutModel(ILoginSeguroService login)
    {
        _login = login;
    }

    // Se mantiene GET por compatibilidad con los enlaces de los otros equipos.
    public async Task<IActionResult> OnGetAsync() => await CerrarSesionAsync();

    public async Task<IActionResult> OnPostAsync() => await CerrarSesionAsync();

    private async Task<IActionResult> CerrarSesionAsync()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            await _login.RegistrarAuditoriaAsync(User.FindFirstValue(ClaimTypes.Email) ?? "Anónimo",
                User.FindFirstValue(ClaimTypes.Role), User.FindFirstValue("EquipoAsignado"), true, "Web Razor (Cookie)", "Cierre de sesión");
        }
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/Account/Login?info=salida");
    }
}
