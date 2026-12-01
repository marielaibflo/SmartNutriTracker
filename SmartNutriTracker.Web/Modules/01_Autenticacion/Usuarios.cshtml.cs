using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SmartNutriTracker.Web.Core.Data;
using SmartNutriTracker.Web.Core.Models;
using SmartNutriTracker.Web.Modules.Autenticacion.Models;
using SmartNutriTracker.Web.Modules.Autenticacion.Services;

namespace SmartNutriTracker.Web.Modules.Autenticacion;

/// <summary>
/// Gestión de usuarios (solo Admin): crear cuentas con correo y contraseña para entregar
/// a la persona, editar sus datos, restablecer contraseña, activar/desactivar y eliminar.
/// También permite editar y eliminar roles personalizados (ej. Médico).
/// </summary>
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = "Admin")]
public class UsuariosModel : PageModel
{
    private readonly AppDbContext _context;
    private readonly ILogger<UsuariosModel> _logger;
    private readonly ILoginSeguroService _seguridad;

    public UsuariosModel(AppDbContext context, ILogger<UsuariosModel> logger, ILoginSeguroService seguridad)
    {
        _context = context;
        _logger = logger;
        _seguridad = seguridad;
    }

    public List<Usuario> Usuarios { get; set; } = new();
    public List<RolSistema> Roles { get; set; } = new();
    public Dictionary<string, int> UsuariosPorRol { get; set; } = new();

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public string? FiltroRol { get; set; }

    [BindProperty] public UsuarioForm Form { get; set; } = new();
    [BindProperty] public RolForm FormRol { get; set; } = new();

    [TempData] public string? Mensaje { get; set; }
    [TempData] public string? Error { get; set; }

    // Credenciales para entregar a la persona (solo se muestran una vez, justo al crear o restablecer).
    [TempData] public string? CredNombre { get; set; }
    [TempData] public string? CredEmail { get; set; }
    [TempData] public string? CredPassword { get; set; }
    [TempData] public string? CredRol { get; set; }

    private int IdActual => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public async Task OnGetAsync()
    {
        await CargarAsync();
    }

    // ======================= USUARIOS =======================

    public async Task<IActionResult> OnPostCrearAsync()
    {
        await RolesSchema.AsegurarAsync(_context);
        var email = (Form.Email ?? "").Trim().ToLowerInvariant();
        var nombre = (Form.NombreCompleto ?? "").Trim();
        var password = string.IsNullOrWhiteSpace(Form.Password) ? GenerarPassword() : Form.Password!;

        var errorRol = await ResolverRolNuevoAsync();
        if (errorRol != null) { Error = errorRol; return RedirectToPage(); }

        var error = await ValidarAsync(nombre, email, Form.Rol, idExcluir: null);
        if (error == null) error = PoliticaPassword.Validar(password, email);
        if (error != null) { Error = error; return RedirectToPage(); }

        var usuario = new Usuario
        {
            NombreCompleto = nombre,
            Email = email,
            PasswordHash = DbInitializer.HashPassword(password),
            Rol = Form.Rol!,
            EquipoAsignado = string.IsNullOrWhiteSpace(Form.EquipoAsignado) ? "Rol " + Form.Rol : Form.EquipoAsignado.Trim(),
            Activo = Form.Activo,
            FechaCreacion = DateTime.UtcNow
        };
        _context.Usuarios.Add(usuario);
        Auditar(email, usuario.Rol, $"Admin creó la cuenta {email} (rol {usuario.Rol})");
        await _context.SaveChangesAsync();

        GuardarCredenciales(usuario, password);
        Mensaje = $"Cuenta creada para {nombre}. Entrégale el correo y la contraseña de abajo.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditarAsync()
    {
        var usuario = await _context.Usuarios.FindAsync(Form.Id);
        if (usuario == null) { Error = "El usuario no existe."; return RedirectToPage(); }

        var errorRol = await ResolverRolNuevoAsync();
        if (errorRol != null) { Error = errorRol; return RedirectToPage(); }

        var email = (Form.Email ?? "").Trim().ToLowerInvariant();
        var nombre = (Form.NombreCompleto ?? "").Trim();
        var error = await ValidarAsync(nombre, email, Form.Rol, idExcluir: usuario.Id);

        // No quedarse sin administradores ni bloquearse a sí mismo.
        var dejaDeSerAdmin = usuario.Rol == "Admin" && usuario.Activo && (Form.Rol != "Admin" || !Form.Activo);
        if (error == null && dejaDeSerAdmin && await EsUltimoAdminAsync(usuario.Id))
            error = "No puedes quitar el rol ni desactivar al último administrador activo.";
        if (error == null && usuario.Id == IdActual && (Form.Rol != "Admin" || !Form.Activo))
            error = "No puedes quitarte el rol Admin ni desactivar tu propia cuenta.";

        var nuevaPassword = Form.Password;
        if (error == null && !string.IsNullOrEmpty(nuevaPassword))
            error = PoliticaPassword.Validar(nuevaPassword, email);

        if (error != null) { Error = error; return RedirectToPage(); }

        usuario.NombreCompleto = nombre;
        usuario.Email = email;
        usuario.Rol = Form.Rol!;
        usuario.EquipoAsignado = string.IsNullOrWhiteSpace(Form.EquipoAsignado) ? usuario.EquipoAsignado : Form.EquipoAsignado.Trim();
        usuario.Activo = Form.Activo;
        if (!string.IsNullOrEmpty(nuevaPassword))
            usuario.PasswordHash = DbInitializer.HashPassword(nuevaPassword);

        Auditar(email, usuario.Rol, $"Admin editó la cuenta #{usuario.Id}" + (string.IsNullOrEmpty(nuevaPassword) ? "" : " y cambió su contraseña"));
        await _context.SaveChangesAsync();

        if (!string.IsNullOrEmpty(nuevaPassword))
        {
            GuardarCredenciales(usuario, nuevaPassword);
            Mensaje = $"Datos de {nombre} actualizados. Entrégale la nueva contraseña.";
        }
        else
        {
            Mensaje = $"Datos de {nombre} actualizados.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRestablecerAsync(int id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);
        if (usuario == null) { Error = "El usuario no existe."; return RedirectToPage(); }

        var password = GenerarPassword();
        usuario.PasswordHash = DbInitializer.HashPassword(password);
        Auditar(usuario.Email, usuario.Rol, $"Admin restableció la contraseña de #{usuario.Id}");
        await _context.SaveChangesAsync();
        await _seguridad.MarcarPasswordAsignadaAsync(usuario.Id); // quita el bloqueo y exige cambiarla al entrar

        GuardarCredenciales(usuario, password);
        Mensaje = $"Nueva contraseña generada para {usuario.NombreCompleto}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEliminarAsync(int id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);
        if (usuario == null) { Error = "El usuario no existe."; return RedirectToPage(); }
        if (usuario.Id == IdActual) { Error = "No puedes eliminar tu propia cuenta."; return RedirectToPage(); }
        if (usuario.Rol == "Admin" && usuario.Activo && await EsUltimoAdminAsync(usuario.Id))
        {
            Error = "No puedes eliminar al último administrador activo.";
            return RedirectToPage();
        }

        // Desvincular la ficha de estudiante (Equipo 2) si la tuviera, para no dejarla apuntando a nada.
        try
        {
            await _context.PerfilesEstudiantes.Where(p => p.UsuarioId == usuario.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.UsuarioId, (int?)null));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[USUARIOS] No se pudo desvincular la ficha del usuario #{Id}", usuario.Id);
        }

        _context.Usuarios.Remove(usuario);
        Auditar(usuario.Email, usuario.Rol, $"Admin eliminó la cuenta #{usuario.Id} ({usuario.NombreCompleto})");
        await _context.SaveChangesAsync();

        Mensaje = $"Se eliminó la cuenta de {usuario.NombreCompleto}.";
        return RedirectToPage();
    }

    // ======================= ROLES =======================

    public async Task<IActionResult> OnPostCrearRolAsync()
    {
        var (rol, creado, error) = await RolesSchema.ObtenerOCrearAsync(_context, FormRol.Nombre, FormRol.Icono, FormRol.Descripcion);
        if (error != null) { Error = error; return RedirectToPage(); }
        if (!creado) { Error = $"El rol {rol!.Nombre} ya existe."; return RedirectToPage(); }

        Auditar("sistema@innovare.edu.bo", rol!.Nombre, $"Admin creó el rol {rol.Nombre}");
        await _context.SaveChangesAsync();
        Mensaje = $"Rol {rol.Icono} {rol.Nombre} creado. Ya puedes crearle usuarios con \"+ Nuevo usuario\".";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditarRolAsync()
    {
        await RolesSchema.AsegurarAsync(_context);
        var rol = await _context.RolesSistema.FindAsync(FormRol.Id);
        if (rol == null) { Error = "El rol no existe."; return RedirectToPage(); }

        var nuevoNombre = Regex.Replace((FormRol.Nombre ?? "").Trim(), @"\s+", " ");
        if (rol.EsBase && nuevoNombre != rol.Nombre)
        { Error = "Los roles base (Admin, Docente, Nutricionista, Médico, Estudiante) no se pueden renombrar."; return RedirectToPage(); }
        if (nuevoNombre.Length < 3 || nuevoNombre.Length > 40 || !Regex.IsMatch(nuevoNombre, @"^[A-Za-zÁÉÍÓÚÜÑáéíóúüñ ]+$"))
        { Error = "El nombre del rol debe tener 3 a 40 letras."; return RedirectToPage(); }

        var lower = nuevoNombre.ToLower();
        if (await _context.RolesSistema.AnyAsync(r => r.Id != rol.Id && r.Nombre.ToLower() == lower))
        { Error = $"Ya existe un rol llamado {nuevoNombre}."; return RedirectToPage(); }

        var nombreAnterior = rol.Nombre;
        rol.Nombre = nuevoNombre;
        rol.Icono = string.IsNullOrWhiteSpace(FormRol.Icono) ? rol.Icono : FormRol.Icono.Trim();
        rol.Descripcion = string.IsNullOrWhiteSpace(FormRol.Descripcion) ? null : FormRol.Descripcion.Trim();

        // Si se renombró, mover a sus usuarios al nuevo nombre.
        if (nombreAnterior != nuevoNombre)
        {
            var afectados = await _context.Usuarios.Where(u => u.Rol == nombreAnterior).ToListAsync();
            foreach (var u in afectados) u.Rol = nuevoNombre;
        }

        Auditar("sistema@innovare.edu.bo", nuevoNombre, $"Admin editó el rol {nombreAnterior}");
        await _context.SaveChangesAsync();
        Mensaje = $"Rol {nuevoNombre} actualizado.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEliminarRolAsync(int id)
    {
        await RolesSchema.AsegurarAsync(_context);
        var rol = await _context.RolesSistema.FindAsync(id);
        if (rol == null) { Error = "El rol no existe."; return RedirectToPage(); }
        if (rol.EsBase) { Error = "Los roles base no se pueden eliminar."; return RedirectToPage(); }

        var cantidad = await _context.Usuarios.CountAsync(u => u.Rol == rol.Nombre);
        if (cantidad > 0)
        {
            Error = $"El rol {rol.Nombre} tiene {cantidad} usuario(s). Elimínalos o cámbiales el rol primero.";
            return RedirectToPage();
        }

        _context.RolesSistema.Remove(rol);
        Auditar("sistema@innovare.edu.bo", rol.Nombre, $"Admin eliminó el rol {rol.Nombre}");
        await _context.SaveChangesAsync();
        Mensaje = $"Rol {rol.Nombre} eliminado.";
        return RedirectToPage();
    }

    // ======================= AUXILIARES =======================

    private async Task CargarAsync()
    {
        await RolesSchema.SincronizarAsync(_context);
        var ordenBase = new[] { "admin", "docente", "nutricionista", "medico", "estudiante" };
        Roles = (await _context.RolesSistema.ToListAsync())
            .OrderBy(r => { var i = Array.IndexOf(ordenBase, RolesSchema.Normalizar(r.Nombre)); return i < 0 ? 100 : i; })
            .ThenBy(r => r.Nombre)
            .ToList();

        var query = _context.Usuarios.AsQueryable();
        if (!string.IsNullOrWhiteSpace(FiltroRol))
            query = query.Where(u => u.Rol == FiltroRol);
        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            var b = Buscar.Trim().ToLower();
            query = query.Where(u => u.NombreCompleto.ToLower().Contains(b) || u.Email.ToLower().Contains(b));
        }
        Usuarios = await query.OrderBy(u => u.Rol).ThenBy(u => u.NombreCompleto).ToListAsync();

        UsuariosPorRol = await _context.Usuarios.GroupBy(u => u.Rol)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Total);
    }

    private async Task<string?> ValidarAsync(string nombre, string email, string? rol, int? idExcluir)
    {
        if (nombre.Length < 3) return "Escribe el nombre completo (mínimo 3 caracteres).";
        if (email.Length == 0 || !new EmailAddressAttribute().IsValid(email)) return "El correo no es válido.";
        if (string.IsNullOrWhiteSpace(rol) || !await _context.RolesSistema.AnyAsync(r => r.Nombre == rol))
            return "Selecciona un rol válido.";
        var otro = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.Id != idExcluir);
        if (otro != null) return $"El correo {email} ya lo usa {otro.NombreCompleto} ({otro.Rol}).";
        return null;
    }

    /// <summary>
    /// El rol se escribe a mano. Si coincide con uno existente (sin importar tildes ni mayúsculas,
    /// ej. "medico" = "Médico") se usa ese; si no existe, se crea automáticamente.
    /// </summary>
    private async Task<string?> ResolverRolNuevoAsync()
    {
        var (rol, creado, error) = await RolesSchema.ObtenerOCrearAsync(_context, Form.Rol, null, null);
        if (error != null) return error;
        if (creado)
        {
            await _context.SaveChangesAsync();
            Auditar("sistema@innovare.edu.bo", rol!.Nombre, $"Admin creó el rol {rol.Nombre}");
        }
        Form.Rol = rol!.Nombre;
        return null;
    }

    private async Task<bool> EsUltimoAdminAsync(int id) =>
        !await _context.Usuarios.AnyAsync(u => u.Rol == "Admin" && u.Activo && u.Id != id);

    private void GuardarCredenciales(Usuario u, string password)
    {
        CredNombre = u.NombreCompleto;
        CredEmail = u.Email;
        CredPassword = password;
        CredRol = u.Rol;
    }

    private void Auditar(string email, string rol, string detalle)
    {
        _context.AuditoriasAcceso.Add(new AuditoriaAcceso
        {
            Email = email,
            Rol = rol,
            EquipoAsignado = "Equipo 1 - Autenticación",
            Exitoso = true,
            Origen = "Gestión de usuarios (Admin)",
            Detalle = detalle.Length > 250 ? detalle[..250] : detalle,
            FechaHora = DateTime.Now
        });
        _logger.LogInformation("[USUARIOS] {Detalle} | por {Admin}", detalle, User.Identity?.Name);
    }

    /// <summary>Contraseña aleatoria legible de 10 caracteres (sin 0/O ni 1/l para dictarla fácil).</summary>
    private static string GenerarPassword()
    {
        // Cumple la política: mayúscula + minúsculas + números + símbolo.
        const string mayus = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string minus = "abcdefghjkmnpqrstuvwxyz";
        const string numeros = "23456789";
        var chars = new char[10];
        chars[0] = mayus[RandomNumberGenerator.GetInt32(mayus.Length)];
        for (int i = 1; i < 7; i++) chars[i] = minus[RandomNumberGenerator.GetInt32(minus.Length)];
        for (int i = 7; i < 9; i++) chars[i] = numeros[RandomNumberGenerator.GetInt32(numeros.Length)];
        chars[9] = '*';
        return new string(chars);
    }
}

public class UsuarioForm
{
    public int Id { get; set; }
    public string? NombreCompleto { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? Rol { get; set; }
    public string? EquipoAsignado { get; set; }
    public bool Activo { get; set; } = true;
}

public class RolForm
{
    public int Id { get; set; }
    public string? Nombre { get; set; }
    public string? Icono { get; set; }
    public string? Descripcion { get; set; }
}
