using EcommerceWeb.Models;
using System.Collections.Generic;

namespace EcommerceWeb.ViewModels
{
    public class AccountDetailsViewModel
    {
        public AppUser User { get; set; }
        public List<Order> Orders { get; set; } // Danh sách đơn hàng đã mua
    }
}