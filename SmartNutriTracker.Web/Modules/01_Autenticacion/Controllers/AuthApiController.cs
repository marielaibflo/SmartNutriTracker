using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Security;
using SmartNutriTracker.Web.Modules.Autenticacion.DTOs;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Modules.Autenticacion.Controllers;

/// <summary>
/// Controlador API REST del Equipo 1 (Módulo 01: Autenticación y Seguridad).
/// Emite tokens JWT y registra auditoría en ILogger y Base de Datos (HU-02, HU-03, HU-05).
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthApiController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ILogger<AuthApiController> _logger;
    private readonly ILoginSeguroService _loginSeguro;

    public AuthApiController(
        AppDbContext context,
        IJwtTokenService jwtTokenService,
        ILogger<AuthApiController> logger,
        ILoginSeguroService loginSeguro)
    {
        _context = context;
        _jwtTokenService = jwtTokenService;
        _logger = logger;
        _loginSeguro = loginSeguro;
    }

    /// <summary>
    /// Inicia sesión vía API REST y retorna un token JWT firmado (HU-02, HU-03).
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        // Misma seguridad que la web: bloqueo tras 5 intentos, mensaje genérico y auditoría (HU-05).
        var r = await _loginSeguro.ValidarAsync(request.Email, request.Password, "API REST (JWT)");

        if (r.Estado == EstadoLogin.Bloqueado)
            return StatusCode(StatusCodes.Status423Locked, new LoginResponseDto
            {
                Exito = false,
                Mensaje = $"Cuenta bloqueada temporalmente por intentos fallidos. Intenta en {r.MinutosRestantes} min."
            });

        if (r.Estado != EstadoLogin.Exitoso)
            return Unauthorized(new LoginResponseDto { Exito = false, Mensaje = "Credenciales inválidas." });

        var usuario = r.Usuario!;
        if (r.DebeCambiarPassword)
            return StatusCode(StatusCodes.Status403Forbidden, new LoginResponseDto
            {
                Exito = false,
                Mensaje = "Debes cambiar tu contraseña temporal en la web (/Account/CambiarPassword) antes de usar la API."
            });

        var (token, expiracion) = _jwtTokenService.GenerarToken(usuario);
        _logger.LogInformation("[AUDITORÍA LOGIN API - EXITOSO] {Email} | {Rol}", usuario.Email, usuario.Rol);

        return Ok(new LoginResponseDto
        {
            Exito = true,
            Mensaje = $"Autenticación exitosa para {usuario.NombreCompleto} ({usuario.Rol})",
            Token = token,
            Expiracion = expiracion,
            Usuario = new UsuarioInfoDto
            {
                Id = usuario.Id,
                NombreCompleto = usuario.NombreCompleto,
                Email = usuario.Email,
                Rol = usuario.Rol,
                EquipoAsignado = usuario.EquipoAsignado
            }
        });
    }

    /// <summary>
    /// Valida el token JWT Bearer enviado en la cabecera Authorization y devuelve los claims del usuario autenticado.
    /// </summary>
    [HttpGet("me")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public IActionResult ObtenerUsuarioActual()
    {
        return Ok(new
        {
            Id = User.FindFirstValue(ClaimTypes.NameIdentifier),
            NombreCompleto = User.FindFirstValue(ClaimTypes.Name),
            Email = User.FindFirstValue(ClaimTypes.Email),
            Rol = User.FindFirstValue(ClaimTypes.Role),
            EquipoAsignado = User.FindFirstValue("EquipoAsignado"),
            Estado = "Token JWT válido y verificado"
        });
    }

    /// <summary>
    /// Consulta el historial de auditoría de accesos (HU-05). Requiere token JWT con Rol 'Admin'.
    /// </summary>
    [HttpGet("auditoria")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    public async Task<IActionResult> ObtenerAuditoria()
    {
        var logs = await _context.AuditoriasAcceso
            .OrderByDescending(a => a.FechaHora)
            .Take(50)
            .ToListAsync();

        return Ok(logs);
    }
}
