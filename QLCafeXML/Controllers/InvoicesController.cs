using Microsoft.AspNetCore.Authorization;
using System.Data;
using Microsoft.AspNetCore.Mvc;
using QLCafeXML.Services;
namespace QLCafeXML.Controllers;

[Authorize]
public class InvoicesController(SqlCafeService sql, InvoiceService invoices, ILogger<InvoicesController> logger) : Controller
{
    public IActionResult Index(string q = "", string status = "", DateTime? from = null, DateTime? to = null)
    {
        if (!ModelState.IsValid)
            throw new QLCafeXML.Models.CafeException("Ngày lọc không hợp lệ.");
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            throw new QLCafeXML.Models.CafeException("Từ ngày không được lớn hơn đến ngày.");
        ViewBag.Search = q;
        ViewBag.Status = status;
        ViewBag.From = from;
        ViewBag.To = to;
        ViewBag.Tables = sql.List("Ban");
        ViewBag.Employees = sql.List("NhanVien");
        var dt = sql.List("HoaDon", q, status);
        foreach (System.Data.DataRow row in dt.Select())
        if ((from.HasValue && (DateTime)row["NgayLap"] < from.Value.Date) || (to.HasValue && (DateTime)row["NgayLap"] >= to.Value.Date.AddDays(1)))
            dt.Rows.Remove(row);
        return View(dt);
    }
    public IActionResult Detail(string id) => View(invoices.Detail(id));
    IActionResult Perform(Action action, string? id = null)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Dữ liệu hóa đơn không hợp lệ. Kiểm tra mã, số lượng và trạng thái.";
            return id == null ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Detail), new
            {
                id
            });
        }
        try
        {
            action();
            TempData["Success"] = "Thao tác hóa đơn thành công.";
        }
        catch (Exception ex) { logger.LogWarning(ex, "Thao tác hóa đơn"); TempData["Error"] = UiErrors.Message(ex); }
        return id == null ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Detail), new
        {
            id
        });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(string maBan, string maNV)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng chọn bàn và nhân viên hợp lệ.";
            return RedirectToAction(nameof(Index));
        }
        try
        {
            var id = invoices.Create(maBan, maNV);
            return RedirectToAction(nameof(Detail), new
            {
                id
            });
        }
        catch (Exception ex) { logger.LogWarning(ex, "Lập hóa đơn"); TempData["Error"] = UiErrors.Message(ex); return RedirectToAction(nameof(Index)); }
    }
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Line(string id, string maMon, int soLuong, bool add = false) => Perform(() => invoices.SetLine(id, maMon, soLuong, add), id);
    [HttpPost, ValidateAntiForgeryToken] public IActionResult RemoveLine(string id, string maMon) => Perform(() => invoices.RemoveLine(id, maMon), id);
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Finish(string id, bool cancel = false, string method = "Tiền mặt", decimal? cash = null) => Perform(() => invoices.Finish(id, cancel, method, cash), id);
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Header(string id, string maBan, string maNV) => Perform(() => invoices.ChangeHeader(id, maBan, maNV), id);
    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken] public IActionResult Delete(string id) => Perform(() => invoices.Delete(id));
    public IActionResult Tables()
    {
        var snapshot = sql.Snapshot();
        return View(new QLCafeXML.Models.TableServiceView(snapshot.Tables["Ban"]!, snapshot.Tables["HoaDon"]!, snapshot.Tables["NhanVien"]!));
    }
    public IActionResult ForTable(string id)
    {
        var open = sql.List("HoaDon", status: "Chưa thanh toán").AsEnumerable().FirstOrDefault(row => row.Field<string>("MaBan") == id);
        if (open != null)
            return RedirectToAction(nameof(Detail), new
            {
                id = open["MaHD"]
            });
        return RedirectToAction(nameof(Tables), new
        {
            table = id
        });
    }
    public IActionResult Receipt(string id, [FromServices] IWebHostEnvironment environment)
    {
        var snapshot = sql.Snapshot();
        if (snapshot.Tables["HoaDon"]!.Rows.Find(id) == null)
            return NotFound();
        var html = XmlXsltService.Transform(snapshot.GetXml(), Path.Combine(environment.ContentRootPath, "XSLT", "HoaDon.xslt"), id);
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'self'";
        return Content(html, "text/html; charset=utf-8");
    }
}
