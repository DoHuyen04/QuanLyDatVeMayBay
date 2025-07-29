using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using QLDatVeMayBay.Controllers;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace QLDatVeMayBay.Tests.Test
{
    public class QuanLyChuyenBayTests
    {
        // Tạo DbContext In-Memory cho mỗi test
        private QLDatVeMayBayContext GetDbContext()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var context = new QLDatVeMayBayContext(options);
            return context;
        }

        // Tạo Controller có TempData
        private QuanLyChuyenBayController CreateController(QLDatVeMayBayContext context)
        {
            var controller = new QuanLyChuyenBayController(context);

            var httpContext = new DefaultHttpContext();
            var tempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
            controller.TempData = tempData;

            return controller;
        }

        // 🧪 TEST: Index trả về View với dữ liệu
       
        // 🧪 TEST: Create – dữ liệu hợp lệ → Redirect
        [Fact]
        public async Task Create_ValidData_RedirectsToIndex()
        {
            var context = GetDbContext();
            context.MayBay.Add(new MayBay { IDMayBay = 1, TenHangHK = "Vietnam Airlines" });
            context.SanBay.AddRange(
                new SanBay { IDSanBay = 1, TenSanBay = "Hà Nội" },
                new SanBay { IDSanBay = 2, TenSanBay = "Hồ Chí Minh" });
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var chuyenBay = new ChuyenBay
            {
                SanBayDi = 1,
                SanBayDen = 2,
                GioCatCanh = DateTime.Now.AddHours(1),
                GioHaCanh = DateTime.Now.AddHours(3),
                GiaVe = 1000000,
                TinhTrang = "Đang bay",
                IDMayBay = 1
            };

            var result = await controller.Create(chuyenBay);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
        }

        // 🧪 TEST: Create – dữ liệu lỗi → trả về View với lỗi
        [Fact]
         public async Task Create_InvalidData_ReturnsViewWithErrors()
        {
            var context = GetDbContext();
            context.MayBay.Add(new MayBay { IDMayBay = 1, TenHangHK = "Bamboo" });
            context.SanBay.AddRange(
                new SanBay { IDSanBay = 1, TenSanBay = "Huế" },
                new SanBay { IDSanBay = 1, TenSanBay = "Huế Duplicate" }); // purposely duplicate
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var chuyenBay = new ChuyenBay
            {
                SanBayDi = 1,
                SanBayDen = 1, // ❌ trùng sân bay
                GioCatCanh = DateTime.Now.AddHours(5),
                GioHaCanh = DateTime.Now.AddHours(3), // ❌ giờ hạ cánh < cất cánh
                GiaVe = -100000, // ❌ giá âm
                TinhTrang = null,
                IDMayBay = 1
            };

            controller.ModelState.AddModelError("test", "forced error"); // mô phỏng lỗi ModelState

            var result = await controller.Create(chuyenBay);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.False(controller.ModelState.IsValid);
        }

        // 🧪 TEST: Delete – xoá chuyến bay thành công
        [Fact]
        public async Task Delete_ValidId_RemovesChuyenBay()
        {
            var context = GetDbContext();
            context.ChuyenBay.Add(new ChuyenBay
            {
                IDChuyenBay = 99,
                SanBayDi = 1,
                SanBayDen = 2,
                GioCatCanh = DateTime.Now,
                GioHaCanh = DateTime.Now.AddHours(1),
                GiaVe = 800000,
                TinhTrang = "Hoãn"
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var result = await controller.Delete(99);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            Assert.Empty(context.ChuyenBay.Where(cb => cb.IDChuyenBay == 99));
        }

        // 🧪 TEST: ChiTiet – hợp lệ trả về View
        [Fact]
        public async Task ChiTiet_ValidId_ReturnsView()
        {
            var context = GetDbContext();
            context.ChuyenBay.Add(new ChuyenBay
            {
                IDChuyenBay = 10,
                SanBayDi = 1,
                SanBayDen = 2,
                GioCatCanh = DateTime.Now,
                GioHaCanh = DateTime.Now.AddHours(2),
                GiaVe = 500000,
                TinhTrang = "Hủy"
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var result = await controller.ChiTiet(10); // 👈 ở đây mong chờ View

            var view = Assert.IsType<ViewResult>(result); // ❌ actual là NotFoundResult
            var model = Assert.IsType<ChuyenBay>(view.Model);
            Assert.Equal(10, model.IDChuyenBay);
        }


        

        [Fact]
        public async Task Edit_ChuyenBayNotFound_ReturnsNotFound()
        {
            var context = GetDbContext();
            var controller = CreateController(context);

            var chuyenBay = new ChuyenBay
            {
                IDChuyenBay = 999, // không tồn tại
                SanBayDi = 1,
                SanBayDen = 2,
                GioCatCanh = DateTime.Now,
                GioHaCanh = DateTime.Now.AddHours(2),
                GiaVe = 500000,
                TinhTrang = "Hủy",
                IDMayBay = 1
            };

            var result = await controller.Edit(chuyenBay);
            Assert.IsType<NotFoundResult>(result);
        }


        [Fact]
        public async Task Delete_InvalidId_ReturnsNotFound()
        {
            var context = GetDbContext();
            var controller = CreateController(context);

            var result = await controller.Delete(12345); // không có chuyến bay này

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task Create_IDMayBayInvalid_ReturnsModelError()
        {
            var context = GetDbContext();

            context.SanBay.AddRange(
                new SanBay { IDSanBay = 1, TenSanBay = "Hà Nội" },
                new SanBay { IDSanBay = 2, TenSanBay = "Hồ Chí Minh" });
            await context.SaveChangesAsync();

            var controller = CreateController(context);

            var chuyenBay = new ChuyenBay
            {
                SanBayDi = 1,
                SanBayDen = 2,
                GioCatCanh = DateTime.Now,
                GioHaCanh = DateTime.Now.AddHours(2),
                GiaVe = 1000000,
                TinhTrang = "Đang bay",
                IDMayBay = 999 // ❌ không tồn tại
            };

            var result = await controller.Create(chuyenBay);

            var view = Assert.IsType<ViewResult>(result);
            Assert.True(controller.ModelState.ContainsKey("IDMayBay"));
        }

        [Fact]
        public async Task ChiTiet_InvalidId_ReturnsNotFound()
        {
            var context = GetDbContext();
            var controller = CreateController(context);

            var result = await controller.ChiTiet(1000); // không tồn tại
            Assert.IsType<NotFoundResult>(result);
        }

    }
}
