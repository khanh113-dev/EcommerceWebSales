using EcommerceWeb.Models;

namespace EcommerceWeb.Models
{
    // Class này dùng để hiển thị trên View và lưu trong Session
    public class CartItem
    {
        public Product Product { get; set; }
        public int Quantity { get; set; }
    }
}