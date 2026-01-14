using EcommerceWeb.Data;
using EcommerceWeb.Helpers;
using EcommerceWeb.Models;
using EcommerceWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceWeb.Controllers
{
    [Authorize]
    public class OrderController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<AppUser> _userManager;
        private readonly IConfiguration _configuration;

        public OrderController(AppDbContext context, UserManager<AppUser> userManager, IConfiguration configuration)
        {
            _context = context;
            _userManager = userManager;
            _configuration = configuration;
        }

        // ==========================================
        // 🛠️ HÀM PHỤ: LẤY GIỎ HÀNG
        // ==========================================
        private List<CartItem> GetCartItems()
        {
            if (User.Identity.IsAuthenticated)
            {
                var userId = _userManager.GetUserId(User);
                return _context.Carts
                    .Include(c => c.Product)
                    .Where(c => c.UserId == userId)
                    .Select(c => new CartItem { Product = c.Product, Quantity = c.Quantity })
                    .ToList();
            }
            return HttpContext.Session.GetObjectFromJson<List<CartItem>>("Cart") ?? new List<CartItem>();
        }

        // ==========================================
        // 🛒 ADD TO CART (AJAX)
        // ==========================================
        [HttpPost]
        [AllowAnonymous]
        public IActionResult AddToCartAjax(int id)
        {
            var product = _context.Products.Find(id);
            if (product == null) return Json(new { success = false, message = "Sản phẩm không tồn tại" });

            // Kiểm tra kho (Sử dụng cột Quantity mới)
            if (product.Quantity <= 0) return Json(new { success = false, message = "Sản phẩm đã hết hàng!" });

            int currentCount = 0;

            if (User.Identity.IsAuthenticated)
            {
                var userId = _userManager.GetUserId(User);
                var dbItem = _context.Carts.FirstOrDefault(c => c.UserId == userId && c.ProductId == id);

                if (dbItem != null)
                {
                    dbItem.Quantity++;
                    _context.Update(dbItem);
                }
                else
                {
                    _context.Carts.Add(new Cart { UserId = userId, ProductId = id, Quantity = 1 });
                }
                _context.SaveChanges();
                currentCount = _context.Carts.Where(c => c.UserId == userId).Sum(c => c.Quantity);
            }
            else
            {
                var cart = HttpContext.Session.GetObjectFromJson<List<CartItem>>("Cart") ?? new List<CartItem>();
                var item = cart.FirstOrDefault(c => c.Product.Id == id);

                if (item != null) item.Quantity++;
                else cart.Add(new CartItem { Product = product, Quantity = 1 });

                HttpContext.Session.SetObjectAsJson("Cart", cart);
                currentCount = cart.Sum(c => c.Quantity);
            }

            return Json(new { success = true, count = currentCount, message = "Đã thêm vào giỏ hàng!" });
        }

        [Authorize]
        public IActionResult Add(int id)
        {
            var product = _context.Products.Find(id);
            if (product == null) return NotFound();

            var userId = _userManager.GetUserId(User);
            var dbItem = _context.Carts.FirstOrDefault(c => c.UserId == userId && c.ProductId == id);

            if (dbItem != null) dbItem.Quantity++;
            else _context.Carts.Add(new Cart { UserId = userId, ProductId = id, Quantity = 1 });

            _context.SaveChanges();
            return RedirectToAction("Cart");
        }

        [AllowAnonymous]
        public IActionResult BuyNow(int id)
        {
            AddToCartAjax(id);
            return RedirectToAction("Checkout");
        }

        [AllowAnonymous]
        public IActionResult Cart()
        {
            return View(GetCartItems());
        }

        [AllowAnonymous]
        public IActionResult Remove(int id)
        {
            if (User.Identity.IsAuthenticated)
            {
                var userId = _userManager.GetUserId(User);
                var dbItem = _context.Carts.FirstOrDefault(c => c.UserId == userId && c.ProductId == id);
                if (dbItem != null)
                {
                    _context.Carts.Remove(dbItem);
                    _context.SaveChanges();
                }
            }
            else
            {
                var cart = HttpContext.Session.GetObjectFromJson<List<CartItem>>("Cart") ?? new List<CartItem>();
                var item = cart.FirstOrDefault(c => c.Product.Id == id);
                if (item != null)
                {
                    cart.Remove(item);
                    HttpContext.Session.SetObjectAsJson("Cart", cart);
                }
            }
            return RedirectToAction("Cart");
        }

        [HttpPost]
        [AllowAnonymous]
        public IActionResult UpdateQuantityAjax(int id, int quantity)
        {
            if (quantity <= 0) return Json(new { success = false });

            List<CartItem> cart = new List<CartItem>();

            if (User.Identity.IsAuthenticated)
            {
                var userId = _userManager.GetUserId(User);
                var dbItem = _context.Carts.Include(c => c.Product).FirstOrDefault(c => c.UserId == userId && c.ProductId == id);
                if (dbItem != null)
                {
                    dbItem.Quantity = quantity;
                    _context.SaveChanges();
                }
                cart = GetCartItems();
            }
            else
            {
                cart = HttpContext.Session.GetObjectFromJson<List<CartItem>>("Cart") ?? new List<CartItem>();
                var item = cart.FirstOrDefault(c => c.Product.Id == id);
                if (item != null)
                {
                    item.Quantity = quantity;
                    HttpContext.Session.SetObjectAsJson("Cart", cart);
                }
            }

            var currentItem = cart.FirstOrDefault(c => c.Product.Id == id);
            var itemTotal = currentItem?.Product.Price * currentItem?.Quantity ?? 0;
            var cartTotal = cart.Sum(i => i.Product.Price * i.Quantity);

            return Json(new { itemTotal, cartTotal });
        }

        // ==========================================
        // 💰 CHECKOUT (GET - TRANG THANH TOÁN)
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            var cart = GetCartItems();
            if (!cart.Any()) return RedirectToAction("Cart");

            var user = await _userManager.GetUserAsync(User);
            var vm = new CheckoutViewModel
            {
                CartItems = cart,
                FullName = user?.FullName,
                Email = user?.Email,
                Phone = user?.PhoneNumber,
                Address = user?.Address
            };

            // 👇👇👇 ĐÃ THÊM ĐOẠN NÀY ĐỂ FIX LỖI HIỂN THỊ 0Đ 👇👇👇
            // Tính toán Subtotal và Total ngay khi load trang
            vm.Subtotal = cart.Sum(c => c.Quantity * c.Product.Price);
            vm.Total = vm.Subtotal; // Mặc định chưa có mã giảm giá thì Total = Subtotal

            return View(vm);
        }

        // ==========================================
        // 💰 CHECKOUT (POST - XỬ LÝ ĐẶT HÀNG)
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel vm)
        {
            // 1. LẤY GIỎ HÀNG
            var cart = GetCartItems();
            if (!cart.Any())
            {
                ModelState.AddModelError("", "Giỏ hàng trống.");
                return RedirectToAction("Cart");
            }

            // 2. TÍNH TOÁN LẠI GIÁ TIỀN (BẮT BUỘC PHẢI TÍNH LẠI)
            var subtotal = cart.Sum(c => c.Product.Price * c.Quantity);
            decimal discount = 0;
            string? appliedCouponCode = null;
            var sessionCouponCode = HttpContext.Session.GetString("CouponCode");

            // Logic Check Coupon
            if (!string.IsNullOrEmpty(sessionCouponCode))
            {
                var coupon = _context.Coupons.FirstOrDefault(c => c.Code == sessionCouponCode && c.IsActive);
                if (coupon != null && coupon.ExpiryDate >= DateTime.Now && coupon.Quantity > 0)
                {
                    bool isLimitReached = false;
                    var userIdCheck = User.Identity.IsAuthenticated ? _userManager.GetUserId(User) : null;
                    if (userIdCheck != null)
                    {
                        var usageCount = _context.CouponUsages.Count(u => u.CouponId == coupon.Id && u.UserId == userIdCheck);
                        if (usageCount >= coupon.UsageLimitPerUser) isLimitReached = true;
                    }

                    if (!isLimitReached)
                    {
                        if (coupon.DiscountType == "Percent") discount = subtotal * (coupon.DiscountValue / 100);
                        else discount = coupon.DiscountValue;

                        if (discount > subtotal) discount = subtotal;
                        appliedCouponCode = coupon.Code;
                    }
                }
            }
            var total = subtotal - discount;

            // 3. GÁN LẠI DỮ LIỆU ĐÃ TÍNH VÀO VIEW MODEL (Để hiển thị lại nếu form lỗi)
            vm.CartItems = cart;
            vm.Subtotal = subtotal;
            vm.Discount = discount;
            vm.Total = total;

            // 4. KIỂM TRA TỒN KHO
            foreach (var item in cart)
            {
                var productInDb = _context.Products.Find(item.Product.Id);
                // Kiểm tra Quantity thay vì Stock cũ
                if (productInDb == null || productInDb.Quantity < item.Quantity)
                {
                    ModelState.AddModelError("", $"Sản phẩm '{item.Product.Name}' chỉ còn {productInDb?.Quantity ?? 0}, bạn đặt {item.Quantity} là quá số lượng.");
                    return View(vm);
                }
            }

            // 5. BỎ QUA CHECK VALIDATION CHO CÁC TRƯỜNG TỰ TÍNH
            ModelState.Remove("Total");
            ModelState.Remove("Subtotal");
            ModelState.Remove("CartItems");
            ModelState.Remove("Discount");

            // 6. KIỂM TRA VALIDATION
            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            // 7. LƯU ĐƠN HÀNG
            var currentUserId = User.Identity.IsAuthenticated ? _userManager.GetUserId(User) : null;

            var order = new Order
            {
                UserId = currentUserId,
                FullName = vm.FullName,
                Phone = vm.Phone,
                Email = vm.Email,
                Address = vm.Address,
                City = "",
                Notes = vm.Notes ?? "",
                PaymentMethod = vm.PaymentMethod,
                Status = "Pending",
                Subtotal = subtotal,
                Discount = discount,
                CouponCode = appliedCouponCode,
                Total = total,
                CreatedAt = DateTime.UtcNow
            };

            order.Details = new List<OrderDetail>();

            foreach (var c in cart)
            {
                var detail = new OrderDetail
                {
                    ProductId = c.Product.Id,
                    ProductName = c.Product.Name,
                    UnitPrice = c.Product.Price,
                    Quantity = c.Quantity
                };
                order.Details.Add(detail);

                // Trừ tồn kho
                var productToUpdate = _context.Products.Find(c.Product.Id);
                if (productToUpdate != null)
                {
                    productToUpdate.Quantity -= c.Quantity;
                    _context.Update(productToUpdate);
                }
            }

            // Trừ số lượng mã giảm giá
            if (!string.IsNullOrEmpty(appliedCouponCode))
            {
                var couponToUpdate = _context.Coupons.FirstOrDefault(c => c.Code == appliedCouponCode);
                if (couponToUpdate != null)
                {
                    couponToUpdate.Quantity -= 1;
                    _context.Update(couponToUpdate);

                    if (currentUserId != null)
                    {
                        _context.CouponUsages.Add(new CouponUsage { UserId = currentUserId, CouponId = couponToUpdate.Id, UsedAt = DateTime.Now });
                    }
                }
            }

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            // 8. XÓA GIỎ HÀNG
            if (User.Identity.IsAuthenticated)
            {
                var dbCarts = _context.Carts.Where(c => c.UserId == currentUserId);
                _context.Carts.RemoveRange(dbCarts);
                await _context.SaveChangesAsync();
            }

            HttpContext.Session.Remove("Cart");
            HttpContext.Session.Remove("CouponCode");

            // 9. XỬ LÝ THANH TOÁN ONLINE
            if (vm.PaymentMethod == "Online")
            {
                var vnPayModel = new VnPayRequestModel
                {
                    Amount = (double)order.Total,
                    CreatedDate = DateTime.Now,
                    Description = $"{order.FullName} {order.Phone}",
                    FullName = order.FullName,
                    OrderId = order.Id
                };
                return Redirect(_configuration["VnPay:BaseUrl"] + "?" + CreateVnpayUrl(vnPayModel));
            }

            // 10. HOÀN TẤT
            return RedirectToAction("Success", new { id = order.Id });
        }

        // ==========================================
        // CÁC HÀM KHÁC (GIỮ NGUYÊN)
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Success(int id)
        {
            var order = _context.Orders
                .Include(o => o.Details)
                .ThenInclude(d => d.Product)
                .FirstOrDefault(o => o.Id == id);

            if (order == null) return NotFound();
            // Cho phép xem nếu là Anonymous hoặc đúng user
            // if (User.Identity.IsAuthenticated && order.UserId != _userManager.GetUserId(User)) return Forbid();

            return View(order);
        }

        [HttpGet]
        public IActionResult Status(int id)
        {
            var order = _context.Orders
                .Include(o => o.Details)
                .ThenInclude(d => d.Product)
                .FirstOrDefault(o => o.Id == id);

            if (order == null) return NotFound();
            // Check đúng user
            // if (order.UserId != _userManager.GetUserId(User)) return Forbid();

            return View(order);
        }

        [HttpGet]
        public IActionResult MyOrders()
        {
            var userId = _userManager.GetUserId(User); // Sửa thành GetUserId

            // Hủy đơn treo quá 10p
            var expiredOrders = _context.Orders
                .Where(o => o.UserId == userId && o.PaymentMethod == "Online" && (o.Status == "Pending" || o.Status == "PaymentFailed") && o.CreatedAt < DateTime.UtcNow.AddMinutes(-10))
                .ToList();

            if (expiredOrders.Any())
            {
                foreach (var order in expiredOrders)
                {
                    order.Status = "Cancelled";
                }
                _context.SaveChanges();
            }

            var orders = _context.Orders
                .Include(o => o.Details)
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.CreatedAt)
                .ToList();

            return View(orders);
        }

        [HttpPost]
        public IActionResult Cancel(int id)
        {
            var userId = _userManager.GetUserId(User);
            var order = _context.Orders.Include(o => o.Details).FirstOrDefault(o => o.Id == id);

            if (order == null) return NotFound();

            if (order.UserId == userId && order.Status == "Pending")
            {
                order.Status = "CancelledByCustomer";

                // Hoàn lại kho
                foreach (var item in order.Details)
                {
                    var product = _context.Products.Find(item.ProductId);
                    if (product != null)
                    {
                        product.Quantity += item.Quantity;
                        _context.Update(product);
                    }
                }
                _context.SaveChanges();
            }
            return RedirectToAction("Status", new { id });
        }

        [HttpPost]
        public IActionResult ApplyCoupon(string code)
        {
            var coupon = _context.Coupons.FirstOrDefault(c => c.Code == code && c.IsActive);
            if (coupon == null || coupon.ExpiryDate < DateTime.Now || coupon.Quantity <= 0)
                return Json(new { success = false, message = "Mã không hợp lệ hoặc đã hết hạn!" });

            var userId = _userManager.GetUserId(User);
            if (userId != null)
            {
                var usageCount = _context.CouponUsages.Count(u => u.CouponId == coupon.Id && u.UserId == userId);
                if (usageCount >= coupon.UsageLimitPerUser)
                    return Json(new { success = false, message = $"Bạn chỉ được dùng mã này {coupon.UsageLimitPerUser} lần!" });
            }

            var cart = GetCartItems();
            var subtotal = cart.Sum(i => i.Product.Price * i.Quantity);
            decimal discountAmount = (coupon.DiscountType == "Percent") ? subtotal * (coupon.DiscountValue / 100) : coupon.DiscountValue;
            if (discountAmount > subtotal) discountAmount = subtotal;

            HttpContext.Session.SetString("CouponCode", code);
            return Json(new { success = true, message = "Áp dụng mã thành công!", discount = discountAmount, newTotal = subtotal - discountAmount });
        }

        // --- CÁC HÀM VNPAY (GIỮ NGUYÊN) ---
        private string CreateVnpayUrl(VnPayRequestModel model)
        {
            string hostName = System.Net.Dns.GetHostName();
            string clientIPAddress = System.Net.Dns.GetHostAddresses(hostName).GetValue(0).ToString();
            string vnp_TmnCode = _configuration["VnPay:TmnCode"];
            string vnp_HashSecret = _configuration["VnPay:HashSecret"];
            string vnp_Url = _configuration["VnPay:BaseUrl"];
            string vnp_ReturnUrl = Url.Action("PaymentCallback", "Order", null, Request.Scheme);

            VnPayLibrary vnpay = new VnPayLibrary();
            vnpay.AddRequestData("vnp_Version", _configuration["VnPay:Version"]);
            vnpay.AddRequestData("vnp_Command", _configuration["VnPay:Command"]);
            vnpay.AddRequestData("vnp_TmnCode", vnp_TmnCode);
            vnpay.AddRequestData("vnp_Amount", (model.Amount * 100).ToString());
            vnpay.AddRequestData("vnp_CreateDate", model.CreatedDate.ToString("yyyyMMddHHmmss"));
            vnpay.AddRequestData("vnp_CurrCode", _configuration["VnPay:CurrCode"]);
            vnpay.AddRequestData("vnp_IpAddr", clientIPAddress);
            vnpay.AddRequestData("vnp_Locale", _configuration["VnPay:Locale"]);
            vnpay.AddRequestData("vnp_OrderInfo", "Thanh toan don hang:" + model.OrderId);
            vnpay.AddRequestData("vnp_OrderType", "other");
            vnpay.AddRequestData("vnp_ReturnUrl", vnp_ReturnUrl);
            vnpay.AddRequestData("vnp_TxnRef", model.OrderId.ToString());

            string paymentUrl = vnpay.CreateRequestUrl(vnp_Url, vnp_HashSecret);
            return paymentUrl.Split('?')[1];
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult PaymentCallback()
        {
            var response = _configuration.GetSection("VnPay");
            if (Request.Query.Count > 0)
            {
                string vnp_HashSecret = response["HashSecret"];
                var vnpayData = Request.Query;
                VnPayLibrary vnpay = new VnPayLibrary();
                foreach (var s in vnpayData)
                {
                    if (!string.IsNullOrEmpty(s.Key) && s.Key.StartsWith("vnp_"))
                        vnpay.AddResponseData(s.Key, vnpayData[s.Key]);
                }

                long orderId = Convert.ToInt64(vnpay.GetResponseData("vnp_TxnRef"));
                long vnp_Amount = Convert.ToInt64(vnpay.GetResponseData("vnp_Amount")) / 100;
                string vnp_ResponseCode = vnpay.GetResponseData("vnp_ResponseCode");
                string vnp_TransactionNo = vnpay.GetResponseData("vnp_TransactionNo");
                string vnp_SecureHash = vnpayData["vnp_SecureHash"];
                bool checkSignature = vnpay.ValidateSignature(vnp_SecureHash, vnp_HashSecret);

                if (checkSignature)
                {
                    var order = _context.Orders.Find((int)orderId);
                    if (order != null)
                    {
                        if (vnp_ResponseCode == "00")
                        {
                            order.Status = "Paid";
                            order.Notes += $" | Đã thanh toán online. Mã GD VNPAY: {vnp_TransactionNo}, Số tiền: {vnp_Amount:N0}đ";
                            _context.SaveChanges();
                            return RedirectToAction("Success", new { id = orderId });
                        }
                        else
                        {
                            order.Status = "PaymentFailed";
                            order.Notes += $" | Thanh toán lỗi. Mã lỗi VNPAY: {vnp_ResponseCode}";
                            _context.SaveChanges();
                            TempData["Message"] = "Lỗi thanh toán VNPAY: " + vnp_ResponseCode;
                            return RedirectToAction("PaymentFail");
                        }
                    }
                }
            }
            return RedirectToAction("PaymentFail");
        }

        [AllowAnonymous]
        public IActionResult PaymentFail() => View();

        [HttpPost]
        public IActionResult RequestReturn(int id, string reason)
        {
            var userId = _userManager.GetUserId(User);
            var order = _context.Orders.Find(id);
            if (order == null) return NotFound();
            if (order.UserId != userId) return Forbid();
            if (order.Status == "Completed")
            {
                order.Status = "ReturnRequested";
                order.Notes = (order.Notes ?? "") + $" | Lý do hoàn: {reason}";
                _context.SaveChanges();
                TempData["Message"] = "Đã gửi yêu cầu hoàn hàng thành công. Vui lòng chờ duyệt.";
            }
            else TempData["Error"] = "Đơn hàng không đủ điều kiện để hoàn trả.";
            return RedirectToAction("Status", new { id = id });
        }

        [HttpPost]
        public IActionResult ConfirmReceived(int id)
        {
            var userId = _userManager.GetUserId(User);
            var order = _context.Orders.FirstOrDefault(o => o.Id == id);
            if (order == null || (User.Identity.IsAuthenticated && order.UserId != userId)) return NotFound();
            if (order.Status == "Shipped")
            {
                order.Status = "Completed";
                order.Notes += " | Khách hàng đã xác nhận nhận được hàng.";
                _context.SaveChanges();
                TempData["Message"] = "Cảm ơn bạn! Đơn hàng đã hoàn tất.";
            }
            else TempData["Error"] = "Đơn hàng chưa được giao, bạn chưa thể xác nhận lúc này!";
            return RedirectToAction("MyOrders");
        }

        [HttpGet]
        public IActionResult RetryPayment(int id)
        {
            var userId = _userManager.GetUserId(User);
            var order = _context.Orders.Find(id);
            if (order == null) return NotFound();
            if (order.UserId != userId) return Forbid();

            // Logic cũ của bạn
            if (order.PaymentMethod == "Online" && (order.Status == "Pending" || order.Status == "PaymentFailed") && order.CreatedAt < DateTime.UtcNow.AddMinutes(-10))
            {
                order.Status = "Cancelled";
                _context.SaveChanges();
                TempData["Message"] = "Đơn hàng đã bị hủy do quá hạn thanh toán (10 phút).";
                return RedirectToAction("Status", new { id = id });
            }
            if (order.Status == "Paid" || order.Status == "Shipped" || order.Status == "Completed" || order.Status == "Cancelled")
                return RedirectToAction("Status", new { id = id });

            var vnPayModel = new VnPayRequestModel
            {
                Amount = (double)order.Total,
                CreatedDate = DateTime.Now,
                Description = $"{order.FullName} {order.Phone}",
                FullName = order.FullName,
                OrderId = order.Id
            };
            return Redirect(_configuration["VnPay:BaseUrl"] + "?" + CreateVnpayUrl(vnPayModel));
        }

        public class VnPayRequestModel
        {
            public int OrderId { get; set; }
            public string FullName { get; set; }
            public string Description { get; set; }
            public double Amount { get; set; }
            public DateTime CreatedDate { get; set; }
        }
    }
}