using iText.IO.Font.Constants;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using QLDatVeMayBay.Data;
using QLDatVeMayBay.Models;
using QLDatVeMayBay.Services;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;




namespace QLDatVeMayBay.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ThongKeController : Controller
    {
        private readonly QLDatVeMayBayContext _context;
        private readonly EmailSettings _emailSettings;

        public ThongKeController(QLDatVeMayBayContext context, IOptions<EmailSettings> emailSettings)
        {
            _context = context;
            _emailSettings = emailSettings.Value;
        }
        public async Task<IActionResult> Index(DateTime? tuNgay, DateTime? denNgay, string trangThai, string hangHK)
        {
            tuNgay ??= DateTime.Now.AddMonths(-1);
            denNgay ??= DateTime.Now;

            ViewData["TuNgay"] = tuNgay.Value.ToString("yyyy-MM-dd");
            ViewData["DenNgay"] = denNgay.Value.ToString("yyyy-MM-dd");
            ViewData["TrangThai"] = trangThai;
            ViewData["HangHK"] = hangHK;

            ViewData["TrangThaiList"] = new List<SelectListItem>
    {
        new SelectListItem { Text = "Hoạt động", Value = "HoatDong" },
        new SelectListItem { Text = "Đã khóa", Value = "BiKhoa" }
    };

            var hangHKList = await _context.MayBay.Select(m => m.TenHangHK).Distinct().ToListAsync();
            ViewData["HangHangKhong"] = hangHKList.Select(h => new SelectListItem { Text = h, Value = h }).ToList();

            // Lấy người dùng KHách hàng theo trạng thái (mặc định là KhachHang)
            var nguoiDungQuery = _context.NguoiDung.Include(n => n.TaiKhoan)
                                     .Where(n => n.TaiKhoan.VaiTro == "KhachHang").AsQueryable();

            if (!string.IsNullOrEmpty(trangThai))
                nguoiDungQuery = nguoiDungQuery.Where(n => n.TaiKhoan.TrangThaiTK == trangThai);

            var tongNguoiDung = await nguoiDungQuery.CountAsync();

            var thangHienTai = DateTime.Now.Month;
            var namHienTai = DateTime.Now.Year;

            var soNguoiDungMoiThangNay = await nguoiDungQuery
                .Where(n => n.TaiKhoan.NgayTao.HasValue &&
                            n.TaiKhoan.NgayTao.Value.Month == thangHienTai &&
                            n.TaiKhoan.NgayTao.Value.Year == namHienTai)
                .CountAsync();

            ViewData["TongNguoiDung"] = tongNguoiDung;
            ViewData["SoNguoiDungMoi"] = soNguoiDungMoiThangNay;

            // Thống kê chuyến bay theo hãng hàng không (nếu chọn)
            var chuyenBayQuery = _context.ChuyenBay.Include(c => c.MayBay).AsQueryable();
            if (!string.IsNullOrEmpty(hangHK))
                chuyenBayQuery = chuyenBayQuery.Where(c => c.MayBay.TenHangHK == hangHK);

            var tongChuyenBay = await chuyenBayQuery.CountAsync();

            // Vé máy bay theo khoảng thời gian lọc và hãng hàng không
            var veQuery = _context.VeMayBay
                .Include(v => v.ChuyenBay).ThenInclude(c => c.MayBay)
                .Include(v => v.ChuyenBay).ThenInclude(c => c.SanBayDiInfo)
                .Where(v => v.ThoiGianDat >= tuNgay && v.ThoiGianDat <= denNgay);

            if (!string.IsNullOrEmpty(hangHK))
                veQuery = veQuery.Where(v => v.ChuyenBay.MayBay.TenHangHK == hangHK);

            var tongVe = await veQuery.CountAsync();

            // Tổng doanh thu
            var tongDoanhThu = await _context.ThanhToan
                .Where(t => t.ThoiGianGiaoDich >= tuNgay && t.ThoiGianGiaoDich <= denNgay)
                .SumAsync(t => (decimal?)t.SoTien) ?? 0;

            // Doanh thu theo tháng
            var doanhThuTheoThang = await _context.ThanhToan
                .Where(t => t.ThoiGianGiaoDich >= tuNgay && t.ThoiGianGiaoDich <= denNgay)
                .GroupBy(t => new { t.ThoiGianGiaoDich.Year, t.ThoiGianGiaoDich.Month })
                .Select(g => new
                {
                    Thang = g.Key.Month + "/" + g.Key.Year,
                    Tong = g.Sum(t => t.SoTien)
                }).ToListAsync();
            ViewData["DataDoanhThuTheoThang"] = JsonSerializer.Serialize(doanhThuTheoThang);

            // Top 5 sân bay đặt vé
            var datTheoSanBay = await veQuery
                .GroupBy(v => v.ChuyenBay.SanBayDiInfo.TenSanBay)
                .Select(g => new { SanBay = g.Key, SoLuong = g.Count() })
                .OrderByDescending(x => x.SoLuong)
                .Take(5)
                .ToListAsync();
            ViewData["DataDatTheoSanBay"] = JsonSerializer.Serialize(datTheoSanBay);

            // Vé huỷ theo tháng
            var veHuyTheoThang = await _context.VeMayBay
                .Where(v => v.ThoiGianDat >= tuNgay && v.ThoiGianDat <= denNgay)
                .GroupBy(v => new { v.ThoiGianDat.Year, v.ThoiGianDat.Month })
                .Select(g => new
                {
                    Thang = g.Key.Month + "/" + g.Key.Year,
                    SoVeHuy = g.Count(v => v.TrangThaiVe == "Đã huỷ"),
                    Tong = g.Count()
                }).ToListAsync();

            var tyLeHuy = veHuyTheoThang.Select(x => new
            {
                x.Thang,
                TyLe = x.Tong == 0 ? 0 : Math.Round(x.SoVeHuy * 100.0 / x.Tong, 2)
            }).ToList();
            ViewData["DataVeHuyTheoThang"] = JsonSerializer.Serialize(tyLeHuy);

            // Doanh thu theo phương thức thanh toán
            var doanhThuTheoPTTT = await _context.ThanhToan
                .Where(t => t.ThoiGianGiaoDich >= tuNgay && t.ThoiGianGiaoDich <= denNgay)
                .GroupBy(t => new { t.ThoiGianGiaoDich.Year, t.ThoiGianGiaoDich.Month })
                .Select(g => new
                {
                    Thang = g.Key.Month + "/" + g.Key.Year,
                    ChiTiet = g.GroupBy(t => t.PhuongThuc)
                        .Select(pt => new
                        {
                            Ten = pt.Key,
                            Tong = pt.Sum(t => t.SoTien)
                        }).ToList()
                }).ToListAsync();
            ViewData["DataDoanhThuTheoPTTT"] = JsonSerializer.Serialize(doanhThuTheoPTTT);

            // Bảng chi tiết tổng hợp
            var bangChiTiet = doanhThuTheoPTTT.Select(dt => new
            {
                Thang = dt.Thang,
                DoanhThu = dt.ChiTiet.Sum(x => x.Tong),
                SoVe = _context.VeMayBay.Count(v => v.ThoiGianDat.Year.ToString() + "/" + v.ThoiGianDat.Month.ToString() == dt.Thang),
                NguoiDungMoi = _context.NguoiDung.Count(n => n.TaiKhoan.NgayTao.HasValue && (n.TaiKhoan.NgayTao.Value.Year.ToString() + "/" + n.TaiKhoan.NgayTao.Value.Month.ToString()) == dt.Thang),
                TyLeHuy = tyLeHuy.FirstOrDefault(x => x.Thang == dt.Thang)?.TyLe ?? 0,
                PhuongThucThanhToan = dt.ChiTiet
            }).ToList();

            ViewData["BangChiTiet"] = bangChiTiet;

            // --- Mới thêm phần ---

            // Top 5 khách hàng mua vé nhiều nhất
            var topKhachHang = await _context.VeMayBay
                .Include(v => v.NguoiDung)
                .Where(v => v.ThoiGianDat >= tuNgay && v.ThoiGianDat <= denNgay)
                .GroupBy(v => new { v.NguoiDung.TenDangNhap, v.NguoiDung.HoTen })
                .Select(g => new
                {
                    TenDangNhap = g.Key.TenDangNhap,
                    HoTen = g.Key.HoTen,
                    SoVeDaDat = g.Count()
                })
                .OrderByDescending(x => x.SoVeDaDat)
                .Take(5)
                .ToListAsync();
            ViewData["TopKhachHang"] = topKhachHang;

            // Số vé theo trạng thái vé theo tháng
            var veTheoTrangThaiTheoThang = await _context.VeMayBay
                .Where(v => v.ThoiGianDat >= tuNgay && v.ThoiGianDat <= denNgay)
                .GroupBy(v => new { v.ThoiGianDat.Year, v.ThoiGianDat.Month, v.TrangThaiVe })
                .Select(g => new
                {
                    Nam = g.Key.Year,
                    Thang = g.Key.Month,
                    TrangThaiVe = g.Key.TrangThaiVe,
                    SoLuong = g.Count()
                })
                .ToListAsync();

            var veTheoTrangThaiTheoThangGrouped = veTheoTrangThaiTheoThang
                .GroupBy(x => $"{x.Thang}/{x.Nam}")
                .Select(g => new
                {
                    Thang = g.Key,
                    SoLuongTheoTrangThai = g.ToDictionary(x => x.TrangThaiVe, x => x.SoLuong)
                })
                .ToList();

            ViewData["VeTheoTrangThaiTheoThang"] = JsonSerializer.Serialize(veTheoTrangThaiTheoThangGrouped);

            // --- Kết thúc phần mới ---

            ViewData["TongChuyenBay"] = tongChuyenBay;
            ViewData["TongVe"] = tongVe;
            ViewData["TongDoanhThu"] = tongDoanhThu;

            return View();
        }

        public IActionResult XuatExcel(DateTime? tuNgay, DateTime? denNgay)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            var fromDate = tuNgay ?? new DateTime(DateTime.Today.Year, 1, 1);
            var toDate = denNgay?.AddDays(1).AddTicks(-1) ?? DateTime.Today.AddDays(1).AddTicks(-1);

            var chiTiet = _context.ThanhToan
                .Where(t => t.ThoiGianGiaoDich >= fromDate && t.ThoiGianGiaoDich <= toDate && t.TrangThaiThanhToan == "Thanh cong")
                .ToList()
                .GroupBy(t => new { t.ThoiGianGiaoDich.Year, t.ThoiGianGiaoDich.Month })
                .Select(g => new
                {
                    Thang = $"{g.Key.Month:D2}/{g.Key.Year}",
                    DoanhThu = g.Sum(t => t.SoTien),
                    SoVe = _context.VeMayBay.Count(v => v.ThoiGianDat.Year == g.Key.Year && v.ThoiGianDat.Month == g.Key.Month),
                    NguoiDungMoi = _context.TaiKhoan.Count(t => t.NgayTao.HasValue && t.NgayTao.Value.Year == g.Key.Year && t.NgayTao.Value.Month == g.Key.Month && t.TrangThaiTK == "HoatDong")
                })
                .ToList();

            using var package = new ExcelPackage();
            var worksheet = package.Workbook.Worksheets.Add("ThongKe");

            // Tiêu đề lớn gộp từ A1 đến D1
            worksheet.Cells["A1:D1"].Merge = true;
            worksheet.Cells["A1"].Value = "BÁO CÁO DOANH THU THEO THÁNG";
            worksheet.Cells["A1"].Style.Font.Bold = true;
            worksheet.Cells["A1"].Style.Font.Size = 16;
            worksheet.Cells["A1"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
            worksheet.Cells["A1"].Style.VerticalAlignment = OfficeOpenXml.Style.ExcelVerticalAlignment.Center;

            // Header ở dòng 3
            var headers = new[] { "Tháng", "Doanh thu", "Số vé đã đặt", "Người dùng mới" };
            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cells[3, i + 1].Value = headers[i];
            }

            // Ghi dữ liệu bắt đầu từ dòng 4 nếu có dữ liệu
            if (chiTiet.Count > 0)
            {
                for (int i = 0; i < chiTiet.Count; i++)
                {
                    worksheet.Cells[i + 4, 1].Value = chiTiet[i].Thang;
                    worksheet.Cells[i + 4, 2].Value = chiTiet[i].DoanhThu;
                    worksheet.Cells[i + 4, 3].Value = chiTiet[i].SoVe;
                    worksheet.Cells[i + 4, 4].Value = chiTiet[i].NguoiDungMoi;
                }
            }
            else
            {
                // Không có dữ liệu thì ghi dòng thông báo
                worksheet.Cells["A4:D4"].Merge = true;
                worksheet.Cells["A4"].Value = "Không có dữ liệu trong khoảng thời gian này";
                worksheet.Cells["A4"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                worksheet.Cells["A4"].Style.Font.Italic = true;
            }

            int totalRows = chiTiet.Count > 0 ? chiTiet.Count + 3 : 4;
            int totalCols = 4;

            // Định dạng header
            using (var headerRange = worksheet.Cells[3, 1, 3, totalCols])
            {
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                headerRange.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightSteelBlue);
                headerRange.Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                headerRange.Style.VerticalAlignment = OfficeOpenXml.Style.ExcelVerticalAlignment.Center;
                headerRange.Style.Border.BorderAround(OfficeOpenXml.Style.ExcelBorderStyle.Thin);
            }

            // Định dạng border toàn bảng dữ liệu (bao gồm header và dữ liệu hoặc dòng thông báo)
            using (var dataRange = worksheet.Cells[3, 1, totalRows, totalCols])
            {
                dataRange.Style.Border.Top.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                dataRange.Style.Border.Bottom.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                dataRange.Style.Border.Left.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                dataRange.Style.Border.Right.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
            }

            if (chiTiet.Count > 0)
            {
                // Căn giữa cột Tháng
                worksheet.Cells[4, 1, totalRows, 1].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;

                // Định dạng tiền tệ cho cột Doanh thu
                worksheet.Cells[4, 2, totalRows, 2].Style.Numberformat.Format = "#,##0 ₫";

                // Căn phải các cột số liệu Doanh thu, Số vé, Người dùng mới
                worksheet.Cells[4, 2, totalRows, 4].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Right;
            }

            // AutoFit cột và bật AutoFilter cho vùng dữ liệu
            worksheet.Cells[3, 1, totalRows, totalCols].AutoFilter = true;
            worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

            var bytes = package.GetAsByteArray();
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ThongKe.xlsx");
        }



        public IActionResult XuatPDF(DateTime? tuNgay, DateTime? denNgay)
        {
            var fromDate = tuNgay ?? new DateTime(DateTime.Today.Year, 1, 1);
            var toDate = denNgay?.AddDays(1).AddTicks(-1) ?? DateTime.Today.AddDays(1).AddTicks(-1);

            var chiTiet = _context.ThanhToan
                .Where(t => t.ThoiGianGiaoDich >= fromDate && t.ThoiGianGiaoDich <= toDate && t.TrangThaiThanhToan == "Đã thanh toán")
                .ToList()
                .GroupBy(t => new { t.ThoiGianGiaoDich.Year, t.ThoiGianGiaoDich.Month })
                .Select(g => new
                {
                    Thang = $"{g.Key.Month:D2}/{g.Key.Year}",
                    DoanhThu = g.Sum(t => t.SoTien),
                    SoVe = _context.VeMayBay.Count(v => v.ThoiGianDat.Year == g.Key.Year && v.ThoiGianDat.Month == g.Key.Month),
                    NguoiDungMoi = _context.TaiKhoan.Count(t => t.NgayTao.HasValue && t.NgayTao.Value.Year == g.Key.Year && t.NgayTao.Value.Month == g.Key.Month && t.TrangThaiTK == "Hoạt động")
                })
                .ToList();

            using var ms = new MemoryStream();
            using var writer = new PdfWriter(ms);
            using var pdf = new PdfDocument(writer);
            var doc = new Document(pdf, PageSize.A4);
            var font = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
            doc.SetFont(font);
            doc.Add(new Paragraph("Báo cáo thống kê"));

            var table = new Table(4).UseAllAvailableWidth();
            table.AddHeaderCell("Tháng");
            table.AddHeaderCell("Doanh thu");
            table.AddHeaderCell("Số vé");
            table.AddHeaderCell("Người dùng mới");

            foreach (var item in chiTiet)
            {
                table.AddCell(item.Thang);
                table.AddCell(item.DoanhThu.ToString("N0"));
                table.AddCell(item.SoVe.ToString());
                table.AddCell(item.NguoiDungMoi.ToString());
            }

            doc.Add(table);
            doc.Close();

            return File(ms.ToArray(), "application/pdf", "ThongKe.pdf");
        }

        public async Task<IActionResult> GuiBaoCaoQuaEmail(string email, DateTime? tuNgay, DateTime? denNgay)
        {
            var pdfFile = XuatPDF(tuNgay, denNgay) as FileContentResult;
            if (pdfFile == null)
                return BadRequest("Không thể tạo PDF.");

            using var smtp = new SmtpClient("smtp.gmail.com")
            {
                Port = 587,
                Credentials = new NetworkCredential("your-email@gmail.com", "your-app-password"),
                EnableSsl = true
            };

            var mail = new MailMessage("your-email@gmail.com", email)
            {
                Subject = "Báo cáo thống kê doanh thu",
                Body = "Vui lòng xem báo cáo thống kê trong file đính kèm."
            };

            mail.Attachments.Add(new Attachment(new MemoryStream(pdfFile.FileContents), "ThongKe.pdf"));
            await smtp.SendMailAsync(mail);

            return Ok("Đã gửi báo cáo qua email.");
        }
        [HttpPost]
        public async Task<IActionResult> GuiExcelQuaEmail(string email, DateTime? tuNgay, DateTime? denNgay)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["ErrorMessage"] = "Email không hợp lệ.";
                return RedirectToAction("ThongKe");
            }

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            var fromDate = tuNgay ?? new DateTime(DateTime.Today.Year, 1, 1);
            var toDate = denNgay?.AddDays(1).AddTicks(-1) ?? DateTime.Today.AddDays(1).AddTicks(-1);

            var chiTiet = _context.ThanhToan
                .Where(t => t.ThoiGianGiaoDich >= fromDate && t.ThoiGianGiaoDich <= toDate && t.TrangThaiThanhToan == "Thanh cong")
                .ToList()
                .GroupBy(t => new { t.ThoiGianGiaoDich.Year, t.ThoiGianGiaoDich.Month })
                .Select(g => new
                {
                    Thang = $"{g.Key.Month:D2}/{g.Key.Year}",
                    DoanhThu = g.Sum(t => t.SoTien),
                    SoVe = _context.VeMayBay.Count(v => v.ThoiGianDat.Year == g.Key.Year && v.ThoiGianDat.Month == g.Key.Month),
                    NguoiDungMoi = _context.TaiKhoan.Count(t => t.NgayTao.HasValue && t.NgayTao.Value.Year == g.Key.Year && t.NgayTao.Value.Month == g.Key.Month && t.TrangThaiTK == "HoatDong")
                })
                .ToList();

            using var package = new ExcelPackage();
            var worksheet = package.Workbook.Worksheets.Add("ThongKe");

            worksheet.Cells["A1:D1"].Merge = true;
            worksheet.Cells["A1"].Value = "BÁO CÁO DOANH THU THEO THÁNG";
            worksheet.Cells["A1"].Style.Font.Bold = true;
            worksheet.Cells["A1"].Style.Font.Size = 16;
            worksheet.Cells["A1"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
            worksheet.Cells["A1"].Style.VerticalAlignment = ExcelVerticalAlignment.Center;

            var headers = new[] { "Tháng", "Doanh thu", "Số vé đã đặt", "Người dùng mới" };
            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cells[3, i + 1].Value = headers[i];
            }

            if (chiTiet.Count > 0)
            {
                for (int i = 0; i < chiTiet.Count; i++)
                {
                    worksheet.Cells[i + 4, 1].Value = chiTiet[i].Thang;
                    worksheet.Cells[i + 4, 2].Value = chiTiet[i].DoanhThu;
                    worksheet.Cells[i + 4, 3].Value = chiTiet[i].SoVe;
                    worksheet.Cells[i + 4, 4].Value = chiTiet[i].NguoiDungMoi;
                }
            }
            else
            {
                worksheet.Cells["A4:D4"].Merge = true;
                worksheet.Cells["A4"].Value = "Không có dữ liệu trong khoảng thời gian này";
                worksheet.Cells["A4"].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                worksheet.Cells["A4"].Style.Font.Italic = true;
            }

            int totalRows = chiTiet.Count > 0 ? chiTiet.Count + 3 : 4;
            int totalCols = 4;

            using (var headerRange = worksheet.Cells[3, 1, 3, totalCols])
            {
                headerRange.Style.Font.Bold = true;
                headerRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                headerRange.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightSteelBlue);
                headerRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                headerRange.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                headerRange.Style.Border.BorderAround(ExcelBorderStyle.Thin);
            }

            using (var dataRange = worksheet.Cells[3, 1, totalRows, totalCols])
            {
                dataRange.Style.Border.Top.Style = ExcelBorderStyle.Thin;
                dataRange.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                dataRange.Style.Border.Left.Style = ExcelBorderStyle.Thin;
                dataRange.Style.Border.Right.Style = ExcelBorderStyle.Thin;
            }

            if (chiTiet.Count > 0)
            {
                worksheet.Cells[4, 1, totalRows, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                worksheet.Cells[4, 2, totalRows, 2].Style.Numberformat.Format = "#,##0 ₫";
                worksheet.Cells[4, 2, totalRows, 4].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
            }

            worksheet.Cells[3, 1, totalRows, totalCols].AutoFilter = true;
            worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

            var bytes = package.GetAsByteArray();

            // Gửi email
            using var smtp = new SmtpClient(_emailSettings.SmtpServer)
            {
                Port = _emailSettings.Port,
                Credentials = new NetworkCredential(_emailSettings.Username, _emailSettings.Password),
                EnableSsl = true
            };

            var mail = new MailMessage(_emailSettings.SenderEmail, email)
            {
                Subject = "📈 Báo cáo doanh thu hệ thống đặt vé máy bay",
                Body = $@"
Xin chào,

📊 Báo cáo doanh thu theo tháng đã được đính kèm trong tệp Excel.

🗓 Thời gian thống kê: {fromDate:dd/MM/yyyy} - {toDate:dd/MM/yyyy}

📎 Vui lòng mở tệp Excel để xem chi tiết về:
- Doanh thu
- Số vé đã đặt
- Số người dùng mới theo từng tháng

Trân trọng,
{_emailSettings.SenderName}
",
                IsBodyHtml = false
            };

            mail.Attachments.Add(new Attachment(new MemoryStream(bytes), "ThongKe.xlsx"));

            await smtp.SendMailAsync(mail);

            TempData["SuccessMessage"] = "✅ Đã gửi báo cáo Excel đến: " + email;
            return RedirectToAction("Index");
        }


    }
}

