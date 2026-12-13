using System.Data;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using QLCafeXML.Models;
using QLCafeXML.Services;

var project = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../QLCafeXML"));
var configuration = new ConfigurationBuilder().AddJsonFile(Path.Combine(project, "appsettings.json"))
    .AddJsonFile(Path.Combine(project, "appsettings.Local.json"), true).AddEnvironmentVariables().Build();
var originalSettings = new SqlConnectionStringBuilder(configuration.GetConnectionString("QLCAFE"));
var testDatabase = "QLCafe_UpgradeVerify_" + Guid.NewGuid().ToString("N");
var masterSettings = new SqlConnectionStringBuilder(originalSettings.ConnectionString) { InitialCatalog = "master", ConnectTimeout = 5 };
var testSettings = new SqlConnectionStringBuilder(originalSettings.ConnectionString) { InitialCatalog = testDatabase, ConnectTimeout = 5 };
var testConfiguration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    { ["ConnectionStrings:QLCAFE"] = testSettings.ConnectionString }).Build();
var sql = new SqlCafeService(testConfiguration);
int passed = 0, failed = 0;
Process? host = null;
bool created = false;
string? originalBefore = null;

void Assert(bool condition, string message = "Điều kiện sai") { if (!condition) throw new Exception(message); }
void Check(string name, Action action)
{
    try { action(); passed++; Console.WriteLine("PASS " + name); }
    catch (Exception exception) { failed++; Console.WriteLine("FAIL " + name + ": " + exception.Message); }
}
void Reject(Action action)
{
    try { action(); }
    catch (Exception exception) when (exception is CafeException or SqlException) { return; }
    throw new Exception("Thao tác sai đã được chấp nhận");
}
string RawSnapshot(string connectionString)
{
    using var connection = new SqlConnection(connectionString); connection.Open();
    using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
    var result = new DataSet("NewDataSet");
    foreach (var name in new[] { "LoaiMon", "NhanVien", "Ban", "Mon", "HoaDon", "ChiTietHoaDon" })
    {
        var key = CafeSchema.Get(name).Key;
        using var command = new SqlCommand($"SELECT * FROM [{name}] ORDER BY [{key}]" + (name == "ChiTietHoaDon" ? ",[MaMon]" : ""), connection, transaction);
        using var adapter = new SqlDataAdapter(command); adapter.Fill(result, name);
    }
    transaction.Commit(); return result.GetXml();
}
object Scalar(string text)
{
    using var connection = sql.Connect(); using var command = new SqlCommand(text, connection);
    return command.ExecuteScalar()!;
}
void Execute(string text)
{
    using var connection = sql.Connect(); using var command = new SqlCommand(text, connection); command.ExecuteNonQuery();
}

try
{
    originalBefore = RawSnapshot(originalSettings.ConnectionString);
    using (var master = new SqlConnection(masterSettings.ConnectionString))
    {
        master.Open();
        var script = File.ReadAllText(Path.Combine(project, "tài liệu Công Nghệ XML", "Quanlyquancafe.sql"));
        script = script[script.IndexOf("CREATE DATABASE QLCAFE;", StringComparison.Ordinal)..];
        script = Regex.Replace(script, @"\bQLCAFE\b", testDatabase);
        foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(batch)) continue;
            using var command = new SqlCommand(batch, master); command.ExecuteNonQuery(); created = true;
        }
    }
    Check("Migration V2 chạy trên dữ liệu cũ", () => DatabaseMigration.Apply(testConfiguration, project));
    if (failed > 0) throw new Exception("Dừng kiểm thử khi migration chưa thành công.");
    Check("Migration chạy lại không thay dữ liệu nghiệp vụ", () =>
    {
        var before = RawSnapshot(testSettings.ConnectionString);
        DatabaseMigration.Apply(testConfiguration, project);
        Assert(before == RawSnapshot(testSettings.ConnectionString));
    });
    Check("Dữ liệu gốc đủ 15 món, 3 hóa đơn", () => { var data = sql.Snapshot(); Assert(data.Tables["Mon"]!.Rows.Count == 15 && data.Tables["HoaDon"]!.Rows.Count == 3); });
    Check("Mật khẩu cũ đã chuyển sang hash", () => Assert((int)Scalar("SELECT COUNT(*) FROM TaiKhoan WHERE MatKhauHash IS NULL OR MatKhau<>N'!HASHED!'") == 0));
    var accounts = new AccountSecurityService(sql);
    Check("Đăng nhập admin giữ mật khẩu cũ", () => Assert(accounts.Authenticate("admin", "12345")?.Role == "Admin"));
    Check("Mật khẩu sai và SQL injection bị từ chối", () => Assert(accounts.Authenticate("admin", "sai") == null && accounts.Authenticate("admin' OR 1=1--", "12345") == null));
    Check("Không được khóa quản trị viên cuối", () => Reject(() => accounts.Save("admin", "admin", "Admin", true, null, null, false)));
    Check("Không được hạ quyền quản trị viên cuối", () => Reject(() => accounts.Save("admin", "admin", "NhanVien", false, null, null, false)));
    Check("Mật khẩu mới phải đủ mạnh", () => Reject(() => accounts.Save("admin", "stafftest", "NhanVien", false, "NV001", "12345", true)));
    Check("Tạo tài khoản và liên kết nhân viên", () => { accounts.Save("admin", "stafftest", "NhanVien", false, "NV001", "Nhanvien123", true); Assert(accounts.Authenticate("stafftest", "Nhanvien123")?.Employee == "NV001"); });
    Check("Khóa tài khoản thu hồi phiên cũ", () =>
    {
        var identity = accounts.Authenticate("stafftest", "Nhanvien123")!;
        accounts.Save("admin", "stafftest", "NhanVien", true, "NV001", null, false);
        Assert(accounts.Authenticate("stafftest", "Nhanvien123") == null && !accounts.IsCurrent(identity.User, identity.Stamp, identity.Role));
        accounts.Save("admin", "stafftest", "NhanVien", false, "NV001", null, false);
    });
    Check("Đổi mật khẩu kiểm tra mật khẩu hiện tại", () => Reject(() => accounts.ChangePassword("stafftest", "sai", "Nhanvien456")));
    Check("Đổi mật khẩu thu hồi phiên và bỏ mật khẩu cũ", () =>
    {
        var old = accounts.Authenticate("stafftest", "Nhanvien123")!;
        accounts.ChangePassword("stafftest", "Nhanvien123", "Nhanvien456");
        Assert(accounts.Authenticate("stafftest", "Nhanvien123") == null && accounts.Authenticate("stafftest", "Nhanvien456") != null && !accounts.IsCurrent(old.User, old.Stamp, old.Role));
    });
    var bills = new InvoiceService(sql);
    string invoice = "";
    Check("Mở hóa đơn và chống trùng bàn", () => { invoice = bills.Create("B001", "NV001"); Reject(() => bills.Create("B001", "NV001")); });
    Check("Thêm món, giữ đơn giá, tính tổng", () => { bills.SetLine(invoice, "M001", 2, true); Assert(bills.Detail(invoice).Header.Field<decimal>("TongTien") == 40000m); });
    Check("Thiếu tiền mặt rollback thanh toán", () => { var before = sql.Snapshot().GetXml(); Reject(() => bills.Finish(invoice, false, "Tiền mặt", 1000)); Assert(before == sql.Snapshot().GetXml()); });
    Check("Ngày thu tiền tách với ngày lập", () =>
    {
        using var connection = sql.Connect(); using var command = new SqlCommand("UPDATE HoaDon SET NgayLap=@date WHERE MaHD=@id", connection);
        command.Parameters.AddWithValue("@date", CafeClock.Today.AddDays(-1)); command.Parameters.AddWithValue("@id", invoice); command.ExecuteNonQuery();
        bills.Finish(invoice, false, "Tiền mặt", 50000);
        var header = bills.Detail(invoice).Header;
        Assert(header.Field<DateTime>("NgayThanhToan").Date == CafeClock.Today && header.Field<DateTime>("NgayLap").Date != CafeClock.Today && header.Field<decimal>("TienKhachDua") == 50000m);
        Assert(header.Field<bool>("NgayThanhToanUocTinh") == false);
    });
    Check("Thanh toán giải phóng bàn và khóa sửa", () => { Assert(sql.List("Ban", "B001").Rows[0]["TrangThai"].ToString() == "Trống"); Reject(() => bills.SetLine(invoice, "M001", 3)); });
    Check("Dữ liệu thanh toán cũ được đánh dấu ước tính", () => Assert((int)Scalar("SELECT COUNT(*) FROM HoaDon WHERE NgayThanhToanUocTinh=1") == 3));
    Check("Import từ chối bàn Có khách không có hóa đơn", () =>
    {
        var data = sql.Snapshot(); data.Tables["Ban"]!.Rows.Find("B001")!["TrangThai"] = "Có khách";
        var before = sql.Snapshot().GetXml(); Reject(() => sql.Import(data, false)); Assert(before == sql.Snapshot().GetXml());
    });
    Check("Xem trước xác định đúng trường thay đổi", () =>
    {
        var incoming = sql.Snapshot(); incoming.Tables["Mon"]!.Rows.Find("M001")!["TenMon"] = "Cà phê nâng cấp";
        var preview = sql.PreviewImport(incoming, "test", false);
        Assert(preview.Changes.Count == 1 && preview.Changes[0].Operation == "Sửa" && preview.Changes[0].Description.Contains("Tên món"));
    });
    Check("SQL đổi sau xem trước thì từ chối đồng bộ", () =>
    {
        var incoming = sql.Snapshot(); var preview = sql.PreviewImport(incoming, "test", false);
        Execute("UPDATE Mon SET MoTa=N'Đã thay đổi ở phiên khác' WHERE MaMon=N'M001'");
        var before = sql.Snapshot().GetXml(); Reject(() => sql.Import(incoming, false, preview.SqlVersion)); Assert(before == sql.Snapshot().GetXml());
    });
    Check("Import tạo bản sao lưu và nhật ký cùng giao dịch", () =>
    {
        var incoming = sql.Snapshot(); incoming.Tables["Mon"]!.Rows.Find("M001")!["TenMon"] = "Cà phê nâng cấp";
        var preview = sql.PreviewImport(incoming, "test", false);
        var backups = sql.Backups().Rows.Count;
        sql.Import(incoming, false, preview.SqlVersion, "admin");
        Assert(sql.Backups().Rows.Count == backups + 1 && sql.List("Mon", "M001").Rows[0]["TenMon"].ToString() == "Cà phê nâng cấp");
        Assert(sql.Audit().AsEnumerable().Any(row => row["ActionName"].ToString() == "Xml.Import"));
    });
    Check("Bản sao lưu giữ dữ liệu trước nhập", () => { var backup = sql.Backups().Rows[0]; Assert(sql.DownloadBackup((Guid)backup["Id"]).Contains("Cà phê đen")); });
    Check("Phân trang SQL có tổng chính xác", () => { var first = sql.ListPage("Mon", null, null, null, null, null, "price-up", 1, 12); var second = sql.ListPage("Mon", null, null, null, null, null, "price-up", 2, 12); Assert(first.Total == 15 && first.Table.Rows.Count == 12 && second.Table.Rows.Count == 3); });

    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = project, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(Path.Combine(project, "bin/Debug/net10.0/QLCafeXML.dll"));
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add("http://127.0.0.1:5097");
    start.Environment["ConnectionStrings__QLCAFE"] = testSettings.ConnectionString;
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    host = Process.Start(start)!;
    host.BeginOutputReadLine(); host.BeginErrorReadLine();
    using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false };
    using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5097"), Timeout = TimeSpan.FromSeconds(10) };
    for (var i = 0; i < 100; i++)
    {
        try { if (client.GetAsync("/Account/Login").GetAwaiter().GetResult().IsSuccessStatusCode) break; } catch (HttpRequestException) { }
        Thread.Sleep(100);
    }
    string Get(string path) { var response = client.GetAsync(path).GetAwaiter().GetResult(); Assert(response.StatusCode == HttpStatusCode.OK, path + " HTTP " + (int)response.StatusCode); return WebUtility.HtmlDecode(response.Content.ReadAsStringAsync().GetAwaiter().GetResult()); }
    HttpResponseMessage Post(string path, Dictionary<string, string> values, string page)
    {
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        values["__RequestVerificationToken"] = token;
        return client.PostAsync(path, new FormUrlEncodedContent(values)).GetAwaiter().GetResult();
    }
    void Login(string username, string password)
    {
        var page = Get("/Account/Login");
        var response = Post("/Account/Login", new() { ["username"] = username, ["password"] = password }, page);
        Assert(response.StatusCode == HttpStatusCode.Redirect, "Đăng nhập HTTP không thành công");
    }
    Check("Đăng nhập HTTP bằng mật khẩu băm", () => Login("admin", "12345"));
    foreach (var path in new[] { "/", "/Invoices/Tables", "/Admin/Accounts", "/Admin/Audit", "/Admin/Backups", "/Xml", "/Xml/Report" })
        Check("HTTP " + path, () => Get(path));
    Check("HTTP thực đơn có phân trang", () => { var page = Get("/Catalog?entity=Mon"); Assert(Regex.Matches(page, "class=\"menu-card ").Count == 12); Assert(Regex.Matches(Get("/Catalog?entity=Mon&page=2"), "class=\"menu-card ").Count == 3); });
    Check("Bản in mới từ SQL không cần xuất XML", () => { var html = Get("/Invoices/Receipt/" + invoice); Assert(html.Contains(invoice) && html.Contains("50,000") && html.Contains("Cà phê nâng cấp")); });
    Check("CSRF chặn thao tác không có token", () => Assert(client.PostAsync("/Invoices/Finish", new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = invoice })).GetAwaiter().GetResult().StatusCode == HttpStatusCode.BadRequest));
    Check("Đồng bộ HTTP phải qua bước xem trước", () => { var page = Get("/Xml"); var version = Regex.Match(page, "name=\"version\"[^>]*value=\"([^\"]+)\"").Groups[1].Value; var response = Post("/Xml/Import", new() { ["version"] = version, ["confirmed"] = "true" }, page); Assert(response.StatusCode == HttpStatusCode.Redirect); Assert(Get("/Xml").Contains("Hãy xem trước thay đổi")); });
    Check("Đăng xuất admin", () => { var page = Get("/"); Assert(Post("/Account/Logout", new(), page).StatusCode == HttpStatusCode.Redirect); });
    Check("Nhân viên đăng nhập và xem thực đơn", () => { Login("stafftest", "Nhanvien456"); Get("/Catalog?entity=Mon"); Get("/Catalog/Detail/M001"); Get("/Invoices/Tables"); });
    Check("Nhân viên không thấy nút quản trị thực đơn", () => { var page = Get("/Catalog?entity=Mon"); Assert(!page.Contains("menu-edit") && !page.Contains("action=\"/Catalog/Delete\"") && !page.Contains("source-tabs")); });
    foreach (var path in new[] { "/Admin/Accounts", "/Catalog/Edit?entity=Mon", "/Catalog?entity=Ban", "/Catalog?entity=Mon&source=xml", "/Xml" })
        Check("Nhân viên bị chặn " + path, () => { var response = client.GetAsync(path).GetAwaiter().GetResult(); Assert(response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.ToString().Contains("Denied")); });
    Check("Nhân viên in được hóa đơn hiện tại", () => Assert(Get("/Invoices/Receipt/" + invoice).Contains(invoice)));
    Check("Khóa tài khoản kết thúc phiên HTTP", () => { accounts.Save("admin", "stafftest", "NhanVien", true, "NV001", null, false); var response = client.GetAsync("/Invoices/Tables").GetAwaiter().GetResult(); Assert(response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.ToString().Contains("Login")); });
}
catch (Exception exception) { failed++; Console.WriteLine("BLOCKED/FAIL " + exception.Message); }
finally
{
    if (host != null && !host.HasExited) { host.Kill(true); host.WaitForExit(5000); }
    if (created)
    {
        if (!Regex.IsMatch(testDatabase, @"^QLCafe_UpgradeVerify_[a-f0-9]{32}$") || testDatabase.Equals(originalSettings.InitialCatalog, StringComparison.OrdinalIgnoreCase)) throw new Exception("Tên database kiểm thử không an toàn.");
        using var master = new SqlConnection(masterSettings.ConnectionString); master.Open();
        using var cleanup = new SqlCommand($"ALTER DATABASE [{testDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{testDatabase}];", master);
        cleanup.ExecuteNonQuery();
    }
    if (originalBefore != null) Check("Database QLCAFE gốc giữ nguyên", () => Assert(originalBefore == RawSnapshot(originalSettings.ConnectionString)));
}
Console.WriteLine($"RESULT {passed} passed, {failed} failed");
Environment.ExitCode = failed > 0 ? 1 : 0;
