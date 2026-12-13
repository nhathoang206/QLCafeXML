namespace QLCafeXML.Models;

/// <summary>Ảnh cục bộ tương ứng cột HinhAnh trong cả SQL và XML.</summary>
public static class CafeImages
{
    public static readonly string[] Names = ["capheden", "caphesua", "bacxiu", "americano", "cappuccino", "tradao", "trachanh", "travai", "nuocepcam", "duahau", "chocolate", "matcha", "sinhtobo", "sinhtoxoai", "coca"];
    public static string Menu(object? filename)
    {
        var name = filename?.ToString()?.Trim() ?? "";
        var stem = Path.GetFileNameWithoutExtension(name);
        if (Names.Contains(stem, StringComparer.OrdinalIgnoreCase))
            return "/images/menu/" + stem.ToLowerInvariant() + ".webp";
        // Chỉ chấp nhận tên tệp cục bộ; không đưa URL hoặc đường dẫn tùy ý vào trang.
        if (name.Length > 0 && name.Length <= 150 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
            return "/images/menu/" + Uri.EscapeDataString(name);
        return "/images/menu/placeholder.svg";
    }
}
