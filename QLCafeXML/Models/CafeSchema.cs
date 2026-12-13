using System.Data;
using System.Globalization;

namespace QLCafeXML.Models;

public record Field(string Name, string Label, Type Type, int Length = 0, bool Required = false,
    string? Lookup = null, string[]? Options = null);
public record Entity(string Name, string Title, string Key, Field[] Fields, bool Editable = true)
{
    public string Columns => string.Join(",", Fields.Select(f => $"[{f.Name}]"));
}

// Tên bảng, cột và kiểu dữ liệu giữ nguyên Quanlyquancafe.sql.
public static class CafeSchema
{
    static Field S(string name, string label, int length, bool required = false, string? lookup = null, string[]? options = null)
        => new(name, label, typeof(string), length, required, lookup, options);
    public static readonly Entity[] Entities =
    [
        new("LoaiMon", "Loại món", "MaLoai", [S("MaLoai","Mã loại",10,true), S("TenLoai","Tên loại",100,true), S("MoTa","Mô tả",250)]),
        new("NhanVien", "Nhân viên", "MaNV", [S("MaNV","Mã nhân viên",10,true), S("HoTen","Họ tên",100,true), S("GioiTinh","Giới tính",10,options:["Nam","Nữ","Khác"]), new("NgaySinh","Ngày sinh",typeof(DateTime)), S("DiaChi","Địa chỉ",200), S("SDT","Số điện thoại",15), S("ChucVu","Chức vụ",50)]),
        new("Ban", "Bàn", "MaBan", [S("MaBan","Mã bàn",10,true), S("TenBan","Tên bàn",50,true), S("TrangThai","Trạng thái",50,true,options:["Trống","Có khách","Đặt trước"])]),
        new("Mon", "Món", "MaMon", [S("MaMon","Mã món",10,true), S("TenMon","Tên món",100,true), S("MaLoai","Loại món",10,true,"LoaiMon"), new("DonGia","Đơn giá (đ)",typeof(decimal),Required:true), S("MoTa","Mô tả",250), S("HinhAnh","Tên tệp ảnh",250), S("TrangThai","Trạng thái",50,options:["Đang bán","Ngừng bán"])]),
        new("HoaDon", "Hóa đơn", "MaHD", [S("MaHD","Mã hóa đơn",10,true),S("MaBan","Bàn",10,true,"Ban"),S("MaNV","Nhân viên",10,true,"NhanVien"),new("NgayLap","Ngày lập",typeof(DateTime),Required:true),new("TongTien","Tổng tiền",typeof(decimal),Required:true),S("TrangThai","Trạng thái",50,true,options:["Chưa thanh toán","Đã thanh toán","Đã hủy"]),new("NgayThanhToan","Ngày thanh toán",typeof(DateTime)),new("NgayThanhToanUocTinh","Ngày thu tiền ước tính",typeof(bool)),S("PhuongThucThanhToan","Phương thức thanh toán",20,options:["Tiền mặt","Chuyển khoản"]),new("TienKhachDua","Tiền khách đưa",typeof(decimal))],false),
        new("ChiTietHoaDon", "Chi tiết hóa đơn", "MaHD", [S("MaHD","Mã hóa đơn",10,true,"HoaDon"),S("MaMon","Món",10,true,"Mon"),new("SoLuong","Số lượng",typeof(int),Required:true),new("DonGia","Đơn giá",typeof(decimal),Required:true),new("ThanhTien","Thành tiền",typeof(decimal),Required:true)],false)
    ];
    public static Entity Get(string name) => Entities.FirstOrDefault(e => e.Name == name) ?? throw new CafeException("Danh mục không tồn tại.");
    public static DataSet EmptyDataSet()
    {
        var ds = new DataSet("NewDataSet") { Locale = CultureInfo.InvariantCulture };
        foreach (var e in Entities)
        {
            var table = new DataTable(e.Name) { Locale = CultureInfo.InvariantCulture };
            foreach (var f in e.Fields)
            {
                var c = table.Columns.Add(f.Name, f.Type);
                c.AllowDBNull = !f.Required;
                if (f.Type == typeof(string))
                    c.MaxLength = f.Length;
            }
            table.PrimaryKey = e.Name == "ChiTietHoaDon" ? [table.Columns["MaHD"]!, table.Columns["MaMon"]!] : [table.Columns[e.Key]!];
            ds.Tables.Add(table);
        }
        return ds;
    }
    public static Dictionary<string, object?> Parse(Entity e, IDictionary<string, string?> form)
    {
        var values = new Dictionary<string, object?>();
        foreach (var f in e.Fields)
        {
            var raw = (form.TryGetValue(f.Name, out var input) ? input : null)?.Trim();
            if (string.IsNullOrEmpty(raw))
            {
                if (f.Required)
                    throw new CafeException($"Vui lòng nhập {f.Label.ToLower()}.");
                values[f.Name] = null;
                continue;
            }
            if (f.Type == typeof(string))
            {
                if (raw.Length > f.Length)
                    throw new CafeException($"{f.Label} tối đa {f.Length} ký tự.");
                if (f.Options != null && !f.Options.Contains(raw))
                    throw new CafeException($"{f.Label} không hợp lệ.");
                if (f.Name == e.Key && !System.Text.RegularExpressions.Regex.IsMatch(raw, @"^[A-Za-z0-9_-]+$"))
                    throw new CafeException("Mã chỉ gồm chữ, số, dấu gạch ngang hoặc gạch dưới.");
                if (f.Name == "SDT" && !System.Text.RegularExpressions.Regex.IsMatch(raw, @"^\+?[0-9 ]{8,15}$"))
                    throw new CafeException("Số điện thoại không hợp lệ.");
                values[f.Name] = raw;
            }
            else if (f.Type == typeof(bool))
            {
                if (!bool.TryParse(raw, out var flag))
                    throw new CafeException($"{f.Label} không hợp lệ.");
                values[f.Name] = flag;
            }
            else if (f.Type == typeof(DateTime))
            {
                if (!DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    throw new CafeException($"{f.Label} không hợp lệ.");
                if (f.Name == "NgaySinh" && date.Date > DateTime.Today)
                    throw new CafeException("Ngày sinh không được ở tương lai.");
                values[f.Name] = date;
            }
            else
            {
                if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) || n < 0 || n != decimal.Truncate(n) || n > 999999999999999999m)
                    throw new CafeException($"{f.Label} phải là số nguyên không âm, tối đa 18 chữ số.");
                if (f.Type == typeof(int))
                {
                    if (n <= 0 || n > int.MaxValue)
                        throw new CafeException("Số lượng phải là số nguyên dương.");
                    values[f.Name] = (int)n;
                }
                else
                    values[f.Name] = n;
            }
        }
        return values;
    }
    public static string Text(object? value) => value == null || value == DBNull.Value ? "" : value is bool flag ? (flag ? "true" : "false") : value is DateTime d ? d.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    public static void ValidatePriceRange(decimal? minPrice, decimal? maxPrice)
    {
        foreach (var price in new[] { minPrice, maxPrice })
            if (price.HasValue && (price.Value < 0 || price.Value != decimal.Truncate(price.Value) || price.Value > 999999999999999999m))
                throw new CafeException("Giá lọc phải là số nguyên không âm, tối đa 18 chữ số.");
        if (minPrice.HasValue && maxPrice.HasValue && minPrice > maxPrice)
            throw new CafeException("Giá từ không được lớn hơn giá đến.");
    }
    public static string Display(object? value) => value is decimal n ? n.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ" : value is DateTime d ? d.ToString("dd/MM/yyyy HH:mm") : Text(value);
}

public class CafeException(string message) : Exception(message);
public class CatalogViewModel
{
    public required Entity Entity
    {
        get; init;
    }
    public required DataTable Table
    {
        get; init;
    }
    public string Source { get; init; } = "sql";
    public string Search { get; init; } = "";
    public string Filter { get; init; } = "";
    public string Category { get; init; } = "";
    public string Sort { get; init; } = "name";
    public decimal? MinPrice
    {
        get; init;
    }
    public decimal? MaxPrice
    {
        get; init;
    }
    public string Engine { get; init; } = "dom";
    public Dictionary<string, DataTable> Lookups { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 12;
    public int TotalCount
    {
        get; init;
    }
    public int PageCount => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}
public class EditViewModel
{
    public required Entity Entity
    {
        get; init;
    }
    public Dictionary<string, string?> Values { get; set; } = [];
    public Dictionary<string, DataTable> Lookups { get; init; } = [];
    public string Source { get; init; } = "sql";
    public string Engine { get; init; } = "dom";
    public string? OriginalId
    {
        get; init;
    }
}
public record InvoiceDetail(DataRow Header, DataTable Lines, DataTable Menu, DataTable Tables, DataTable Employees);
public record OpenInvoiceChoice(string Id, string Table);
public record DrinkDetail(DataRow Drink, DataRow? Category, List<DataRow> Related, string Source, string Engine, List<OpenInvoiceChoice> OpenInvoices);
public record XmlReportRow(string MaHD, DateTime NgayLap, string TenBan, string NhanVien, string TenMon, int SoLuong, decimal DonGia, decimal ThanhTien, string TrangThai);
public record BestSeller(string MaMon, string TenMon, int SoLuong, decimal DoanhThu);
public record XmlReport(List<XmlReportRow> Rows, List<BestSeller> BestSellers, decimal Total)
{
    public int SoldQuantity => BestSellers.Sum(item => item.SoLuong);
}
public record XmlCategoryCount(string MaLoai, string TenLoai, int Count);
public class XmlWorkspaceViewModel
{
    public string Content { get; set; } = "";
    public string Version { get; set; } = "";
    public string XPath { get; set; } = "/NewDataSet/Mon[DonGia >= 35000]";
    public List<string> Results { get; set; } = [];
    public List<string> Messages { get; set; } = [];
    public Dictionary<string, int> Counts { get; set; } = [];
    public bool Valid
    {
        get; set;
    }
    public List<XmlCategoryCount> CategoryCounts { get; set; } = [];
}
