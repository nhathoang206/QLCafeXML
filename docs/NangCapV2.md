# Nâng cấp QLCafeXML V2

Dự án tiếp tục sử dụng ASP.NET Core MVC, .NET 10, SQL Server và XML. Mở QLCafeXML.slnx bằng Visual Studio màu tím, đặt QLCafeXML làm Startup Project, chọn profile http và bấm F5.

## Thay đổi đã triển khai

- Kiểm tra hai chiều trạng thái bàn và hóa đơn. Không chấp nhận bàn Có khách khi không có hóa đơn đang mở.
- Thêm ngày thanh toán, cờ ngày lịch sử ước tính, phương thức thanh toán và tiền khách đưa. Thống kê doanh thu theo ngày thu tiền, dùng múi giờ Việt Nam.
- Thanh toán tiền mặt kiểm tra tiền khách đưa; giao diện tính tiền thừa. Hỗ trợ ghi nhận chuyển khoản sau khi nhân viên xác nhận đã nhận tiền.
- Màn hình bàn phục vụ mở đúng hóa đơn theo bàn, mở bàn trống và chọn món nhanh bằng ảnh.
- Bản in 80 mm lấy snapshot SQL hiện tại, tạo XML trong bộ nhớ và chuyển XSLT. Không phụ thuộc lần xuất XML trước.
- Nhân viên xem thực đơn, chi tiết món và in hóa đơn; các thao tác quản trị vẫn kiểm tra quyền ở server.
- Quản lý tài khoản, liên kết nhân viên, đổi mật khẩu và khóa tài khoản. Băm mật khẩu bằng PasswordHasher của ASP.NET Core. Thu hồi phiên cũ khi tài khoản thay đổi và bảo vệ quản trị viên cuối cùng.
- Giới hạn 10 yêu cầu đăng nhập mỗi phút theo IP; giữ kiểm tra CSRF và cookie HttpOnly.
- Xem trước thêm, sửa, xóa khi nhập XML. Kiểm tra phiên bản SQL và XML trước áp dụng. Mỗi lần nhập lưu bản dữ liệu trước thay đổi trong cùng transaction.
- Nhật ký SQL lưu người thao tác, đối tượng và hành động. Trang sao lưu cho phép tải XML trước đồng bộ và đưa lại qua luồng xem trước để phục hồi.
- Cây DOM trong Trung tâm XML và chức năng phục hồi bản sao lưu XML. Nội dung cây hiển thị bằng textContent, không đưa dữ liệu XML vào HTML thô.
- Phân trang danh mục, giữ bộ lọc; SQL dùng OFFSET/FETCH. Với XML, sắp xếp toàn bộ trước phân trang.
- 15 ảnh thực đơn chuyển sang WebP, tổng dung lượng từ 32.635.854 xuống 1.056.514 byte, giảm khoảng 96,8%. Ảnh PNG gốc giữ trong mã nguồn và được loại khỏi bản publish.

## Nâng cấp SQL

Sql/UpgradeV2.sql bổ sung các cột và bảng SchemaVersions, AuditLog, DataBackups, các index và ràng buộc ngày thu tiền. DatabaseMigration áp dụng script trong transaction, tạo bản sao dữ liệu nghiệp vụ trước nâng cấp và chuyển mật khẩu cũ sang hash. Không chạy phần DROP DATABASE của SQL gốc.

Khi chạy profile Development trong Visual Studio, Database:AutoUpgrade bật mặc định: ứng dụng thử nâng cấp một lần lúc khởi động. Nếu SQL chưa sẵn sàng, ứng dụng ghi log và vẫn mở trang đăng nhập. Sau khi bật SQL Server, chạy lại ứng dụng.

Cũng có thể chạy công cụ riêng từ thư mục chứa solution:

```powershell
dotnet run --project tools/DatabaseSetup -- --upgrade
```

Script SQL riêng chỉ nâng cấp cấu trúc; phần chuyển mật khẩu sang hash được thực hiện trong DatabaseMigration bằng C#. Sau khi nâng cấp, sử dụng mã nguồn V2 để đăng nhập. Mật khẩu hiện có được giữ nguyên giá trị sử dụng; mật khẩu mới cần 8–100 ký tự, có chữ và số.

Dữ liệu cũ chưa lưu ngày thu tiền nên ngày lập được dùng làm ngày thu ước tính và đánh dấu NgayThanhToanUocTinh. Các lần thanh toán mới ghi thời gian thực tế.

ConnectionStrings:QLCAFE đặt trong appsettings.Local.json, User Secrets hoặc biến môi trường ConnectionStrings__QLCAFE. appsettings.Local.json không được commit hoặc publish. Bản chia sẻ appsettings.json để trống kết nối. Bản nâng cấp giữ lại cấu hình kết nối cũ ở file local khi áp dụng vào dự án gốc.

## Kiểm tra

```powershell
dotnet run --project tools/Verification
dotnet run --project tools/HttpVerification
dotnet run --project tools/UpgradeVerification
```

Verification kiểm tra dữ liệu XML, XSD, DOM, XDocument, LINQ, XPath, XSLT, phục hồi và các quy tắc mới. HttpVerification chạy MVC/Razor, CSRF, phân quyền và giới hạn đăng nhập trong bộ nhớ. Nó dùng dữ liệu SQL giả lập chỉ đọc, không thay thế kiểm thử SQL thật.

UpgradeVerification cần kết nối SQL thật. Công cụ tạo database riêng có tiền tố QLCafe_UpgradeVerify_, kiểm tra migration, tài khoản, hóa đơn và đồng bộ, sau đó xóa đúng database kiểm thử. Công cụ so sánh dữ liệu QLCAFE trước/sau để xác minh không thay đổi dữ liệu gốc.

Migration V2 đã được xác nhận khi chạy ứng dụng trên IIS Express: đăng nhập SQL thật thành công, có nhật ký Database.Upgrade và bản sao lưu trước nâng cấp. Bộ UpgradeVerification chạy từ tiến trình công cụ vẫn chưa kết nối được SQL (Named Pipes lỗi 40), nên chưa xác nhận đầy đủ bộ kiểm thử trên database riêng. Xem docs/KiemThuToanDien_20261209.md để biết phạm vi thực thi và các giới hạn còn lại.
