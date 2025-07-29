using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Services;
using OfficeOpenXml; // Dành cho EPPlus 8+

var builder = WebApplication.CreateBuilder(args);

// ======= 🔒 1. Xác thực Cookie =======
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/TaiKhoan/DangNhap";
        options.LogoutPath = "/TaiKhoan/DangXuat";
        options.AccessDeniedPath = "/TaiKhoan/AccessDenied";
    });

// ======= 🗃 2. Cấu hình DbContext =======
builder.Services.AddDbContext<QLDatVeMayBayContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("QLDatVeMayBayContext")));

// ======= 📧 3. Cấu hình EmailService =======
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.AddScoped<IEmailSender, EmailSender>(); // Interface
builder.Services.AddScoped<EmailService>();              // Nếu dùng cụ thể

// ======= 📁 4. EPPlus License (EPPlus 8+) =======
ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

// ======= 🧠 5. Session và Context =======
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddHttpContextAccessor();

// ======= 🖥️ 6. MVC + Razor =======
builder.Services.AddControllersWithViews();

var app = builder.Build();

// ======= ⚠️ 7. Middleware xử lý lỗi =======
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// ======= 🧩 8. Middleware pipeline =======
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();   // Bắt buộc trước Authorization
app.UseAuthorization();

app.UseSession();          // Bắt buộc sau Routing, trước MapRoute

// ======= 🗺️ 9. Định tuyến =======
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// ======= 🛠️ 10. Tự động migrate nếu cần (tùy chỉnh thêm nếu cần ApplyMigrations) =======
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<QLDatVeMayBayContext>();
    // context.Database.Migrate(); // ← Uncomment nếu muốn tự động migrate DB
}

app.Run();
