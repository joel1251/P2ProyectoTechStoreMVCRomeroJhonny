using Microsoft.AspNetCore.Identity;
using TechStoreMVC.Models;

namespace TechStoreMVC.Services
{
    /// <summary>
    /// Conecta el segundo factor propio de TechStore con el flujo estándar de
    /// ASP.NET Core Identity.
    ///
    /// Gracias a este proveedor, <c>SignInManager.PasswordSignInAsync</c> sigue
    /// devolviendo <c>RequiresTwoFactor</c> y la cookie temporal de dos factores
    /// la gestiona Identity —con toda su protección— mientras que la validación
    /// real la resuelve <see cref="IMfaService"/> contra el secreto cifrado con
    /// Data Protection.
    ///
    /// No genera tokens: el código lo produce la app autenticadora del usuario.
    /// </summary>
    public class ProtectedAuthenticatorTokenProvider : IUserTwoFactorTokenProvider<ApplicationUser>
    {
        public const string NombreProveedor = "ProtectedAuthenticator";

        private readonly IMfaService _mfa;

        public ProtectedAuthenticatorTokenProvider(IMfaService mfa)
        {
            _mfa = mfa;
        }

        public Task<bool> CanGenerateTwoFactorTokenAsync(
            UserManager<ApplicationUser> manager, ApplicationUser user)
            => _mfa.EstaHabilitadoAsync(user.Id);

        /// <summary>El código lo genera el dispositivo del usuario, no el servidor.</summary>
        public Task<string> GenerateAsync(
            string purpose, UserManager<ApplicationUser> manager, ApplicationUser user)
            => Task.FromResult(string.Empty);

        public async Task<bool> ValidateAsync(
            string purpose, string token, UserManager<ApplicationUser> manager, ApplicationUser user)
        {
            var resultado = await _mfa.ValidarCodigoAsync(user.Id, token);
            return resultado.Valido;
        }
    }
}
