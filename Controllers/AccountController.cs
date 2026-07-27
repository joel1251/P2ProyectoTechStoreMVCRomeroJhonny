using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using System.Security.Claims;
using TechStoreMVC.Models;
using TechStoreMVC.Services;
using TechStoreMVC.ViewModels;

namespace TechStoreMVC.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser>  _userManager;
        private readonly TechStoreMVC.Data.AppDbContext _context;
        private readonly IEmailSender _correo;
        private readonly IMfaService _mfa;
        private readonly IAuditService _auditoria;
        private readonly IWebHostEnvironment _entorno;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser>  userManager,
            TechStoreMVC.Data.AppDbContext context,
            IEmailSender correo,
            IMfaService mfa,
            IAuditService auditoria,
            IWebHostEnvironment entorno)
        {
            _signInManager = signInManager;
            _userManager   = userManager;
            _context       = context;
            _correo        = correo;
            _mfa           = mfa;
            _auditoria     = auditoria;
            _entorno       = entorno;
        }

        // ══════════════════════════════════════════════════════════════════
        //  REGISTRO
        // ══════════════════════════════════════════════════════════════════

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Register() => View();

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                NombreCompleto = model.NombreCompleto,
                EmailConfirmed = false          // ← se confirma por correo
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);

                await _auditoria.RegistrarAsync(
                    AccionAuditoria.Registro, ResultadoAuditoria.Fallo, "ApplicationUser", model.Email,
                    "Registro rechazado por validaciones de Identity.");

                return View(model);
            }

            await _userManager.AddToRoleAsync(user, "Cliente");

            _context.Clientes.Add(new Cliente
            {
                Nombre = model.NombreCompleto,
                Cedula = model.Cedula,
                Telefono = model.Telefono,
                Activo = true,
                FechaCreacion = DateTime.UtcNow,
                ApplicationUserId = user.Id
            });
            await _context.SaveChangesAsync();

            await _auditoria.RegistrarAsync(
                AccionAuditoria.Registro, ResultadoAuditoria.Exito, "ApplicationUser", user.Id,
                $"Cuenta creada para {model.Email} con rol Cliente.");

            await EnviarEnlaceConfirmacionAsync(user);

            TempData["Success"] =
                "Cuenta creada. Revisa tu correo y confirma la dirección antes de iniciar sesión.";
            return RedirectToAction(nameof(ConfirmacionPendiente), new { email = model.Email });
        }

        // ══════════════════════════════════════════════════════════════════
        //  CONFIRMACIÓN DE CORREO
        // ══════════════════════════════════════════════════════════════════

        [AllowAnonymous]
        [HttpGet]
        public IActionResult ConfirmacionPendiente(string? email)
        {
            ViewBag.Email = email;
            ViewBag.DescripcionSmtp = _correo.DescribirConfiguracion();
            return View();
        }

        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> ConfirmEmail(string userId, string code)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
            {
                ViewBag.Message = "El enlace de confirmación no es válido.";
                ViewBag.Exito = false;
                return View();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                // No se revela si el usuario existe.
                ViewBag.Message = "El enlace de confirmación no es válido o ya expiró.";
                ViewBag.Exito = false;
                return View();
            }

            string tokenDecodificado;
            try
            {
                tokenDecodificado = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            }
            catch (FormatException)
            {
                ViewBag.Message = "El enlace de confirmación está dañado.";
                ViewBag.Exito = false;
                return View();
            }

            var result = await _userManager.ConfirmEmailAsync(user, tokenDecodificado);

            ViewBag.Exito = result.Succeeded;
            ViewBag.Message = result.Succeeded
                ? "Gracias por confirmar tu correo. Ya puedes iniciar sesión."
                : "No se pudo confirmar el correo. Solicita un enlace nuevo.";

            await _auditoria.RegistrarAsync(
                AccionAuditoria.ConfirmacionCorreo,
                result.Succeeded ? ResultadoAuditoria.Exito : ResultadoAuditoria.Fallo,
                "ApplicationUser", user.Id,
                result.Succeeded ? "Correo confirmado." : "Token de confirmacion invalido o expirado.");

            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReenviarConfirmacion(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);

            // Respuesta uniforme: no revela si la cuenta existe.
            if (user != null && !await _userManager.IsEmailConfirmedAsync(user))
                await EnviarEnlaceConfirmacionAsync(user);

            TempData["Success"] = "Si la cuenta existe y está pendiente, enviamos un enlace nuevo.";
            return RedirectToAction(nameof(ConfirmacionPendiente), new { email });
        }

        // ══════════════════════════════════════════════════════════════════
        //  LOGIN (con segundo factor)
        // ══════════════════════════════════════════════════════════════════

        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> Login(string? returnUrl = null)
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _signInManager.PasswordSignInAsync(
                model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.Login, ResultadoAuditoria.Exito, "ApplicationUser", model.Email,
                    "Inicio de sesion con contrasena.",
                    usuarioNombreExplicito: model.Email);

                if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                    return Redirect(model.ReturnUrl);
                return RedirectToAction("Index", "Home");
            }

            if (result.RequiresTwoFactor)
            {
                // Identity emitió la cookie temporal de dos factores; la sesión
                // definitiva no existe todavía.
                return RedirectToAction(nameof(LoginMfa),
                    new { returnUrl = model.ReturnUrl, recordarSesion = model.RememberMe });
            }

            if (result.IsLockedOut)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.Login, ResultadoAuditoria.Denegado, "ApplicationUser", model.Email,
                    "Cuenta bloqueada temporalmente por intentos fallidos.",
                    usuarioNombreExplicito: model.Email);

                ModelState.AddModelError(string.Empty,
                    "Tu cuenta quedó bloqueada temporalmente por múltiples intentos fallidos. Intenta en unos minutos.");
                return View(model);
            }

            if (result.IsNotAllowed)
            {
                var usuario = await _userManager.FindByEmailAsync(model.Email);
                if (usuario != null && !await _userManager.IsEmailConfirmedAsync(usuario))
                {
                    await _auditoria.RegistrarAsync(
                        AccionAuditoria.Login, ResultadoAuditoria.Denegado, "ApplicationUser", model.Email,
                        "Inicio de sesion bloqueado: correo sin confirmar.",
                        usuarioNombreExplicito: model.Email);

                    TempData["Error"] = "Debes confirmar tu correo antes de iniciar sesión.";
                    return RedirectToAction(nameof(ConfirmacionPendiente), new { email = model.Email });
                }
            }

            await _auditoria.RegistrarAsync(
                AccionAuditoria.Login, ResultadoAuditoria.Fallo, "ApplicationUser", model.Email,
                "Credenciales incorrectas.",
                usuarioNombreExplicito: model.Email);

            // Mensaje genérico: no distingue usuario inexistente de contraseña errónea.
            ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");
            return View(model);
        }

        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> LoginMfa(string? returnUrl = null, bool recordarSesion = false)
        {
            var usuario = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (usuario == null)
            {
                TempData["Error"] = "La verificación en dos pasos expiró. Inicia sesión nuevamente.";
                return RedirectToAction(nameof(Login));
            }

            return View(new LoginMfaViewModel { ReturnUrl = returnUrl, RecordarSesion = recordarSesion });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LoginMfa(LoginMfaViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var usuario = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (usuario == null)
            {
                TempData["Error"] = "La verificación en dos pasos expiró. Inicia sesión nuevamente.";
                return RedirectToAction(nameof(Login));
            }

            var codigo = model.Codigo.Trim().Replace(" ", string.Empty);

            var result = await _signInManager.TwoFactorSignInAsync(
                ProtectedAuthenticatorTokenProvider.NombreProveedor,
                codigo,
                model.RecordarSesion,
                model.RecordarDispositivo);

            if (result.Succeeded)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.LoginMfa, ResultadoAuditoria.Exito, "ApplicationUser", usuario.Id,
                    "Segundo factor verificado correctamente.",
                    usuarioIdExplicito: usuario.Id, usuarioNombreExplicito: usuario.Email);

                if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                    return Redirect(model.ReturnUrl);
                return RedirectToAction("Index", "Home");
            }

            if (result.IsLockedOut)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.LoginMfa, ResultadoAuditoria.Denegado, "ApplicationUser", usuario.Id,
                    "Cuenta bloqueada durante la verificacion en dos pasos.",
                    usuarioIdExplicito: usuario.Id, usuarioNombreExplicito: usuario.Email);

                ModelState.AddModelError(string.Empty, "Cuenta bloqueada temporalmente. Intenta más tarde.");
                return View(model);
            }

            await _auditoria.RegistrarAsync(
                AccionAuditoria.LoginMfa, ResultadoAuditoria.Fallo, "ApplicationUser", usuario.Id,
                "Codigo de segundo factor invalido, expirado o reutilizado.",
                usuarioIdExplicito: usuario.Id, usuarioNombreExplicito: usuario.Email);

            ModelState.AddModelError(string.Empty,
                "Código inválido o expirado. Verifica que la hora de tu dispositivo esté sincronizada.");
            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _auditoria.RegistrarAsync(
                AccionAuditoria.Logout, ResultadoAuditoria.Exito, "ApplicationUser",
                _userManager.GetUserId(User), "Cierre de sesion.");

            await _signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccesoDenegado()
        {
            _ = _auditoria.RegistrarAsync(
                AccionAuditoria.AccesoDenegado, ResultadoAuditoria.Denegado, "Ruta",
                Request.Headers.Referer.ToString(),
                "El usuario no tiene el rol requerido para la ruta solicitada.");

            return View();
        }

        // ══════════════════════════════════════════════════════════════════
        //  SEGUNDO FACTOR (activación / desactivación)
        // ══════════════════════════════════════════════════════════════════

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Seguridad()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var modelo = new EstadoSeguridadViewModel
            {
                Correo = user.Email ?? string.Empty,
                CorreoConfirmado = user.EmailConfirmed,
                MfaHabilitado = await _mfa.EstaHabilitadoAsync(user.Id),
                CodigosRecuperacionRestantes = await _mfa.CodigosRecuperacionRestantesAsync(user.Id),
                DescripcionSmtp = _correo.DescribirConfiguracion()
            };

            if (TempData["CodigosRecuperacion"] is string serializado)
                modelo.CodigosRecuperacionNuevos =
                    System.Text.Json.JsonSerializer.Deserialize<List<string>>(serializado);

            return View(modelo);
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> ActivarMfa()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (await _mfa.EstaHabilitadoAsync(user.Id))
            {
                TempData["Success"] = "Tu segundo factor ya está activo.";
                return RedirectToAction(nameof(Seguridad));
            }

            var inscripcion = await _mfa.IniciarInscripcionAsync(user.Id, user.Email ?? user.UserName!);

            return View(new ActivarMfaViewModel
            {
                SecretoFormateado = inscripcion.SecretoBase32,
                UriOtpAuth = inscripcion.UriOtpAuth,
                QrPngBase64 = inscripcion.QrPngBase64
            });
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActivarMfa(ActivarMfaViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (!ModelState.IsValid)
                return View(await RellenarInscripcionAsync(user, model));

            var resultado = await _mfa.ConfirmarInscripcionAsync(user.Id, model.Codigo);

            if (!resultado.Valido)
            {
                ModelState.AddModelError(string.Empty, resultado.Error!);

                await _auditoria.RegistrarAsync(
                    AccionAuditoria.MfaActivado, ResultadoAuditoria.Fallo, "ApplicationUser", user.Id,
                    "Codigo de confirmacion invalido durante la activacion del segundo factor.");

                return View(await RellenarInscripcionAsync(user, model));
            }

            // Identity necesita saber que este usuario tiene segundo factor para
            // que PasswordSignInAsync devuelva RequiresTwoFactor.
            await _userManager.SetTwoFactorEnabledAsync(user, true);

            var codigos = await _mfa.RegenerarCodigosRecuperacionAsync(user.Id);
            TempData["CodigosRecuperacion"] = System.Text.Json.JsonSerializer.Serialize(codigos);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.MfaActivado, ResultadoAuditoria.Exito, "ApplicationUser", user.Id,
                $"Segundo factor TOTP activado. Desfase de reloj observado: {resultado.DesfasePasos} pasos.");

            TempData["Success"] = "Segundo factor activado. Guarda tus códigos de recuperación.";
            return RedirectToAction(nameof(Seguridad));
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> DesactivarMfa()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (!await _mfa.EstaHabilitadoAsync(user.Id))
            {
                TempData["Error"] = "El segundo factor no está activo.";
                return RedirectToAction(nameof(Seguridad));
            }

            return View(new DesactivarMfaViewModel());
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DesactivarMfa(DesactivarMfaViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var resultado = await _mfa.DesactivarAsync(user.Id, model.Codigo);

            if (!resultado.Valido)
            {
                ModelState.AddModelError(string.Empty, resultado.Error!);

                await _auditoria.RegistrarAsync(
                    AccionAuditoria.MfaDesactivado, ResultadoAuditoria.Fallo, "ApplicationUser", user.Id,
                    "Intento de desactivar el segundo factor con un codigo invalido.");

                return View(model);
            }

            await _userManager.SetTwoFactorEnabledAsync(user, false);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.MfaDesactivado, ResultadoAuditoria.Exito, "ApplicationUser", user.Id,
                "Segundo factor TOTP desactivado por el propio usuario tras validar un codigo vigente.");

            TempData["Success"] = "Segundo factor desactivado.";
            return RedirectToAction(nameof(Seguridad));
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RegenerarCodigosRecuperacion()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var codigos = await _mfa.RegenerarCodigosRecuperacionAsync(user.Id);
            if (codigos.Count == 0)
            {
                TempData["Error"] = "Activa primero el segundo factor.";
                return RedirectToAction(nameof(Seguridad));
            }

            TempData["CodigosRecuperacion"] = System.Text.Json.JsonSerializer.Serialize(codigos);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.MfaActivado, ResultadoAuditoria.Exito, "ApplicationUser", user.Id,
                "Codigos de recuperacion regenerados (los anteriores quedaron invalidados).");

            TempData["Success"] = "Códigos de recuperación regenerados. Los anteriores dejaron de servir.";
            return RedirectToAction(nameof(Seguridad));
        }

        // ══════════════════════════════════════════════════════════════════
        //  RECUPERACIÓN DE CONTRASEÑA
        // ══════════════════════════════════════════════════════════════════

        [AllowAnonymous]
        [HttpGet]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);

            // Nunca se revela si la cuenta existe o si el correo está confirmado:
            // la respuesta es idéntica en todos los casos.
            if (user != null && await _userManager.IsEmailConfirmedAsync(user))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var codigo = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

                var enlace = Url.Action(
                    nameof(ResetPassword), "Account",
                    new { email = user.Email, code = codigo },
                    protocol: Request.Scheme)!;

                var envio = await _correo.EnviarAsync(
                    user.Email!,
                    "TechStore — Restablecer tu contraseña",
                    PlantillaCorreo(
                        "Restablecer contraseña",
                        "Recibimos una solicitud para restablecer la contraseña de tu cuenta TechStore. " +
                        "El enlace caduca y solo puede usarse una vez. Si no fuiste tú, ignora este mensaje.",
                        "Restablecer mi contraseña", enlace));

                await _auditoria.RegistrarAsync(
                    AccionAuditoria.RecuperacionPassword,
                    envio.Exito ? ResultadoAuditoria.Exito : ResultadoAuditoria.Fallo,
                    "ApplicationUser", user.Id,
                    $"Enlace de recuperacion emitido (canal {envio.Canal}).");

                // En desarrollo con buzón local se muestra el enlace para poder
                // demostrar el flujo sin abrir el archivo .eml.
                if (_entorno.IsDevelopment() && envio.Canal == "buzon-local")
                    TempData["EnlaceDesarrollo"] = enlace;
            }
            else
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.RecuperacionPassword, ResultadoAuditoria.Fallo, "ApplicationUser", model.Email,
                    "Solicitud de recuperacion para una cuenta inexistente o sin correo confirmado.");
            }

            return RedirectToAction(nameof(ForgotPasswordConfirmation));
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult ForgotPasswordConfirmation()
        {
            ViewBag.DescripcionSmtp = _correo.DescribirConfiguracion();
            return View();
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult ResetPassword(string? email = null, string? code = null)
        {
            if (string.IsNullOrWhiteSpace(code))
                return BadRequest("El enlace de restablecimiento no es válido.");

            return View(new ResetPasswordViewModel { Code = code, Email = email ?? string.Empty });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                // Respuesta idéntica al caso exitoso: no filtra existencia.
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.CambioPassword, ResultadoAuditoria.Fallo, "ApplicationUser", model.Email,
                    "Restablecimiento para un correo inexistente.");
                return RedirectToAction(nameof(ResetPasswordConfirmation));
            }

            string token;
            try
            {
                token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Code));
            }
            catch (FormatException)
            {
                ModelState.AddModelError(string.Empty, "El enlace de restablecimiento está dañado.");
                return View(model);
            }

            var result = await _userManager.ResetPasswordAsync(user, token, model.Password);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.CambioPassword,
                result.Succeeded ? ResultadoAuditoria.Exito : ResultadoAuditoria.Fallo,
                "ApplicationUser", user.Id,
                result.Succeeded
                    ? "Contrasena restablecida mediante enlace de recuperacion."
                    : "Token de restablecimiento invalido o expirado.");

            if (result.Succeeded) return RedirectToAction(nameof(ResetPasswordConfirmation));

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            return View(model);
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult ResetPasswordConfirmation() => View();

        // ══════════════════════════════════════════════════════════════════
        //  GOOGLE
        // ══════════════════════════════════════════════════════════════════

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ExternalLogin(string provider, string? returnUrl = null)
        {
            var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Account", new { returnUrl });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return Challenge(properties, provider);
        }

        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
        {
            returnUrl ??= Url.Content("~/");

            if (remoteError != null)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.Login, ResultadoAuditoria.Fallo, "ApplicationUser", null,
                    "El proveedor externo devolvio un error de autenticacion.");
                TempData["Error"] = "El proveedor externo rechazó el inicio de sesión.";
                return RedirectToAction(nameof(Login));
            }

            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null) return RedirectToAction(nameof(Login));

            // bypassTwoFactor: false — el segundo factor también aplica a Google.
            var result = await _signInManager.ExternalLoginSignInAsync(
                info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: false);

            if (result.Succeeded)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.Login, ResultadoAuditoria.Exito, "ApplicationUser", null,
                    $"Inicio de sesion con proveedor externo {info.LoginProvider}.");
                return LocalRedirect(returnUrl);
            }

            if (result.RequiresTwoFactor)
                return RedirectToAction(nameof(LoginMfa), new { returnUrl });

            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            var name = info.Principal.FindFirstValue(ClaimTypes.Name);

            if (string.IsNullOrWhiteSpace(email)) return RedirectToAction(nameof(Login));

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    NombreCompleto = name ?? email,
                    // El proveedor externo ya verificó la titularidad del correo.
                    EmailConfirmed = true
                };

                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded) return RedirectToAction(nameof(Login));

                await _userManager.AddToRoleAsync(user, "Cliente");

                _context.Clientes.Add(new Cliente
                {
                    Nombre = name ?? email,
                    Cedula = "0000000000",
                    Telefono = "N/A",
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow,
                    ApplicationUserId = user.Id
                });
                await _context.SaveChangesAsync();
            }

            var addLoginResult = await _userManager.AddLoginAsync(user, info);
            if (!addLoginResult.Succeeded) return RedirectToAction(nameof(Login));

            await _signInManager.SignInAsync(user, isPersistent: false);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.Login, ResultadoAuditoria.Exito, "ApplicationUser", user.Id,
                $"Cuenta vinculada e iniciada con {info.LoginProvider}.");

            return LocalRedirect(returnUrl);
        }

        // ══════════════════════════════════════════════════════════════════
        //  Helpers
        // ══════════════════════════════════════════════════════════════════

        private async Task EnviarEnlaceConfirmacionAsync(ApplicationUser user)
        {
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var codigo = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

            var enlace = Url.Action(
                nameof(ConfirmEmail), "Account",
                new { userId = user.Id, code = codigo },
                protocol: Request.Scheme)!;

            var envio = await _correo.EnviarAsync(
                user.Email!,
                "TechStore — Confirma tu correo electrónico",
                PlantillaCorreo(
                    "Confirma tu correo",
                    $"Hola {user.NombreCompleto ?? user.Email}, confirma tu dirección para activar tu cuenta TechStore.",
                    "Confirmar mi correo", enlace));

            if (_entorno.IsDevelopment() && envio.Canal == "buzon-local")
                TempData["EnlaceDesarrollo"] = enlace;
        }

        private async Task<ActivarMfaViewModel> RellenarInscripcionAsync(
            ApplicationUser user, ActivarMfaViewModel model)
        {
            var inscripcion = await _mfa.IniciarInscripcionAsync(user.Id, user.Email ?? user.UserName!);
            model.SecretoFormateado = inscripcion.SecretoBase32;
            model.UriOtpAuth = inscripcion.UriOtpAuth;
            model.QrPngBase64 = inscripcion.QrPngBase64;
            return model;
        }

        /// <summary>Plantilla HTML mínima y sin recursos externos para los correos.</summary>
        private static string PlantillaCorreo(string titulo, string mensaje, string textoBoton, string enlace)
        {
            var enlaceSeguro = HtmlEncoder.Default.Encode(enlace);
            return $"""
                <!DOCTYPE html>
                <html lang="es"><body style="margin:0;padding:24px;background:#f3f2ee;font-family:Arial,Helvetica,sans-serif;color:#1a1a2e">
                  <div style="max-width:520px;margin:0 auto;background:#fff;border-radius:12px;padding:32px">
                    <h1 style="font-size:20px;margin:0 0 16px">{HtmlEncoder.Default.Encode(titulo)}</h1>
                    <p style="font-size:14px;line-height:1.6;color:#4a4a63">{HtmlEncoder.Default.Encode(mensaje)}</p>
                    <p style="margin:28px 0">
                      <a href="{enlaceSeguro}" style="display:inline-block;background:#e85d35;color:#fff;text-decoration:none;padding:12px 24px;border-radius:8px;font-weight:bold;font-size:14px">{HtmlEncoder.Default.Encode(textoBoton)}</a>
                    </p>
                    <p style="font-size:12px;color:#8888aa;line-height:1.5">
                      Si el botón no funciona, copia este enlace en tu navegador:<br>
                      <span style="word-break:break-all">{enlaceSeguro}</span>
                    </p>
                    <hr style="border:none;border-top:1px solid #eceae4;margin:24px 0">
                    <p style="font-size:11px;color:#a0a0b8;margin:0">TechStore — mensaje automático, no respondas a este correo.</p>
                  </div>
                </body></html>
                """;
        }
    }
}
