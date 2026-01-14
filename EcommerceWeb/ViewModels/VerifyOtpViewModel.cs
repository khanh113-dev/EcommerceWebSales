using System.ComponentModel.DataAnnotations;

namespace EcommerceWeb.ViewModels
{
    public class VerifyOtpViewModel
    {
        [Required(ErrorMessage = "Mã OTP không được để trống.")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "Mã OTP phải đúng 6 ký tự.")]
        public string OtpInput { get; set; }  // *** Bắt buộc phải đúng tên, chữ Hoa đầu ***
    }
}