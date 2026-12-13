using System.Data;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public static class CafeIntegrity
{
    public static void Ensure(DataSet ds)
    {
        foreach (var e in CafeSchema.Entities)
            foreach (DataRow row in ds.Tables[e.Name]!.Rows)
            {
                var fields = e.Fields.ToDictionary(f => f.Name, f => row.IsNull(f.Name) ? (string?)null : CafeSchema.Text(row[f.Name]));
                CafeSchema.Parse(e, fields);
                foreach (var f in e.Fields.Where(f => f.Lookup != null))
                {
                    var target = CafeSchema.Get(f.Lookup!);
                    if (ds.Tables[target.Name]!.Rows.Find(row[f.Name]) == null)
                        throw new CafeException($"{e.Title}: {f.Label} '{row[f.Name]}' không tồn tại.");
                }
            }
        foreach (DataRow line in ds.Tables["ChiTietHoaDon"]!.Rows)
            if ((decimal)line["ThanhTien"] != (int)line["SoLuong"] * (decimal)line["DonGia"])
                throw new CafeException($"{line["MaHD"]}: thành tiền không bằng số lượng × đơn giá.");
        var activeTables = new HashSet<string>();
        foreach (DataRow hd in ds.Tables["HoaDon"]!.Rows)
        {
            var total = ds.Tables["ChiTietHoaDon"]!.AsEnumerable().Where(r => r.Field<string>("MaHD") == hd.Field<string>("MaHD")).Sum(r => r.Field<decimal>("ThanhTien"));
            if ((decimal)hd["TongTien"] != total)
                throw new CafeException($"{hd["MaHD"]}: tổng tiền không khớp chi tiết ({total:N0} đ).");
            if (hd.Field<string>("TrangThai") == "Chưa thanh toán")
            {
                var id = hd.Field<string>("MaBan")!;
                if (!activeTables.Add(id))
                    throw new CafeException($"Bàn {id} có nhiều hóa đơn đang mở.");
                if (ds.Tables["Ban"]!.Rows.Find(id)!.Field<string>("TrangThai") != "Có khách")
                    throw new CafeException($"Bàn {id} có hóa đơn đang mở, trạng thái phải là Có khách.");
            }
            if (hd.Field<string>("TrangThai") == "Đã thanh toán" && total <= 0)
                throw new CafeException($"{hd["MaHD"]}: hóa đơn đã thanh toán phải có món.");
            if (!hd.IsNull("NgayThanhToan"))
            {
                if (hd.Field<string>("TrangThai") != "Đã thanh toán")
                    throw new CafeException($"{hd["MaHD"]}: chỉ hóa đơn đã thanh toán mới có ngày thu tiền.");
                // SQL datetime cũ làm tròn theo bước 1/300 giây; datetime2 giữ độ chính xác cao hơn.
                if (hd.Field<DateTime>("NgayThanhToan").AddMilliseconds(2) < hd.Field<DateTime>("NgayLap"))
                    throw new CafeException($"{hd["MaHD"]}: ngày thanh toán không được trước ngày lập.");
            }
            if (hd.Field<string>("PhuongThucThanhToan") == "Tiền mặt" && !hd.IsNull("TienKhachDua") && hd.Field<decimal>("TienKhachDua") < total)
                throw new CafeException($"{hd["MaHD"]}: tiền khách đưa nhỏ hơn tổng tiền.");
        }
        foreach (DataRow table in ds.Tables["Ban"]!.Rows)
        {
            if (table.Field<string>("TrangThai") == "Có khách" && !activeTables.Contains(table.Field<string>("MaBan")!))
                throw new CafeException($"Bàn {table["MaBan"]} có trạng thái Có khách nhưng không có hóa đơn đang mở.");
        }
    }
}
