# Kết quả kiểm thử QLCafeXML trên IIS Express

Ngày kiểm thử: **09/12/2026**, múi giờ Việt Nam.

Mã nguồn được kiểm tra: `C:\Users\nhath\Documents\Codex\2026-12-08\new-chat\QLCafeXML`.

Ứng dụng chạy bằng **IIS Express trong Visual Studio**, địa chỉ kiểm thử `http://localhost:63446/`. Đăng nhập quản trị thành công và đọc được dữ liệu SQL thật.

## Kết quả

| Nhóm | Kết quả | Phạm vi được xác nhận |
|---|---:|---|
| Verification | **66 đạt, 0 lỗi** | XML, XSD, XPath, DOM, XDocument, LINQ, XSLT, sao lưu, phục hồi và quy tắc nghiệp vụ |
| HttpVerification | **44 đạt, 0 lỗi** | MVC/Razor trong bộ nhớ; CSRF, phân quyền, phiên bản XML, tải tệp và giới hạn 5 MB; dùng fixture SQL chỉ đọc |
| Giao diện thực tế trên IIS | **46 bước đạt** | Các trang chính; ghi SQL, gọi món, thanh toán, hủy, bản in, đồng bộ và khôi phục dữ liệu |
| Build Debug | **0 cảnh báo, 0 lỗi** | Bản sửa đã được nạp lại vào IIS Express |
| Publish Release | **Thành công** | Không kèm cấu hình SQL riêng; ảnh thực đơn PNG lớn không nằm trong publish |
| Cú pháp UpgradeV2.sql | **0 lỗi** | Kiểm tra bằng SQL Server ScriptDom; kết quả cú pháp không thay thế kiểm thử thực thi migration |
| UpgradeVerification trên database riêng | **Bị chặn trước khi tạo database thử** | Tiến trình công cụ không kết nối được SQL: Named Pipes, lỗi 40 |

Tổng cộng **110 ca tự động đạt** và **46 bước kiểm tra giao diện thực tế đạt**. Đây là phạm vi đã thực thi; kết quả không phải cam kết mọi trường hợp có thể xảy ra đều đã được kiểm chứng.

## Những gì đã kiểm tra trên IIS và SQL thật

| Mã | Bước kiểm tra | Kết quả |
|---|---|---|
| UI-01 | Trang bàn phục vụ | Đạt |
| UI-02 | Danh sách hóa đơn | Đạt |
| UI-03 | Danh mục loại món | Đạt |
| UI-04 | Danh mục nhân viên | Đạt |
| UI-05 | Thực đơn đồ uống | Đạt |
| UI-06 | Danh mục bàn | Đạt |
| UI-07 | Quản lý tài khoản | Đạt: mở và đọc danh sách; không đổi mật khẩu tài khoản thật |
| UI-08 | Nhật ký thay đổi | Đạt: có bản ghi migration V2 |
| UI-09 | Danh sách sao lưu SQL | Đạt: có bản sao lưu trước migration và trước đồng bộ |
| UI-10 | Trung tâm XML | Đạt |
| UI-11 | Báo cáo LINQ | Đạt: 275.000đ, 8 dòng chi tiết, 9 phần đã bán |
| UI-12 | Biểu mẫu đổi mật khẩu | Đạt: hiển thị; không thực hiện đổi mật khẩu thật |
| UI-13 | Xuất SQL → XML làm mốc khôi phục | Đạt: 6 bảng nghiệp vụ, không có TaiKhoan; nội dung XML giữ nguyên so với trước kiểm tra |
| UI-14 | XPath `count(/NewDataSet/Mon)` | Đạt: trả 15 |
| UI-15 | XSD từ chối giá âm | Đạt: báo lỗi MinInclusive; không ghi vào tệp |
| UI-16 | Thêm loại món SQL có mã riêng | Đạt |
| UI-17 | Sửa loại món và hiển thị ký tự HTML | Đạt: chuỗi `<b>` được hiển thị dưới dạng văn bản |
| UI-18 | Ngày sinh tương lai | Đạt: trình duyệt chặn ngày 2099, max là 09/12/2026 |
| UI-19 | Thêm nhân viên SQL có mã riêng | Đạt |
| UI-20 | Bàn Có khách nhưng không có hóa đơn | Đạt: server từ chối |
| UI-21 | Thêm bàn trống SQL có mã riêng | Đạt |
| UI-22 | Giá món âm | Đạt: ràng buộc biểu mẫu không chấp nhận |
| UI-23 | Thêm món SQL có mã riêng | Đạt |
| UI-24 | Tìm món theo mã vừa tạo | Đạt: đúng 1 kết quả |
| UI-25 | Chi tiết món và ảnh | Đạt: ảnh tải được |
| UI-26 | Sửa giá món thử | Đạt: từ 12.500đ thành 15.000đ |
| UI-27 | Mở hóa đơn cho bàn thử | Đạt: HD004, bàn chuyển sang Có khách |
| UI-28 | Gọi hai phần món thử | Đạt: tổng 30.000đ |
| UI-29 | Sửa số lượng thành ba | Đạt: tổng 45.000đ |
| UI-30 | Bỏ dòng món vừa tạo | Đạt: hóa đơn trở về trống |
| UI-31 | Khách đưa 10.000đ cho hóa đơn 30.000đ | Đạt: từ chối thanh toán, hóa đơn vẫn mở |
| UI-32 | Khách đưa 50.000đ | Đạt: thanh toán, ghi tiền thừa 20.000đ và khóa giao diện sửa |
| UI-33 | Bản in hóa đơn lấy dữ liệu SQL mới nhất | Đạt: đúng HD004, ngày thu tiền, món, tổng, khách đưa và tiền thừa; không cần xuất XML trước đó |
| UI-34 | Thanh toán giải phóng bàn | Đạt: bàn trở về Trống |
| UI-35 | Thanh toán hóa đơn không có món | Đạt: server từ chối |
| UI-36 | Hủy hóa đơn thử HD005 | Đạt |
| UI-37 | Hủy hóa đơn giải phóng bàn | Đạt |
| UI-38 | Ghi nhận chuyển khoản trên HD006 | Đạt: hóa đơn Đã thanh toán, tổng 15.000đ; không thực hiện giao dịch ngân hàng |
| UI-39 | Bản in chuyển khoản | Đạt: ghi đúng phương thức, số lượng và ngày thu |
| UI-40 | Xem trước khôi phục từ XML gốc | Đạt: đúng 9 thay đổi, tất cả chỉ xóa dữ liệu thử đã tạo |
| UI-41 | Áp dụng khôi phục dữ liệu nghiệp vụ | Đạt: nội dung trang Tổng quan trùng hoàn toàn với trước thử |
| UI-42 | Kiểm tra lại lỗi version sau sửa và restart IIS | Đạt: chỉ còn thông báo nghiệp vụ đúng |
| UI-43 | Phân trang SQL | Đạt: 12 món ở trang 1, 3 món ở trang 2 |
| UI-44 | Sắp xếp giá SQL tăng dần | Đạt: thứ tự tăng đúng trên trang đầu |
| UI-45 | Tìm ký tự `%` | Đạt: không bị coi là wildcard, trả 0 món |
| UI-46 | Lọc loại L001 | Đạt: đúng 5 món cà phê |

Không phát hiện ảnh hỏng hoặc tràn ngang trên các trang desktop đã mở. Chưa kiểm tra lại bố cục điện thoại trong phiên này.

## Lỗi phát hiện và đã sửa

### QA-001 — Thông báo version XML xuất hiện trên biểu mẫu SQL

Khi lưu bàn ở trạng thái Có khách mà chưa có hóa đơn, server từ chối đúng nhưng hiển thị thêm `The version field is required.`. Tham số `version` không nullable bị MVC tự đánh dấu bắt buộc, trong khi biểu mẫu SQL không cần khóa phiên bản XML.

Đã sửa `CatalogController.Save` và `Delete` để nhận phiên bản tùy chọn. Nhánh XML vẫn chuyển phiên bản vào cơ chế chống ghi đè và từ chối phiên bản thiếu/sai. Hai ca hồi quy MVC xác nhận biểu mẫu SQL không còn thông báo thừa và không làm mất bảo vệ ghi XML. Đã build, khởi động lại IIS và thử lại tình huống lỗi thực tế: đạt.

### QA-002 — Dữ liệu thử thêm trùng ngày thanh toán

Bộ Verification trước đây thêm XElement NgayThanhToan mới vào hóa đơn đã có trường này sau nâng cấp V2, làm ca lọc ngày thu tiền thất bại vì XSD. Đây là lỗi tạo dữ liệu thử. Đã sửa để cập nhật trường hiện có và giữ thứ tự XSD; các ca ngày thanh toán và tiền khách đưa kiểm tra đúng thông báo nghiệp vụ. Chạy lại đạt 66/66.

Đồng thời mở rộng bộ MVC từ 28 lên 44 ca, bổ sung kiểm thử multipart upload, tệp quá 5 MB, tệp sai đuôi, XML sai XSD, DTD, phiên bản lỗi, thiếu bước xem trước, tải XML/XSD và truy cập khi chưa đăng nhập.

## Dữ liệu và dấu vết kiểm thử

Các mã thử: `QA261209`, `QN261209`, `QB261209`, `QM261209`; hóa đơn thử `HD004`, `HD005`, `HD006`. Đã dọn 7 bản ghi chính và 2 dòng chi tiết bằng luồng xem trước đồng bộ, sau khi xác nhận không có thay đổi ngoài những mã này.

Dữ liệu nghiệp vụ sau khôi phục: **6 loại, 4 nhân viên, 10 bàn, 15 món, 3 hóa đơn đã thanh toán, tổng doanh thu 275.000đ**, không còn hóa đơn đang phục vụ. Nội dung Tổng quan sau khôi phục khớp nội dung trước kiểm thử.

Nhật ký thao tác và bản sao lưu trước đồng bộ được giữ làm dấu vết kiểm thử. Không tuyên bố toàn bộ database giống từng byte trước kiểm tra, vì các bảng audit/backup có thêm dữ liệu.

Migration V2 đã được xác nhận trên IIS qua đăng nhập SQL thật, các trang quản trị mới và bản ghi `Database.Upgrade` lúc **04:42:05 ngày 09/12/2026** cùng bản sao lưu trước nâng cấp. Điều này khác với bộ kiểm thử migration trên database riêng, vốn vẫn chưa kết nối được từ tiến trình công cụ.

## Giới hạn còn lại

- UpgradeVerification bị chặn bởi kết nối Named Pipes lỗi 40 trước khi tạo database thử. Chưa chứng minh được toàn bộ ca rollback, chạy lại migration và thao tác tài khoản trên database riêng bằng bộ công cụ này.
- Sau 46 bước giao diện, phiên trình duyệt ChatGPT mất kết nối ở bước tải bản sao lưu SQL. Chưa xác nhận nội dung tệp sao lưu SQL tải qua trình duyệt và chưa đăng nhập tài khoản nhân viên trên IIS trong phiên này. Phân quyền nhân viên đã được kiểm tra qua MVC với fixture.
- Tiến trình công cụ cũng bị từ chối socket khi thử HTTP trực tiếp tới IIS. Không thay đổi firewall, quyền truy cập hoặc cấu hình bảo mật để vượt giới hạn này.
- Chưa chạy thử tải nhiều người dùng, đua dữ liệu đồng thời, kiểm tra máy in vật lý, bố cục điện thoại và quét NuGet vulnerability trực tuyến đầy đủ.

## Chạy lại

Tại thư mục chứa `QLCafeXML.slnx`:

```powershell
dotnet run --project tools/Verification -c Release
dotnet run --project tools/HttpVerification -c Release
dotnet run --project tools/UpgradeVerification -c Release
```

Nhật ký của lần chạy này nằm trong `artifacts/test-20261209/`. Ma trận từng ca: [MaTranKiemThu_20261209.csv](MaTranKiemThu_20261209.csv).

Để kiểm tra web, chọn **IIS Express** trong Visual Studio và chạy dự án. Bản đang mở đã nạp bản sửa QA-001.
