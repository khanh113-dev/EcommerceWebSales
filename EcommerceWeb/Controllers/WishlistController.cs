using EcommerceWeb.Data;
using EcommerceWeb.Helpers;
using EcommerceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceWeb.Controllers
{
    [Authorize] // Bắt buộc đăng nhập (Khách chưa đăng nhập sẽ bị lỗi 401 khi bấm tim)
    public class WishlistController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<AppUser> _userManager;

        public WishlistController(AppDbContext context, UserManager<AppUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // 1. Hiển thị danh sách Yêu thích
        public IActionResult Index()
        {
            var userId = _userManager.GetUserId(User);
            var products = _context.Wishlists
                .Include(w => w.Product)
                .Where(w => w.UserId == userId)
                .Select(w => w.Product)
                .ToList();

            return View(products);
        }

        // 2. Thêm vào Yêu thích AJAX
        // SỬA: Đổi thành [HttpPost] để khớp với lệnh $.ajax type: 'POST' bên View
        [HttpPost]
        public IActionResult AddToWishlistAjax(int id)
        {
            var userId = _userManager.GetUserId(User);

            // Kiểm tra xem đã có chưa
            var exists = _context.Wishlists.Any(w => w.UserId == userId && w.ProductId == id);

            if (!exists)
            {
                _context.Wishlists.Add(new Wishlist { UserId = userId, ProductId = id });
                _context.SaveChanges();

                // Đếm lại số lượng
                var count = _context.Wishlists.Count(w => w.UserId == userId);

                // SỬA QUAN TRỌNG: Đổi tên biến trả về thành 'count' để khớp với JS (response.count)
                return Json(new { success = true, message = "Đã thêm vào yêu thích!", count = count });
            }

            // Nếu đã có rồi, vẫn trả về count hiện tại để đảm bảo badge không bị sai
            var currentCount = _context.Wishlists.Count(w => w.UserId == userId);
            return Json(new { success = false, message = "Sản phẩm này đã có trong mục yêu thích!", count = currentCount });
        }

        // 3. Xóa khỏi Yêu thích
        public IActionResult Remove(int id)
        {
            var userId = _userManager.GetUserId(User);
            var item = _context.Wishlists.FirstOrDefault(w => w.UserId == userId && w.ProductId == id);

            if (item != null)
            {
                _context.Wishlists.Remove(item);
                _context.SaveChanges();
            }

            return RedirectToAction("Index");
        }

        // 4. Chuyển từ Yêu thích sang Giỏ hàng
        public IActionResult MoveToCart(int id)
        {
            var userId = _userManager.GetUserId(User);

            // Bước A: Xóa khỏi danh sách yêu thích
            var item = _context.Wishlists.FirstOrDefault(w => w.UserId == userId && w.ProductId == id);
            if (item != null)
            {
                _context.Wishlists.Remove(item);
                _context.SaveChanges();
            }

            // Bước B: Chuyển hướng sang Action Add của OrderController
            return RedirectToAction("Add", "Order", new { id = id });
        }
    }
}