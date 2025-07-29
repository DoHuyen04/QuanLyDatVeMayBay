using QLDatVeMayBay.Models;

namespace QLDatVeMayBay.Services
{
    public class EmailHelper
    {
        public static string TaoNoiDungVeHTML(VeMayBay ve)
        {
            var qrUrl = $"https://api.qrserver.com/v1/create-qr-code/?data=VeID:{ve.IDVe};CB:{ve.ChuyenBay?.IDChuyenBay};Nguoi:{ve.NguoiDung?.HoTen}&size=160x160";

            return $@"
            <div style='font-family:Segoe UI, sans-serif; background:#f9fafb; padding:30px;'>
                <div style='max-width:700px; margin:auto; background:white; padding:30px; border-radius:16px; box-shadow:0 8px 30px rgba(0,0,0,0.1);'>
                    <h2 style='text-align:center; color:#2c7a7b;'>🎫 Vé Máy Bay</h2>
                    <p style='text-align:center; font-size:14px;'>Mã vé: <strong>#{ve.IDVe}</strong></p>

                    <table style='width:100%; font-size:15px; margin-top:20px;'>
                        <tr>
                            <td><strong>👤 Hành khách:</strong></td><td>{ve.NguoiDung?.HoTen}</td>
                        </tr>
                        <tr>
                            <td><strong>✈️ Chuyến bay:</strong></td><td>{ve.ChuyenBay?.IDChuyenBay} - {ve.ChuyenBay?.MayBay?.TenHangHK}</td>
                        </tr>
                        <tr>
                            <td><strong>🪑 Ghế:</strong></td><td>{ve.Ghe?.HangGhe}</td>
                        </tr>
                        <tr>
                            <td><strong>📅 Thời gian đặt:</strong></td><td>{ve.ThoiGianDat:dd/MM/yyyy HH:mm}</td>
                        </tr>
                        <tr>
                            <td><strong>📍 Từ:</strong></td><td>{ve.ChuyenBay?.SanBayDiInfo?.TenSanBay}</td>
                        </tr>
                        <tr>
                            <td><strong>📍 Đến:</strong></td><td>{ve.ChuyenBay?.SanBayDenInfo?.TenSanBay}</td>
                        </tr>
                        <tr>
                            <td><strong>📌 Trạng thái:</strong></td><td>{ve.TrangThaiVe}</td>
                        </tr>
                    </table>

                    <div style='text-align:center; margin-top:30px;'>
                        <p style='font-weight:600;'>🔳 Mã QR Check-in</p>
                        <img src='{qrUrl}' alt='QR Code' style='border:1px solid #ccc; padding:5px; background:#fff; border-radius:8px;'/>
                        <p style='font-size:13px; color:gray;'>Quét mã tại quầy làm thủ tục</p>
                    </div>

                    <hr style='margin:30px 0;'/>
                    <p style='text-align:center; font-size:13px; color:#999;'>Cảm ơn bạn đã sử dụng dịch vụ của chúng tôi!</p>
                </div>
            </div>";
        }
    }
}
