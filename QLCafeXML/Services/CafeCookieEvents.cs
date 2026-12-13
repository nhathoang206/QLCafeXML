using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace QLCafeXML.Services;

public class CafeCookieEvents(AccountSecurityService accounts, ILogger<CafeCookieEvents> logger) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        try
        {
            if (principal != null && accounts.IsCurrent(principal.Identity?.Name ?? "",
                    principal.FindFirstValue("security_stamp") ?? "", principal.FindFirstValue(ClaimTypes.Role) ?? ""))
                return;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Không thể xác minh phiên đăng nhập");
            context.RejectPrincipal();
            return;
        }
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
