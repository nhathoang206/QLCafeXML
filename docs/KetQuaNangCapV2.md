# Kết quả kiểm tra nâng cấp V2

Ngày kiểm tra: 08–09/12/2026.

| Bộ kiểm tra | Kết quả | Phạm vi |
|---|---|---|
| Verification | 66 đạt, 0 lỗi | XML, XSD, XPath, DOM, XDocument, LINQ, XSLT, sao lưu và quy tắc nghiệp vụ |
| HttpVerification | 44 đạt, 0 lỗi | MVC/Razor trong bộ nhớ, phân trang, CSRF, phân quyền, upload XML, bản in, WebP và giới hạn đăng nhập |
| Kiểm thử IIS thực tế | 46 bước đạt | CRUD SQL, hóa đơn, thanh toán, hủy, bản in và khôi phục dữ liệu nghiệp vụ |
| ScriptDom SQL parser | 0 lỗi cú pháp | Sql/UpgradeV2.sql |
| UpgradeVerification | Chưa thực thi trên database riêng | Kết nối SQL của tiến trình công cụ báo Named Pipes lỗi 40; không tính vào các ca đã đạt |

HttpVerification dùng fixture SQL chỉ đọc để kiểm tra controller và view. Kết quả này không chứng minh câu lệnh SQL hoặc xác thực với database thật đã hoạt động. Bộ kiểm thử SQL riêng nằm tại tools/UpgradeVerification và cần chạy khi có kết nối SQL Server.

Migration V2 đã được xác nhận trên IIS Express qua đăng nhập, các trang quản trị mới và nhật ký Database.Upgrade lúc 04:42:05 ngày 09/12/2026, có bản sao lưu trước nâng cấp. Bộ kiểm thử SQL trên database riêng vẫn bị giới hạn kết nối. Xem [báo cáo kiểm thử toàn diện](KiemThuToanDien_20261209.md) để phân biệt phạm vi đã chạy và phần chưa xác minh.

Các lỗi được kiểm tra bổ sung gồm: bàn Có khách không có hóa đơn mở; ngày thu tiền trước ngày lập; tiền mặt chưa đủ; lọc doanh thu theo ngày thanh toán; phục hồi XML sai đường dẫn hoặc sai phiên bản; nhân viên truy cập chức năng quản trị; bản in lấy snapshot mới mà không cần xuất XML ra đĩa.

Ảnh thực đơn: 32.635.854 byte PNG → 1.056.514 byte WebP, giảm khoảng 96,8%.

Đã nâng dependency System.Security.Cryptography.Pkcs từ 9.0.11 lên 9.0.21, bản vá cho hai cảnh báo được Visual Studio phát hiện: [GHSA-2fmv-rv2c-59x7](https://github.com/advisories/GHSA-2fmv-rv2c-59x7) và [GHSA-846f-f764-76mx](https://github.com/advisories/GHSA-846f-f764-76mx). Restore kiểm thử dùng cache NuGet cục bộ vì môi trường chặn truy cập nuget.org; chưa thực hiện được quét vulnerability trực tuyến đầy đủ sau thay đổi.
