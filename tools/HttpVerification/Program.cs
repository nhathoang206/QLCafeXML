using System.Data;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using QLCafeXML.Models;
using QLCafeXML.Services;

Console.OutputEncoding = new UTF8Encoding(false);
// Kiểm tra MVC/Razor/CSRF/phân quyền trong bộ nhớ, không kết nối mạng hoặc database.
var project=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../QLCafeXML"));
var fixture=Path.GetFullPath(Path.Combine(project,"../artifacts/http-memory"));
Directory.CreateDirectory(fixture);
foreach(var folder in new[]{"XMLData","Schemas","XSLT"})
{
    Directory.CreateDirectory(Path.Combine(fixture,folder));
    foreach(var file in Directory.GetFiles(Path.Combine(project,folder)))File.Copy(file,Path.Combine(fixture,folder,Path.GetFileName(file)),true);
}
var server=new MemoryServer();
var builder=WebApplication.CreateBuilder(new WebApplicationOptions{ContentRootPath=fixture,ApplicationName=typeof(QLCafeXML.Controllers.XmlController).Assembly.GetName().Name,EnvironmentName="Development"});
builder.Logging.ClearProviders();
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(fixture,"Keys")));
builder.WebHost.UseServer(server);
builder.Services.AddControllersWithViews(options=>{options.Filters.Add<CafeExceptionFilter>();options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());}).AddApplicationPart(typeof(QLCafeXML.Controllers.XmlController).Assembly);
builder.Services.AddAuthentication("Fixture").AddScheme<AuthenticationSchemeOptions,FixtureAuthentication>("Fixture",_=>{});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options=>{options.RejectionStatusCode=429;options.AddPolicy("login",context=>RateLimitPartition.GetFixedWindowLimiter("fixture",_=>new FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(1)}));});
builder.Services.AddSingleton<XmlCafeService>();
builder.Services.AddScoped<SqlCafeService,ReadFixtureSql>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddScoped<AccountSecurityService>();
var app=builder.Build();
app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(Path.Combine(project,"wwwroot"))});
app.UseRouting();app.UseRateLimiter();app.UseAuthentication();app.UseAuthorization();
app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
await app.StartAsync();
int passed=0,failed=0;
var cookies=new CookieContainer();
void Assert(bool condition,string message="Điều kiện sai"){if(!condition)throw new Exception(message);}
async Task Check(string name,Func<Task> action){try{await action();passed++;Console.WriteLine("PASS "+name);}catch(Exception ex){failed++;Console.WriteLine("FAIL "+name+": "+ex.Message);}}
async Task<MemoryReply> Send(string method,string path,string role="Admin",Dictionary<string,string>? form=null,byte[]? body=null,string? contentType=null)
{
    var result=await server.Send(method,path,role,cookies.GetCookieHeader(new Uri("http://localhost")),form,body,contentType);
    if(result.Headers.TryGetValue("Set-Cookie",out var values))foreach(var value in values)cookies.SetCookies(new Uri("http://localhost"),value!);
    return result;
}
string Hidden(MemoryReply reply,string name)=>WebUtility.HtmlDecode(Regex.Match(reply.Body,"name=\""+Regex.Escape(name)+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
async Task<MemoryReply> Post(string path,Dictionary<string,string> fields,MemoryReply page,string role="Admin")
{
    fields["__RequestVerificationToken"]=Hidden(page,"__RequestVerificationToken");
    return await Send("POST",path,role,fields);
}
async Task<MemoryReply> Upload(string filename, byte[] bytes, MemoryReply page)
{
    using var multipart=new MultipartFormDataContent("CafeXmlVerificationBoundary");
    multipart.Add(new StringContent(Hidden(page,"__RequestVerificationToken")),"__RequestVerificationToken");
    multipart.Add(new StringContent(Hidden(page,"version")),"version");
    multipart.Add(new ByteArrayContent(bytes),"file",filename);
    return await Send("POST","/Xml/Upload",body:await multipart.ReadAsByteArrayAsync(),contentType:multipart.Headers.ContentType!.ToString());
}
foreach(var path in new[]{"/","/Invoices/Tables","/Invoices/Detail/HD001","/Catalog?entity=Mon","/Catalog/Detail/M001","/Xml","/Xml/Report","/Xml/Html?type=menu","/Xml/Html?type=invoices","/Account/Password"})
    await Check("MVC render "+path,async()=>{var page=await Send("GET",path);Assert(page.Status==200,"HTTP "+page.Status);Assert(!page.Body.Contains("at QLCafeXML."));});
await Check("Phân trang XML giữ đủ dữ liệu",async()=>{var first=await Send("GET","/Catalog?entity=Mon&source=xml&engine=linq");var next=await Send("GET","/Catalog?entity=Mon&source=xml&engine=linq&page=2");Assert(Regex.Matches(first.Body,"class=\"menu-card ").Count==12&&Regex.Matches(next.Body,"class=\"menu-card ").Count==3);});
foreach(var engine in new[]{"dom","linq"})
    await Check("Sắp xếp toàn bộ trước khi phân trang "+engine,async()=>{var page=await Send("GET","/Catalog?entity=Mon&source=xml&engine="+engine+"&sort=price-up&page=2");var ids=Regex.Matches(page.Body,"<span class=\"code-label\">([^<]+)</span>").Select(match=>match.Groups[1].Value).ToArray();Assert(page.Status==200&&ids.SequenceEqual(new[]{"M014","M011","M012"}));});
await Check("Nhân viên xem chi tiết món và bàn phục vụ",async()=>{Assert((await Send("GET","/Catalog?entity=Mon","NhanVien")).Status==200);Assert((await Send("GET","/Catalog/Detail/M001","NhanVien")).Status==200);Assert((await Send("GET","/Invoices/Tables","NhanVien")).Status==200);});
await Check("Giao diện nhân viên ẩn nút sửa/xóa",async()=>{var page=await Send("GET","/Catalog?entity=Mon","NhanVien");Assert(!page.Body.Contains("menu-edit")&&!page.Body.Contains("action=\"/Catalog/Delete\"")&&!page.Body.Contains("source-tabs"));});
foreach(var path in new[]{"/Catalog/Edit?entity=Mon","/Catalog?entity=Ban","/Catalog?entity=Mon&source=xml","/Xml","/Admin/Accounts","/Admin/Audit"})
    await Check("Phân quyền server chặn nhân viên "+path,async()=>Assert((await Send("GET",path,"NhanVien")).Status==403));
await Check("CSRF chặn POST không có token",async()=>Assert((await Send("POST","/Xml/Save",form:new(){["content"]="<NewDataSet/>"})).Status==400));
await Check("Biểu mẫu SQL không yêu cầu version XML khi dữ liệu sai",async()=>
{
    var page=await Send("GET","/Catalog/Edit?entity=Ban");
    var result=await Post("/Catalog/Save",new(){["entity"]="Ban",["source"]="sql",["engine"]="dom",["MaBan"]="TSTVERSION",["TenBan"]="",["TrangThai"]="Trống",["version"]=""},page);
    var body=WebUtility.HtmlDecode(result.Body);
    Assert(result.Status==200&&body.Contains("Tên bàn")&&!body.Contains("version field is required"));
});
await Check("Thiếu version vẫn chặn ghi XML và không tạo bản ghi",async()=>
{
    var page=await Send("GET","/Catalog/Edit?entity=LoaiMon&source=xml");
    var result=await Post("/Catalog/Save",new(){["entity"]="LoaiMon",["source"]="xml",["engine"]="dom",["MaLoai"]="VERCHK",["TenLoai"]="Kiểm thử phiên bản"},page);
    Assert(result.Status==200&&!WebUtility.HtmlDecode(result.Body).Contains("version field is required"));
    Assert(app.Services.GetRequiredService<XmlCafeService>().List("LoaiMon","VERCHK").Rows.Count==0);
});
await Check("XPath qua controller trả kết quả thật",async()=>{var center=await Send("GET","/Xml");var result=await Post("/Xml/XPath",new(){["expression"]="count(//Mon)"},center);Assert(result.Status==200&&result.Body.Contains("xpath-result\">15"));});
await Check("XSD qua controller từ chối XML sai",async()=>{var center=await Send("GET","/Xml");var result=await Post("/Xml/Validate",new(){["content"]="<NewDataSet><Mon/></NewDataSet>",["version"]=Hidden(center,"version")},center);Assert(result.Status==200&&WebUtility.HtmlDecode(result.Body).Contains("Lỗi XSD"));});
await Check("XML qua HTTP từ chối DTD",async()=>{var center=await Send("GET","/Xml");var result=await Post("/Xml/Validate",new(){["content"]="<!DOCTYPE NewDataSet [<!ENTITY demo 'test'>]><NewDataSet>&demo;</NewDataSet>",["version"]=Hidden(center,"version")},center);Assert(result.Status==200&&WebUtility.HtmlDecode(result.Body).Contains("DTD"));});
await Check("XPath sai qua HTTP trả lỗi có hướng dẫn",async()=>{var center=await Send("GET","/Xml");var result=await Post("/Xml/XPath",new(){["expression"]="//Mon["},center);Assert(result.Status==200&&WebUtility.HtmlDecode(result.Body).Contains("XPath")&&!result.Body.Contains("at QLCafeXML."));});
await Check("Lưu XML sai phiên bản không ghi đè",async()=>{var xml=app.Services.GetRequiredService<XmlCafeService>();var before=xml.Read();var center=await Send("GET","/Xml");var result=await Post("/Xml/Save",new(){["content"]=before.Content,["version"]="stale-version"},center);Assert(result.Status==302&&xml.Read()==before);});
await Check("Đồng bộ HTTP thiếu bước xem trước bị chặn",async()=>{var center=await Send("GET","/Xml");var result=await Post("/Xml/Import",new(){["version"]=Hidden(center,"version"),["confirmed"]="true"},center);var page=await Send("GET","/Xml");Assert(result.Status==302&&WebUtility.HtmlDecode(page.Body).Contains("Hãy xem trước thay đổi"));});
await Check("Upload không có tệp bị từ chối",async()=>{var center=await Send("GET","/Xml");var before=app.Services.GetRequiredService<XmlCafeService>().Version;var result=await Post("/Xml/Upload",new(){["version"]=Hidden(center,"version")},center);Assert(result.Status==302&&app.Services.GetRequiredService<XmlCafeService>().Version==before);});
await Check("Upload sai đuôi tệp bị từ chối",async()=>{var center=await Send("GET","/Xml");var xml=app.Services.GetRequiredService<XmlCafeService>();var before=xml.Version;var result=await Upload("test.txt",Encoding.UTF8.GetBytes(xml.Read().Content),center);Assert(result.Status==302&&xml.Version==before);var page=await Send("GET","/Xml");Assert(WebUtility.HtmlDecode(page.Body).Contains("Chọn tệp .xml"));});
await Check("Upload quá 5 MB bị từ chối",async()=>{var center=await Send("GET","/Xml");var xml=app.Services.GetRequiredService<XmlCafeService>();var before=xml.Version;var result=await Upload("large.xml",new byte[5_000_001],center);Assert(result.Status==302&&xml.Version==before);var page=await Send("GET","/Xml");Assert(WebUtility.HtmlDecode(page.Body).Contains("tối đa 5 MB"));});
await Check("Upload XML sai XSD không ghi đè tệp",async()=>{var center=await Send("GET","/Xml");var xml=app.Services.GetRequiredService<XmlCafeService>();var before=xml.Read();var result=await Upload("invalid.xml",Encoding.UTF8.GetBytes("<NewDataSet><Mon/></NewDataSet>"),center);Assert(result.Status==302&&xml.Read()==before);});
await Check("Upload XML hợp lệ lưu và tạo bản sao",async()=>{var center=await Send("GET","/Xml");var xml=app.Services.GetRequiredService<XmlCafeService>();var content=xml.Read().Content;var backups=xml.Backups().Select(b=>b.Name).ToHashSet();var result=await Upload("valid.xml",Encoding.UTF8.GetBytes(content),center);Assert(result.Status==302&&xml.Read().Content==content&&xml.Backups().Any(b=>!backups.Contains(b.Name)));});
await Check("Tải XML và XSD đúng nội dung",async()=>{var xml=await Send("GET","/Xml/Download");var schema=await Send("GET","/Xml/Schema");Assert(xml.Status==200&&xml.Body.Contains("<NewDataSet>")&&!xml.Body.Contains("<TaiKhoan>")&&schema.Status==200&&schema.Body.Contains("<xs:schema"));});
await Check("Báo cáo XSLT nhân viên render qua HTTP",async()=>{var page=await Send("GET","/Xml/Html?type=employees");Assert(page.Status==200&&WebUtility.HtmlDecode(page.Body).Contains("Trần Nhật Hoàng"));});
foreach(var path in new[]{"/","/Invoices/Tables","/Xml"})
    await Check("Chưa đăng nhập không xem được "+path,async()=>Assert((await Send("GET",path,"Anonymous")).Status==401));
await Check("Cây XML và danh sách phục hồi có giao diện",async()=>{var center=await Send("GET","/Xml");Assert(center.Body.Contains("id=\"xml-tree\"")&&center.Body.Contains("/Xml/PreviewImport")&&WebUtility.HtmlDecode(center.Body).Contains("Phục hồi"));});
await Check("Bản in dùng snapshot SQL hiện tại, không cần xuất XML",async()=>{var page=await Send("GET","/Invoices/Receipt/LIVE99","NhanVien");Assert(page.Status==200&&page.Body.Contains("LIVE99")&&page.Body.Contains("20,000"));});
await Check("Ảnh WebP được phục vụ đúng loại nội dung",async()=>{var page=await Send("GET","/images/menu/capheden.webp");Assert(page.Status==200&&page.Headers.ContentType.ToString().StartsWith("image/webp"));});
await Check("Giới hạn đăng nhập trả 429 sau 10 lần",async()=>{var login=await Send("GET","/Account/Login","Anonymous");for(var i=0;i<10;i++)Assert((await Post("/Account/Login",new(){["username"]="",["password"]=""},login,"Anonymous")).Status==200);Assert((await Post("/Account/Login",new(){["username"]="",["password"]=""},login,"Anonymous")).Status==429);});
await app.StopAsync();
Console.WriteLine($"RESULT {passed} passed, {failed} failed (MVC in-memory; SQL được thay bằng fixture chỉ đọc)");
Environment.ExitCode=failed>0?1:0;

public class FixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder):AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role=Request.Headers["X-Test-Role"].ToString();
        if(role=="Anonymous")return Task.FromResult(AuthenticateResult.NoResult());
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name,"fixture"),new Claim(ClaimTypes.Role,role)],Scheme.Name)),Scheme.Name)));
    }
}
public class ReadFixtureSql(XmlCafeService xml):SqlCafeService(new ConfigurationBuilder().Build())
{
    public override DataSet Snapshot()
    {
        var data=xml.Snapshot();var header=data.Tables["HoaDon"]!.NewRow();
        header["MaHD"]="LIVE99";header["MaBan"]="B001";header["MaNV"]="NV001";header["NgayLap"]=CafeClock.Now;header["TongTien"]=20000m;header["TrangThai"]="Chưa thanh toán";
        data.Tables["HoaDon"]!.Rows.Add(header);data.Tables["Ban"]!.Rows.Find("B001")!["TrangThai"]="Có khách";
        data.Tables["ChiTietHoaDon"]!.Rows.Add("LIVE99","M001",1,20000m,20000m);return data;
    }
    public override DataTable List(string name,string? search=null,string? status=null,string? category=null,decimal? minPrice=null,decimal? maxPrice=null)=>xml.List(name,search,status,category,"linq",minPrice,maxPrice);
    public override (DataTable Table,int Total) ListPage(string name,string? search,string? status,string? category,decimal? minPrice,decimal? maxPrice,string sort,int page,int pageSize)
    {
        var all=xml.List(name,search,status,category,"linq",minPrice,maxPrice,sort);var result=all.Clone();
        foreach(var row in all.AsEnumerable().Skip((page-1)*pageSize).Take(pageSize))result.ImportRow(row);
        return(result,all.Rows.Count);
    }
}
public record MemoryReply(int Status,string Body,IHeaderDictionary Headers);
public class MemoryServer:IServer
{
    public IFeatureCollection Features{get;}=new FeatureCollection();
    private Func<IFeatureCollection,Task>? dispatch;
    public Task StartAsync<TContext>(IHttpApplication<TContext> application,CancellationToken token) where TContext:notnull
    {
        dispatch=async features=>{var context=application.CreateContext(features);try{await application.ProcessRequestAsync(context);if(features.Get<IHttpResponseFeature>() is MemoryResponse response)await response.Complete();}finally{application.DisposeContext(context,null);}};
        return Task.CompletedTask;
    }
    public Task StopAsync(CancellationToken token)=>Task.CompletedTask;
    public void Dispose(){}
    public async Task<MemoryReply> Send(string method,string path,string role,string cookies,Dictionary<string,string>? form,byte[]? rawBody=null,string? contentType=null)
    {
        var uri=new Uri("http://localhost"+path);var body=rawBody??Encoding.UTF8.GetBytes(form==null?"":string.Join("&",form.Select(pair=>WebUtility.UrlEncode(pair.Key)+"="+WebUtility.UrlEncode(pair.Value))));
        var request=new HttpRequestFeature{Method=method,Path=uri.AbsolutePath,QueryString=uri.Query,Scheme="http",Protocol="HTTP/1.1",RawTarget=path,Body=new MemoryStream(body)};
        request.Headers.Host="localhost";request.Headers["X-Test-Role"]=role;request.Headers.Cookie=cookies;
        if(form!=null||rawBody!=null){request.Headers.ContentType=contentType??"application/x-www-form-urlencoded";request.Headers.ContentLength=body.Length;}
        var features=new FeatureCollection();var response=new MemoryResponse();using var output=new MemoryStream();
        features.Set<IHttpRequestFeature>(request);features.Set<IHttpResponseFeature>(response);features.Set<IHttpResponseBodyFeature>(new StreamResponseBodyFeature(output));
        features.Set<IHttpRequestBodyDetectionFeature>(new BodyDetection(body.Length>0));
        await dispatch!(features);
        return new(response.StatusCode,Encoding.UTF8.GetString(output.ToArray()),response.Headers);
    }
}
public class BodyDetection(bool present):IHttpRequestBodyDetectionFeature{public bool CanHaveBody=>present;}
public class MemoryResponse:IHttpResponseFeature
{
    public int StatusCode{get;set;}=200;public string? ReasonPhrase{get;set;}public IHeaderDictionary Headers{get;set;}=new HeaderDictionary();public Stream Body{get;set;}=Stream.Null;public bool HasStarted=>false;
    private readonly List<(Func<object,Task> Callback,object State)> starts=[];private readonly List<(Func<object,Task> Callback,object State)> completed=[];
    public void OnStarting(Func<object,Task> callback,object state)=>starts.Add((callback,state));
    public void OnCompleted(Func<object,Task> callback,object state)=>completed.Add((callback,state));
    public async Task Complete(){foreach(var item in starts.AsEnumerable().Reverse())await item.Callback(item.State);foreach(var item in completed.AsEnumerable().Reverse())await item.Callback(item.State);}
}
