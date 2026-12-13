# Rà soát menu và chi tiết đồ uống

## Phần thiếu đã sửa

- Thẻ món trước đây chỉ có sửa/xóa: bổ sung trang Catalog/Detail/{MaMon}, liên kết tại ảnh, tên và nút Xem chi tiết.
- Món trên dashboard trước đây không bấm được: ảnh và tên nay mở trang chi tiết.
- Nhóm đồ uống trước đây chỉ là danh mục: thêm thanh chọn cả 6 nhóm trên thực đơn và liên kết ở tên nhóm trong danh mục LoaiMon.
- Bổ sung sắp xếp tên, mã, giá tăng/giảm; giữ tìm kiếm, trạng thái và nhóm khi đổi nhóm.
- Trang chi tiết hiển thị ảnh lớn, mô tả đầy đủ, giá, mã, nhóm, trạng thái, nguồn dữ liệu; liên kết sửa, quay lại thực đơn và các món cùng nhóm.
- Trang chi tiết SQL cho phép chọn hóa đơn đang phục vụ, số lượng và thêm món thông qua nghiệp vụ hóa đơn hiện có. Không có hóa đơn mở thì hiển thị lời nhắc và liên kết mở hóa đơn. Món ngừng bán và dữ liệu XML không có form gọi món.
- Điều hướng đổi tên rõ ràng: Thực đơn đồ uống, Nhóm đồ uống, Bàn phục vụ, Nhân viên; mục Báo cáo LINQ hiển thị trạng thái đang chọn.
- Mã món không tồn tại trả HTTP 404 với trang thông báo và liên kết quay lại.

## Kiểm chứng

- Build Release: 0 Warning, 0 Error.
- Check-DrinkNavigation.ps1: 76 passed, 0 failed. Mở đủ 15 liên kết chi tiết qua SQL, XmlDocument, XDocument; kiểm tra 6 nhóm, sắp xếp giá, liên kết dashboard và 404.
- SqlVerification: 46 passed, 0 failed, gồm kiểm tra mới mở trang chi tiết, thêm món vào hóa đơn và xác minh tổng tiền. Kiểm thử trên database riêng; xác nhận QLCAFE gốc không thay đổi.
- Website đang chạy tại http://localhost:5109. Tải lại Ctrl+F5 để nhận bản mới.

Giới hạn: công cụ môi trường chưa có trình duyệt khả dụng để chụp và kiểm tra trực quan; các kiểm tra trên thực hiện bằng HTTP và dữ liệu SQL thực tế.
