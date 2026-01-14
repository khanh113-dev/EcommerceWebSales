using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations.Schema; // Thêm thư viện này nếu cần định nghĩa cột

namespace EcommerceWeb.Models
{
    public class Product
    {
        public int Id { get; set; }
        public string Name { get; set; }

        [Precision(18, 2)]
        public decimal Price { get; set; }

        public string Description { get; set; }
        public string? ImageUrl { get; set; }

        // Đây là tồn kho (Stock) bạn đã có
        public int Stock { get; set; }

        // 👇 THÊM DÒNG NÀY ĐỂ SỬA LỖI (Controller đang gọi Product.Quantity)
        public int Quantity { get; set; }

        public int CategoryId { get; set; }

        public Category? Category { get; set; }

        // Thông số của mấy linh kiện
        public string Specifications { get; set; } = string.Empty;
    }
}