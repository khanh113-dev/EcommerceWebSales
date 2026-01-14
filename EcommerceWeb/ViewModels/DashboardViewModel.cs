using EcommerceWeb.Models;

namespace EcommerceWeb.ViewModels
{
    public class DashboardViewModel
    {
        public decimal TotalRevenue { get; set; }
        public int TotalOrders { get; set; }
        public int TotalProducts { get; set; }
        public int TotalCustomers { get; set; }
        public decimal[] MonthlyRevenue { get; set; } // Biểu đồ doanh thu tháng
        public decimal[] DailyRevenue { get; set; } // ngày
        public int[] DailyLabels { get; set; }
        

        // Dữ liệu cho biểu đồ tròn (Mảng 4 số: Pending, Shipped, Completed, Cancelled)
        public int[] OrderStatusCounts { get; set; }

        // Danh sách Top bán chạy
        public List<ProductStats> TopSellingProducts { get; set; }

        // Danh sách Ít người mua
        public List<ProductStats> LowSellingProducts { get; set; }
    }

    // Class phụ để chứa thông tin thống kê sản phẩm
    public class ProductStats
    {
        public string Name { get; set; }
        public decimal Price { get; set; }
        public int Sold { get; set; } // Số lượng đã bán
    }
}