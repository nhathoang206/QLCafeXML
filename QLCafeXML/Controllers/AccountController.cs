using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QLCafeXML.Services;
namespace QLCafeXML.Controllers;

public class AccountController(ILogger<AccountController> logger, AccountSecurityService security) : Controller
{
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string? username, string? password, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.Username = username;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) || username.Length > 50 || password.Length > 100)
        {
            ModelState.AddModelError("", "Vui lòng nhập tên đăng nhập và mật khẩu hợp lệ.");
            return View();
        }
        try
        {
            var account = security.Authenticate(username.Trim(), password);
            if (account == null)
            {
                ModelState.AddModelError("", "Tên đăng nhập hoặc mật khẩu không đúng.");
                return View();
            }
            var claims = new[] { new Claim(ClaimTypes.Name, account.User), new Claim(ClaimTypes.Role, account.Role), new Claim("security_stamp", account.Stamp), new Claim("employee", account.Employee ?? "") };
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
        }
        catch (Exception ex) { logger.LogError(ex, "Đăng nhập SQL thất bại"); ModelState.AddModelError("", UiErrors.Message(ex)); return View(); }
    }
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }
    [AllowAnonymous]
    public IActionResult Denied()
    {
        ViewBag.Message = "Bạn không có quyền quản trị cho chức năng này.";
        return View("~/Views/Shared/Problem.cshtml");
    }
    [Authorize] public IActionResult Password() => View();
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Password(string current, string replacement, string confirm)
    {
        try
        {
            if (replacement != confirm)
                throw new QLCafeXML.Models.CafeException("Mật khẩu nhập lại không khớp.");
            security.ChangePassword(User.Identity!.Name!, current ?? "", replacement ?? "");
            await HttpContext.SignOutAsync();
            TempData["Success"] = "Đã đổi mật khẩu. Vui lòng đăng nhập lại.";
            return RedirectToAction(nameof(Login));
        }
        catch (Exception ex) { logger.LogWarning(ex, "Đổi mật khẩu"); ModelState.AddModelError("", UiErrors.Message(ex)); return View(); }
    }
}
