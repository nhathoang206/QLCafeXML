# Kết quả kiểm tra Website Quản lý quán Cafe

Cập nhật sau khi nhận ảnh anh1.png và thông tin SQL Server, ngày 07/10/2026. .NET SDK 10.0.400, target net10.0, Microsoft.Data.SqlClient 6.1.6.

| Hạng mục | Kết quả |
|---|---|
| Kết nối SQL Server | Thành công: LAPTOP-Q9QL0PUF, SQL Server Authentication |
| Database QLCAFE | Đã tồn tại, đủ dữ liệu mẫu; không chạy lại CREATE/INSERT |
| Đăng nhập admin / 12345 | Thành công qua sp_DangNhap |
| Service XML / XSD / XPath / LINQ / XSLT | 42 passed, 0 failed |
| HTTP XML, form, CSRF, render view | 32 passed, 0 failed |
| SQL + HTTP bằng xác thực SQL thật | 45 passed, 0 failed |
| Tổng số ca tự động | 119 passed, 0 failed |
| Build Debug và Release | 0 Error, 0 Warning |
| Publish Release | Thành công, chứa XMLData, Schemas, XSLT |
| Kiểm tra giao diện qua ảnh trình duyệt | Chưa thực hiện; công cụ không có trình duyệt khả dụng |

## Kết nối thực tế

Ảnh anh1.png thể hiện server LAPTOP-Q9QL0PUF, tài khoản sa, SQL Server Authentication. Cấu hình đã được chuyển từ Windows Authentication sang thông tin này. Môi trường chạy báo không hỗ trợ mã hóa SQL khi Encrypt=True; cấu hình kết nối cục bộ dùng Encrypt=False. Lỗi SSPI trước đó đã được giải quyết bằng xác thực SQL.

DatabaseSetup kiểm tra QLCAFE hiện có: 6 loại món, 4 nhân viên, 10 bàn, 15 món, 3 hóa đơn và 8 chi tiết. Database đã tồn tại nên không tạo lại và không ghi đè dữ liệu.

## 45 kiểm tra SQL và HTTP

Công cụ tools/SqlVerification tạo database có tên QLCAFE_Verify_<GUID> từ SQL giảng viên, chỉ thay tên database và bỏ phần DROP database cũ. Mọi thao tác thêm/sửa/xóa và đồng bộ diễn ra trên database này. Cuối cùng công cụ dừng máy chủ kiểm tra, xóa database tạm và so sánh snapshot QLCAFE gốc trước/sau để xác minh giữ nguyên dữ liệu.

Đã kiểm tra trực tiếp SQL Server:

- Đăng nhập hợp lệ, sai mật khẩu và chuỗi SQL injection; snapshot đúng dữ liệu giảng viên.
- CRUD LoaiMon, NhanVien, Ban và Mon: thêm, đọc/tìm, sửa tiếng Việt, xóa, mã trùng. Tìm kiếm escape các ký tự %, _, [, dấu nháy; lọc loại và trạng thái món.
- Ngăn xóa dữ liệu đang được FK tham chiếu; FK sai rollback thao tác thêm.
- Lập hóa đơn, cập nhật bàn Có khách, ngăn mở trùng bàn, cộng số lượng và tự tính tổng.
- Chốt giá tại lúc gọi món: đổi giá danh mục không thay giá chi tiết cũ; hóa đơn mới dùng giá mới.
- Thêm/sửa/bỏ món cập nhật tổng; số lượng hoặc mã món sai không thay đổi hóa đơn.
- Bàn có hóa đơn mở không được đổi thành Trống; chuyển bàn/nhân viên cập nhật đúng; ngăn chuyển vào bàn đang có khách.
- Thanh toán giải phóng bàn và khóa sửa; không xóa hóa đơn đã thanh toán.
- Hủy rồi xóa hóa đơn cùng chi tiết; ngăn thanh toán hóa đơn rỗng; nhân viên sai rollback lập hóa đơn và giữ trạng thái bàn.
- SQL FOR XML PATH; SQL → XML bằng DataSet.WriteXml, kiểm tra XSD, báo cáo LINQ/XSLT.
- XML → SQL ở chế độ Gộp: thêm và cập nhật; Đồng bộ toàn bộ: phản ánh xóa và giữ bảng TaiKhoan.
- Lỗi tổng tiền hoặc FK trong import rollback toàn bộ, snapshot SQL trước/sau lỗi giống nhau.

Đã chạy ứng dụng chính với database kiểm thử và xác thực cookie/SQL thật, không dùng tài khoản test tự động để bỏ qua Login:

- Form đăng nhập thành công và render dashboard.
- Các trang 4 danh mục SQL, hóa đơn, chi tiết, Trung tâm XML, báo cáo LINQ và hướng dẫn trả 200.
- Form CRUD SQL thêm/sửa/xóa món và kiểm tra dữ liệu lưu trong database.
- Form lập hóa đơn, thêm/sửa/bỏ món, hủy/xóa hóa đơn và kiểm tra tổng tiền SQL.
- Form SQL → XML → SQL cùng kiểm tra XSD và báo cáo HTML XSLT.
- Đăng xuất chuyển về Login và ngăn truy cập dashboard.

## 42 kiểm tra service XML

Dữ liệu kiểm thử tách biệt trong artifacts/verification. Đã kiểm tra ReadXml/WriteXml không mất dữ liệu, CRUD 4 danh mục bằng XmlDocument và XDocument, tìm/lọc, XPath node/count/sum, join/group/Sum báo cáo, XSD, FK, tổng tiền, trạng thái, ngày sinh, XML sai, DTD/entity, phiên bản cũ và sao lưu. Ba XSLT tạo HTML đúng, lọc Data và escape ký tự đặc biệt.

Doanh thu mẫu từ XML là 275.000 đ; HD001 là 75.000 đ; Bạc xỉu bán 3 ly/90.000 đ.

## 32 kiểm tra HTTP XML và render views

Đã kiểm tra Login, chuyển hướng khi chưa đăng nhập, CSRF 400, các route XML, 4 danh mục ở hai chế độ XML, form CRUD XML thực tế, lỗi giá âm, XPath scalar, XSD sai, tham số XSLT và CSP. Views dashboard, danh sách/chi tiết hóa đơn đã thanh toán hoặc đang mở được render với fixture. Các kiểm tra này bổ sung cho các luồng SQL thật phía trên.

Không còn chặn kết nối SQL. Bố cục hình ảnh desktop/mobile cần xem trực tiếp trên trình duyệt vì môi trường công cụ không có trình duyệt khả dụng.
