using EcommerceWeb.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using EcommerceWeb.Models;
using EcommerceWeb.Helpers; // Thêm namespace này để nhận diện GroqService

var builder = WebApplication.CreateBuilder(args);

// 1. Dịch vụ cơ bản
builder.Services.AddControllersWithViews();

// Đăng ký GroqService (AI)
builder.Services.AddSingleton<GroqService>();

// 2. Database Context
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 3. Cấu hình Identity (Giữ nguyên logic password của bạn)
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 6;
    options.Password.RequireDigit = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// 4. Cấu hình Cookie cho Identity
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(1);
});

// 5. CẤU HÌNH SESSION (QUAN TRỌNG CHO GIỎ HÀNG VÀ CHAT AI)
builder.Services.AddDistributedMemoryCache(); // Lưu Session vào RAM
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30); // Session tồn tại 30 phút
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    // Lưu ý: Chat AI sẽ dùng chung cookie session này để lưu lịch sử
    options.Cookie.Name = ".Ecommerce.Cart.Session";
});

var app = builder.Build();

// --- PIPELINE (MIDDLEWARE) ---

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// 6. KÍCH HOẠT SESSION (Bắt buộc phải đứng trước UseRouting)
// Nhờ dòng này mà ChatController mới dùng được HttpContext.Session
app.UseSession();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// --- SEEDING DATA (Giữ nguyên logic của bạn) ---
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    // Tạo Roles
    if (!await roleManager.RoleExistsAsync("Admin"))
        await roleManager.CreateAsync(new IdentityRole("Admin"));
    if (!await roleManager.RoleExistsAsync("User"))
        await roleManager.CreateAsync(new IdentityRole("User"));

    // Tạo Admin
    var adminEmail = "admin@ecommerce.com";
    var adminUser = await userManager.FindByEmailAsync(adminEmail);
    if (adminUser == null)
    {
        adminUser = new AppUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true,
            FullName = "Quản trị viên",
            Address = "Hệ thống"
        };
        await userManager.CreateAsync(adminUser, "Admin@123");
        await userManager.AddToRoleAsync(adminUser, "Admin");
    }
}

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();