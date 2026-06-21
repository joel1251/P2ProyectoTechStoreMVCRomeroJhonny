using Microsoft.AspNetCore.Identity;

namespace TechStoreMVC.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? NombreCompleto { get; set; }
    }
}
