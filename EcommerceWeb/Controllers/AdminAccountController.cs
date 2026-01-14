using EcommerceWeb.Data;
using EcommerceWeb.Models;
using EcommerceWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceWeb.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminAccountController : Controller
    {
        private readonly UserManager<AppUser> _userManager; // Giả định bạn dùng Identity
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly AppDbContext _context;

        public AdminAccountController(UserManager<AppUser> userManager, RoleManager<IdentityRole> roleManager, AppDbContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
        }

        // Danh sách tài khoản
        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users.ToListAsync();
            var accountList = new List<AccountManagementViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                accountList.Add(new AccountManagementViewModel
                {
                    Id = user.Id,
                    FullName = user.FullName, // Field tùy chỉnh trong ApplicationUser của bạn
                    Email = user.Email,
                    UserName = user.UserName,
                    Role = roles.FirstOrDefault() ?? "No Role"
                });
            }

            return View(accountList);
        }

        // Xóa tài khoản khách hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            // Kiểm tra bảo vệ: Không cho phép Admin tự xóa chính mình hoặc xóa Admin khác (tùy bạn)
            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Contains("Admin"))
            {
                TempData["Error"] = "Không thể xóa tài khoản quản trị viên!";
                return RedirectToAction(nameof(Index));
            }

            var result = await _userManager.DeleteAsync(user);
            if (result.Succeeded)
            {
                TempData["Success"] = "Đã xóa tài khoản thành công.";
            }

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            // 1. Lấy thông tin User
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            // 2. Lấy danh sách Order của User đó
            var orders = await _context.Orders
                .Where(o => o.UserId == id)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            // 3. QUAN TRỌNG: Tạo ViewModel để chứa cả 2 dữ liệu trên
            var viewModel = new EcommerceWeb.ViewModels.AccountDetailsViewModel
            {
                User = user,
                Orders = orders
            };

            // 4. Trả về viewModel (KHÔNG được trả về user)
            return View(viewModel);
        }
    }
}