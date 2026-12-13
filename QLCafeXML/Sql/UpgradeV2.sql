-- Chạy trên database QLCAFE hiện có. DatabaseMigration thực thi trong transaction.
-- Không xóa database, bảng, tài khoản hoặc dữ liệu nghiệp vụ.
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
    CREATE TABLE dbo.SchemaVersions (VersionNumber int PRIMARY KEY, AppliedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME());

IF COL_LENGTH('dbo.HoaDon', 'NgayThanhToan') IS NULL
    ALTER TABLE dbo.HoaDon ADD NgayThanhToan datetime2(7) NULL;
IF COL_LENGTH('dbo.HoaDon', 'NgayThanhToanUocTinh') IS NULL
    ALTER TABLE dbo.HoaDon ADD NgayThanhToanUocTinh bit NOT NULL CONSTRAINT DF_HoaDon_UocTinh DEFAULT 0;
IF COL_LENGTH('dbo.HoaDon', 'PhuongThucThanhToan') IS NULL
    ALTER TABLE dbo.HoaDon ADD PhuongThucThanhToan nvarchar(20) NULL;
IF COL_LENGTH('dbo.HoaDon', 'TienKhachDua') IS NULL
    ALTER TABLE dbo.HoaDon ADD TienKhachDua decimal(18,0) NULL;
IF COL_LENGTH('dbo.TaiKhoan', 'MatKhauHash') IS NULL
    ALTER TABLE dbo.TaiKhoan ADD MatKhauHash nvarchar(512) NULL;
IF COL_LENGTH('dbo.TaiKhoan', 'Khoa') IS NULL
    ALTER TABLE dbo.TaiKhoan ADD Khoa bit NOT NULL CONSTRAINT DF_TaiKhoan_Khoa DEFAULT 0;
IF COL_LENGTH('dbo.TaiKhoan', 'SecurityStamp') IS NULL
    ALTER TABLE dbo.TaiKhoan ADD SecurityStamp uniqueidentifier NOT NULL CONSTRAINT DF_TaiKhoan_Stamp DEFAULT NEWID();
IF COL_LENGTH('dbo.TaiKhoan', 'MaNV') IS NULL
    ALTER TABLE dbo.TaiKhoan ADD MaNV nvarchar(10) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_TaiKhoan_NhanVien')
    ALTER TABLE dbo.TaiKhoan ADD CONSTRAINT FK_TaiKhoan_NhanVien FOREIGN KEY (MaNV) REFERENCES dbo.NhanVien(MaNV);

IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
    CREATE TABLE dbo.AuditLog (
        Id bigint IDENTITY PRIMARY KEY,
        CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
        Actor nvarchar(50) NOT NULL,
        ActionName nvarchar(60) NOT NULL,
        Resource nvarchar(100) NOT NULL,
        Detail nvarchar(1000) NOT NULL
    );
IF OBJECT_ID(N'dbo.DataBackups', N'U') IS NULL
    CREATE TABLE dbo.DataBackups (
        Id uniqueidentifier PRIMARY KEY,
        CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
        Actor nvarchar(50) NOT NULL,
        Reason nvarchar(100) NOT NULL,
        XmlContent nvarchar(max) NOT NULL
    );
GO
-- Các cột mới đã tồn tại trước khi SQL Server biên dịch batch này.
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE VersionNumber = 2)
BEGIN
    -- Dữ liệu cũ không có thời điểm thu tiền: giữ ngày lập làm giá trị ước tính, đánh dấu rõ.
    UPDATE dbo.HoaDon
    SET NgayThanhToan = NgayLap, NgayThanhToanUocTinh = 1
    WHERE TrangThai = N'Đã thanh toán' AND NgayThanhToan IS NULL;

    UPDATE dbo.Ban
    SET TrangThai = N'Trống'
    WHERE TrangThai = N'Có khách'
      AND NOT EXISTS (SELECT 1 FROM dbo.HoaDon h WHERE h.MaBan = Ban.MaBan AND h.TrangThai = N'Chưa thanh toán');

    IF EXISTS (SELECT MaBan FROM dbo.HoaDon WHERE TrangThai=N'Chưa thanh toán' GROUP BY MaBan HAVING COUNT(*)>1)
        THROW 51000, N'Có bàn có nhiều hóa đơn đang mở. Cần xử lý trước khi nâng cấp.', 1;

    UPDATE dbo.Ban SET TrangThai = N'Có khách'
    WHERE EXISTS (SELECT 1 FROM dbo.HoaDon h WHERE h.MaBan = Ban.MaBan AND h.TrangThai = N'Chưa thanh toán');

    CREATE UNIQUE INDEX UX_HoaDon_BanDangMo ON dbo.HoaDon(MaBan) WHERE TrangThai=N'Chưa thanh toán';
    CREATE INDEX IX_HoaDon_ThanhToan ON dbo.HoaDon(NgayThanhToan) INCLUDE (TongTien, TrangThai);
    CREATE INDEX IX_ChiTietHoaDon_Mon ON dbo.ChiTietHoaDon(MaMon) INCLUDE (MaHD, SoLuong, ThanhTien);
    CREATE INDEX IX_Mon_LoaiGia ON dbo.Mon(MaLoai, DonGia) INCLUDE (TenMon, TrangThai);
    INSERT dbo.SchemaVersions(VersionNumber) VALUES (2);
END;
IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE name=N'CK_HoaDon_NgayThuTien')
    ALTER TABLE dbo.HoaDon WITH CHECK ADD CONSTRAINT CK_HoaDon_NgayThuTien
    CHECK ((TrangThai=N'Đã thanh toán' AND NgayThanhToan IS NOT NULL AND NgayThanhToan>=NgayLap)
        OR (TrangThai<>N'Đã thanh toán' AND NgayThanhToan IS NULL));
IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE name=N'CK_HoaDon_TienKhachDua')
    ALTER TABLE dbo.HoaDon WITH CHECK ADD CONSTRAINT CK_HoaDon_TienKhachDua
    CHECK(TienKhachDua IS NULL OR (TienKhachDua>=0 AND (PhuongThucThanhToan<>N'Tiền mặt' OR TienKhachDua>=TongTien)));
