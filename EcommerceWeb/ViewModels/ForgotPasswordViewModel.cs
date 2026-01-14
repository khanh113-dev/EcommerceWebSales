using System.ComponentModel.DataAnnotations;

namespace EcommerceWeb.ViewModels
{
    public class ForgotPasswordViewModel
    {
        [Required, EmailAddress]
        public string Email { get; set; }
    }
}