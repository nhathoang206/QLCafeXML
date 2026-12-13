using System.Xml;
using System.Xml.Linq;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

/// <summary>Truy vấn trực tiếp XElement từ XML; không phụ thuộc SQL Server.</summary>
public static class XmlLinqService
{
    static XDocument Load(string content)
    {
        using var reader = XmlReader.Create(new StringReader(content), XmlCafeService.SafeReader());
        return XDocument.Load(reader);
    }

    public static List<Dictionary<string, string?>> Query(string content, Entity entity,
        string? search, string? status, string? category, decimal? minPrice, decimal? maxPrice, string sort)
    {
        var document = Load(content);
        IEnumerable<XElement> query = document.Descendants(entity.Name);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(node => entity.Fields.Any(field =>
                ((string?)node.Element(field.Name))?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true));
        if (!string.IsNullOrEmpty(status))
            query = query.Where(node => (string?)node.Element("TrangThai") == status);
        if (entity.Name == "Mon")
        {
            if (!string.IsNullOrEmpty(category))
                query = query.Where(node => (string?)node.Element("MaLoai") == category);
            if (minPrice.HasValue)
                query = query.Where(node => (decimal)node.Element("DonGia")! >= minPrice.Value);
            if (maxPrice.HasValue)
                query = query.Where(node => (decimal)node.Element("DonGia")! <= maxPrice.Value);
            query = sort switch
            {
                "price-up" => query.OrderBy(node => (decimal)node.Element("DonGia")!).ThenBy(node => (string?)node.Element("TenMon")),
                "price-down" => query.OrderByDescending(node => (decimal)node.Element("DonGia")!).ThenBy(node => (string?)node.Element("TenMon")),
                "name" => query.OrderBy(node => (string?)node.Element("TenMon")),
                _ => query.OrderBy(node => (string?)node.Element("MaMon"))
            };
        }
        else
            query = query.OrderBy(node => (string?)node.Element(entity.Key));
        return query.Select(node => entity.Fields.ToDictionary(field => field.Name,
            field => (string?)node.Element(field.Name))).ToList();
    }

    public static List<XmlCategoryCount> CountByCategory(string content)
    {
        var document = Load(content);
        var groups = document.Descendants("Mon").GroupBy(node => (string)node.Element("MaLoai")!)
            .ToDictionary(group => group.Key, group => group.Count());
        return document.Descendants("LoaiMon").OrderBy(node => (string?)node.Element("MaLoai"))
            .Select(node => new XmlCategoryCount((string)node.Element("MaLoai")!,
                (string)node.Element("TenLoai")!, groups.GetValueOrDefault((string)node.Element("MaLoai")!))).ToList();
    }
}
