using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using QLDatVeMayBay.Controllers;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Models;
using QLDatVeMayBay.ViewModels;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace QLDatVeMayBay.Tests.Test
{
    public class TaiKhoanControllerTests
    {
        private string HashPassword(string password)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
            return BitConverter.ToString(bytes).Replace("-", "").ToLower();
        }

        private TaiKhoanController CreateController(QLDatVeMayBayContext context)
        {
            var mockConfig = new Mock<IConfiguration>();
            return new TaiKhoanController(context, mockConfig.Object)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext()
                }
            };
        }

        private void ValidateModel(object model, Controller controller)
        {
            var validationContext = new ValidationContext(model, null, null);
            var validationResults = new List<ValidationResult>();
            Validator.TryValidateObject(model, validationContext, validationResults, true);

            foreach (var validationResult in validationResults)
            {
                var memberName = validationResult.MemberNames.FirstOrDefault() ?? "";
                controller.ModelState.AddModelError(memberName, validationResult.ErrorMessage);
            }
        }

        [Fact]
        public async Task DangNhap_DungThongTin_ChuyenHuongDashboard()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "admin",
                MatKhau = HashPassword("123456"),
                VaiTro = "Admin",
                TrangThaiTK = "HoatDong",
                NguoiDung = new NguoiDung
                {
                    Email = "admin@email.com",
                    IDNguoiDung = 1,
                    HoTen = "Admin"
                }
            });

            await context.SaveChangesAsync();

            var controller = CreateController(context);

            var model = new DangNhapViewModel
            {
                TenDangNhapOrEmail = "admin",
                MatKhau = "123456",
                VaiTro = "Admin",
                GhiNhoDangNhap = false
            };

            ValidateModel(model, controller);

            // Act
            var result = await controller.DangNhap(model);

            // Assert
            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Dashboard", redirect.ActionName);
            Assert.Equal("Admin", redirect.ControllerName);
        }

        [Fact]
        public async Task DangNhap_SaiMatKhau_TroVeViewDangNhap()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "admin",
                MatKhau = HashPassword("123456"),
                VaiTro = "Admin",
                TrangThaiTK = "HoatDong",
                NguoiDung = new NguoiDung
                {
                    Email = "admin@email.com",
                    IDNguoiDung = 1,
                    HoTen = "Admin"
                }
            });

            await context.SaveChangesAsync();

            var controller = CreateController(context);

            var model = new DangNhapViewModel
            {
                TenDangNhapOrEmail = "admin",
                MatKhau = "wrongpassword",
                VaiTro = "Admin",
                GhiNhoDangNhap = false
            };

            ValidateModel(model, controller);

            // Act
            var result = await controller.DangNhap(model);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);
            Assert.False(viewResult.ViewData.ModelState.IsValid);
            Assert.Contains("Mật khẩu không đúng.", viewResult.ViewData.ModelState["MatKhau"].Errors.Select(e => e.ErrorMessage));
        }

        [Fact]
        public async Task DangNhap_TaiKhoanKhongTonTai_TroVeViewDangNhap()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);
            await context.SaveChangesAsync();

            var controller = CreateController(context);

            var model = new DangNhapViewModel
            {
                TenDangNhapOrEmail = "nonexistent",
                MatKhau = "any",
                VaiTro = "Admin",
                GhiNhoDangNhap = false
            };

            ValidateModel(model, controller);

            // Act
            var result = await controller.DangNhap(model);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);
            Assert.False(viewResult.ViewData.ModelState.IsValid);
            Assert.Contains("Tài khoản không tồn tại hoặc chưa được kích hoạt.", viewResult.ViewData.ModelState["TenDangNhapOrEmail"].Errors.Select(e => e.ErrorMessage));
        }

        [Fact]
        public async Task DangNhap_SaiVaiTro_TroVeViewDangNhap()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "user",
                MatKhau = HashPassword("123456"),
                VaiTro = "KhachHang",
                TrangThaiTK = "HoatDong",
                NguoiDung = new NguoiDung
                {
                    Email = "user@email.com",
                    IDNguoiDung = 2,
                    HoTen = "User"
                }
            });

            await context.SaveChangesAsync();

            var controller = CreateController(context);

            var model = new DangNhapViewModel
            {
                TenDangNhapOrEmail = "user",
                MatKhau = "123456",
                VaiTro = "Admin", // Sai vai trò so với tài khoản
                GhiNhoDangNhap = false
            };

            ValidateModel(model, controller);

            // Act
            var result = await controller.DangNhap(model);

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);
            Assert.False(viewResult.ViewData.ModelState.IsValid);

            Assert.True(viewResult.ViewData.ModelState.ContainsKey("VaiTro")); // check tồn tại key
            var errors = viewResult.ViewData.ModelState["VaiTro"].Errors.Select(e => e.ErrorMessage);
            Assert.Contains("Vai trò không đúng với tài khoản.", errors);
        }


    }
}
