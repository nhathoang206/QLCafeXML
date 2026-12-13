<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="html" encoding="utf-8" indent="yes"/>
  <xsl:param name="Data" select="''"/>
  <xsl:template match="/NewDataSet">
    <html lang="vi"><head><meta charset="utf-8"/><meta name="viewport" content="width=device-width, initial-scale=1"/><title>Thực đơn Cafe</title>
      <style>body{font:14px system-ui,Arial;color:#253b31;margin:0;background:#f6f3ed}main{max-width:1140px;margin:auto;padding:45px 30px}header{border-bottom:1px solid #e1dfd1;padding-bottom:25px;margin-bottom:28px}h1{font-size:36px;letter-spacing:-1px;margin:14px 0;color:#204c3b}header small{font-size:10px;letter-spacing:2px;color:#8c9977}header p,footer{font-size:11px;color:#879177;line-height:1.8}.grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:23px}.card{overflow:hidden;border-radius:16px;border:1px solid #e5e1d5;background:white}.photo{width:100%;aspect-ratio:1.3;object-fit:cover;background:#eee8de}.copy{padding:20px}.category{font-size:9px;letter-spacing:1px;color:#8b977a}h2{font-size:18px;margin:9px 0}.description{color:#939a86;font-size:11px;min-height:32px;line-height:1.7}.price{font-size:23px;color:#355e3c;font-weight:750}.meta{display:flex;justify-content:space-between;align-items:center;margin-top:14px;font-size:10px;color:#9a9e8b}.status{border-radius:20px;background:#edf1e2;color:#698255;padding:6px 10px}footer{margin-top:28px}@media(max-width:800px){.grid{grid-template-columns:repeat(2,1fr)}main{padding:28px 18px}}@media(max-width:450px){.grid{grid-template-columns:1fr}h1{font-size:29px}}@media print{.grid{grid-template-columns:repeat(3,1fr)}.card{break-inside:avoid}.photo{max-height:150px}main{padding:10px}}</style>
    </head><body><main>
      <header><small>CAFE XML · BÁO CÁO THỰC ĐƠN</small><h1>Mỗi món, một hương vị.</h1><p>Thực đơn quán Cafe · Dữ liệu từ XMLData/QLCAFE.xml · Chuyển đổi bằng XSLT</p></header>
      <div class="grid">
        <xsl:for-each select="Mon[$Data='' or MaMon=$Data or MaLoai=$Data]"><xsl:sort select="TenMon"/>
          <xsl:variable name="loai" select="MaLoai"/><xsl:variable name="anh" select="substring-before(HinhAnh,'.')"/>
          <article class="card"><img class="photo" alt="" loading="lazy"><xsl:attribute name="src"><xsl:choose>
            <xsl:when test="$anh!='' and contains('|capheden|caphesua|bacxiu|americano|cappuccino|tradao|trachanh|travai|nuocepcam|duahau|chocolate|matcha|sinhtobo|sinhtoxoai|coca|',concat('|',$anh,'|'))"><xsl:value-of select="concat('/images/menu/',$anh,'.webp')"/></xsl:when>
            <xsl:otherwise>/images/menu/placeholder.svg</xsl:otherwise>
          </xsl:choose></xsl:attribute></img><div class="copy"><span class="category"><xsl:value-of select="/NewDataSet/LoaiMon[MaLoai=$loai]/TenLoai"/></span><h2><xsl:value-of select="TenMon"/></h2><p class="description"><xsl:value-of select="MoTa"/></p><div class="price"><xsl:value-of select="format-number(DonGia,'#,##0')"/> đ</div><div class="meta"><span>STT <xsl:value-of select="position()"/> · <xsl:value-of select="MaMon"/></span><span class="status"><xsl:value-of select="TrangThai"/></span></div></div></article>
        </xsl:for-each>
      </div><footer>Số món: <xsl:value-of select="count(Mon[$Data='' or MaMon=$Data or MaLoai=$Data])"/> · Cafe XML</footer>
    </main></body></html>
  </xsl:template>
</xsl:stylesheet>
