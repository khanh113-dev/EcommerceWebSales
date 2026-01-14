using EcommerceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EcommerceWeb.Controllers
{
    // Yêu cầu phải đăng nhập mới được vào trang này
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly SignInManager<AppUser> _signInManager;

        public ProfileController(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        // 1. Mở trang hồ sơ
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            return View(user);
        }

        // 2. Xử lý lưu thông tin khi bấm nút
        [HttpPost]
        public async Task<IActionResult> UpdateInfo(string fullName, string address, string phoneNumber)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            // Cập nhật thông tin mới
            user.FullName = fullName;
            user.Address = address;
            user.PhoneNumber = phoneNumber;

            // Lưu xuống Database
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                // Refresh lại phiên đăng nhập để thông tin có hiệu lực ngay
                await _signInManager.RefreshSignInAsync(user);
                TempData["SuccessMessage"] = "Cập nhật hồ sơ thành công!";
            }
            else
            {
                TempData["ErrorMessage"] = "Có lỗi xảy ra, vui lòng thử lại.";
            }

            return RedirectToAction("Index");
        }
    }
}