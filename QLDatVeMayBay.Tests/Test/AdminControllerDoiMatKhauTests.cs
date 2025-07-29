using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using QLDatVeMayBay.AdminViewModels; // Giả sử DoiMatKhauViewModel nằm đây
using QLDatVeMayBay.Controllers;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Models;
using System;
using System.Threading.Tasks;
using Xunit;

public class AdminControllerDoiMatKhauTests
{
    // Fake Session cho test
    public class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _storage = new();
        public IEnumerable<string> Keys => _storage.Keys;
        public string Id => Guid.NewGuid().ToString();
        public bool IsAvailable => true;
        public void Clear() => _storage.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _storage.Remove(key);
        public void Set(string key, byte[] value) => _storage[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _storage.TryGetValue(key, out value);
    }

    private AdminController CreateController(QLDatVeMayBayContext context, string tenDangNhapSession = "admin")
    {
        var controller = new AdminController(context)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        // Thiết lập session giả
        controller.HttpContext.Session = new TestSession();

        if (tenDangNhapSession != null)
            controller.HttpContext.Session.SetString("TenDangNhap", tenDangNhapSession);

        // Khởi tạo TempData cho controller
        var tempDataProviderMock = new Mock<ITempDataProvider>();
        controller.TempData = new TempDataDictionary(controller.HttpContext, tempDataProviderMock.Object);

        return controller;
    }

    private string HashPassword(string password) => BCrypt.Net.BCrypt.HashPassword(password);

    [Fact]
    public async Task DoiMatKhau_Get_ReturnsView()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);
        var controller = CreateController(context);

        var result = controller.DoiMatKhau();

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Null(viewResult.ViewName); // Trả về view mặc định
    }

    [Fact]
    public async Task DoiMatKhau_Post_ModelStateInvalid_ReturnsViewWithModel()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);
        var controller = CreateController(context);

        controller.ModelState.AddModelError("MatKhauCu", "Required");

        var model = new DoiMatKhauViewModel();

        var result = await controller.DoiMatKhau(model);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal(model, viewResult.Model);
    }

    [Fact]
    public async Task DoiMatKhau_Post_NoSession_RedirectsToDangNhap()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);
        var controller = CreateController(context, tenDangNhapSession: null);

        var model = new DoiMatKhauViewModel();

        var result = await controller.DoiMatKhau(model);

        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("DangNhap", redirectResult.ActionName);
        Assert.Equal("TaiKhoan", redirectResult.ControllerName);
    }

    [Fact]
    public async Task DoiMatKhau_Post_TaiKhoanNotFound_ReturnsNotFound()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);
        var controller = CreateController(context, "admin");

        var model = new DoiMatKhauViewModel();

        var result = await controller.DoiMatKhau(model);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Không tìm thấy tài khoản.", notFoundResult.Value);
    }

    [Fact]
    public async Task DoiMatKhau_Post_MatKhauHienTaiKhongHopLe_ReturnsViewWithModelError()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);

        // Thêm tài khoản với mật khẩu không đúng định dạng BCrypt
        context.TaiKhoan.Add(new TaiKhoan
        {
            TenDangNhap = "admin",
            MatKhau = "plainpassword" // Không phải hash
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, "admin");
        var model = new DoiMatKhauViewModel
        {
            MatKhauCu = "any",
            MatKhauMoi = "newpassword"
        };

        var result = await controller.DoiMatKhau(model);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Contains(controller.ModelState[string.Empty].Errors, e => e.ErrorMessage.Contains("Định dạng mật khẩu hiện tại không hợp lệ"));
    }

    [Fact]
    public async Task DoiMatKhau_Post_MatKhauCuSai_ReturnsViewWithModelError()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);

        // Thêm tài khoản với mật khẩu hash hợp lệ
        var hashedPassword = HashPassword("correctpassword");
        context.TaiKhoan.Add(new TaiKhoan
        {
            TenDangNhap = "admin",
            MatKhau = hashedPassword
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, "admin");
        var model = new DoiMatKhauViewModel
        {
            MatKhauCu = "wrongpassword",
            MatKhauMoi = "newpassword"
        };

        var result = await controller.DoiMatKhau(model);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Contains(controller.ModelState["MatKhauCu"].Errors, e => e.ErrorMessage.Contains("Mật khẩu hiện tại không đúng"));
    }

    [Fact]
    public async Task DoiMatKhau_Post_MatKhauMoiTrungMatKhauCu_ReturnsViewWithModelError()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);

        var password = "samepassword";
        var hashedPassword = HashPassword(password);
        context.TaiKhoan.Add(new TaiKhoan
        {
            TenDangNhap = "admin",
            MatKhau = hashedPassword
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, "admin");
        var model = new DoiMatKhauViewModel
        {
            MatKhauCu = password,
            MatKhauMoi = password
        };

        var result = await controller.DoiMatKhau(model);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Contains(controller.ModelState["MatKhauMoi"].Errors, e => e.ErrorMessage.Contains("Mật khẩu mới không được trùng mật khẩu hiện tại"));
    }

    [Fact]
    public async Task DoiMatKhau_Post_ThanhCong_RedirectsToDoiMatKhauWithSuccessMessage()
    {
        var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new QLDatVeMayBayContext(options);

        var oldPassword = "oldpassword";
        var hashedOldPassword = HashPassword(oldPassword);
        context.TaiKhoan.Add(new TaiKhoan
        {
            TenDangNhap = "admin",
            MatKhau = hashedOldPassword
        });
        await context.SaveChangesAsync();

        var controller = CreateController(context, "admin");
        var model = new DoiMatKhauViewModel
        {
            MatKhauCu = oldPassword,
            MatKhauMoi = "newsecurepassword"
        };

        var result = await controller.DoiMatKhau(model);

        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("DoiMatKhau", redirectResult.ActionName);
        Assert.Equal("✅ Đổi mật khẩu thành công!", controller.TempData["Success"]);

        // Verify password updated in db
        var updatedTaiKhoan = await context.TaiKhoan.FindAsync("admin");
        Assert.True(BCrypt.Net.BCrypt.Verify("newsecurepassword", updatedTaiKhoan.MatKhau));
    }
}
