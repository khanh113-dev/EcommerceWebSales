using EcommerceWeb.Models;
using EcommerceWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using MimeKit;
using MailKit.Net.Smtp;
using ECommerceWeb.ViewModels;
namespace EcommerceWeb.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly SignInManager<AppUser> _signInManager;

        public AccountController(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        [HttpGet]
        public IActionResult Register() => View();

        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = new AppUser { UserName = model.Email, Email = model.Email };
            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(user, "User");

                // Không auto login nữa, mà chỉ báo thành công rồi chuyển về Login
                TempData["RegisterSuccess"] = "Đăng ký thành công! Vui lòng đăng nhập để tiếp tục";
                return RedirectToAction("Login");
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user != null)
            {
                var result = await _signInManager.PasswordSignInAsync(
                    user, model.Password, model.RememberMe, lockoutOnFailure: false);

                if (result.Succeeded)
                {
                    // Kiểm tra role
                    if (await _userManager.IsInRoleAsync(user, "Admin"))
                    {
                        return RedirectToAction("Revenue", "Admin");
                    }
                    else
                    {
                        return RedirectToAction("Index", "Home");
                    }
                }
            }

            ModelState.AddModelError("", "Đăng nhập không hợp lệ");
            return View(model);
        }


        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [Authorize]
        public IActionResult AccessDenied() => View();
        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        // Xử lý gửi mã OTP vào email
        [HttpPost]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                TempData["Error"] = "Email không tồn tại hoặc không hợp lệ.";
                return View(model);
            }

            var otp = GenerateOtp(6);

            // **Chỗ này gọi hàm gửi mail**
            var emailSent = await SendOtpEmailAsync(user.Email, otp);
            if (!emailSent)
            {
                // Sửa chỗ xử lý lỗi gửi mã OTP
                ModelState.AddModelError("","Gửi mã OTP thất bại, vui lòng thử lại sau");
                return View(model);
            }

            TempData["OtpCode"] = otp;
            TempData["Email"] = user.Email;
            TempData.Keep("OtpCode");
            TempData.Keep("Email");

            return RedirectToAction(nameof(VerifyOtp));
        }

        // GET: Trang xác thực mã OTP
        [HttpGet]
        public IActionResult VerifyOtp()
        {
            var email = TempData["Email"] as string;
            var otp = TempData["OtpCode"] as string;

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(otp))
                return RedirectToAction(nameof(ForgotPassword));

            TempData.Keep("Email");
            TempData.Keep("OtpCode");
            return View();
        }

        // POST: Xác thực mã OTP người dùng nhập
        [HttpPost]
        public IActionResult VerifyOtp(string otpInput)
        {
            var email = TempData["Email"] as string;
            var otpCorrect = TempData["OtpCode"] as string;

            // 1. Logic cũ: Kiểm tra hết hạn (Session null)
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(otpCorrect))
            {
                // Thay vì Redirect ngay lập tức, trả về JSON báo lỗi để Client xử lý
                return Json(new { success = false, message = "Thời gian xác thực đã hết. Vui lòng gửi lại mã." });
            }

            // 2. Logic cũ: Kiểm tra nhập trống
            if (string.IsNullOrEmpty(otpInput))
            {
                TempData.Keep("Email");
                TempData.Keep("OtpCode");
                // Trả về JSON báo lỗi thay vì return View
                return Json(new { success = false, message = "Vui lòng nhập mã OTP." });
            }

            // 3. Logic cũ: Kiểm tra sai mã
            if (otpInput != otpCorrect)
            {
                TempData.Keep("Email");
                TempData.Keep("OtpCode");
                // Trả về JSON báo lỗi thay vì return View
                return Json(new { success = false, message = "Mã OTP không đúng." });
            }

            // 4. Logic cũ: Thành công -> Lưu trạng thái
            TempData["EmailVerified"] = email;
            TempData.Keep("EmailVerified");

            // QUAN TRỌNG: Trả về success = true. 
            // Lúc này đoạn Script ở View sẽ nhận được, hiện Popup "Thành công", rồi mới tự chuyển sang trang ResetPassword.
            return Json(new { success = true });
        }

        // GET: Trang Đặt lại mật khẩu
        [HttpGet]
        public IActionResult ResetPassword()
        {
            var email = TempData["EmailVerified"] as string;
            if (string.IsNullOrEmpty(email))
                return RedirectToAction(nameof(ForgotPassword));

            TempData.Keep("EmailVerified");
            return View();
        }

        // POST: Xử lý đặt lại mật khẩu
        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            // 1. Lấy Email đã xác thực từ bước OTP trước
            var email = TempData["EmailVerified"] as string;

            // Kiểm tra nếu mất Session (hết hạn)
            if (string.IsNullOrEmpty(email))
            {
                // Thay vì Redirect ngay, trả về JSON báo lỗi để Client xử lý
                return Json(new { success = false, message = "Phiên làm việc đã hết hạn. Vui lòng thực hiện lại quy trình." });
            }

            // 2. Kiểm tra dữ liệu đầu vào (độ dài mật khẩu, khớp nhau...)
            if (!ModelState.IsValid)
            {
                TempData.Keep("EmailVerified"); // Giữ lại session
                                                // Trả về báo lỗi
                return Json(new { success = false, message = "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại mật khẩu." });
            }

            // 3. Tìm user
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return Json(new { success = false, message = "Người dùng không tồn tại." });
            }

            // 4. LOGIC CŨ CỦA BẠN (Giữ nguyên)
            // Tạo token reset ngay tại chỗ vì đã qua bước OTP
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            // Thực hiện đổi mật khẩu
            var result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);

            // 5. Xử lý kết quả
            if (!result.Succeeded)
            {
                // Nếu lỗi (ví dụ: mật khẩu trùng cái cũ, lỗi server...)
                TempData.Keep("EmailVerified");

                // Gom tất cả lỗi thành 1 chuỗi để hiện ra popup
                var errorMsg = string.Join("\n", result.Errors.Select(e => e.Description));

                return Json(new { success = false, message = errorMsg });
            }

            // 6. THÀNH CÔNG -> Dọn dẹp TempData
            TempData.Remove("OtpCode");
            TempData.Remove("Email");
            TempData.Remove("EmailVerified");

            // Không cần set TempData["Success"] nữa vì SweetAlert đã lo việc hiện thông báo

            // QUAN TRỌNG: Trả về JSON success = true
            // Lúc này, đoạn Script bên View sẽ hiện Popup "Thành công" -> Người dùng bấm OK -> JS tự chuyển về trang Login
            return Json(new { success = true });
        }

        // Tạo mã OTP ngẫu nhiên
        private string GenerateOtp(int length)
        {
            using var rng = RandomNumberGenerator.Create();
            var bytes = new byte[length];
            rng.GetBytes(bytes);
            var chars = new char[length];
            for (int i = 0; i < length; i++)
                chars[i] = (char)('0' + (bytes[i] % 10));
            return new string(chars);
        }

        // Gửi mail OTP bằng MailKit
        private async Task<bool> SendOtpEmailAsync(string email, string otp)
        {
            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress("DKT Shop", "khanhdqv22@uef.edu.vn")); // Thay email thật
                message.To.Add(MailboxAddress.Parse(email));
                message.Subject = "Mã OTP đặt lại mật khẩu - DKT Shop";

                message.Body = new TextPart("html")
                {
                    Text = $@"
                <div style='font-family: Arial, sans-serif; font-size:16px; color:#333;'>
                    <h2>DKT SHOP</h2>
                    <p>Chào bạn,</p>
                    <p>Mã OTP đặt lại mật khẩu của bạn là:</p>
                    <h1 style='color:#4a90e2;'>{otp}</h1>
                    <p>Mã có hiệu lực trong vòng 10 phút. Vui lòng không chia sẻ mã này với người khác.</p>
                    <p>Trân trọng,<br/>Đội ngũ DKT SHOP</p>
                </div>"
                };

                using var client = new MailKit.Net.Smtp.SmtpClient();
                // Kết nối SMTP
                await client.ConnectAsync("smtp.gmail.com", 587, MailKit.Security.SecureSocketOptions.StartTls);
                await client.AuthenticateAsync("khanhdqv22@uef.edu.vn", "xsqy vxqj enoy lvif");
                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                return true;
            }
            catch (Exception ex)
            {
                // Lưu lỗi để hiển thị trong View nếu cần
                ViewBag.EmailSendError = ex.Message;
                Console.WriteLine("Lỗi gửi mail OTP: " + ex.Message);
                return false;
            }
        }
    }
}

