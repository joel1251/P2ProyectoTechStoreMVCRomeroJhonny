using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TechStoreMVC.Models;

namespace TechStoreMVC.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // ── Panel de Administración (solo Administrador) ──────────────────────
    [Authorize(Roles = "Administrador")]
    public IActionResult PanelAdministracion()
    {
        return View();
    }

    // ── Pruebas de Permisos (todos los roles autenticados) ─────────────────
    public async Task<IActionResult> PruebasPermisos()
    {
        var user  = await _userManager.GetUserAsync(User);
        var roles = user != null ? await _userManager.GetRolesAsync(user) : new List<string>();
        ViewBag.Usuario = user?.NombreCompleto ?? user?.Email ?? "Desconocido";
        ViewBag.Email   = user?.Email ?? "";
        ViewBag.Roles   = roles;
        return View();
    }

    // ── Error ──────────────────────────────────────────────────────────────
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [AllowAnonymous]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
