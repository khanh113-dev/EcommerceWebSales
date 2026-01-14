using System.ComponentModel.DataAnnotations;

namespace ECommerceWeb.ViewModels // Nhớ đổi namespace theo dự án của bạn
{
    public class ResetPasswordViewModel
    {
        [Display(Name = "Mật khẩu mới")]
        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
        [StringLength(100, ErrorMessage = "{0} phải có độ dài ít nhất {2} ký tự.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; }

        [Display(Name = "Xác nhận mật khẩu")]
        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "Mật khẩu xác nhận không khớp.")]
        public string ConfirmPassword { get; set; }

        // --- Các trường phụ (Optional) ---

        // Email có thể để ở đây để dùng cho Hidden Field nếu cần, 
        // nhưng không bắt buộc [Required] vì bạn đang lấy từ TempData.
        public string? Email { get; set; }

        // Token: Tuyệt đối KHÔNG để [Required] vì quy trình của bạn 
        // là server tự sinh token sau khi verify OTP.
        public string? Token { get; set; }
    }
}