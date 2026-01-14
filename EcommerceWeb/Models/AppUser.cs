using Microsoft.AspNetCore.Identity;

namespace EcommerceWeb.Models
{
    // Và thêm 2 ngăn chứa mới là FullName và Address
    public class AppUser : IdentityUser
    {
        public string? FullName { get; set; }
        public string? Address { get; set; }
    }
}