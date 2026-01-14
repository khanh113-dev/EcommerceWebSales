using EcommerceWeb.Data;
using EcommerceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceWeb.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminOrderController : Controller
    {
        private readonly AppDbContext _context;

        // ✅ Đồng bộ status chuẩn (GIỮ ĐÚNG: Shipped, KHÔNG dùng Shipping)
        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Pending", "Paid", "Shipped", "Completed", "Cancelled", "ReturnRequested"
        };

        public AdminOrderController(AppDbContext context)
        {
            _context = context;
        }

        // 1) DANH SÁCH ĐƠN HÀNG (filter status)
        public async Task<IActionResult> Index(string? status)
        {
            var query = _context.Orders.AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                if (AllowedStatuses.Contains(status))
                    query = query.Where(o => o.Status == status);
            }

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            ViewBag.CurrentStatus = string.IsNullOrWhiteSpace(status) ? "All" : status;

            return View(orders);
        }

        // 2) CHI TIẾT
        public async Task<IActionResult> Details(int id)
        {
            var order = await _context.Orders
                .Include(o => o.Details)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            // nếu db có status null -> tự coi là Pending để view khỏi lỗi
            order.Status ??= "Pending";

            return View(order);
        }

        // 3) UpdateStatus (nếu bạn dùng dropdown)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            if (string.IsNullOrWhiteSpace(status) || !AllowedStatuses.Contains(status))
            {
                TempData["Error"] = "Trạng thái không hợp lệ.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            order.Status ??= "Pending";

            // ✅ chặn cập nhật khi đã kết thúc
            if (order.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
                order.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Đơn đã kết thúc (Completed/Cancelled) nên không thể cập nhật.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (!IsValidTransition(order.Status, status))
            {
                TempData["Error"] = $"Không thể chuyển từ {order.Status} sang {status}.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = status;
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Đã cập nhật trạng thái đơn #{id} thành: {status}";
            return RedirectToAction(nameof(Details), new { id });
        }

        private bool IsValidTransition(string current, string next)
        {
            // Cho phép giữ nguyên status
            if (current.Equals(next, StringComparison.OrdinalIgnoreCase)) return true;

            return current switch
            {
                "Pending" => next is "Paid" or "Shipped" or "Cancelled",
                "Paid" => next is "Shipped" or "Cancelled",
                "Shipped" => next is "Completed" or "ReturnRequested",
                // Nếu có yêu cầu hoàn trả: admin có thể Cancel (hoàn tiền) hoặc cho quay lại Shipped (từ chối)
                "ReturnRequested" => next is "Cancelled" or "Shipped",
                _ => true
            };
        }

        // A) Xác nhận & giao hàng (Pending/Paid -> Shipped)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartShipping(int id)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            order.Status ??= "Pending";

            if (order.Status != "Pending" && order.Status != "Paid")
            {
                TempData["Error"] = "Chỉ có thể chuyển sang Đang giao hàng khi đơn Pending/Paid.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = "Shipped";
            await _context.SaveChangesAsync();

            TempData["Message"] = "Đã chuyển trạng thái sang Đang giao hàng (Shipped).";
            return RedirectToAction(nameof(Details), new { id });
        }

        // B) Admin xác nhận khách đã nhận (Shipped -> Completed) ✅ hết 404
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForceComplete(int id)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            order.Status ??= "Pending";

            if (order.Status != "Shipped")
            {
                TempData["Error"] = "Chỉ có thể xác nhận hoàn tất khi đơn đang Shipped (Đang giao hàng).";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = "Completed";
            await _context.SaveChangesAsync();

            TempData["Message"] = "Admin đã xác nhận khách nhận hàng (Completed).";
            return RedirectToAction(nameof(Details), new { id });
        }

        // C) Hủy đơn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int id, string reason)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            order.Status ??= "Pending";

            if (order.Status == "Completed")
            {
                TempData["Error"] = "Đơn đã hoàn thành không thể hủy.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = "Cancelled";

            // ✅ lưu lý do hủy vào Notes (nếu Order có Notes)
            if (!string.IsNullOrWhiteSpace(reason))
            {
                order.Notes = string.IsNullOrWhiteSpace(order.Notes)
                    ? $"[Admin hủy] {reason}"
                    : $"{order.Notes} | [Admin hủy] {reason}";
            }

            await _context.SaveChangesAsync();

            TempData["Message"] = "Đã hủy đơn hàng thành công.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // D) Đồng ý hoàn trả (ReturnRequested -> Cancelled)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptReturn(int id)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            order.Status ??= "Pending";

            if (order.Status != "ReturnRequested")
            {
                TempData["Error"] = "Chỉ xử lý hoàn trả khi đơn ở trạng thái ReturnRequested.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = "Cancelled";
            await _context.SaveChangesAsync();

            TempData["Message"] = "Đã đồng ý hoàn trả (đơn chuyển Cancelled).";
            return RedirectToAction(nameof(Details), new { id });
        }

        // E) Từ chối hoàn trả (ReturnRequested -> Shipped)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectReturn(int id)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            order.Status ??= "Pending";

            if (order.Status != "ReturnRequested")
            {
                TempData["Error"] = "Chỉ xử lý hoàn trả khi đơn ở trạng thái ReturnRequested.";
                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = "Shipped";
            await _context.SaveChangesAsync();

            TempData["Message"] = "Đã từ chối hoàn trả (đơn quay lại Shipped).";
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
