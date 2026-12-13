/*==========================================================
    ĐỒ ÁN CÔNG NGHỆ XML
    WEBSITE QUẢN LÝ QUÁN CAFE

    DATABASE: QLCAFE
==========================================================*/

USE master;
GO

/*==========================================================
    1. XÓA DATABASE CŨ NẾU ĐÃ TỒN TẠI
==========================================================*/

IF EXISTS (SELECT name FROM sys.databases WHERE name = N'QLCAFE')
BEGIN
    ALTER DATABASE QLCAFE
    SET SINGLE_USER WITH ROLLBACK IMMEDIATE;

    DROP DATABASE QLCAFE;
END
GO


/*==========================================================
    2. TẠO DATABASE
==========================================================*/

CREATE DATABASE QLCAFE;
GO

USE QLCAFE;
GO


/*==========================================================
    3. BẢNG TÀI KHOẢN
==========================================================*/

CREATE TABLE TaiKhoan
(
    TenDangNhap NVARCHAR(50) NOT NULL,
    MatKhau NVARCHAR(100) NOT NULL,
    Quyen NVARCHAR(20) NOT NULL,

    CONSTRAINT PK_TaiKhoan
        PRIMARY KEY (TenDangNhap)
);
GO


/*==========================================================
    4. BẢNG NHÂN VIÊN
==========================================================*/

CREATE TABLE NhanVien
(
    MaNV NVARCHAR(10) NOT NULL,
    HoTen NVARCHAR(100) NOT NULL,
    GioiTinh NVARCHAR(10),
    NgaySinh DATE,
    DiaChi NVARCHAR(200),
    SDT NVARCHAR(15),
    ChucVu NVARCHAR(50),

    CONSTRAINT PK_NhanVien
        PRIMARY KEY (MaNV)
);
GO


/*==========================================================
    5. BẢNG LOẠI MÓN
==========================================================*/

CREATE TABLE LoaiMon
(
    MaLoai NVARCHAR(10) NOT NULL,
    TenLoai NVARCHAR(100) NOT NULL,
    MoTa NVARCHAR(250),

    CONSTRAINT PK_LoaiMon
        PRIMARY KEY (MaLoai)
);
GO


/*==========================================================
    6. BẢNG MÓN
==========================================================*/

CREATE TABLE Mon
(
    MaMon NVARCHAR(10) NOT NULL,
    TenMon NVARCHAR(100) NOT NULL,
    MaLoai NVARCHAR(10) NOT NULL,
    DonGia DECIMAL(18,0) NOT NULL,
    MoTa NVARCHAR(250),
    HinhAnh NVARCHAR(250),
    TrangThai NVARCHAR(50),

    CONSTRAINT PK_Mon
        PRIMARY KEY (MaMon),

    CONSTRAINT FK_Mon_LoaiMon
        FOREIGN KEY (MaLoai)
        REFERENCES LoaiMon(MaLoai),

    CONSTRAINT CK_Mon_DonGia
        CHECK (DonGia >= 0)
);
GO


/*==========================================================
    7. BẢNG BÀN
==========================================================*/

CREATE TABLE Ban
(
    MaBan NVARCHAR(10) NOT NULL,
    TenBan NVARCHAR(50) NOT NULL,
    TrangThai NVARCHAR(50) NOT NULL,

    CONSTRAINT PK_Ban
        PRIMARY KEY (MaBan)
);
GO


/*==========================================================
    8. BẢNG HÓA ĐƠN
==========================================================*/

CREATE TABLE HoaDon
(
    MaHD NVARCHAR(10) NOT NULL,
    MaBan NVARCHAR(10) NOT NULL,
    MaNV NVARCHAR(10) NOT NULL,
    NgayLap DATETIME NOT NULL DEFAULT GETDATE(),
    TongTien DECIMAL(18,0) NOT NULL DEFAULT 0,
    TrangThai NVARCHAR(50) NOT NULL,

    CONSTRAINT PK_HoaDon
        PRIMARY KEY (MaHD),

    CONSTRAINT FK_HoaDon_Ban
        FOREIGN KEY (MaBan)
        REFERENCES Ban(MaBan),

    CONSTRAINT FK_HoaDon_NhanVien
        FOREIGN KEY (MaNV)
        REFERENCES NhanVien(MaNV),

    CONSTRAINT CK_HoaDon_TongTien
        CHECK (TongTien >= 0)
);
GO


/*==========================================================
    9. BẢNG CHI TIẾT HÓA ĐƠN
==========================================================*/

CREATE TABLE ChiTietHoaDon
(
    MaHD NVARCHAR(10) NOT NULL,
    MaMon NVARCHAR(10) NOT NULL,
    SoLuong INT NOT NULL,
    DonGia DECIMAL(18,0) NOT NULL,
    ThanhTien DECIMAL(18,0) NOT NULL,

    CONSTRAINT PK_ChiTietHoaDon
        PRIMARY KEY (MaHD, MaMon),

    CONSTRAINT FK_CTHD_HoaDon
        FOREIGN KEY (MaHD)
        REFERENCES HoaDon(MaHD),

    CONSTRAINT FK_CTHD_Mon
        FOREIGN KEY (MaMon)
        REFERENCES Mon(MaMon),

    CONSTRAINT CK_CTHD_SoLuong
        CHECK (SoLuong > 0),

    CONSTRAINT CK_CTHD_DonGia
        CHECK (DonGia >= 0),

    CONSTRAINT CK_CTHD_ThanhTien
        CHECK (ThanhTien >= 0)
);
GO


/*==========================================================
    10. THÊM TÀI KHOẢN
==========================================================*/

INSERT INTO TaiKhoan
(
    TenDangNhap,
    MatKhau,
    Quyen
)
VALUES
(N'admin', N'12345', N'Admin'),
(N'hoang', N'12345', N'Admin'),
(N'nhanvien1', N'12345', N'NhanVien'),
(N'nhanvien2', N'12345', N'NhanVien');
GO


/*==========================================================
    11. THÊM NHÂN VIÊN
==========================================================*/

INSERT INTO NhanVien
(
    MaNV,
    HoTen,
    GioiTinh,
    NgaySinh,
    DiaChi,
    SDT,
    ChucVu
)
VALUES
(
    N'NV001',
    N'Trần Nhật Hoàng',
    N'Nam',
    '2006-01-01',
    N'Hà Tĩnh',
    N'0901234567',
    N'Quản lý'
),
(
    N'NV002',
    N'Nguyễn Văn An',
    N'Nam',
    '2004-05-15',
    N'Đà Nẵng',
    N'0912345678',
    N'Nhân viên'
),
(
    N'NV003',
    N'Lê Thị Mai',
    N'Nữ',
    '2005-08-20',
    N'Quảng Nam',
    N'0987654321',
    N'Nhân viên'
),
(
    N'NV004',
    N'Phạm Minh Đức',
    N'Nam',
    '2004-11-10',
    N'Đà Nẵng',
    N'0977777777',
    N'Nhân viên'
);
GO


/*==========================================================
    12. THÊM LOẠI MÓN
==========================================================*/

INSERT INTO LoaiMon
(
    MaLoai,
    TenLoai,
    MoTa
)
VALUES
(
    N'L001',
    N'Cà phê',
    N'Các loại cà phê'
),
(
    N'L002',
    N'Trà',
    N'Các loại trà'
),
(
    N'L003',
    N'Nước ép',
    N'Nước ép trái cây'
),
(
    N'L004',
    N'Đá xay',
    N'Các loại đồ uống đá xay'
),
(
    N'L005',
    N'Sinh tố',
    N'Các loại sinh tố'
),
(
    N'L006',
    N'Nước ngọt',
    N'Các loại nước ngọt'
);
GO


/*==========================================================
    13. THÊM MÓN
==========================================================*/

INSERT INTO Mon
(
    MaMon,
    TenMon,
    MaLoai,
    DonGia,
    MoTa,
    HinhAnh,
    TrangThai
)
VALUES
(
    N'M001',
    N'Cà phê đen',
    N'L001',
    20000,
    N'Cà phê đen truyền thống',
    N'capheden.jpg',
    N'Đang bán'
),
(
    N'M002',
    N'Cà phê sữa',
    N'L001',
    25000,
    N'Cà phê sữa đá',
    N'caphesua.jpg',
    N'Đang bán'
),
(
    N'M003',
    N'Bạc xỉu',
    N'L001',
    30000,
    N'Bạc xỉu thơm béo',
    N'bacxiu.jpg',
    N'Đang bán'
),
(
    N'M004',
    N'Americano',
    N'L001',
    35000,
    N'Cà phê Americano',
    N'americano.jpg',
    N'Đang bán'
),
(
    N'M005',
    N'Cappuccino',
    N'L001',
    40000,
    N'Cappuccino',
    N'cappuccino.jpg',
    N'Đang bán'
),
(
    N'M006',
    N'Trà đào cam sả',
    N'L002',
    35000,
    N'Trà đào kết hợp cam và sả',
    N'tradao.jpg',
    N'Đang bán'
),
(
    N'M007',
    N'Trà chanh',
    N'L002',
    25000,
    N'Trà chanh thanh mát',
    N'trachanh.jpg',
    N'Đang bán'
),
(
    N'M008',
    N'Trà vải',
    N'L002',
    35000,
    N'Trà vải',
    N'travai.jpg',
    N'Đang bán'
),
(
    N'M009',
    N'Nước ép cam',
    N'L003',
    35000,
    N'Nước cam tươi',
    N'nuocepcam.jpg',
    N'Đang bán'
),
(
    N'M010',
    N'Nước ép dưa hấu',
    N'L003',
    35000,
    N'Nước ép dưa hấu',
    N'duahau.jpg',
    N'Đang bán'
),
(
    N'M011',
    N'Chocolate đá xay',
    N'L004',
    45000,
    N'Chocolate đá xay',
    N'chocolate.jpg',
    N'Đang bán'
),
(
    N'M012',
    N'Matcha đá xay',
    N'L004',
    45000,
    N'Matcha đá xay',
    N'matcha.jpg',
    N'Đang bán'
),
(
    N'M013',
    N'Sinh tố bơ',
    N'L005',
    40000,
    N'Sinh tố bơ',
    N'sinhtobo.jpg',
    N'Đang bán'
),
(
    N'M014',
    N'Sinh tố xoài',
    N'L005',
    40000,
    N'Sinh tố xoài',
    N'sinhtoxoai.jpg',
    N'Đang bán'
),
(
    N'M015',
    N'Coca Cola',
    N'L006',
    20000,
    N'Nước ngọt Coca Cola',
    N'coca.jpg',
    N'Đang bán'
);
GO


/*==========================================================
    14. THÊM BÀN
==========================================================*/

INSERT INTO Ban
(
    MaBan,
    TenBan,
    TrangThai
)
VALUES
(N'B001', N'Bàn 01', N'Trống'),
(N'B002', N'Bàn 02', N'Trống'),
(N'B003', N'Bàn 03', N'Trống'),
(N'B004', N'Bàn 04', N'Trống'),
(N'B005', N'Bàn 05', N'Trống'),
(N'B006', N'Bàn 06', N'Trống'),
(N'B007', N'Bàn 07', N'Trống'),
(N'B008', N'Bàn 08', N'Trống'),
(N'B009', N'Bàn 09', N'Trống'),
(N'B010', N'Bàn 10', N'Trống');
GO


/*==========================================================
    15. THÊM HÓA ĐƠN MẪU
==========================================================*/

INSERT INTO HoaDon
(
    MaHD,
    MaBan,
    MaNV,
    NgayLap,
    TongTien,
    TrangThai
)
VALUES
(
    N'HD001',
    N'B001',
    N'NV001',
    '2026-10-01 08:30:00',
    75000,
    N'Đã thanh toán'
),
(
    N'HD002',
    N'B002',
    N'NV002',
    '2026-10-02 09:15:00',
    95000,
    N'Đã thanh toán'
),
(
    N'HD003',
    N'B003',
    N'NV003',
    '2026-10-03 14:20:00',
    105000,
    N'Đã thanh toán'
);
GO


/*==========================================================
    16. THÊM CHI TIẾT HÓA ĐƠN
==========================================================*/

INSERT INTO ChiTietHoaDon
(
    MaHD,
    MaMon,
    SoLuong,
    DonGia,
    ThanhTien
)
VALUES
-- HD001 = 75.000
(N'HD001', N'M001', 1, 20000, 20000),
(N'HD001', N'M002', 1, 25000, 25000),
(N'HD001', N'M003', 1, 30000, 30000),

-- HD002 = 95.000
(N'HD002', N'M006', 1, 35000, 35000),
(N'HD002', N'M003', 2, 30000, 60000),

-- HD003 = 105.000
(N'HD003', N'M009', 1, 35000, 35000),
(N'HD003', N'M007', 1, 25000, 25000),
(N'HD003', N'M012', 1, 45000, 45000);
GO


/*==========================================================
    17. VIEW DANH SÁCH MÓN
==========================================================*/

CREATE VIEW vw_DanhSachMon
AS
SELECT
    M.MaMon,
    M.TenMon,
    L.TenLoai,
    M.DonGia,
    M.MoTa,
    M.HinhAnh,
    M.TrangThai
FROM Mon M
INNER JOIN LoaiMon L
    ON M.MaLoai = L.MaLoai;
GO


/*==========================================================
    18. VIEW CHI TIẾT HÓA ĐƠN
==========================================================*/

CREATE VIEW vw_ChiTietHoaDon
AS
SELECT
    HD.MaHD,
    HD.NgayLap,
    B.TenBan,
    NV.HoTen AS TenNhanVien,
    M.TenMon,
    CT.SoLuong,
    CT.DonGia,
    CT.ThanhTien,
    HD.TrangThai
FROM ChiTietHoaDon CT
INNER JOIN HoaDon HD
    ON CT.MaHD = HD.MaHD
INNER JOIN Mon M
    ON CT.MaMon = M.MaMon
INNER JOIN Ban B
    ON HD.MaBan = B.MaBan
INNER JOIN NhanVien NV
    ON HD.MaNV = NV.MaNV;
GO


/*==========================================================
    19. PROCEDURE TÌM KIẾM MÓN
==========================================================*/

CREATE PROCEDURE sp_TimKiemMon
    @TuKhoa NVARCHAR(100)
AS
BEGIN

    SELECT
        M.MaMon,
        M.TenMon,
        L.TenLoai,
        M.DonGia,
        M.MoTa,
        M.TrangThai

    FROM Mon M

    INNER JOIN LoaiMon L
        ON M.MaLoai = L.MaLoai

    WHERE
        M.MaMon LIKE N'%' + @TuKhoa + N'%'
        OR
        M.TenMon LIKE N'%' + @TuKhoa + N'%'
        OR
        L.TenLoai LIKE N'%' + @TuKhoa + N'%';

END;
GO


/*==========================================================
    20. PROCEDURE THÊM MÓN
==========================================================*/

CREATE PROCEDURE sp_ThemMon

    @MaMon NVARCHAR(10),
    @TenMon NVARCHAR(100),
    @MaLoai NVARCHAR(10),
    @DonGia DECIMAL(18,0),
    @MoTa NVARCHAR(250),
    @HinhAnh NVARCHAR(250)

AS
BEGIN

    INSERT INTO Mon
    (
        MaMon,
        TenMon,
        MaLoai,
        DonGia,
        MoTa,
        HinhAnh,
        TrangThai
    )

    VALUES
    (
        @MaMon,
        @TenMon,
        @MaLoai,
        @DonGia,
        @MoTa,
        @HinhAnh,
        N'Đang bán'
    );

END;
GO


/*==========================================================
    21. PROCEDURE SỬA MÓN
==========================================================*/

CREATE PROCEDURE sp_SuaMon

    @MaMon NVARCHAR(10),
    @TenMon NVARCHAR(100),
    @MaLoai NVARCHAR(10),
    @DonGia DECIMAL(18,0),
    @MoTa NVARCHAR(250),
    @HinhAnh NVARCHAR(250),
    @TrangThai NVARCHAR(50)

AS
BEGIN

    UPDATE Mon

    SET
        TenMon = @TenMon,
        MaLoai = @MaLoai,
        DonGia = @DonGia,
        MoTa = @MoTa,
        HinhAnh = @HinhAnh,
        TrangThai = @TrangThai

    WHERE MaMon = @MaMon;

END;
GO


/*==========================================================
    22. PROCEDURE XÓA MÓN
==========================================================*/

CREATE PROCEDURE sp_XoaMon
    @MaMon NVARCHAR(10)
AS
BEGIN

    DELETE FROM Mon
    WHERE MaMon = @MaMon;

END;
GO


/*==========================================================
    23. KIỂM TRA ĐĂNG NHẬP
==========================================================*/

CREATE PROCEDURE sp_DangNhap

    @TenDangNhap NVARCHAR(50),
    @MatKhau NVARCHAR(100)

AS
BEGIN

    SELECT
        TenDangNhap,
        Quyen

    FROM TaiKhoan

    WHERE
        TenDangNhap = @TenDangNhap
        AND MatKhau = @MatKhau;

END;
GO


/*==========================================================
    24. XEM DOANH THU
==========================================================*/

CREATE VIEW vw_DoanhThu
AS

SELECT
    CAST(NgayLap AS DATE) AS Ngay,
    SUM(TongTien) AS DoanhThu

FROM HoaDon

WHERE TrangThai = N'Đã thanh toán'

GROUP BY CAST(NgayLap AS DATE);
GO


/*==========================================================
    25. KIỂM TRA DỮ LIỆU
==========================================================*/

SELECT * FROM TaiKhoan;
SELECT * FROM NhanVien;
SELECT * FROM LoaiMon;
SELECT * FROM Mon;
SELECT * FROM Ban;
SELECT * FROM HoaDon;
SELECT * FROM ChiTietHoaDon;

SELECT * FROM vw_DanhSachMon;
SELECT * FROM vw_ChiTietHoaDon;
SELECT * FROM vw_DoanhThu;
GO


/*==========================================================
    26. TEST ĐĂNG NHẬP
==========================================================*/

EXEC sp_DangNhap
    @TenDangNhap = N'admin',
    @MatKhau = N'12345';
GO


/*==========================================================
    27. TEST TÌM KIẾM
==========================================================*/

EXEC sp_TimKiemMon
    @TuKhoa = N'Cà phê';
GO


/*==========================================================
    28. TEST XML TRỰC TIẾP TỪ SQL SERVER
==========================================================*/

SELECT
    MaMon,
    TenMon,
    MaLoai,
    DonGia,
    MoTa,
    HinhAnh,
    TrangThai

FROM Mon

FOR XML PATH('Mon'), ROOT('DanhSachMon');
GO