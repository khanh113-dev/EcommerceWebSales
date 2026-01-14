using System.ComponentModel.DataAnnotations;
using EcommerceWeb.Models;

namespace EcommerceWeb.ViewModels
{
    public class CheckoutViewModel
    {
        // Danh sách sản phẩm
        public List<CartItem> CartItems { get; set; } = new List<CartItem>();

        // ============================================================
        // 🛠️ PHẦN ĐÃ SỬA: Chuyển sang { get; set; }
        // ============================================================

        // 1. Sửa thành { get; set; } để Controller có thể gán giá trị tính toán từ Server vào
        public decimal Subtotal { get; set; }

        // 2. Đổi tên từ 'DiscountAmount' thành 'Discount' cho khớp với Controller
        public decimal Discount { get; set; }

        // 3. Sửa thành { get; set; } thay vì công thức tự tính.
        // Lý do: Giá trị này phải được tính ở Controller để đảm bảo bảo mật & chính xác
        public decimal Total { get; set; }

        // ============================================================

        [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
        public string FullName { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
        public string Phone { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập địa chỉ")]
        public string Address { get; set; }

        public string? Notes { get; set; }

        public string PaymentMethod { get; set; } = "COD";
    }
}