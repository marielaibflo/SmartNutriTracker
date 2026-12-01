using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SmartNutriTracker.Web.Core.Security;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Pages.Account;

/// <summary>
/// Registro seguro del estudiante: no es un registro libre. El colegio carga la ficha (Equipo 2) y el
/// nutricionista o docente genera un código de activación. El estudiante crea su cuenta con su CI + ese código.
/// </summary>
[AllowAnonymous]
public class ActivarModel : PageModel
{
    private readonly IActivacionCuentaService _activacion;
    private readonly IJwtTokenService _jwt;

    public ActivarModel(IActivacionCuentaService activacion, IJwtTokenService jwt)
    {
        _activacion = activacion;
        _jwt = jwt;
    }

    [BindProperty] public ActivarInput Input { get; set; } = new();

    public string? MensajeError { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect("/");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            MensajeError = "Revisa los datos marcados.";
            return Page();
        }
        if (Input.Password != Input.ConfirmarPassword)
        {
            ModelState.AddModelError("Input.ConfirmarPassword", "Las contraseñas no coinciden.");
            MensajeError = "Revisa los datos marcados.";
            return Page();
        }

        var (usuario, error) = await _activacion.ActivarAsync(Input.Documento, Input.Codigo, Input.Email, Input.Password);
        if (usuario == null)
        {
            MensajeError = error;
            Input.Password = Input.ConfirmarPassword = string.Empty;
            return Page();
        }

        var (token, _) = _jwt.GenerarToken(usuario);
        await SesionWeb.IniciarAsync(HttpContext, usuario, token, recordarme: false, debeCambiar: false, metodo: "Activación");
        return Redirect(SesionWeb.Inicio(usuario.Rol) + "?bienvenida=1");
    }
}

public class ActivarInput
{
    [Required(ErrorMessage = "Escribe tu número de documento (CI).")]
    [StringLength(30)]
    public string Documento { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe el código de activación.")]
    [StringLength(20)]
    public string Codigo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe tu correo.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe una contraseña.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repite la contraseña.")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}
