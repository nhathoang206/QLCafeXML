using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public class XmlCafeService(IWebHostEnvironment env)
{
    readonly object gate = new();
    public string DataPath => Path.Combine(env.ContentRootPath, "XMLData", "QLCAFE.xml");
    public string SchemaPath => Path.Combine(env.ContentRootPath, "Schemas", "QLCAFE.xsd");
    public static XmlReaderSettings SafeReader() => new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 5_000_000 };
    static string Hash(string content) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    string ReadUnlocked() => File.Exists(DataPath) ? File.ReadAllText(DataPath, Encoding.UTF8) : throw new CafeException("Chưa có XML. Hãy xuất dữ liệu SQL Server trước.");
    public (string Content, string Version) Read()
    {
        lock (gate)
        {
            var s = ReadUnlocked();
            return (s, Hash(s));
        }
    }
    void CheckVersion(string expected)
    {
        var current = File.Exists(DataPath) ? Hash(ReadUnlocked()) : "";
        if (current != expected)
            throw new CafeException("XML đã thay đổi ở phiên khác. Hãy tải lại trước khi lưu.");
    }
    public List<string> Validate(string content) => XmlSchemaValidator.Validate(content, SchemaPath, ToDataSet);
    public DataSet ToDataSet(string content)
    {
        var ds = CafeSchema.EmptyDataSet();
        using var r = XmlReader.Create(new StringReader(content), SafeReader());
        ds.ReadXml(r, XmlReadMode.IgnoreSchema);
        return ds;
    }
    public DataSet Snapshot()
    {
        var (s, _) = Read();
        var errors = Validate(s);
        if (errors.Count > 0)
            throw new CafeException(string.Join("\n", errors));
        return ToDataSet(s);
    }
    void WriteUnlocked(string content)
    {
        var errors = Validate(content);
        if (errors.Count > 0)
            throw new CafeException("XML không hợp lệ: " + string.Join("; ", errors));
        Directory.CreateDirectory(Path.GetDirectoryName(DataPath)!);
        if (File.Exists(DataPath))
        {
            var backup = Path.Combine(env.ContentRootPath, "XMLData", "Backups");
            Directory.CreateDirectory(backup);
            File.Copy(DataPath, Path.Combine(backup, $"QLCAFE-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.xml"));
        }
        var temp = DataPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            File.Move(temp, DataPath, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public void SaveContent(string content, string version)
    {
        lock (gate)
        {
            CheckVersion(version);
            WriteUnlocked(content);
        }
    }
    public void Export(DataSet ds, string version)
    {
        using var sw = new Utf8StringWriter();
        using (var w = XmlWriter.Create(sw, new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) }))
            ds.WriteXml(w, XmlWriteMode.IgnoreSchema);
        SaveContent(sw.ToString(), version);
    }
    public DataTable List(string name, string? search = null, string? status = null, string? category = null, string engine = "dom", decimal? minPrice = null, decimal? maxPrice = null, string sort = "code")
    {
        CafeSchema.ValidatePriceRange(minPrice, maxPrice);
        var e = CafeSchema.Get(name);
        var (s, _) = Read();
        var result = CafeSchema.EmptyDataSet().Tables[name]!;
        var errors = Validate(s);
        if (errors.Count > 0)
            throw new CafeException("Không thể đọc XML: " + string.Join("; ", errors));
        IEnumerable<Dictionary<string, string?>> rows;
        if (engine == "linq")
        {
            rows = XmlLinqService.Query(s, e, search, status, category, minPrice, maxPrice, sort);
        }
        else
        {
            var doc = new XmlDocument { XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(s), SafeReader());
            doc.Load(reader);
            rows = doc.GetElementsByTagName(name).OfType<XmlElement>().Select(node => e.Fields.ToDictionary(f => f.Name, f => (string?)node[f.Name]?.InnerText));
        }
        foreach (var raw in rows)
        {
            if (!string.IsNullOrEmpty(search) && !raw.Values.Any(v => v?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true))
                continue;
            if (!string.IsNullOrEmpty(status) && raw.GetValueOrDefault("TrangThai") != status)
                continue;
            if (!string.IsNullOrEmpty(category) && name == "Mon" && raw.GetValueOrDefault("MaLoai") != category)
                continue;
            if (name == "Mon")
            {
                var price = decimal.Parse(raw["DonGia"]!, CultureInfo.InvariantCulture);
                if (minPrice.HasValue && price < minPrice.Value || maxPrice.HasValue && price > maxPrice.Value)
                    continue;
            }
            var parsed = CafeSchema.Parse(e, raw);
            result.Rows.Add(e.Fields.Select(f => parsed[f.Name] ?? DBNull.Value).ToArray());
        }
        return result;
    }
    public List<XmlCategoryCount> CountByCategory()
    {
        var (s, _) = Read();
        var errors = Validate(s);
        if (errors.Count > 0)
            throw new CafeException(string.Join("; ", errors));
        return XmlLinqService.CountByCategory(s);
    }
    public void Save(string name, Dictionary<string, object?> values, string? originalId, string engine, string version)
    {
        var e = CafeSchema.Get(name);
        if (!e.Editable)
            throw new CafeException("Chỉ chỉnh sửa danh mục trực tiếp trong XML.");
        lock (gate)
        {
            CheckVersion(version);
            var s = ReadUnlocked();
            var id = CafeSchema.Text(values[e.Key]);
            if (originalId != null && id != originalId)
                throw new CafeException("Không được đổi mã khi sửa.");
            if (engine == "linq")
            {
                using var r = XmlReader.Create(new StringReader(s), SafeReader());
                var doc = XDocument.Load(r);
                var node = doc.Root!.Elements(name).FirstOrDefault(n => (string?)n.Element(e.Key) == id);
                if (originalId == null && node != null)
                    throw new CafeException("Mã đã tồn tại trong XML.");
                if (originalId != null && node == null)
                    throw new CafeException("Không tìm thấy bản ghi XML.");
                var fresh = new XElement(name, e.Fields.Where(f => values[f.Name] != null).Select(f => new XElement(f.Name, CafeSchema.Text(values[f.Name]))));
                if (node == null)
                    doc.Root.Add(fresh);
                else
                    node.ReplaceWith(fresh);
                WriteUnlocked(doc.ToString());
            }
            else
            {
                var doc = new XmlDocument { XmlResolver = null };
                using var r = XmlReader.Create(new StringReader(s), SafeReader());
                doc.Load(r);
                var node = doc.GetElementsByTagName(name).OfType<XmlElement>().FirstOrDefault(n => n[e.Key]?.InnerText == id);
                if (originalId == null && node != null)
                    throw new CafeException("Mã đã tồn tại trong XML.");
                if (originalId != null && node == null)
                    throw new CafeException("Không tìm thấy bản ghi XML.");
                var fresh = doc.CreateElement(name);
                foreach (var f in e.Fields.Where(f => values[f.Name] != null))
                {
                    var child = doc.CreateElement(f.Name);
                    child.InnerText = CafeSchema.Text(values[f.Name]);
                    fresh.AppendChild(child);
                }
                if (node == null)
                    doc.DocumentElement!.AppendChild(fresh);
                else
                    doc.DocumentElement!.ReplaceChild(fresh, node);
                WriteUnlocked(doc.OuterXml);
            }
        }
    }
    public void Delete(string name, string id, string engine, string version)
    {
        var e = CafeSchema.Get(name);
        if (!e.Editable)
            throw new CafeException("Chỉ chỉnh sửa danh mục trực tiếp trong XML.");
        lock (gate)
        {
            CheckVersion(version);
            var s = ReadUnlocked();
            if (engine == "linq")
            {
                using var r = XmlReader.Create(new StringReader(s), SafeReader());
                var doc = XDocument.Load(r);
                var node = doc.Root!.Elements(name).FirstOrDefault(n => (string?)n.Element(e.Key) == id) ?? throw new CafeException("Không tìm thấy bản ghi XML.");
                node.Remove();
                WriteUnlocked(doc.ToString());
            }
            else
            {
                var doc = new XmlDocument { XmlResolver = null };
                using var r = XmlReader.Create(new StringReader(s), SafeReader());
                doc.Load(r);
                var node = doc.GetElementsByTagName(name).OfType<XmlElement>().FirstOrDefault(n => n[e.Key]?.InnerText == id) ?? throw new CafeException("Không tìm thấy bản ghi XML.");
                node.ParentNode!.RemoveChild(node);
                WriteUnlocked(doc.OuterXml);
            }
        }
    }
    public List<string> XPath(string expression) => XmlXPathService.Execute(Read().Content, expression);
    public XmlReport Report(string? invoice = null, string? status = null, DateTime? from = null, DateTime? to = null)
    {
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            throw new CafeException("Từ ngày không được lớn hơn đến ngày.");
        var (s, _) = Read();
        var errors = Validate(s);
        if (errors.Count > 0)
            throw new CafeException(string.Join("; ", errors));
        using var r = XmlReader.Create(new StringReader(s), SafeReader());
        var x = XDocument.Load(r);
        var root = x.Root!;
        // Bài 6: join master/detail/item, where, orderby, group và Sum trực tiếp trên XElement.
        var query = from hd in root.Elements("HoaDon")
                    join ct in root.Elements("ChiTietHoaDon") on (string?)hd.Element("MaHD") equals (string?)ct.Element("MaHD")
                    join mon in root.Elements("Mon") on (string?)ct.Element("MaMon") equals (string?)mon.Element("MaMon")
                    join ban in root.Elements("Ban") on (string?)hd.Element("MaBan") equals (string?)ban.Element("MaBan")
                    join nv in root.Elements("NhanVien") on (string?)hd.Element("MaNV") equals (string?)nv.Element("MaNV")
                    let date = (string?)hd.Element("TrangThai") == "Đã thanh toán" ? ((DateTime?)hd.Element("NgayThanhToan") ?? (DateTime)hd.Element("NgayLap")!) : (DateTime)hd.Element("NgayLap")!
                    where (string.IsNullOrEmpty(invoice) || ((string)hd.Element("MaHD")!).Contains(invoice, StringComparison.OrdinalIgnoreCase))
                       && (string.IsNullOrEmpty(status) || (string?)hd.Element("TrangThai") == status)
                       && (!@from.HasValue || date.Date >= @from.Value.Date) && (!to.HasValue || date.Date <= to.Value.Date)
                    orderby date descending, (string?)mon.Element("TenMon")
                    select new
                    {
                        Row = new XmlReportRow((string)hd.Element("MaHD")!, date, (string)ban.Element("TenBan")!, (string)nv.Element("HoTen")!, (string)mon.Element("TenMon")!, (int)ct.Element("SoLuong")!, (decimal)ct.Element("DonGia")!, (decimal)ct.Element("ThanhTien")!, (string)hd.Element("TrangThai")!),
                        Code = (string)mon.Element("MaMon")!
                    };
        var list = query.ToList();
        var best = (from q in list where q.Row.TrangThai == "Đã thanh toán" group q by new { q.Code, q.Row.TenMon } into g orderby g.Sum(q => q.Row.ThanhTien) descending select new BestSeller(g.Key.Code, g.Key.TenMon, g.Sum(q => q.Row.SoLuong), g.Sum(q => q.Row.ThanhTien))).ToList();
        return new(list.Select(q => q.Row).ToList(), best, list.Where(q => q.Row.TrangThai == "Đã thanh toán").Sum(q => q.Row.ThanhTien));
    }
    public string Transform(string type, string data = "")
    {
        var file = type switch
        {
            "menu" => "ThucDon.xslt",
            "invoices" => "HoaDon.xslt",
            "employees" => "NhanVien.xslt",
            _ => throw new CafeException("Báo cáo XSLT không tồn tại.")
        };
        var (s, _) = Read();
        var errors = Validate(s);
        if (errors.Count > 0)
            throw new CafeException(string.Join("; ", errors));
        return XmlXsltService.Transform(s, Path.Combine(env.ContentRootPath, "XSLT", file), data);
    }
    public void WithSnapshot(string version, Action<DataSet> action)
    {
        lock (gate)
        {
            CheckVersion(version);
            action(Snapshot());
        }
    }
    public string Version => Read().Version;
    public List<XmlBackup> Backups()
    {
        var directory = Path.Combine(env.ContentRootPath, "XMLData", "Backups");
        if (!Directory.Exists(directory))
            return [];
        return new DirectoryInfo(directory).GetFiles("QLCAFE-*.xml").OrderByDescending(file => file.CreationTimeUtc).Take(30)
            .Select(file => new XmlBackup(file.Name, file.CreationTimeUtc, file.Length)).ToList();
    }
    public void Restore(string name, string version)
    {
        if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name) || !System.Text.RegularExpressions.Regex.IsMatch(name, @"^QLCAFE-[0-9]{17}-[a-f0-9]{32}\.xml$"))
            throw new CafeException("Tên bản sao lưu không hợp lệ.");
        var path = Path.Combine(env.ContentRootPath, "XMLData", "Backups", name);
        if (!File.Exists(path))
            throw new CafeException("Bản sao lưu không tồn tại.");
        if (new FileInfo(path).Length > 5_000_000)
            throw new CafeException("Bản sao lưu vượt quá 5 MB.");
        SaveContent(File.ReadAllText(path, Encoding.UTF8), version);
    }
}
public class Utf8StringWriter : StringWriter
{
    public override Encoding Encoding => new UTF8Encoding(false);
}


