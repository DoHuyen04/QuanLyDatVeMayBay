using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QLDatVeMayBay.AdminViewModels;
using QLDatVeMayBay.Controllers;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace QLDatVeMayBay.Tests.Test
{
    public class AdminControllerTests
    {
        // Fake session cho test
        public class TestSession : ISession
        {
            private readonly Dictionary<string, byte[]> _storage = new Dictionary<string, byte[]>();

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

        // Tạo controller với fake session
        private AdminController CreateController(QLDatVeMayBayContext context, string tenDangNhapSession = "admin")
        {
            var controller = new AdminController(context)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext()
                }
            };

            controller.HttpContext.Session = new TestSession();

            if (tenDangNhapSession != null)
                controller.HttpContext.Session.SetString("TenDangNhap", tenDangNhapSession);

            return controller;
        }

        [Fact]
        public async Task CaNhan_CapNhatThanhCong_TraVeViewVaThongBao()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.NguoiDung.Add(new NguoiDung
            {
                TenDangNhap = "admin",
                HoTen = "Old Name",
                Email = "admin@email.com",
                SoDienThoai = "0123456789",
                GioiTinh = "Nam",
                QuocTich = "VN",
                CCCD = "123456789"
            });

            await context.SaveChangesAsync();

            var controller = CreateController(context, "admin");

            var model = new ThongTinCaNhanViewModel
            {
                HoTen = "New Name",
                Email = "newemail@email.com",
                SoDienThoai = "0987654321",
                GioiTinh = "Nữ",
                QuocTich = "VN",
                CCCD = "987654321"
            };

            var result = await controller.CaNhan(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);

            Assert.Equal("Cập nhật thông tin cá nhân thành công!", viewResult.ViewData["ThongBao"]);

            var user = await context.NguoiDung.FirstOrDefaultAsync(u => u.TenDangNhap == "admin");
            Assert.NotNull(user);
            Assert.Equal("New Name", user.HoTen);
            Assert.Equal("newemail@email.com", user.Email);
            Assert.Equal("0987654321", user.SoDienThoai);
            Assert.Equal("Nữ", user.GioiTinh);
            Assert.Equal("VN", user.QuocTich);
            Assert.Equal("987654321", user.CCCD);
        }

        [Fact]
        public async Task CaNhan_ModelStateKhongHopLe_TraVeViewModel()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);
            var controller = CreateController(context, "admin");

            var model = new ThongTinCaNhanViewModel
            {
                HoTen = "", // Bỏ trống họ tên => lỗi Required
                Email = "not-an-email", // Sai định dạng Email
                SoDienThoai = "abc123", // Sai định dạng số điện thoại
                GioiTinh = "Không hợp lệ", // Sai Regex giới tính (chỉ Nam, Nữ, Khác)
                QuocTich = new string('a', 101), // Quá 100 ký tự
                CCCD = "123" // Không đủ 9 chữ số
            };

            var validationContext = new ValidationContext(model);
            var validationResults = new List<ValidationResult>();
            Validator.TryValidateObject(model, validationContext, validationResults, true);

            foreach (var validationResult in validationResults)
            {
                foreach (var memberName in validationResult.MemberNames)
                {
                    controller.ModelState.AddModelError(memberName, validationResult.ErrorMessage);
                }
            }

            var result = await controller.CaNhan(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);
            Assert.False(controller.ModelState.IsValid);

            Assert.Contains(controller.ModelState["HoTen"].Errors, e => e.ErrorMessage == "Họ tên không được để trống");
            Assert.Contains(controller.ModelState["Email"].Errors, e => e.ErrorMessage == "Email không đúng định dạng");
            Assert.Contains(controller.ModelState["SoDienThoai"].Errors, e => e.ErrorMessage.Contains("Số điện thoại không hợp lệ"));
            Assert.Contains(controller.ModelState["GioiTinh"].Errors, e => e.ErrorMessage == "Giới tính phải là Nam, Nữ hoặc Khác");
            Assert.Contains(controller.ModelState["QuocTich"].Errors, e => e.ErrorMessage == "Quốc tịch tối đa 100 ký tự");
            Assert.Contains(controller.ModelState["CCCD"].Errors, e => e.ErrorMessage == "CCCD/CMND phải gồm 9 đến 12 chữ số");
        }

        [Fact]
        public async Task CaNhan_EmailTrung_TraVeViewVaLoiModelState()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.NguoiDung.AddRange(
                new NguoiDung
                {
                    TenDangNhap = "admin",
                    Email = "admin@email.com"
                },
                new NguoiDung
                {
                    TenDangNhap = "otherUser",
                    Email = "other@email.com"
                });

            await context.SaveChangesAsync();

            var controller = CreateController(context, "admin");

            var model = new ThongTinCaNhanViewModel
            {
                HoTen = "Admin Name",
                Email = "other@email.com", // Trùng email user khác
            };

            var result = await controller.CaNhan(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(nameof(model.Email)));
            var errors = controller.ModelState[nameof(model.Email)].Errors.Select(e => e.ErrorMessage);
            Assert.Contains("Email đã được sử dụng bởi người dùng khác", errors);
        }

        [Fact]
        public async Task CaNhan_SoDienThoaiTrung_TraVeViewVaLoiModelState()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.NguoiDung.AddRange(
                new NguoiDung
                {
                    TenDangNhap = "admin",
                    SoDienThoai = "0123456789"
                },
                new NguoiDung
                {
                    TenDangNhap = "otherUser",
                    SoDienThoai = "0987654321"
                });

            await context.SaveChangesAsync();

            var controller = CreateController(context, "admin");

            var model = new ThongTinCaNhanViewModel
            {
                HoTen = "Admin",
                Email = "admin@email.com",
                SoDienThoai = "0987654321" // Trùng sđt user khác
            };

            var result = await controller.CaNhan(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(nameof(model.SoDienThoai)));
            var errors = controller.ModelState[nameof(model.SoDienThoai)].Errors.Select(e => e.ErrorMessage);
            Assert.Contains("Số điện thoại đã được sử dụng bởi người dùng khác", errors);
        }

        [Fact]
        public async Task CaNhan_CCCDTrung_TraVeViewVaLoiModelState()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.NguoiDung.AddRange(
                new NguoiDung
                {
                    TenDangNhap = "admin",
                    CCCD = "123456789"
                },
                new NguoiDung
                {
                    TenDangNhap = "otherUser",
                    CCCD = "987654321"
                });

            await context.SaveChangesAsync();

            var controller = CreateController(context, "admin");

            var model = new ThongTinCaNhanViewModel
            {
                HoTen = "Admin",
                Email = "admin@email.com",
                CCCD = "987654321" // Trùng CCCD user khác
            };

            var result = await controller.CaNhan(model);

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Null(viewResult.ViewName);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(nameof(model.CCCD)));
            var errors = controller.ModelState[nameof(model.CCCD)].Errors.Select(e => e.ErrorMessage);
            Assert.Contains("CCCD/CMND đã được sử dụng bởi người dùng khác", errors);
        }

        [Fact]
        public async Task CaNhan_KhongCoSession_RedirectVeDangNhap()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            var controller = CreateController(context, tenDangNhapSession: null);

            var model = new ThongTinCaNhanViewModel
            {
                HoTen = "Admin",
                Email = "admin@email.com"
            };

            var result = await controller.CaNhan(model);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("DangNhap", redirectResult.ActionName);
            Assert.Equal("TaiKhoan", redirectResult.ControllerName);
        }

        [Fact]
        public async Task CaNhan_NguoiDungKhongTonTai_TraVeNotFound()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            var controller = CreateController(context, "admin");

            var model = new ThongTinCaNhanViewModel
            {
                HoTen = "Admin",
                Email = "admin@email.com"
            };

            // Không thêm user nào vào db, nên sẽ ko tìm thấy

            var result = await controller.CaNhan(model);

            Assert.IsType<NotFoundResult>(result);
        }
        [Fact]
        public async Task Dashboard_KhongCoSession_RedirectVeDangNhap()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);
            var controller = CreateController(context, tenDangNhapSession: null);

            var result = await controller.Dashboard();

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("DangNhap", redirectResult.ActionName);
            Assert.Equal("TaiKhoan", redirectResult.ControllerName);
        }

        [Fact]
        public async Task Dashboard_TaiKhoanKhongTonTai_ReturnUnauthorized()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);
            // Không thêm tài khoản admin vào db

            var controller = CreateController(context, "admin");

            var result = await controller.Dashboard();

            Assert.IsType<UnauthorizedResult>(result);
        }

        [Fact]
        public async Task Dashboard_TaiKhoanKhongPhaiAdmin_ReturnUnauthorized()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "user1",
                VaiTro = "KhachHang"
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, "user1");

            var result = await controller.Dashboard();

            Assert.IsType<UnauthorizedResult>(result);
        }
        [Fact]
        public async Task Dashboard_KhongCoDuLieu_ViewBagVanDuocGanMacDuKhongCoDuLieu()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "admin",
                VaiTro = "Admin"
            });
            context.NguoiDung.Add(new NguoiDung
            {
                TenDangNhap = "admin",
                HoTen = "Admin"
            });
            await context.SaveChangesAsync();

            var controller = CreateController(context, "admin");

            var result = await controller.Dashboard();

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.NotNull(viewResult);

            Assert.Equal(1, (int)controller.ViewBag.TongNguoiDung);    // Sửa ở đây
            Assert.Equal(0, (int)controller.ViewBag.TongChuyenBay);
            Assert.Equal(0, (int)controller.ViewBag.TongVe);
            Assert.Equal(0m, (decimal)controller.ViewBag.DoanhThuThang);
            Assert.NotNull(controller.ViewBag.VeStatusLabels);
            Assert.NotNull(controller.ViewBag.VeStatusData);
            Assert.NotNull(controller.ViewBag.ThangLabels);
            Assert.NotNull(controller.ViewBag.DoanhThuData);
        }

        [Fact]
        public async Task Dashboard_DuDieuKien_TraVeViewVaViewBagDayDu()
        {
            var options = new DbContextOptionsBuilder<QLDatVeMayBayContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var context = new QLDatVeMayBayContext(options);

            // 1. Tài khoản Admin
            context.TaiKhoan.Add(new TaiKhoan
            {
                TenDangNhap = "admin",
                VaiTro = "Admin",
                NgayTao = DateTime.Today
            });

            // 2. Người dùng
            context.NguoiDung.Add(new NguoiDung
            {
                IDNguoiDung = 1,
                TenDangNhap = "admin",
                HoTen = "Admin"
            });

            // 3. Sân bay
            context.SanBay.AddRange(
                new SanBay { IDSanBay = 1, TenSanBay = "SGN" },
                new SanBay { IDSanBay = 2, TenSanBay = "HAN" }
            );

            // 4. Máy bay
            context.MayBay.Add(new MayBay
            {
                IDMayBay = 1,
                TenHangHK = "Airbus A320",
                LoaiMayBayId = 1
            });

            // 5. Chuyến bay
            context.ChuyenBay.Add(new ChuyenBay
            {
                IDChuyenBay = 1,
                IDMayBay = 1,
                SanBayDi = 1,
                SanBayDen = 2,
                GioCatCanh = DateTime.Now.AddHours(1),
                GioHaCanh = DateTime.Now.AddHours(3),
                GiaVe = 1000000,
                TinhTrang = "Sẵn sàng"
            });

            // 6. Ghế ngồi
            context.GheNgoi.Add(new GheNgoi
            {
                IDGhe = 1,
                IDChuyenBay = 1,
                HangGhe = "Phổ thông",
                TrangThai = "Đã đặt"
            });

            // 7. Vé máy bay
            context.VeMayBay.Add(new VeMayBay
            {
                IDVe = 1,
                IDNguoiDung = 1,
                IDChuyenBay = 1,
                IDGhe = 1,
                TrangThaiVe = "Đã thanh toán",
                ThoiGianDat = DateTime.Today
            });

            // 8. Thanh toán
            context.ThanhToan.Add(new ThanhToan
            {
                IDThanhToan = 1,
                IDVe = 1,
                SoTien = 1000000,
                ThoiGianGiaoDich = DateTime.Now
            });

            await context.SaveChangesAsync();

            // 9. Khởi tạo controller và session
            var controller = new AdminController(context)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext()
                }
            };
            controller.HttpContext.Session = new TestSession();
            controller.HttpContext.Session.SetString("TenDangNhap", "admin");

            // Act
            var result = await controller.Dashboard();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.NotNull(viewResult);

            // Kiểm tra ViewBag
            Assert.True(controller.ViewBag.TongNguoiDung >= 0);
            Assert.True(controller.ViewBag.TongChuyenBay >= 0);
            Assert.True(controller.ViewBag.TongVe >= 0);
            Assert.NotNull(controller.ViewBag.DoanhThuThang);
            Assert.NotNull(controller.ViewBag.DoanhThuData);
            Assert.NotNull(controller.ViewBag.VeStatusLabels);
            Assert.NotNull(controller.ViewBag.VeStatusData);
            Assert.NotNull(controller.ViewBag.NguoiDungMoi);
            Assert.True(controller.ViewBag.VeDatHomNay >= 0);
            Assert.True(controller.ViewBag.VeHuyThang >= 0);
            Assert.True(controller.ViewBag.NguoiDungMoiHomNay >= 0);
        }

    }
}
