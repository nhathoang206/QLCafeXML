using System.Data;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using QLCafeXML.Models;
using QLCafeXML.Services;

Console.OutputEncoding = new System.Text.UTF8Encoding(false);
var project=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../QLCafeXML"));
var testRoot=Path.GetFullPath(Path.Combine(project,"../artifacts/verification"));
Directory.CreateDirectory(testRoot);
foreach(var folder in new[]{"XMLData","Schemas","XSLT"}) {
    Directory.CreateDirectory(Path.Combine(testRoot,folder));
    foreach(var file in Directory.GetFiles(Path.Combine(project,folder)))File.Copy(file,Path.Combine(testRoot,folder,Path.GetFileName(file)),true);
}
var xml=new XmlCafeService(new TestEnvironment(testRoot));
int passed=0,failed=0;
void Check(string name,Action test){try{test();passed++;Console.WriteLine("PASS "+name);}catch(Exception ex){failed++;Console.WriteLine("FAIL "+name+": "+ex.Message);}}
void Assert(bool condition,string message="Điều kiện sai"){if(!condition)throw new Exception(message);}
void Reject(Action action){try{action();}catch(CafeException){return;}throw new Exception("Dữ liệu sai đã được chấp nhận");}
var original=xml.Read().Content;
string EditXml(Action<XDocument> edit){var x=XDocument.Parse(original);edit(x);return x.ToString();}
void SetPaymentField(XElement invoice, string field, object value)
{
    invoice.SetElementValue(field, value);
    foreach (var name in new[] { "NgayThanhToan", "NgayThanhToanUocTinh", "PhuongThucThanhToan", "TienKhachDua" })
    {
        var element = invoice.Element(name);
        if (element == null) continue;
        element.Remove();
        invoice.Add(element);
    }
}
Dictionary<string,object?> Mon(string id)=>CafeSchema.Parse(CafeSchema.Get("Mon"),new Dictionary<string,string?>{{"MaMon",id},{"TenMon","Cà phê kiểm thử & sữa <ngon>"},{"MaLoai","L001"},{"DonGia","32000"},{"MoTa","Thử CRUD thực tế"},{"TrangThai","Đang bán"}});
Check("XSD + nghiệp vụ: dữ liệu SQL gốc",()=>Assert(xml.Validate(original).Count==0,string.Join("; ",xml.Validate(original))));
Check("DataSet.ReadXml: 6 bảng, 15 món, 8 chi tiết",()=>{var ds=xml.Snapshot();Assert(ds.Tables.Count==6&&ds.Tables["Mon"]!.Rows.Count==15&&ds.Tables["ChiTietHoaDon"]!.Rows.Count==8);});
Check("LINQ join: doanh thu 275.000 đ / 8 dòng",()=>{var report=xml.Report();Assert(report.Rows.Count==8&&report.Total==275000m);});
Check("LINQ lọc HD001 và tổng 75.000 đ",()=>{var report=xml.Report("HD001");Assert(report.Rows.Count==3&&report.Total==75000m);});
Check("LINQ ngày và trạng thái",()=>Assert(xml.Report(status:"Đã thanh toán",from:new DateTime(2026,10,2),to:new DateTime(2026,10,2)).Total==95000m));
Check("LINQ group Sum: Bạc xỉu 3 ly / 90.000 đ",()=>{var best=xml.Report().BestSellers.First(b=>b.MaMon=="M003");Assert(best.SoLuong==3&&best.DoanhThu==90000m);});
Check("XPath chọn nút",()=>Assert(xml.XPath("/NewDataSet/Mon[MaLoai='L001']").Count==5));
Check("XPath count",()=>Assert(xml.XPath("count(/NewDataSet/Mon)").Single()=="15"));
Check("XPath sum",()=>Assert(xml.XPath("sum(/NewDataSet/HoaDon/TongTien)").Single()=="275000"));
Check("XPath sai cú pháp bị từ chối",()=>{try{xml.XPath("//Mon[");}catch(System.Xml.XPath.XPathException){return;}throw new Exception("XPath sai được chấp nhận");});
Check("XSD từ chối giá âm",()=>Assert(xml.Validate(EditXml(x=>x.Descendants("DonGia").First().Value="-1")).Count>0));
Check("XSD từ chối số lượng 0",()=>Assert(xml.Validate(EditXml(x=>x.Descendants("SoLuong").First().Value="0")).Count>0));
Check("XSD từ chối khóa chính trùng",()=>Assert(xml.Validate(EditXml(x=>x.Root!.Add(new XElement(x.Root.Elements("Mon").First())))).Count>0));
Check("XSD từ chối khóa ngoại sai",()=>Assert(xml.Validate(EditXml(x=>x.Root!.Elements("Mon").First().Element("MaLoai")!.Value="L999")).Count>0));
Check("XSD từ chối tên quá dài",()=>Assert(xml.Validate(EditXml(x=>x.Descendants("TenMon").First().Value=new string('a',101))).Count>0));
Check("Nghiệp vụ từ chối thành tiền sai",()=>Assert(xml.Validate(EditXml(x=>x.Descendants("ThanhTien").First().Value="999")).Count>0));
Check("Nghiệp vụ từ chối tổng tiền sai",()=>Assert(xml.Validate(EditXml(x=>x.Descendants("TongTien").First().Value="999")).Count>0));
Check("XML sai cú pháp",()=>Assert(xml.Validate("<NewDataSet>").Count>0));
Check("DTD / XXE bị từ chối",()=>Assert(xml.Validate("<!DOCTYPE NewDataSet [<!ENTITY e SYSTEM 'file:///c:/windows/win.ini'>]><NewDataSet>&e;</NewDataSet>").Count>0));
Check("XmlDocument thêm, đọc, sửa, xóa",()=>{xml.Save("Mon",Mon("TSTDOM"),null,"dom",xml.Version);Assert(xml.List("Mon","TSTDOM").Rows.Count==1);var m=Mon("TSTDOM");m["DonGia"]=36000m;xml.Save("Mon",m,"TSTDOM","dom",xml.Version);Assert(xml.List("Mon","TSTDOM").Rows[0].Field<decimal>("DonGia")==36000m);xml.Delete("Mon","TSTDOM","dom",xml.Version);Assert(xml.List("Mon","TSTDOM").Rows.Count==0);});
Check("XDocument thêm, sửa, xóa + LINQ tìm kiếm",()=>{xml.Save("Mon",Mon("TSTLINQ"),null,"linq",xml.Version);Assert(xml.List("Mon","TSTLINQ",engine:"linq").Rows.Count==1);var m=Mon("TSTLINQ");m["TenMon"]="Trà mới";xml.Save("Mon",m,"TSTLINQ","linq",xml.Version);Assert(xml.List("Mon","Trà mới",engine:"linq").Rows.Count==1);xml.Delete("Mon","TSTLINQ","linq",xml.Version);});
Check("DOM không xóa loại đang tham chiếu",()=>Reject(()=>xml.Delete("LoaiMon","L001","dom",xml.Version)));
Check("XDocument không xóa món đã bán",()=>Reject(()=>xml.Delete("Mon","M001","linq",xml.Version)));
Check("Khóa phiên bản ngăn ghi đè",()=>Reject(()=>xml.Save("Mon",Mon("STALE"),null,"dom","version-cu")));
Check("Mã trùng bị từ chối",()=>Reject(()=>xml.Save("Mon",Mon("M001"),null,"dom",xml.Version)));
Check("Chỉnh XML sai không ảnh hưởng tệp hiện tại",()=>{var before=xml.Read().Content;Reject(()=>xml.SaveContent("<NewDataSet><bad/></NewDataSet>",xml.Version));Assert(xml.Read().Content==before);});
Check("Xuất DataSet.WriteXml rồi ReadXml không mất dữ liệu",()=>{var ds=xml.Snapshot();xml.Export(ds,xml.Version);Assert(xml.Snapshot().Tables["Mon"]!.Rows.Count==15&&xml.Report().Total==275000m);});
Check("Bản sao lưu được tạo",()=>Assert(Directory.GetFiles(Path.Combine(testRoot,"XMLData","Backups")).Length>=6));
Check("XSLT thực đơn HTML có tên loại",()=>{var html=xml.Transform("menu");Assert(html.Contains("Cà phê đen")&&html.Contains("Cà phê")&&html.Contains("<html"));});
Check("XSLT tham số Data lọc mã món",()=>{var html=xml.Transform("menu","M001");Assert(html.Contains("Cà phê đen")&&!html.Contains("Cappuccino"));});
Check("XSLT hóa đơn nối chi tiết",()=>{var html=xml.Transform("invoices","HD001");Assert(html.Contains("HD001")&&!html.Contains("HD002")&&html.Contains("75,000")&&html.Contains("Trần Nhật Hoàng"));});
Check("XSLT danh sách nhân viên",()=>Assert(xml.Transform("employees").Contains("Nguyễn Văn An")));
Check("XSLT escape dữ liệu",()=>{xml.Save("Mon",Mon("ESCAPE"),null,"dom",xml.Version);var html=xml.Transform("menu","ESCAPE");Assert(html.Contains("&lt;ngon&gt;")&&!html.Contains("<ngon>"));xml.Delete("Mon","ESCAPE","dom",xml.Version);});
Check("Tìm kiếm + loại + trạng thái XML",()=>Assert(xml.List("Mon",category:"L001",status:"Đang bán").Rows.Count==5));
foreach(var engine in new[]{"dom","linq"})
foreach(var name in new[]{"LoaiMon","NhanVien","Ban"})
Check($"CRUD {name} bằng {engine}",()=>
{
    var e=CafeSchema.Get(name);var raw=new Dictionary<string,string?> {{e.Key,"TESTCRUD"},{e.Fields[1].Name,"Dữ liệu kiểm thử"}};
    if(name=="Ban")raw["TrangThai"]="Trống";
    var values=CafeSchema.Parse(e,raw);xml.Save(name,values,null,engine,xml.Version);
    Assert(xml.List(name,"TESTCRUD",engine:engine).Rows.Count==1);
    values[e.Fields[1].Name]="Đã sửa kiểm thử";xml.Save(name,values,"TESTCRUD",engine,xml.Version);
    Assert(xml.List(name,"Đã sửa kiểm thử",engine:engine).Rows.Count==1);
    xml.Delete(name,"TESTCRUD",engine,xml.Version);Assert(xml.List(name,"TESTCRUD",engine:engine).Rows.Count==0);
});
Check("Nghiệp vụ từ chối ngày sinh tương lai",()=>Assert(xml.Validate(EditXml(x=>x.Descendants("NgaySinh").First().Value=DateTime.Today.AddDays(1).ToString("yyyy-MM-ddTHH:mm:ss"))).Count>0));
Check("XSD từ chối trạng thái hóa đơn ngoài danh sách",()=>Assert(xml.Validate(EditXml(x=>x.Root!.Elements("HoaDon").First().Element("TrangThai")!.Value="Sai trạng thái")).Count>0));
xml.SaveContent(original,xml.Version);
Check("LINQ XML món dưới 30.000 đ",()=>{var table=xml.List("Mon",engine:"linq",maxPrice:29999,sort:"code");Assert(string.Join(",",table.AsEnumerable().Select(r=>r.Field<string>("MaMon")))=="M001,M002,M007,M015");});
Check("LINQ XML khoảng giá kết hợp loại",()=>{var table=xml.List("Mon",category:"L001",engine:"linq",minPrice:25000,maxPrice:35000);Assert(table.Rows.Count==3);});
foreach(var sort in new[]{"price-up","price-down"})
Check("LINQ trực tiếp XElement "+sort,()=>{var values=xml.List("Mon",engine:"linq",sort:sort).AsEnumerable().Select(r=>r.Field<decimal>("DonGia")).ToList();Assert(values.SequenceEqual(sort=="price-up"?values.Order():values.OrderDescending()));});
Check("LINQ thống kê đủ loại, kể cả loại rỗng",()=>{xml.Save("LoaiMon",CafeSchema.Parse(CafeSchema.Get("LoaiMon"),new Dictionary<string,string?>{{"MaLoai","EMPTY"},{"TenLoai","Loại chưa có món"}}),null,"linq",xml.Version);var counts=xml.CountByCategory();Assert(counts.Sum(r=>r.Count)==15&&counts.First(r=>r.MaLoai=="L001").Count==5&&counts.First(r=>r.MaLoai=="EMPTY").Count==0);xml.Delete("LoaiMon","EMPTY","linq",xml.Version);});
Check("Báo cáo LINQ tổng số phần từ XML",()=>Assert(xml.Report().SoldQuantity==9));
Check("Báo cáo LINQ tìm một phần mã",()=>Assert(xml.Report("HD00").Rows.Count==8));
Check("Từ chối khoảng giá sai",()=>Reject(()=>xml.List("Mon",engine:"linq",minPrice:40000,maxPrice:20000)));
Check("Từ chối khoảng ngày sai",()=>Reject(()=>xml.Report(from:new DateTime(2026,10,3),to:new DateTime(2026,10,1))));
Check("DOM lưu thật, instance mới đọc lại được",()=>{xml.Save("Mon",Mon("RELOAD"),null,"dom",xml.Version);var fresh=new XmlCafeService(new TestEnvironment(testRoot));Assert(fresh.List("Mon","RELOAD").Rows.Count==1);xml.Delete("Mon","RELOAD","dom",xml.Version);});
Check("XML không tồn tại trả lỗi có hướng dẫn",()=>{var root=Path.Combine(testRoot,"missing");Directory.CreateDirectory(root);var absent=new XmlCafeService(new TestEnvironment(root));Reject(()=>absent.Read());});
Check("XSD thiếu được báo lỗi validation",()=>{var path=xml.SchemaPath;File.Move(path,path+".off");try{Assert(xml.Validate(original).Any(e=>e.Contains("Không thể đọc lược đồ")));}finally{File.Move(path+".off",path);}});
Check("XSLT lỗi không trả HTML thành công giả",()=>{var path=Path.Combine(testRoot,"XSLT","ThucDon.xslt");var source=File.ReadAllText(path);File.WriteAllText(path,"<invalid/>");try{try{xml.Transform("menu");}catch(System.Xml.Xsl.XsltException){return;}throw new Exception("XSLT sai vẫn thành công");}finally{File.WriteAllText(path,source);}});
Check("Từ chối bàn Có khách không có hóa đơn đang mở",()=>Assert(xml.Validate(EditXml(x=>x.Root!.Elements("Ban").First().Element("TrangThai")!.Value="Có khách")).Count>0));
Check("Từ chối ngày thu tiền trước ngày lập",()=>Assert(xml.Validate(EditXml(x=>SetPaymentField(x.Root!.Elements("HoaDon").First(),"NgayThanhToan","2020-01-01T10:00:00"))).Any(error => error.Contains("thanh toán") || error.Contains("thu tiền"))));
Check("Từ chối tiền mặt chưa đủ trong XML",()=>Assert(xml.Validate(EditXml(x=>{var invoice=x.Root!.Elements("HoaDon").First();SetPaymentField(invoice,"PhuongThucThanhToan","Tiền mặt");SetPaymentField(invoice,"TienKhachDua",1);})).Any(error => error.Contains("khách đưa") || error.Contains("tiền mặt"))));
Check("LINQ báo cáo lọc theo ngày thu tiền thực tế",()=>
{
    var content=EditXml(x=>SetPaymentField(x.Root!.Elements("HoaDon").First(),"NgayThanhToan","2026-12-08T10:00:00"));
    try{xml.SaveContent(content,xml.Version);Assert(xml.Report(from:new DateTime(2026,12,8),to:new DateTime(2026,12,8)).Total==75000m);}
    finally{xml.SaveContent(original,xml.Version);}
});
Check("Phục hồi bản sao lưu XML từ giao diện service",()=>
{
    xml.Save("Mon",Mon("RESTORE"),null,"dom",xml.Version);
    var backup=xml.Backups().First();
    xml.Restore(backup.Name,xml.Version);
    Assert(xml.List("Mon","RESTORE").Rows.Count==0);
});
Check("Phục hồi không cho truy cập đường dẫn ngoài",()=>Reject(()=>xml.Restore("../../appsettings.json",xml.Version)));
Check("Phục hồi kiểm tra phiên bản XML",()=>Reject(()=>xml.Restore(xml.Backups().First().Name,"stale")));
Check("Mật khẩu mới từ chối ngắn hoặc thiếu chữ/số",()=>{Reject(()=>AccountSecurityService.ValidatePassword("12345"));Reject(()=>AccountSecurityService.ValidatePassword("abcdefgh"));AccountSecurityService.ValidatePassword("CaPhe2026");});
Check("Mật khẩu được băm và kiểm tra bằng PasswordHasher",()=>{var h=new Microsoft.AspNetCore.Identity.PasswordHasher<string>();var hash=h.HashPassword("hoang","CaPhe2026");Assert(hash!="CaPhe2026"&&h.VerifyHashedPassword("hoang",hash,"CaPhe2026")!=Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed&&h.VerifyHashedPassword("hoang",hash,"sai")==Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed);});
Check("Quyền sửa danh mục được bảo vệ tại action",()=>{var action=typeof(QLCafeXML.Controllers.CatalogController).GetMethod("Save")!;Assert(action.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true).Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Any(a=>a.Roles=="Admin"));});
Check("Trang quản lý tài khoản chỉ dành cho Admin",()=>Assert(typeof(QLCafeXML.Controllers.AdminController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute),true).Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Any(a=>a.Roles=="Admin")));
Console.WriteLine($"RESULT {passed} passed, {failed} failed");
if(failed>0)Environment.Exit(1);

if(args.Contains("--sql")){
    var cfg=new ConfigurationBuilder().AddJsonFile(Path.Combine(project,"appsettings.json")).AddJsonFile(Path.Combine(project,"appsettings.Local.json"),true).AddEnvironmentVariables().Build();
    var sql=new SqlCafeService(cfg);
    try{using var c=sql.Connect();Console.WriteLine("SQL CONNECTED "+c.DataSource);Assert(sql.Login("admin","12345")?.Role=="Admin");Assert(sql.Snapshot().Tables.Count==6);Console.WriteLine("SQL READ / LOGIN PASS");}
    catch(Exception ex){Console.WriteLine("SQL BLOCKED: "+ex.Message);Environment.ExitCode=2;}
}
if(args.Contains("--serve")){
    // Chỉ máy chủ kiểm thử dùng xác thực test; ứng dụng thật luôn dùng cookie + SQL sp_DangNhap.
    var b=WebApplication.CreateBuilder(new WebApplicationOptions{ContentRootPath=testRoot,ApplicationName=typeof(QLCafeXML.Controllers.XmlController).Assembly.GetName().Name});
    b.Logging.ClearProviders();b.Logging.AddConsole();
    b.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(testRoot,"Keys")));
    b.Configuration.AddJsonFile(Path.Combine(project,"appsettings.json"),optional:false).AddEnvironmentVariables();
    b.WebHost.UseUrls("http://127.0.0.1:5088");
    b.Services.AddControllersWithViews(o=>o.Filters.Add<CafeExceptionFilter>()).AddApplicationPart(typeof(QLCafeXML.Controllers.XmlController).Assembly);
    b.Services.AddControllersWithViews().AddApplicationPart(typeof(VerificationPagesController).Assembly);
    b.Services.AddAuthentication("VerificationOnly").AddScheme<AuthenticationSchemeOptions,VerificationAuth>("VerificationOnly",_=>{});
    b.Services.AddAuthorization();b.Services.AddScoped<SqlCafeService>();b.Services.AddScoped<InvoiceService>();b.Services.AddSingleton<XmlCafeService>();b.Services.AddScoped<AccountSecurityService>();
    var app=b.Build();app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(Path.Combine(project,"wwwroot"))});app.UseRouting();app.UseAuthentication();app.UseAuthorization();app.MapControllerRoute("default","{controller=Xml}/{action=Index}/{id?}");await app.RunAsync();
}
public class VerificationAuth(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder):AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder){protected override Task<AuthenticateResult> HandleAuthenticateAsync()=>Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.Name,"admin"),new Claim(ClaimTypes.Role,"Admin")},Scheme.Name)),Scheme.Name)));}
public class TestEnvironment(string root):IWebHostEnvironment{
    public string ApplicationName{get;set;}="Verification";public string EnvironmentName{get;set;}="Development";public string ContentRootPath{get;set;}=root;public IFileProvider ContentRootFileProvider{get;set;}=new PhysicalFileProvider(root);public string WebRootPath{get;set;}=root;public IFileProvider WebRootFileProvider{get;set;}=new PhysicalFileProvider(root);
}
// Các trang kiểm tra view dùng fixture XML, không kiểm thử hoặc thay thế nghiệp vụ SQL.
[Microsoft.AspNetCore.Authorization.Authorize]
public class VerificationPagesController(XmlCafeService xml):Microsoft.AspNetCore.Mvc.Controller
{
    public Microsoft.AspNetCore.Mvc.IActionResult Dashboard()=>View("~/Views/Home/Index.cshtml",xml.Snapshot());
    public Microsoft.AspNetCore.Mvc.IActionResult InvoiceList()
    {
        var ds=xml.Snapshot();ViewBag.Tables=ds.Tables["Ban"];ViewBag.Employees=ds.Tables["NhanVien"];ViewBag.Search="";ViewBag.Status="";
        return View("~/Views/Invoices/Index.cshtml",ds.Tables["HoaDon"]);
    }
    public Microsoft.AspNetCore.Mvc.IActionResult InvoiceDetail(bool open=false)
    {
        var ds=xml.Snapshot();var header=ds.Tables["HoaDon"]!.Rows.Find("HD001")!;if(open)header["TrangThai"]="Chưa thanh toán";
        var lines=ds.Tables["ChiTietHoaDon"]!.Clone();foreach(var row in ds.Tables["ChiTietHoaDon"]!.AsEnumerable().Where(r=>r.Field<string>("MaHD")=="HD001"))lines.ImportRow(row);
        return View("~/Views/Invoices/Detail.cshtml",new InvoiceDetail(header,lines,ds.Tables["Mon"]!,ds.Tables["Ban"]!,ds.Tables["NhanVien"]!));
    }
}
