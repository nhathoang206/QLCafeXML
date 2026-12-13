using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QLCafeXML.Services;

namespace QLCafeXML.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController(AccountSecurityService accounts, SqlCafeService sql, ILogger<AdminController> logger) : Controller
{
    public IActionResult Accounts()
    {
        ViewBag.Employees = sql.List("NhanVien");
        return View(accounts.List());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveAccount(string username, string role, bool locked, string? employee, string? password, bool create)
    {
        try
        {
            accounts.Save(User.Identity!.Name!, username ?? "", role, locked, employee, password, create);
            TempData["Success"] = "Đã lưu tài khoản. Các phiên cũ của tài khoản này đã hết hiệu lực.";
        }
        catch (Exception exception) { logger.LogWarning(exception, "Lưu tài khoản"); TempData["Error"] = UiErrors.Message(exception); }
        return RedirectToAction(nameof(Accounts));
    }

    public IActionResult Audit(int page = 1)
    {
        ViewBag.Page = Math.Clamp(page, 1, 10000);
        return View(sql.Audit(page));
    }
    public IActionResult Backups() => View(sql.Backups());
    public IActionResult DownloadBackup(Guid id) => File(System.Text.Encoding.UTF8.GetBytes(sql.DownloadBackup(id)), "application/xml", $"QLCAFE-backup-{id}.xml");
}
