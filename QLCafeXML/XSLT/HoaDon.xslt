<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="html" encoding="utf-8" indent="yes"/><xsl:param name="Data" select="''"/>
  <xsl:template match="/NewDataSet">
    <html lang="vi"><head><meta charset="utf-8"/><title>Báo cáo hóa đơn</title><style>body{font:16px Arial;margin:40px;color:#24372d;background:#f8f5ef}article{background:white;padding:24px;margin:24px 0;border-radius:12px;break-inside:avoid}table{width:100%;border-collapse:collapse}td,th{text-align:left;padding:12px;border-bottom:1px solid #ddd}h1,h2{color:#204c3b}.total{text-align:right;font-weight:bold;font-size:22px}@media print{@page{margin:3mm}body{width:74mm;margin:0;background:white;font-size:11px}article{padding:0;margin:0;border-radius:0}h1{font-size:17px}h2{font-size:14px}td,th{padding:4px 1px;font-size:10px}.total{font-size:15px}.no-print{display:none}} </style></head><body>
      <h1>Hóa đơn quán Cafe</h1><p>Báo cáo XML + XSLT · Có thể in từ trình duyệt</p>
      <xsl:for-each select="HoaDon[$Data='' or MaHD=$Data]"><xsl:sort select="NgayLap" order="descending"/>
        <xsl:variable name="id" select="MaHD"/><xsl:variable name="ban" select="MaBan"/><xsl:variable name="nv" select="MaNV"/>
        <article><h2><xsl:value-of select="MaHD"/> · <xsl:value-of select="/NewDataSet/Ban[MaBan=$ban]/TenBan"/></h2>
        <p>Nhân viên: <xsl:value-of select="/NewDataSet/NhanVien[MaNV=$nv]/HoTen"/> · Ngày lập: <xsl:value-of select="NgayLap"/></p><p>Ngày thu tiền: <xsl:value-of select="NgayThanhToan"/><xsl:if test="NgayThanhToanUocTinh='true'"> (ước tính từ ngày lập)</xsl:if></p><p>Thanh toán: <xsl:value-of select="PhuongThucThanhToan"/></p><p>Trạng thái: <xsl:value-of select="TrangThai"/></p>
        <table><thead><tr><th>Món</th><th>Số lượng</th><th>Đơn giá</th><th>Thành tiền</th></tr></thead><tbody>
          <xsl:for-each select="/NewDataSet/ChiTietHoaDon[MaHD=$id]"><xsl:variable name="mon" select="MaMon"/>
            <tr><td><xsl:value-of select="/NewDataSet/Mon[MaMon=$mon]/TenMon"/></td><td><xsl:value-of select="SoLuong"/></td><td><xsl:value-of select="format-number(DonGia,'#,##0')"/> đ</td><td><xsl:value-of select="format-number(ThanhTien,'#,##0')"/> đ</td></tr>
          </xsl:for-each>
        </tbody></table><p class="total">Tổng tiền: <xsl:value-of select="format-number(TongTien,'#,##0')"/> đ</p><xsl:if test="TienKhachDua"><p>Khách đưa: <xsl:value-of select="format-number(TienKhachDua,'#,##0')"/> đ · Tiền thừa: <xsl:value-of select="format-number(TienKhachDua - TongTien,'#,##0')"/> đ</p></xsl:if></article>
      </xsl:for-each>
    </body></html>
  </xsl:template>
</xsl:stylesheet>
