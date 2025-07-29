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
using System.Security.Claims;
using System.Threading.Tasks;
using Xunit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Routing;

namespace QLDatVeMayBay.Tests
{
    public class KhachHangControllerTests
    {
        private QLDatVeMayBayContext GetDbContext()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            return new QLDatVeMayBayContext(options);
        }

        private TaiKhoanController GetController(QLDatVeMayBayContext context)
        {
            var configMock = new Mock<IConfiguration>();
            var controller = new TaiKhoanController(context, configMock.Object);
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };
            return controller;
        }

        [Fact]
        public async Task DangKy_HopLe_TaoTaiKhoanVaNguoiDungThanhCong()
        {
            var context = GetDbContext();
            var controller = GetController(context);

            var model = new RegisterViewModel
            {
                TenDangNhap = "khach1",
                MatKhau = "123456",
                HoTen = "Nguyen Van A",
                Email = "test1@email.com",
                SoDienThoai = "0909123456",
                GioiTinh = "Nam",
                QuocTich = "VN",
                CCCD = "123456789"
            };

            var result = await controller.DangKy(model);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.True(await context.TaiKhoan.AnyAsync(t => t.TenDangNhap == model.TenDangNhap));
        }

        [Fact]
        public async Task DangNhap_HopLe_ChuyenTrangThanhCong()
        {
            var context = GetDbContext();
            var controller = GetController(context);

            var taiKhoan = new TaiKhoan
            {
                TenDangNhap = "khach2",
                MatKhau = controller.GetType().GetMethod("HashPassword", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                            .Invoke(controller, new object[] { "matkhau" })!.ToString()!,
                VaiTro = "KhachHang",
                TrangThaiTK = "HoatDong",
                NguoiDung = new NguoiDung { Email = "khach2@email.com" }
            };
            context.TaiKhoan.Add(taiKhoan);
            await context.SaveChangesAsync();

            var model = new DangNhapViewModel
            {
                TenDangNhapOrEmail = "khach2",
                MatKhau = "matkhau",
                VaiTro = "KhachHang",
                GhiNhoDangNhap = false
            };

            var result = await controller.DangNhap(model);

            Assert.IsType<RedirectToActionResult>(result);
            var redirect = result as RedirectToActionResult;
            Assert.Equal("TimKiem", redirect!.ActionName);
            Assert.Equal("ChuyenBay", redirect.ControllerName);
        }

        [Fact]
        public async Task DangKy_TrungTenDangNhap_TraVeModelError()
        {
            var context = GetDbContext();
            context.TaiKhoan.Add(new TaiKhoan { TenDangNhap = "trungten", MatKhau = "abc" });
            await context.SaveChangesAsync();

            var controller = GetController(context);

            var model = new RegisterViewModel
            {
                TenDangNhap = "trungten",
                MatKhau = "123456",
                Email = "email1@example.com"
            };

            var result = await controller.DangKy(model);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("TenDangNhap"));
        }

        [Fact]
        public async Task DangKy_TrungEmail_TraVeModelError()
        {
            var context = GetDbContext();
            context.NguoiDung.Add(new NguoiDung { TenDangNhap = "u1", Email = "same@email.com" });
            await context.SaveChangesAsync();

            var controller = GetController(context);

            var model = new RegisterViewModel
            {
                TenDangNhap = "uniqueuser",
                MatKhau = "123456",
                Email = "same@email.com"
            };

            var result = await controller.DangKy(model);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("Email"));
        }

        [Fact]
        public async Task DangNhap_SaiMatKhau_TraVeModelError()
        {
            var context = GetDbContext();
            var controller = GetController(context);

            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "dangnhap1",
                MatKhau = controller.GetType().GetMethod("HashPassword", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .Invoke(controller, new object[] { "matkhau" })!.ToString()!,
                TrangThaiTK = "HoatDong",
                VaiTro = "KhachHang",
                NguoiDung = new NguoiDung { Email = "abc@email.com" }
            });
            await context.SaveChangesAsync();

            var model = new DangNhapViewModel
            {
                TenDangNhapOrEmail = "dangnhap1",
                MatKhau = "sai",
                VaiTro = "KhachHang"
            };

            var result = await controller.DangNhap(model);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("MatKhau"));
        }

        [Fact]
        public async Task DangNhap_SaiVaiTro_TraVeModelError()
        {
            var context = GetDbContext();
            var controller = GetController(context);

            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "khach3",
                MatKhau = controller.GetType().GetMethod("HashPassword", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .Invoke(controller, new object[] { "matkhau" })!.ToString()!,
                TrangThaiTK = "HoatDong",
                VaiTro = "KhachHang",
                NguoiDung = new NguoiDung { Email = "khach3@email.com" }
            });
            await context.SaveChangesAsync();

            var model = new DangNhapViewModel
            {
                TenDangNhapOrEmail = "khach3",
                MatKhau = "matkhau",
                VaiTro = "Admin"
            };

            var result = await controller.DangNhap(model);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("VaiTro"));
        }

        [Fact]
        public async Task XacNhanEmail_MaSaiHoacHetHan_TraVeModelError()
        {
            var context = GetDbContext();
            var controller = GetController(context);

            context.MaXacNhan.Add(new MaXacNhan
            {
                TenDangNhap = "khach4",
                Ma = "111111",
                ThoiGianHetHan = DateTime.Now.AddMinutes(-5)
            });
            await context.SaveChangesAsync();

            var model = new XacNhanEmailViewModel
            {
                TenDangNhap = "khach4",
                MaXacNhan = "111111"
            };

            var result = await controller.XacNhanEmail(model);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey("MaXacNhan"));
        }
    }
}