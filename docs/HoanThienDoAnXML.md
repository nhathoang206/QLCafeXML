# WEBSITE QUẢN LÝ QUÁN CAFE – MÔN CÔNG NGHỆ XML

Hoàn thiện trên project QLCafeXML hiện hữu. Giữ giao diện Cafe XML, các ảnh, đăng nhập, dashboard, chi tiết món và các luồng đang chạy. Đối chiếu Mau bao cao.docx (class TaoXML, DataTable/DataSet, DOM, XSD, XslCompiledTransform), bài 4a/4b, bài 5/6, XPath, bài XSLT và Quanlyquancafe.sql.

## Các file thêm/sửa

Thêm Services/XmlLinqService.cs, XmlSchemaValidator.cs, XmlXPathService.cs, XmlXsltService.cs; tools/Check-XmlErrors.ps1 và tài liệu này.

Sửa Services/XmlCafeService.cs, SqlCafeService.cs, InvoiceService.cs, UiErrors.cs; Controllers/CatalogController.cs, InvoicesController.cs, XmlController.cs; Models/CafeSchema.cs; Views/Shared/_Layout.cshtml, Views/Catalog/Index.cshtml, Detail.cshtml, Views/Xml/Index.cshtml, Report.cshtml; XSLT/ThucDon.xslt, NhanVien.xslt; tools/Verification/Program.cs, tools/SqlVerification/Program.cs.

Bỏ bốn tệp scaffold không được sử dụng: Models/ErrorViewModel.cs, Views/Shared/Error.cshtml, Views/Home/Privacy.cshtml và Views/Shared/_ValidationScriptsPartial.cshtml. Trang lỗi thực tế vẫn là Views/Shared/Problem.cshtml, qua CafeExceptionFilter và /Home/Error.

## Bổ sung và sửa lỗi

- Thống nhất LoaiMon thành “Loại món” trên website.
- Thực đơn thêm khoảng giá; SQL dùng tham số, XmlDocument đọc XML thật, XDocument lọc/sắp xếp trực tiếp trên XElement. Giữ tìm kiếm, loại, trạng thái và thứ tự hiện có.
- Trung tâm XML giữ bố cục và bổ sung demo tìm tên, lọc loại, giá dưới 30.000, khoảng giá, giá tăng/giảm và thống kê theo loại từ XML. Loại chưa có món vẫn có số lượng 0.
- Các ví dụ XPath gồm //Mon, //Mon[DonGia < 30000], //Mon[MaLoai='L001']; nhận cả biểu thức tùy nhập, node/count/sum và báo lỗi cú pháp.
- XSD validation thật, có dòng lỗi; thiếu schema cũng được thông báo. Chỉ xuất thông báo “✓ XML hợp lệ theo XSD” sau validation và kiểm tra nghiệp vụ.
- Báo cáo LINQ tìm một phần mã hóa đơn, kiểm tra khoảng ngày; số phần đã bán lấy Sum(SoLuong) của hóa đơn thanh toán, tách với số loại món khác nhau.
- XSLT vẫn dùng XslCompiledTransform với tham số Data; thực đơn thêm STT, nhân viên bổ sung ngày sinh. Ảnh nhúng trong HTML thực đơn tải xuống vẫn hoạt động.
- Ngăn đặt bàn Có khách khi chưa có hóa đơn; ngăn sửa trạng thái khác Có khách khi có hóa đơn đang phục vụ. Validate mã/số lượng/trạng thái phía server; các giao dịch hóa đơn và import vẫn rollback khi lỗi.
- Bốn service chuyên trách được gọi qua XmlCafeService hiện có; giữ cùng đường dẫn XML, gate, khóa phiên bản SHA256, kiểm tra hợp lệ, sao lưu và ghi nguyên tử. Không tạo project hoặc thay kiến trúc lưu trữ.

## Vị trí dữ liệu và công nghệ

| Nội dung | Vị trí trong QLCafeXML | Code thực tế |
|---|---|---|
| XML chính | XMLData/QLCAFE.xml | ReadXml/WriteXml, 6 bảng nghiệp vụ |
| Sao lưu | XMLData/Backups | Bản trước mỗi lần ghi |
| XSD | Schemas/QLCAFE.xsd | Kiểu dữ liệu, key/keyref, độ dài, trạng thái |
| XSLT | XSLT/ThucDon.xslt, NhanVien.xslt, HoaDon.xslt | Template/for-each/value-of/sort/tham số Data |
| SQL → XML | SqlCafeService.Snapshot + XmlCafeService.Export | SqlDataAdapter + DataSet.WriteXml |
| XML → SQL | XmlCafeService.WithSnapshot + SqlCafeService.Import | DataSet.ReadXml, UPDATE/INSERT, transaction |
| XmlDocument CRUD | Services/XmlCafeService.cs, nhánh dom | Load, XmlElement, CreateElement, AppendChild, ReplaceChild, RemoveChild; ghi XML thật |
| XDocument CRUD | Services/XmlCafeService.cs, nhánh linq | XDocument.Load, XElement, Add/ReplaceWith/Remove |
| LINQ tìm/lọc/sort/thống kê | Services/XmlLinqService.cs | Descendants, Where, Select, OrderBy/OrderByDescending, GroupBy, Count |
| Báo cáo join 5 bảng | XmlCafeService.Report | XDocument, join/where/orderby/group/Sum |
| XPath | Services/XmlXPathService.cs | XmlDocument.CreateNavigator, Evaluate, XPathNodeIterator |
| XSD validation | Services/XmlSchemaValidator.cs | XmlReaderSettings.ValidationType=Schema, ValidationEventHandler |
| XML + XSLT → HTML | Services/XmlXsltService.cs | XslCompiledTransform.Load/Transform, XsltArgumentList |

TaiKhoan không xuất vào XML vì chứa mật khẩu. Đăng nhập vẫn dùng SQL/sp_DangNhap; import giữ nguyên tài khoản và các procedures/views. Gộp là chế độ mặc định, giữ bản ghi SQL khác; chế độ thay thế toàn bộ vẫn cần xác nhận rõ từ người dùng.

## Kiểm tra

| Bộ kiểm tra | Kết quả |
|---|---|
| Verification: DOM, XDocument, LINQ, XPath, XSD, XSLT, lỗi và đọc lại XML | 55 passed, 0 failed |
| SqlVerification: CRUD đủ 4 biểu mẫu, hóa đơn, đồng bộ và cookie/SQL authentication | 51 passed, 0 failed |
| Smoke-Http: route, CSRF, CRUD XML, report, render view | 32 passed, 0 failed |
| Check-XmlErrors: SQL ngắt ở fixture, XML/XSD/XPath/XSLT lỗi qua HTTP | 54 passed, 0 failed |
| Check-DrinkNavigation: 15 món ở SQL/DOM/XDocument, lọc loại/sort/404 | 76 passed, 0 failed |
| Tổng | 268 passed, 0 failed |

Kiểm thử ghi dữ liệu SQL trên database QLCAFE_Verify_GUID, sau đó dọn database và xác nhận snapshot QLCAFE gốc giữ nguyên. Các lỗi file được tạo trong artifacts/verification, phục hồi trong finally; không sửa XML chính để thử lỗi. Bộ kiểm thử lỗi dùng server fixture không kết nối SQL; các tab XML và báo cáo/XSLT vẫn hoạt động, chứng minh dữ liệu XML không bị thay bằng truy vấn SQL.

Không còn TODO/NotImplemented hoặc nút rỗng trong code ứng dụng. Không có dữ liệu kết quả XML/XSD/XSLT hard-code. Các ngưỡng demo và tên bảng/cột là tham số/metadata, không phải dữ liệu giả. Môi trường không có trình duyệt CUA để chụp bố cục; kiểm chứng thực hiện qua HTTP và dữ liệu thật.

## Thứ tự demo cho giảng viên

1. Đăng nhập admin / 12345; giới thiệu dashboard và database QLCAFE.
2. CRUD Loại món, Nhân viên, Bàn, Món. Thử tìm tên, lọc loại/trạng thái và sắp xếp giá; mở chi tiết đồ uống.
3. Lập hóa đơn ở bàn trống, chọn nhân viên, thêm món/đổi số lượng, kiểm tra tổng, thanh toán và bàn về Trống.
4. Trung tâm XML → Xuất toàn bộ dữ liệu. Mở XMLData/QLCAFE.xml, chỉ ra 6 bảng và các cột giống SQL.
5. CRUD XML · XmlDocument: thêm một món mới, sửa, tải lại trang và kiểm tra XML trên đĩa.
6. XML · XDocument: sửa cùng món; demo tìm tên, loại L001, giá dưới 30.000, khoảng giá, sort và thống kê số món theo loại.
7. Báo cáo LINQ: lọc mã/ngày/trạng thái, chỉ ra join 5 bảng và tổng doanh thu/số dòng/số phần tính từ XML.
8. XPath: chạy ba ví dụ, count/sum, rồi nhập XPath sai để thấy thông báo.
9. XSD: Kiểm tra XSD khi đúng; đổi DonGia thành -1 trong ô soạn thảo, kiểm tra lại để thấy lỗi. Tải lại trang để bỏ thay đổi sai chưa lưu.
10. XSLT: chọn Món/Nhân viên/Hóa đơn → Chuyển đổi XSLT. Thử Data=HD001, tải HTML và mở kết quả.
11. XML → SQL: chọn Gộp, xác nhận, đồng bộ món demo; chuyển tab SQL và tìm món đó để chứng minh cập nhật thật. Sau demo xóa món mới nếu chưa được dùng trong hóa đơn.
12. Đăng xuất; mở lại trang quản trị để thấy chuyển về đăng nhập.

Website: http://localhost:5109. Các bước demo ghi dữ liệu thật khi người dùng bấm nút; các lần kiểm thử tự động không thay dữ liệu gốc.
