using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QLCafeXML.Models;
using QLCafeXML.Services;
namespace QLCafeXML.Controllers;

[Authorize(Roles = "Admin")]
public class XmlController(SqlCafeService sql, XmlCafeService xml, ILogger<XmlController> logger, IWebHostEnvironment env) : Controller
{
    XmlWorkspaceViewModel Workspace()
    {
        try
        {
            var (s, v) = xml.Read();
            var errors = xml.Validate(s);
            var model = new XmlWorkspaceViewModel { Content = s, Version = v, Messages = errors, Valid = errors.Count == 0 };
            if (model.Valid)
            {
                var ds = xml.ToDataSet(s);
                model.Counts = CafeSchema.Entities.ToDictionary(e => e.Name, e => ds.Tables[e.Name]!.Rows.Count);
                model.CategoryCounts = XmlLinqService.CountByCategory(s);
            }
            return model;
        }
        catch (Exception ex) when (ex is CafeException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Đọc Trung tâm XML");
            return new()
            {
                Messages = [UiErrors.Message(ex)]
            };
        }
    }
    public IActionResult Index()
    {
        ViewBag.Backups = xml.Backups();
        return View(Workspace());
    }
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult PreviewImport(string version, bool replace = false)
    {
        SyncPreview? preview = null;
        xml.WithSnapshot(version, data => preview = sql.PreviewImport(data, version, replace));
        return View(preview);
    }
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Export(string version) => Perform(() => xml.Export(sql.Snapshot(), version), "Đã xuất SQL Server → XML bằng SqlDataAdapter và DataSet.WriteXml.");
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Import(string version, bool replace = false, bool confirmed = false, string? sqlVersion = null)
    {
        if (!confirmed)
        {
            TempData["Error"] = "Vui lòng xác nhận cập nhật SQL Server sau khi xem dữ liệu XML.";
            return RedirectToAction(nameof(Index));
        }
        if (string.IsNullOrEmpty(sqlVersion))
        {
            TempData["Error"] = "Hãy xem trước thay đổi trước khi đồng bộ SQL Server.";
            return RedirectToAction(nameof(Index));
        }
        return Perform(() => xml.WithSnapshot(version, ds => sql.Import(ds, replace, sqlVersion, User.Identity!.Name!)), replace ? "Đã đồng bộ toàn bộ 6 bảng nghiệp vụ XML → SQL Server, bao gồm xóa bản ghi vắng mặt." : "Đã gộp XML → SQL Server; thêm mới và cập nhật theo khóa chính.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Validate(string content, string version)
    {
        var errors = xml.Validate(content ?? "");
        return View("Index", new XmlWorkspaceViewModel { Content = content ?? "", Version = version, Valid = errors.Count == 0, Messages = errors.Count > 0 ? errors : ["✓ XML hợp lệ theo XSD. Chọn Lưu XML hợp lệ trước khi đồng bộ sang SQL Server."] });
    }
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Save(string content, string version) => Perform(() => xml.SaveContent(content ?? "", version), "Đã lưu XML hợp lệ và sao lưu phiên bản cũ.");
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(5_500_000)]
    public async Task<IActionResult> Upload(IFormFile? file, string version)
    {
        if (file == null || file.Length == 0 || file.Length > 5_000_000 || !string.Equals(Path.GetExtension(file.FileName), ".xml", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Chọn tệp .xml có dung lượng tối đa 5 MB.";
            return RedirectToAction(nameof(Index));
        }
        using var reader = new StreamReader(file.OpenReadStream());
        var content = await reader.ReadToEndAsync();
        return Perform(() => xml.SaveContent(content, version), "Đã nhập tệp XML sau khi kiểm tra XSD.");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult XPath(string expression)
    {
        var model = Workspace();
        model.XPath = expression;
        try
        {
            model.Results = xml.XPath(expression);
        }
        catch (Exception ex) { logger.LogWarning(ex, "XPath"); model.Messages.Add(UiErrors.Message(ex)); }
        return View("Index", model);
    }
    public IActionResult Download() => File(System.Text.Encoding.UTF8.GetBytes(xml.Read().Content), "application/xml; charset=utf-8", "QLCAFE.xml");
    public IActionResult Schema() => File(System.IO.File.ReadAllBytes(xml.SchemaPath), "application/xml", "QLCAFE.xsd");
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Restore(string name, string version) => Perform(() => xml.Restore(name, version), "Đã phục hồi XML và sao lưu phiên bản trước phục hồi.");
    public IActionResult SqlXml() => File(System.Text.Encoding.UTF8.GetBytes(sql.MenuXml()), "application/xml; charset=utf-8", "DanhSachMon.xml");
    public IActionResult Report(string? invoice = null, string? status = null, DateTime? from = null, DateTime? to = null)
    {
        if (!ModelState.IsValid)
            throw new CafeException("Ngày lọc không hợp lệ. Vui lòng nhập ngày đúng định dạng.");
        ViewBag.Invoice = invoice;
        ViewBag.Status = status;
        ViewBag.From = from;
        ViewBag.To = to;
        return View(xml.Report(invoice, status, from, to));
    }
    public IActionResult Html(string type = "menu", string data = "", bool download = false)
    {
        var html = xml.Transform(type, data);
        if (download)
        {
            // Bản HTML tải xuống mang theo ảnh để mở hoặc trình bày ngoại tuyến.
            if (type == "menu")
            {
                var root = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
                foreach (var name in CafeImages.Names.Append("placeholder"))
                {
                    var extension = name == "placeholder" ? "svg" : "webp";
                    var marker = $"src=\"/images/menu/{name}.{extension}\"";
                    if (!html.Contains(marker, StringComparison.Ordinal))
                        continue;
                    var path = Path.Combine(root, "images", "menu", $"{name}.{extension}");
                    if (!System.IO.File.Exists(path))
                        continue;
                    var mime = extension == "svg" ? "image/svg+xml" : "image/webp";
                    var encoded = Convert.ToBase64String(System.IO.File.ReadAllBytes(path));
                    html = html.Replace(marker, $"src=\"data:{mime};base64,{encoded}\"", StringComparison.Ordinal);
                }
            }
            return File(System.Text.Encoding.UTF8.GetBytes(html), "text/html; charset=utf-8", $"BaoCao-{type}.html");
        }
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src 'self'; base-uri 'none'; frame-ancestors 'self'";
        return Content(html, "text/html; charset=utf-8");
    }
    IActionResult Perform(Action action, string message)
    {
        try
        {
            action();
            TempData["Success"] = message;
        }
        catch (Exception ex) { logger.LogWarning(ex, "Xử lý XML"); TempData["Error"] = UiErrors.Message(ex); }
        return RedirectToAction(nameof(Index));
    }
}
