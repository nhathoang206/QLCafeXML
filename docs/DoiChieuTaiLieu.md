# Đối chiếu tài liệu Công nghệ XML

## Mẫu báo cáo và hướng dẫn bài tập lớn

`Mau bao cao.docx` trình bày ứng dụng quản lý với các phần giới thiệu, khảo sát nghiệp vụ, phân tích thiết kế, dữ liệu, cài đặt và kết luận. Các yêu cầu kỹ thuật gồm database, XML, XSD, XSLT, database → XML, thêm/sửa/xóa XML, hiển thị trình duyệt, cập nhật database và kiểm tra hợp lệ. Class TaoXML sử dụng SqlDataAdapter/DataTable.WriteXml, XmlDocument và XslCompiledTransform với tham số Data.

Project áp dụng các phần này vào quản lý quán Cafe bằng MVC. Luồng SQL → XML → chỉnh sửa → XSD → HTML hoặc SQL được thao tác từ giao diện, có kiểm tra quan hệ và lưu dữ liệu thật. XSD tách thành file riêng thay vì nhúng vào từng file XML. SQL dùng tham số thay vì nối chuỗi dữ liệu như ví dụ; nhập nhiều bảng sử dụng transaction để tránh dữ liệu dở dang.

`huong dan bai tap lon.docx` cho phép mô phỏng web hoặc WinForms và liệt kê quản lý quán Cafe trong các đề tài. Giao diện web MVC phù hợp phạm vi này.

## SQL gốc

`Quanlyquancafe.sql` là nguồn tên bảng, cột, độ dài, kiểu dữ liệu và dữ liệu mẫu. Các bảng: TaiKhoan, NhanVien, LoaiMon, Mon, Ban, HoaDon, ChiTietHoaDon. Các view và procedures gốc được giữ trong database khi setup; website đăng nhập qua sp_DangNhap. SQL FOR XML PATH xuất thêm DanhSachMon.xml đúng truy vấn cuối file.

Công cụ setup không chạy phần xóa database hiện hữu. XML nghiệp vụ gồm 6 bảng; TaiKhoan không xuất vì chứa mật khẩu, xác thực luôn từ SQL.

## Bài thực hành

| Tài liệu gốc | Nội dung được áp dụng | Vị trí code |
|---|---|---|
| Bai 1. Xml_Chapter2_Console_Application1.pdf | XmlDocument, GetElementsByTagName, CreateElement, AppendChild, RemoveChild, đọc và sửa node | XmlCafeService.List/Save/Delete, nhánh dom |
| Bai 2. F_Xml_Chapter2_Windows_Application.pdf | Đăng nhập, dashboard, lọc danh sách và CRUD XML | Account, Home, Catalog controllers và views |
| Bai 3_Windows Forms Application with XML_V2.0.docx | Library đọc XML, tìm node, xử lý lỗi và ghi trên cùng cây tài liệu | XmlCafeService và UiErrors |
| Bai 4a. XML và Chuyển đổi RDB data sang XML.pdf | ADO.NET, SqlConnection, SqlDataAdapter, DataTable, SQL FOR XML | SqlCafeService.Snapshot/MenuXml, XmlCafeService.Export |
| Bai 4b. Chuyen doi tu xml qua sqlserver.pdf | DataSet.ReadXml, SqlCommand, cập nhật nhiều bảng | XmlCafeService.ToDataSet, SqlCafeService.Import |
| Bai 5. XML_Chuong4_Thuc hành lớp XDocument.pdf | XElement/XDocument, tìm kiếm, thêm, sửa, xóa, sắp xếp | XmlCafeService.List/Save/Delete, nhánh linq |
| Bai 6.F _ XDocument và LINQ.pdf | Nối master/detail/item, lọc, nhóm và tổng hợp dữ liệu | XmlCafeService.Report, Xml/Report view |
| XML_XPath_XQuery.pdf | XPath lấy nút đầu/cuối, điều kiện, đếm và tổng hợp | XmlCafeService.XPath, mẫu biểu thức trong giao diện |

## Bài giảng và tài liệu bổ sung

| Tài liệu | Chủ đề liên quan và cách vận dụng |
|---|---|
| 1_CoBan.pdf | Ôn tập cú pháp, thẻ, thuộc tính, mã hóa, cấu trúc cây; XML của project là UTF-8, một gốc và các phần tử con. |
| Chương 1 XML1.pdf | Tổng quan XML, DTD, XML Schema, kiểu dữ liệu và ràng buộc. Schemas/QLCAFE.xsd dùng complexType, sequence, choice, restriction. |
| CHƯƠNG 2 XML.pdf | XPath, parser và DOM. XML reader được cấu hình an toàn; XmlDocument/XPathNavigator truy cập cây. |
| Chương 3 XML.pdf | ADO.NET, DataSet/DataTable, DataAdapter, DataReader, ReadXml/WriteXml. Luồng chuyển đổi sử dụng các lớp tương ứng. |
| chương 4 XML.pdf | LINQ to XML: XElement, Descendants/Elements, where, orderby, biến đổi tài liệu. CRUD XDocument và báo cáo LINQ áp dụng trực tiếp. |
| chuong 5.pdf | XSL/XSLT, template, value-of, for-each, điều kiện, tham số và sort. Ba stylesheet tạo HTML thực đơn, hóa đơn và nhân viên. |
| chuong 6.pdf | DOM với JavaScript, parent/child/sibling, append/remove. Áp dụng cùng nguyên tắc cây DOM trong XmlDocument phía server. |
| chương 7. ung dung.pdf | RSS, web service và các ứng dụng XML; cung cấp bối cảnh trao đổi dữ liệu. Project tập trung quản lý Cafe và chuyển đổi XML theo yêu cầu. |
| BAI GIANG C#.pdf | ADO.NET và lập trình C# cho truy vấn/cập nhật database. Dùng SqlConnection, SqlCommand và SqlDataAdapter với disposal rõ ràng. |
| bài tập XML.pdf | Đặc tả bằng DTD/XSD, độ dài/mẫu mã, kiểu số, dựng cây và thao tác DOM. XSD kiểm tra các dữ liệu nghiệp vụ tương ứng. |
| Cong nghe XML va Ung dung.pdf | Tổng quan, cấu trúc, lược đồ, DOM/XPath và biến đổi XSLT, các ví dụ quản lý. Tách dữ liệu XML khỏi cách trình bày HTML. |
| Học XML cơ bản và nâng cao.pdf | Cú pháp XML, entity/CDATA, namespace, DOM, DTD/schema, ứng dụng và database. Escape dữ liệu khi tạo node, chặn entity ngoài. |
| ĐCCT_5505135_Công Nghệ XML.pdf | Chuẩn đầu ra về tổ chức dữ liệu, truy vấn, XSLT, DOM, tích hợp database và trình bày đồ án. Guide và test suite bao phủ các phần được yêu cầu. |

Toàn bộ 20 PDF và 3 DOCX đã được trích xuất nội dung vào docs để khảo sát; SQL được đọc trực tiếp. Một số PDF gốc thiếu ánh xạ phông chữ Unicode nên phần chữ tiếng Việt trong bản text có ký tự lỗi; các ví dụ C#/XML và tài liệu Word vẫn đọc được. Các file tài liệu gốc không bị sửa.
