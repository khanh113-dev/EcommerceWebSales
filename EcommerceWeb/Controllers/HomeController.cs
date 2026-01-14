using EcommerceWeb.Data;
using EcommerceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace EcommerceWeb.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;

        public HomeController(AppDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            // 1. Lấy danh mục
            var category = _context.Categories.ToList();

            // 2.Tăng giới hạn lên 100 sản phẩm
            var featuredProducts = _context.Products
                .Include(p => p.Category)
                .OrderByDescending(p => p.Id) // Ưu tiên sản phẩm mới nhập
                .Take(100)
                .ToList();

            // 3. Slider sản phẩm mới nhất (Giữ nguyên 6 cái chạy slide)
            var latestProducts = _context.Products
                .Include(p => p.Category)
                .OrderByDescending(p => p.Id)
                .Take(6)
                .ToList();

            // 4. Sản phẩm rẻ nhất
            var allProducts = _context.Products
                .Include(p => p.Category)
                .ToList();

            var cheapestProducts = allProducts
                .GroupBy(p => p.CategoryId)
                .Select(g => g.OrderBy(p => p.Price).First())
                .ToList();

            // Truyền dữ liệu sang View
            ViewBag.Categories = category;
            ViewBag.Featured = featuredProducts;
            ViewBag.Latest = latestProducts;
            ViewBag.Cheapest = cheapestProducts;

            return View();
        }

        public IActionResult Contact()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
