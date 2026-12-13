using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QLCafeXML.Models;
using QLCafeXML.Services;
namespace QLCafeXML.Controllers;

[Authorize]
public class CatalogController(SqlCafeService sql, XmlCafeService xml, ILogger<CatalogController> logger) : Controller
{
    static string Source(string source) => source == "xml" ? "xml" : "sql";
    static string Engine(string engine) => engine == "linq" ? "linq" : "dom";
    DataTable List(string name, string source, string? q = null, string? status = null, string? category = null, string engine = "dom", decimal? minPrice = null, decimal? maxPrice = null, string sort = "code") => source == "xml" ? xml.List(name, q, status, category, engine, minPrice, maxPrice, sort) : sql.List(name, q, status, category, minPrice, maxPrice);
    Dictionary<string, DataTable> Lookups(Entity e, string source) => e.Fields.Where(f => f.Lookup != null).Select(f => f.Lookup!).Distinct().ToDictionary(n => n, n => List(n, source));
    public IActionResult Index(string entity = "Mon", string source = "sql", string q = "", string status = "", string category = "", string engine = "dom", string sort = "name", decimal? minPrice = null, decimal? maxPrice = null, int page = 1)
    {
        var e = CafeSchema.Get(entity);
        if (!e.Editable)
            return RedirectToAction("Index", "Invoices");
        source = Source(source);
        engine = Engine(engine);
        if (!User.IsInRole("Admin") && (entity != "Mon" || source != "sql"))
            return Forbid();
        ViewBag.Version = source == "xml" ? xml.Version : "";
        if (!ModelState.IsValid)
            throw new CafeException("Giá lọc không hợp lệ. Vui lòng nhập số nguyên không âm.");
        CafeSchema.ValidatePriceRange(minPrice, maxPrice);
        sort = sort is "price-up" or "price-down" or "code" ? sort : "name";
        page = Math.Clamp(page, 1, 100000);
        const int pageSize = 12;
        System.Data.DataTable table;
        int totalCount;
        if (source == "sql")
        {
            var result = sql.ListPage(entity, q, status, category, minPrice, maxPrice, sort, page, pageSize);
            table = result.Table;
            totalCount = result.Total;
        }
        else
        {
            var all = List(entity, source, q, status, category, engine, minPrice, maxPrice, sort);
            if (entity == "Mon" && engine != "linq")
                all = new DataView(all) { Sort = sort switch { "price-up" => "DonGia ASC,TenMon ASC,MaMon ASC", "price-down" => "DonGia DESC,TenMon ASC,MaMon ASC", "code" => "MaMon ASC", _ => "TenMon ASC,MaMon ASC" } }.ToTable();
            totalCount = all.Rows.Count;
            table = all.Clone();
            foreach (var row in all.AsEnumerable().Skip((page - 1) * pageSize).Take(pageSize))
                table.ImportRow(row);
        }
        if (entity == "Mon" && !(source == "xml" && engine == "linq"))
        {
            var view = new DataView(table) { Sort = sort switch { "price-up" => "DonGia ASC, TenMon ASC", "price-down" => "DonGia DESC, TenMon ASC", "code" => "MaMon ASC", _ => "TenMon ASC" } };
            table = view.ToTable();
        }
        return View(new CatalogViewModel { Entity = e, Table = table, Source = source, Search = q, Filter = status, Category = category, Engine = engine, Sort = sort, MinPrice = minPrice, MaxPrice = maxPrice, Lookups = Lookups(e, source), Page = page, PageSize = pageSize, TotalCount = totalCount });
    }
    public IActionResult Detail(string id, string source = "sql", string engine = "dom")
    {
        source = Source(source);
        engine = Engine(engine);
        if (!User.IsInRole("Admin") && source != "sql")
            return Forbid();
        var menu = List("Mon", source, engine: engine);
        var drink = menu.AsEnumerable().FirstOrDefault(r => r.Field<string>("MaMon") == id);
        if (drink == null)
        {
            Response.StatusCode = 404;
            ViewBag.Source = source;
            ViewBag.Engine = engine;
            return View("DrinkNotFound");
        }
        var category = List("LoaiMon", source, engine: engine).AsEnumerable().FirstOrDefault(r => r["MaLoai"].Equals(drink["MaLoai"]));
        var related = menu.AsEnumerable().Where(r => r["MaLoai"].Equals(drink["MaLoai"]) && !r["MaMon"].Equals(drink["MaMon"])).Take(4).ToList();
        var choices = new List<OpenInvoiceChoice>();
        if (source == "sql")
        {
            var tables = List("Ban", "sql").AsEnumerable().ToDictionary(r => r.Field<string>("MaBan")!, r => r.Field<string>("TenBan")!);
            choices = List("HoaDon", "sql", status: "Chưa thanh toán").AsEnumerable().Select(r => new OpenInvoiceChoice(r.Field<string>("MaHD")!, tables.GetValueOrDefault(r.Field<string>("MaBan")!, r.Field<string>("MaBan")!))).ToList();
        }
        return View(new DrinkDetail(drink, category, related, source, engine, choices));
    }
    [Authorize(Roles = "Admin")]
    public IActionResult Edit(string entity = "Mon", string source = "sql", string? id = null, string engine = "dom")
    {
        var e = CafeSchema.Get(entity);
        if (!e.Editable)
            return BadRequest();
        source = Source(source);
        engine = Engine(engine);
        ViewBag.Version = source == "xml" ? xml.Version : "";
        var values = e.Fields.ToDictionary(f => f.Name, f => (string?)"");
        if (id != null)
        {
            var row = List(entity, source).AsEnumerable().FirstOrDefault(r => r.Field<string>(e.Key) == id);
            if (row == null)
                return NotFound();
            values = e.Fields.ToDictionary(f => f.Name, f => (string?)CafeSchema.Text(row[f.Name]));
        }
        else
        foreach (var f in e.Fields.Where(f => f.Options != null))
            values[f.Name] = f.Options![0];
        return View(new EditViewModel { Entity = e, Values = values, Source = source, Engine = engine, OriginalId = id, Lookups = Lookups(e, source) });
    }
    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public IActionResult Save(string entity, string source, string engine, string? originalId, string? version)
    {
        var e = CafeSchema.Get(entity);
        if (!e.Editable)
            return BadRequest();
        source = Source(source);
        engine = Engine(engine);
        var raw = e.Fields.ToDictionary(f => f.Name, f => (string?)Request.Form[f.Name].ToString());
        try
        {
            var values = CafeSchema.Parse(e, raw);
            if (source == "xml")
                xml.Save(entity, values, originalId, engine, version ?? "");
            else
                sql.Save(entity, values, originalId, User.Identity!.Name!);
            TempData["Success"] = source == "xml" ? "Đã lưu XML và kiểm tra XSD. Có thể đồng bộ sang SQL Server tại Trung tâm XML." : "Đã lưu dữ liệu vào SQL Server.";
            return RedirectToAction(nameof(Index), new
            {
                entity,
                source,
                engine
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Lưu {Entity}", entity);
            ModelState.AddModelError("", UiErrors.Message(ex));
            ViewBag.Version = version ?? "";
            return View("Edit", new EditViewModel { Entity = e, Source = source, Engine = engine, OriginalId = originalId, Values = raw, Lookups = Lookups(e, source) });
        }
    }
    [Authorize(Roles = "Admin"), HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(string entity, string source, string id, string engine, string? version)
    {
        source = Source(source);
        engine = Engine(engine);
        try
        {
            if (source == "xml")
                xml.Delete(entity, id, engine, version ?? "");
            else
                sql.Delete(entity, id, User.Identity!.Name!);
            TempData["Success"] = "Đã xóa bản ghi.";
        }
        catch (Exception ex) { logger.LogWarning(ex, "Xóa {Entity}", entity); TempData["Error"] = UiErrors.Message(ex); }
        return RedirectToAction(nameof(Index), new
        {
            entity,
            source,
            engine
        });
    }
}
