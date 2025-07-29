using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QLDatVeMayBay.Controllers;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Models;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace QLDatVeMayBay.Tests
{
    public class NguoiDungControllerTests
    {
        private async Task<QLDatVeMayBayContext> GetDbContext()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(databaseName: System.Guid.NewGuid().ToString())
                .Options;

            var context = new QLDatVeMayBayContext(options);
            context.Database.EnsureCreated();

            var tk1 = new TaiKhoan { TenDangNhap = "user1", MatKhau = "123", VaiTro = "KhachHang", TrangThaiTK = "HoatDong" };
            var nd1 = new NguoiDung { IDNguoiDung = 1, TenDangNhap = "user1", HoTen = "Người Dùng 1", Email = "u1@gmail.com", TaiKhoan = tk1 };

            var tk2 = new TaiKhoan { TenDangNhap = "admin", MatKhau = "admin", VaiTro = "Admin", TrangThaiTK = "BiKhoa" };
            var nd2 = new NguoiDung { IDNguoiDung = 2, TenDangNhap = "admin", HoTen = "Quản trị", Email = "admin@gmail.com", TaiKhoan = tk2 };

            context.TaiKhoan.AddRange(tk1, tk2);
            context.NguoiDung.AddRange(nd1, nd2);

            // Thêm nhiều dữ liệu để test phân trang
            for (int i = 3; i <= 25; i++)
            {
                var tk = new TaiKhoan { TenDangNhap = $"user{i}", MatKhau = "123", VaiTro = "KhachHang", TrangThaiTK = "HoatDong" };
                var nd = new NguoiDung { IDNguoiDung = i, TenDangNhap = $"user{i}", HoTen = $"ND{i}", Email = $"u{i}@gmail.com", TaiKhoan = tk };
                context.TaiKhoan.Add(tk);
                context.NguoiDung.Add(nd);
            }

            await context.SaveChangesAsync();
            return context;
        }

        [Fact]
        public async Task Index_FilterPaging_ReturnsCorrectPage()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.Index("", "", "", 3) as ViewResult;

            var model = Assert.IsAssignableFrom<IEnumerable<NguoiDung>>(result.Model);
            Assert.Equal(5, model.Count()); // page 3 phải có 5 user cuối cùng
            Assert.Equal(3, result.ViewData["Page"]);
            Assert.Equal(3, result.ViewData["TotalPages"]);
        }

        [Fact]
        public async Task Index_Filter_ReturnsCorrectResult()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.Index("Quản trị", "BiKhoa", "Admin") as ViewResult;

            var model = Assert.IsAssignableFrom<IEnumerable<NguoiDung>>(result.Model);
            Assert.Single(model);
            Assert.Equal("admin", model.First().TenDangNhap);
        }

        [Fact]
        public async Task DoiTrangThai_Toggle_Success()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.DoiTrangThai("admin") as RedirectToActionResult;
            var updated = await context.TaiKhoan.FindAsync("admin");

            Assert.Equal("Index", result.ActionName);
            Assert.Equal("HoatDong", updated.TrangThaiTK);
        }

        [Fact]
        public async Task DoiTrangThai_NotFound()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.DoiTrangThai("khongco") as NotFoundResult;
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task ChiTiet_Found_ReturnsView()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.ChiTiet("user1") as ViewResult;
            var model = Assert.IsType<NguoiDung>(result.Model);
            Assert.Equal("user1", model.TenDangNhap);
        }

        [Fact]
        public async Task ChiTiet_NotFound_ReturnsNotFound()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.ChiTiet("nope");
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task XacNhanXoa_ReturnsView()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.XacNhanXoa("user1") as ViewResult;
            Assert.Equal("user1", ((NguoiDung)result.Model).TenDangNhap);
        }

        [Fact]
        public async Task XacNhanXoa_NotFound()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.XacNhanXoa("unknown");
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Xoa_ValidUser_DeletesAndRedirects()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.Xoa("user1") as RedirectToActionResult;
            var tk = await context.TaiKhoan.FindAsync("user1");

            Assert.Equal("Index", result.ActionName);
            Assert.Null(tk);
        }

        [Fact]
        public async Task Xoa_NotFound_ReturnsNotFound()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.Xoa("abc123");
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Get_ReturnsUser()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.Edit(1) as ViewResult;
            Assert.IsType<NguoiDung>(result.Model);
        }

        [Fact]
        public async Task Edit_Get_InvalidId_ReturnsNotFound()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.Edit(9999);
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Edit_Post_ValidData_UpdatesUser()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var updated = new NguoiDung
            {
                IDNguoiDung = 1,
                HoTen = "New Name",
                Email = "new@mail.com",
                SoDienThoai = "012345",
                GioiTinh = "Nam"
            };

            var result = await controller.Edit(updated, "Admin") as RedirectToActionResult;

            Assert.Equal("Index", result.ActionName);
            var nd = await context.NguoiDung.FindAsync(1);
            Assert.Equal("New Name", nd.HoTen);
        }

        [Fact]
        public async Task Edit_Post_InvalidModel_ReturnsView()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);
            controller.ModelState.AddModelError("Email", "Required");

            var model = new NguoiDung { IDNguoiDung = 1 };
            var result = await controller.Edit(model, "KhachHang") as ViewResult;

            Assert.Equal(model, result.Model);
        }

        [Fact]
        public async Task XuatExcel_Filters_ReturnsFile()
        {
            var context = await GetDbContext();
            var controller = new NguoiDungController(context);

            var result = await controller.XuatExcel("ND1", "HoatDong", "KhachHang") as FileStreamResult;

            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.ContentType);
            Assert.Equal("DanhSachNguoiDung.xlsx", result.FileDownloadName);
        }
    }
}
