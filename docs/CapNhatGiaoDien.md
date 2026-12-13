# Cập nhật giao diện Cafe XML — 07/10/2026

- Thêm 15 ảnh đồ uống và 1 ảnh không gian quán trong wwwroot/images. Ảnh dùng ở đăng nhập, dashboard, thực đơn, thư viện chọn ảnh khi sửa món, chi tiết hóa đơn và HTML XSLT.
- Giữ nguyên tên HinhAnh .jpg trong SQL/XML giảng viên; CafeImages ánh xạ sang ảnh PNG cục bộ. Danh sách tài sản và prompt ở Bo-anh-CafeXML.md (imagegen tích hợp).
- Thực đơn dạng thẻ ảnh, tên loại, mô tả, giá, trạng thái, nút sửa/xóa; bộ lọc và các nguồn SQL/XmlDocument/XDocument vẫn hoạt động.
- HTML thực đơn tải xuống nhúng ảnh cục bộ vào tệp, có thể mở ngoại tuyến.
- Dashboard có ảnh nền quán, doanh thu, sơ đồ bàn, biểu đồ và món bán nhiều tính từ hóa đơn đã thanh toán.
- Thêm giao diện xanh trầm/kem/gỗ, biểu tượng SVG, bố cục cho điện thoại, giảm hiệu ứng khi thiết bị yêu cầu.
- Bỏ Hướng dẫn trình bày khỏi menu. Không thay đổi nghiệp vụ hoặc database QLCAFE gốc.

## Kiểm tra

- Build Release: 0 Warning, 0 Error.
- tools/Verification: 42 passed, 0 failed (DOM, XDocument, LINQ, XPath, XSD, XSLT và nghiệp vụ XML).
- tools/SqlVerification: 45 passed, 0 failed (SQL, hóa đơn, đăng nhập cookie và biểu mẫu HTTP). Kiểm thử trên database riêng; QLCAFE gốc được xác nhận giữ nguyên.
- Đăng nhập SQL thật admin / 12345 và kiểm tra 14 đường dẫn trang: HTTP 200.
- 15 ảnh món và 1 ảnh quán: HTTP 200, Content-Type image/png.
- HTML XSLT tải xuống lọc M001: xác nhận ảnh nhúng base64 có chữ ký PNG hợp lệ và không còn tham chiếu ảnh ngoài tệp.
- Đã mở và kiểm tra từng ảnh tạo ra. Môi trường không có trình duyệt trong công cụ CUA nên chưa xác minh trực quan toàn bộ bố cục bằng trình duyệt tự động.

Website chạy tại http://localhost:5109. Nếu đang mở bản cũ, tải lại bằng Ctrl+F5.
