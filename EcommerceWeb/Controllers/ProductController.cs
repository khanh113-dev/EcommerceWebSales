using EcommerceWeb.Data;
using EcommerceWeb.Models;
using EcommerceWeb.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Linq;

public class ProductController : Controller
{
    private readonly AppDbContext _context;

    public ProductController(AppDbContext context)
    {
        _context = context;
    }

    // Thêm tham số 'sort' vào hàm
    public IActionResult Index(string search, string category, decimal? minPrice, decimal? maxPrice, string sort)
    {
        var products = _context.Products.Include(p => p.Category).AsQueryable();

        // --- 1. Giữ nguyên logic Tìm kiếm & Lọc cũ của bạn ---
        if (!string.IsNullOrEmpty(search))
        {
            search = search.Trim();
            products = products.Where(p => p.Name.Contains(search));
            ViewData["CurrentSearch"] = search;
            category = null;
        }

        if (!string.IsNullOrEmpty(category))
        {
            string decodedCategory = System.Net.WebUtility.UrlDecode(category);
            products = products.Where(p =>
                p.Category.Name == decodedCategory ||
                (decodedCategory == "PCBuild" && p.Category.Name == "PC lắp sẵn")
            );
            ViewData["CurrentCategory"] = decodedCategory;
        }

        if (minPrice.HasValue)
            products = products.Where(p => p.Price >= minPrice.Value);

        if (maxPrice.HasValue)
            products = products.Where(p => p.Price <= maxPrice.Value);

        // --- 2. THÊM LOGIC SẮP XẾP TẠI ĐÂY ---

        // Lưu lại trạng thái sắp xếp để View hiển thị đúng (nếu cần)
        ViewData["CurrentSort"] = sort;

        switch (sort)
        {
            case "price_asc": // Giá tăng dần
                products = products.OrderBy(p => p.Price);
                break;
            case "price_desc": // Giá giảm dần
                products = products.OrderByDescending(p => p.Price);
                break;
            default: // Mặc định (ví dụ: mới nhất hoặc theo tên)
                products = products.OrderBy(p => p.Name);
                break;
        }

        return View(products.ToList());
    }

    // Trang chi tiết sản phẩm
    public IActionResult Details(int id)
    {
        var product = _context.Products
            .Include(p => p.Category)
            .FirstOrDefault(p => p.Id == id);

        if (product == null) return NotFound();

        var specs = string.IsNullOrEmpty(product.Specifications)
            ? new List<SpecificationItem>()
            : JsonConvert.DeserializeObject<List<SpecificationItem>>(product.Specifications);

        ViewBag.Specifications = specs;
        return View(product);
    }
}
