using System;
using System.Linq;
using EcommerceWeb.Data;
using EcommerceWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceWeb.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;

        public AdminController(AppDbContext context)
        {
            _context = context;
        }

        public IActionResult Index() => RedirectToAction("Revenue");

        public IActionResult Products(int? categoryId)
        {
            ViewBag.Categories = _context.Categories.ToList();
            ViewBag.CurrentCategoryId = categoryId;

            var query = _context.Products.Include(p => p.Category).AsQueryable();
            if (categoryId.HasValue)
                query = query.Where(p => p.CategoryId == categoryId.Value);

            var products = query.OrderByDescending(p => p.Id).ToList();
            return View("~/Views/AdminProduct/Index.cshtml", products);
        }

        public IActionResult Revenue()
        {
            // ✅ Không tính doanh thu với đơn bị hủy (mọi kiểu Cancel...)
            var validOrdersQuery = _context.Orders
                .Where(o => !o.Status.Contains("Cancel"));

            var totalRevenue = validOrdersQuery.Sum(o => o.Total);
            var totalOrders = _context.Orders.Count();
            var totalProducts = _context.Products.Count();
            var totalCustomers = _context.Users.Count();

            var thisYear = DateTime.Now.Year;

            decimal[] revenueData = new decimal[12];
            var ordersThisYear = validOrdersQuery
                .Where(o => o.CreatedAt.Year == thisYear)
                .Select(o => new { o.CreatedAt.Month, o.Total })
                .ToList();

            foreach (var order in ordersThisYear)
                revenueData[order.Month - 1] += order.Total;

            var thisMonth = DateTime.Now.Month;
            var daysInMonth = DateTime.DaysInMonth(thisYear, thisMonth);

            decimal[] dailyRevenueData = new decimal[daysInMonth];
            int[] dailyLabels = new int[daysInMonth];

            var ordersThisMonth = validOrdersQuery
                .Where(o => o.CreatedAt.Year == thisYear && o.CreatedAt.Month == thisMonth)
                .Select(o => new { o.CreatedAt.Day, o.Total })
                .ToList();

            for (int i = 0; i < daysInMonth; i++) dailyLabels[i] = i + 1;
            foreach (var order in ordersThisMonth)
                dailyRevenueData[order.Day - 1] += order.Total;

            int[] statusCounts = new int[4];
            statusCounts[0] = _context.Orders.Count(o => o.Status == "Pending");
            statusCounts[1] = _context.Orders.Count(o => o.Status == "Shipped");
            statusCounts[2] = _context.Orders.Count(o => o.Status == "Completed");
            statusCounts[3] = _context.Orders.Count(o => o.Status.Contains("Cancel"));

            var productSalesStats = _context.OrderDetails
                .GroupBy(od => od.ProductId)
                .Select(g => new { ProductId = g.Key, TotalSold = g.Sum(x => x.Quantity) })
                .ToList();

            var allProducts = _context.Products.ToList()
                .Select(p => new ProductStats
                {
                    Name = p.Name,
                    Price = p.Price,
                    Sold = productSalesStats.FirstOrDefault(s => s.ProductId == p.Id)?.TotalSold ?? 0
                })
                .ToList();

            var topSelling = allProducts.OrderByDescending(p => p.Sold).Take(5).ToList();
            var lowSelling = allProducts.OrderBy(p => p.Sold).Take(5).ToList();

            var viewModel = new DashboardViewModel
            {
                TotalRevenue = totalRevenue,
                TotalOrders = totalOrders,
                TotalProducts = totalProducts,
                TotalCustomers = totalCustomers,
                MonthlyRevenue = revenueData,
                DailyRevenue = dailyRevenueData,
                DailyLabels = dailyLabels,
                OrderStatusCounts = statusCounts,
                TopSellingProducts = topSelling,
                LowSellingProducts = lowSelling
            };

            return View(viewModel);
        }

        public IActionResult Dashboard() => RedirectToAction("Revenue");
        public IActionResult Categories() => View();
    }
}
