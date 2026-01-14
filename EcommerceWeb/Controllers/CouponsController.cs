using EcommerceWeb.Data;
using EcommerceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceWeb.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CouponsController : Controller
    {
        private readonly AppDbContext _context;

        public CouponsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Coupons
        public async Task<IActionResult> Index()
        {
            return View(await _context.Coupons.OrderByDescending(c => c.Id).ToListAsync());
        }

        // GET: Coupons/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var coupon = await _context.Coupons.FirstOrDefaultAsync(m => m.Id == id);
            if (coupon == null) return NotFound();

            return View(coupon);
        }

        // GET: Coupons/Create
        public IActionResult Create()
        {
            // Gợi ý ngày hết hạn là ngày mai
            return View(new Coupon { ExpiryDate = DateTime.Now.AddDays(1), UsageLimitPerUser = 1 });
        }

        // POST: Coupons/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Coupon coupon)
        {
            // Kiểm tra trùng mã code
            if (_context.Coupons.Any(c => c.Code == coupon.Code))
            {
                ModelState.AddModelError("Code", "Mã giảm giá này đã tồn tại!");
            }

            // Kiểm tra hạn sử dụng
            if (coupon.ExpiryDate <= DateTime.Now)
            {
                ModelState.AddModelError("ExpiryDate", "Hạn sử dụng phải lớn hơn thời điểm hiện tại.");
            }

            if (ModelState.IsValid)
            {
                _context.Add(coupon);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(coupon);
        }

        // GET: Coupons/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon == null) return NotFound();
            return View(coupon);
        }

        // POST: Coupons/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Coupon coupon)
        {
            if (id != coupon.Id) return NotFound();

            // Kiểm tra trùng mã (nếu người dùng sửa code thành code của mã khác)
            if (_context.Coupons.Any(c => c.Code == coupon.Code && c.Id != id))
            {
                ModelState.AddModelError("Code", "Mã giảm giá này đã được sử dụng bởi chương trình khác!");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(coupon);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CouponExists(coupon.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(coupon);
        }

        // GET: Coupons/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var coupon = await _context.Coupons.FirstOrDefaultAsync(m => m.Id == id);
            if (coupon == null) return NotFound();

            return View(coupon);
        }

        // POST: Coupons/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon != null)
            {
                _context.Coupons.Remove(coupon);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        private bool CouponExists(int id)
        {
            return _context.Coupons.Any(e => e.Id == id);
        }
    }
}