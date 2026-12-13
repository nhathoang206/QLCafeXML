using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using System.Threading.RateLimiting;
using QLCafeXML.Services;
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true).AddEnvironmentVariables();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AccountSecurityService>();
builder.Services.AddScoped<CafeCookieEvents>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
// Console logging works in Visual Studio, terminal, Docker and restricted Windows accounts.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => { o.ValueLengthLimit = 5_000_000; o.MultipartBodyLengthLimit = 5_500_000; });
builder.Services.AddControllersWithViews(o => { o.Filters.Add<CafeExceptionFilter>(); o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()); });
builder.Services.AddScoped<SqlCafeService>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddSingleton<XmlCafeService>();
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "Keys")));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o => { o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/Denied"; o.Cookie.Name = "QLCafe.Auth"; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Lax; o.ExpireTimeSpan = TimeSpan.FromHours(4); o.SlidingExpiration = true; });
builder.Services.AddAuthorization();
builder.Services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options => options.EventsType = typeof(CafeCookieEvents));
var app = builder.Build();
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:AutoUpgrade"))
{
    try
    {
        DatabaseMigration.Apply(app.Configuration, app.Environment.ContentRootPath);
        app.Logger.LogInformation("Database QLCAFE đã sẵn sàng với schema V2.");
    }
    catch (Exception exception) { app.Logger.LogWarning(exception, "Chưa nâng cấp được SQL. Bật SQL Server và chạy lại ứng dụng hoặc tools/DatabaseSetup -- --upgrade."); }
}
app.UseExceptionHandler("/Home/Error");
if (!app.Environment.IsDevelopment()) { app.UseHsts(); app.UseHttpsRedirection(); }
app.Use(async (context, next) => { context.Response.Headers.XContentTypeOptions = "nosniff"; context.Response.Headers.XFrameOptions = "SAMEORIGIN"; await next(); });
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
public partial class Program;
