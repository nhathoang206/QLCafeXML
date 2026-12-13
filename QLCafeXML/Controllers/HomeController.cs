using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QLCafeXML.Services;
namespace QLCafeXML.Controllers;

[Authorize]
public class HomeController(SqlCafeService sql) : Controller
{
    public IActionResult Index() => View(sql.Snapshot());
    [AllowAnonymous] public IActionResult Error() => View("~/Views/Shared/Problem.cshtml");
    public IActionResult Guide() => View();
}
