using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TechStoreMVC.Controllers
{
    [Authorize]
    public class PasarelaController : Controller
    {
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Index(int metodoPagoId)
        {
            // Pasamos el ID del método de pago a la vista simulada para que
            // luego lo envíe al ConfirmarCheckout real
            ViewBag.MetodoPagoId = metodoPagoId;
            return View();
        }
    }
}
