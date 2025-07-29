// File: ThongKeControllerTests.cs

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using QLDatVeMayBay.Controllers;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Models;
using QLDatVeMayBay.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace QLDatVeMayBay.Tests.Test
{
    public class ThongKeControllerTests
    {
        private QLDatVeMayBayContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new QLDatVeMayBayContext(options);
        }

        private ThongKeController CreateController(QLDatVeMayBayContext context)
        {
            var mockOptions = new Mock<IOptions<EmailSettings>>();
            mockOptions.Setup(o => o.Value).Returns(new EmailSettings
            {
                SenderEmail = "test@example.com",
                SenderName = "Test",
                SmtpServer = "smtp.test.com",
                Port = 587,
                Username = "user",
                Password = "pass"
            });

            return new ThongKeController(context, mockOptions.Object);
        }

        [Fact]
        public async Task Index_NoFilter_ReturnsViewWithData()
        {
            // Arrange
            var context = GetInMemoryDbContext();

            context.MayBay.Add(new MayBay { IDMayBay = 1, TenHangHK = "Vietnam Airlines" });
            context.SanBay.AddRange(
                new SanBay { IDSanBay = 1, TenSanBay = "Hà Nội" },
                new SanBay { IDSanBay = 2, TenSanBay = "Hồ Chí Minh" });

            var taiKhoan = new TaiKhoan
            {
                TenDangNhap = "user1",
                MatKhau = "123456",
                VaiTro = "KhachHang",
                TrangThaiTK = "HoatDong",
                NgayTao = DateTime.Now
            };
            context.TaiKhoan.Add(taiKhoan);
            context.SaveChanges(); // Đảm bảo EF sinh ID trước khi gán

            context.NguoiDung.Add(new NguoiDung
            {
                HoTen = "Nguyen Van A",
                TaiKhoan = taiKhoan
            });

            context.ChuyenBay.Add(new ChuyenBay
            {
                IDChuyenBay = 1,
                SanBayDi = 1,
                SanBayDen = 2,
                IDMayBay = 1,
                GioCatCanh = DateTime.Now,
                GioHaCanh = DateTime.Now.AddHours(2),
                GiaVe = 200000,
                TinhTrang = "Hoạt động"
            });

            context.ThanhToan.Add(new ThanhToan
            {
                IDThanhToan = 1,
                SoTien = 500000,
                ThoiGianGiaoDich = DateTime.Now,
                TrangThaiThanhToan = "Thanh cong",
                PhuongThuc = "Chuyen Khoan"
            });

            context.SaveChanges();

            var controller = CreateController(context);

            // Act
            var result = await controller.Index(null, null, null, null);

            // Assert
            var view = Assert.IsType<ViewResult>(result);
            Assert.NotNull(view);
            Assert.True(view.ViewData.ContainsKey("TongDoanhThu"));
            Assert.True(view.ViewData.ContainsKey("TongChuyenBay"));
            Assert.True(view.ViewData.ContainsKey("TongVe"));
            Assert.True(view.ViewData.ContainsKey("SoNguoiDungMoi"));
        }


        [Fact]
        public async Task Index_FilterByHangHK_ReturnsFilteredResult()
        {
            // Arrange
            var context = GetInMemoryDbContext();
            context.MayBay.Add(new MayBay { IDMayBay = 1, TenHangHK = "Bamboo Airways" });
            context.SaveChanges();

            var controller = CreateController(context);

            // Act
            var result = await controller.Index(null, null, null, "Bamboo Airways");

            // Assert
            var view = Assert.IsType<ViewResult>(result);
            Assert.NotNull(view);
            Assert.Equal("Bamboo Airways", view.ViewData["HangHK"]);
        }

        [Fact]
        public void XuatExcel_ReturnsFile()
        {
            // Arrange
            var context = GetInMemoryDbContext();
            context.ThanhToan.Add(new ThanhToan
            {
                IDThanhToan = 1,
                SoTien = 1000000,
                ThoiGianGiaoDich = DateTime.Now,
                TrangThaiThanhToan = "Thanh cong"
            });
            context.SaveChanges();

            var controller = CreateController(context);

            // Act
            var result = controller.XuatExcel(null, null);

            // Assert
            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.ContentType);
        }
    }
}