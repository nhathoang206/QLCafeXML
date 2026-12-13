# QLCafeXML V2

Website quản lý quán cà phê bằng ASP.NET Core MVC, .NET 10, SQL Server, XmlDocument, XDocument, XSD, XPath, LINQ và XSLT.

Mở **QLCafeXML.slnx** bằng **Visual Studio màu tím**, đặt QLCafeXML làm Startup Project, chọn **IIS Express**, bấm **F5**. Địa chỉ HTTP trong cấu hình hiện tại: http://localhost:63446.

Kết nối SQL được giữ trong **QLCafeXML/appsettings.Local.json**, không đưa lên Git hoặc bản publish. Trong Development, ứng dụng tự thử nâng cấp schema V2 lúc khởi động; nếu SQL chưa bật, bật dịch vụ rồi chạy lại ứng dụng. Các tài khoản cũ giữ nguyên mật khẩu sử dụng; mật khẩu trong database được chuyển thành hash.

Chi tiết chức năng, migration, bản sao lưu và kiểm thử: [docs/NangCapV2.md](docs/NangCapV2.md).

Kết quả kiểm thử trên IIS Express ngày 09/12/2026: [110 ca tự động và 46 bước thực tế](docs/KiemThuToanDien_20261209.md).

```powershell
dotnet restore QLCafeXML
dotnet run --project tools/DatabaseSetup -- --upgrade
dotnet run --project QLCafeXML --launch-profile http
```

Kiểm tra không cần mạng/database:

```powershell
dotnet run --project tools/Verification
dotnet run --project tools/HttpVerification
```

Kiểm tra SQL trên database tạm khi SQL Server sẵn sàng:

```powershell
dotnet run --project tools/UpgradeVerification
```

Migration không xóa database. Dữ liệu nghiệp vụ được sao lưu trước nâng cấp và trước mỗi lần đồng bộ XML. Báo cáo doanh thu dùng ngày thu tiền; dữ liệu lịch sử dùng ngày lập ước tính có đánh dấu.

Khi áp dụng bản nâng cấp vào dự án cũ, dùng gói ApDungNangCapQLCafeXML.ps1: kiểm tra checksum, dừng nếu mã nguồn đã thay đổi, sao lưu file trước khi ghi và giữ cấu hình kết nối riêng. Không cần file ZIP.
