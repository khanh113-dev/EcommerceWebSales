using System.ComponentModel.DataAnnotations;

namespace EcommerceWeb.Models
{
    public class Coupon
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã code")]
        [StringLength(20, ErrorMessage = "Mã không được quá 20 ký tự")]
        public string Code { get; set; }

        // Loại giảm giá: "Amount" (Số tiền) hoặc "Percent" (Phần trăm)
        public string DiscountType { get; set; } = "Amount";

        // Giá trị giảm (Nếu là Amount thì là VNĐ, nếu là Percent thì là %)
        [Required(ErrorMessage = "Vui lòng nhập giá trị giảm")]
        [Range(0, double.MaxValue, ErrorMessage = "Giá trị phải lớn hơn 0")]
        public decimal DiscountValue { get; set; }

        // Giới hạn số lần dùng cho mỗi tk
        [Range(1, int.MaxValue, ErrorMessage = "Tối thiểu là 1 lần")]
        public int UsageLimitPerUser { get; set; } = 1;

        [Required]
        public int Quantity { get; set; } // Tổng số lượng mã toàn hệ thống

        public DateTime ExpiryDate { get; set; } // Hạn sử dụng

        public bool IsActive { get; set; } = true;
    }
}