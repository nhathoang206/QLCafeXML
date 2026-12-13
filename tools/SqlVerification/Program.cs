using System.Data;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.FileProviders;
using QLCafeXML.Models;
using QLCafeXML.Services;

var project=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../QLCafeXML"));
var cfg=new ConfigurationBuilder().AddJsonFile(Path.Combine(project,"appsettings.json")).AddJsonFile(Path.Combine(project,"appsettings.Local.json"),true).AddEnvironmentVariables().Build();
var actual=new SqlCafeService(cfg);
var actualBefore=actual.Snapshot().GetXml();
var settings=new SqlConnectionStringBuilder(cfg.GetConnectionString("QLCAFE"));
var database="QLCAFE_Verify_"+Guid.NewGuid().ToString("N");
settings.InitialCatalog="master";
using var master=new SqlConnection(settings.ConnectionString);master.Open();
var created=false;
var passed=0;var failed=0;
Process? host=null;
void Assert(bool condition,string reason="Điều kiện sai"){if(!condition)throw new Exception(reason);}
void Check(string label,Action action){try{action();passed++;Console.WriteLine("PASS "+label);}catch(Exception ex){failed++;Console.WriteLine("FAIL "+label+": "+ex.Message);}}
void Reject(Action action){try{action();}catch(Exception ex) when(ex is CafeException or SqlException){return;}throw new Exception("Thao tác sai đã được chấp nhận");}
Dictionary<string,object?> Values(string name,params (string Field,string Value)[] items)=>CafeSchema.Parse(CafeSchema.Get(name),items.ToDictionary(i=>i.Field,i=>(string?)i.Value));
Dictionary<string,object?> RowValues(DataRow row,string name)=>CafeSchema.Get(name).Fields.ToDictionary(f=>f.Name,f=>row.IsNull(f.Name)?null:(object?)row[f.Name]);
var fixture=Path.GetFullPath(Path.Combine(project,"../artifacts/sql-verification",database));
Directory.CreateDirectory(fixture);
void CopyFolder(string src,string dest){Directory.CreateDirectory(dest);foreach(var f in Directory.GetFiles(src))File.Copy(f,Path.Combine(dest,Path.GetFileName(f)),true);foreach(var sub in Directory.GetDirectories(src))CopyFolder(sub,Path.Combine(dest,Path.GetFileName(sub)));}
foreach(var folder in new[]{"Schemas","XSLT","wwwroot"})CopyFolder(Path.Combine(project,folder),Path.Combine(fixture,folder));
Directory.CreateDirectory(Path.Combine(fixture,"XMLData"));
File.Copy(Path.Combine(project,"appsettings.json"),Path.Combine(fixture,"appsettings.json"));
try
{
    var script=File.ReadAllText(Path.Combine(project,"tài liệu Công Nghệ XML","Quanlyquancafe.sql"),Encoding.UTF8);
    script=script[script.IndexOf("CREATE DATABASE QLCAFE;",StringComparison.Ordinal)..];
    script=Regex.Replace(script,@"\bQLCAFE\b",database);
    var batches=Regex.Split(script,@"^\s*GO\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase);
    foreach(var batch in batches.Where(b=>!string.IsNullOrWhiteSpace(b)))
    {using var command=new SqlCommand(batch,master){CommandTimeout=60};command.ExecuteNonQuery();created=true;}
    settings.InitialCatalog=database;
    var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:QLCAFE",settings.ConnectionString}}).Build();
    DatabaseMigration.Apply(config,project);var sql=new SqlCafeService(config);var bills=new InvoiceService(sql);var xml=new XmlCafeService(new FixtureEnvironment(fixture));
    Check("SQL QLCAFE thật: admin / 12345",()=>Assert(actual.Login("admin","12345")?.Role=="Admin"));
    Check("SQL đăng nhập sai bị từ chối",()=>Assert(sql.Login("admin","sai")==null&&sql.Login("admin' OR 1=1--","12345")==null));
    Check("SQL snapshot đúng dữ liệu giảng viên",()=>{var ds=sql.Snapshot();CafeIntegrity.Ensure(ds);Assert(ds.Tables["Mon"]!.Rows.Count==15&&ds.Tables["HoaDon"]!.Rows.Count==3);});
    foreach(var name in new[]{"LoaiMon","NhanVien","Ban","Mon"})
    Check("SQL CRUD "+name,()=>
    {
        var e=CafeSchema.Get(name);var fields=new List<(string,string)>{(e.Key,"SQLTEST"),(e.Fields[1].Name,"Kiểm %_[' thử")};
        if(name=="Ban")fields.Add(("TrangThai","Trống"));
        if(name=="Mon"){fields.Add(("MaLoai","L001"));fields.Add(("DonGia","31000"));fields.Add(("TrangThai","Đang bán"));}
        var values=Values(name,fields.ToArray());sql.Save(name,values,null);
        Assert(sql.List(name,"SQLTEST").Rows.Count==1);
        Assert(sql.List(name,"%_['").Rows.Count==1,"LIKE phải escape ký tự đặc biệt");
        values[e.Fields[1].Name]="Đã sửa tiếng Việt";sql.Save(name,values,"SQLTEST");
        Assert(sql.List(name,"Đã sửa tiếng Việt").Rows.Count==1);
        Reject(()=>sql.Save(name,values,null));
        sql.Delete(name,"SQLTEST");Assert(sql.List(name,"SQLTEST").Rows.Count==0);
    });
    Check("SQL tìm và lọc món",()=>Assert(sql.List("Mon","Cà phê",status:"Đang bán",category:"L001").Rows.Count>=2));
    Check("SQL FK ngăn xóa loại / món đã dùng",()=>{Reject(()=>sql.Delete("LoaiMon","L001"));Reject(()=>sql.Delete("Mon","M001"));Assert(sql.List("Mon","M001").Rows.Count==1);});
    Check("SQL FK sai rollback thêm món",()=>{Reject(()=>sql.Save("Mon",Values("Mon",("MaMon","BADFK"),("TenMon","Sai khóa"),("MaLoai","L999"),("DonGia","1")),null));Assert(sql.List("Mon","BADFK").Rows.Count==0);});
    string id="",other="";
    Check("Lập hóa đơn và chiếm bàn",()=>{id=bills.Create("B001","NV001");Assert(bills.Detail(id).Header.Field<decimal>("TongTien")==0m&&sql.List("Ban","B001").Rows[0]["TrangThai"].ToString()=="Có khách");});
    Check("Không mở trùng bàn",()=>Reject(()=>bills.Create("B001","NV001")));
    Check("Thêm món / cộng số lượng / tính tổng",()=>{bills.SetLine(id,"M001",2,true);bills.SetLine(id,"M001",1,true);Assert(bills.Detail(id).Header.Field<decimal>("TongTien")==60000m);});
    Check("Đơn giá cũ giữ nguyên sau đổi giá món",()=>{var values=RowValues(sql.List("Mon","M001").Rows[0],"Mon");values["DonGia"]=22000m;sql.Save("Mon",values,"M001");bills.SetLine(id,"M001",4);Assert(bills.Detail(id).Header.Field<decimal>("TongTien")==80000m);other=bills.Create("B002","NV002");bills.SetLine(other,"M001",1,true);Assert(bills.Detail(other).Header.Field<decimal>("TongTien")==22000m);values["DonGia"]=20000m;sql.Save("Mon",values,"M001");});
    Check("Thêm / bỏ món cập nhật tổng",()=>{bills.SetLine(id,"M002",1,true);Assert(bills.Detail(id).Header.Field<decimal>("TongTien")==105000m);bills.RemoveLine(id,"M002");Assert(bills.Detail(id).Header.Field<decimal>("TongTien")==80000m);});
    Check("Số lượng / món sai không thay đổi hóa đơn",()=>{Reject(()=>bills.SetLine(id,"M001",0));Reject(()=>bills.SetLine(id,"MISSING",1));Assert(bills.Detail(id).Header.Field<decimal>("TongTien")==80000m);});
    Check("Bàn đang mở không đặt trạng thái trống",()=>{var v=RowValues(sql.List("Ban","B001").Rows[0],"Ban");v["TrangThai"]="Trống";Reject(()=>sql.Save("Ban",v,"B001"));});
    Check("Chuyển bàn và nhân viên",()=>{bills.ChangeHeader(id,"B003","NV003");var hd=bills.Detail(id).Header;Assert(hd["MaBan"].ToString()=="B003"&&hd["MaNV"].ToString()=="NV003"&&sql.List("Ban","B001").Rows[0]["TrangThai"].ToString()=="Trống");});
    Check("Chuyển sang bàn đang có khách bị từ chối",()=>{Reject(()=>bills.ChangeHeader(id,"B002","NV001"));Assert(bills.Detail(id).Header["MaBan"].ToString()=="B003");});
    Check("Thanh toán / giải phóng bàn / khóa sửa",()=>{bills.Finish(id,false);Assert(bills.Detail(id).Header["TrangThai"].ToString()=="Đã thanh toán"&&sql.List("Ban","B003").Rows[0]["TrangThai"].ToString()=="Trống");Reject(()=>bills.SetLine(id,"M001",1));Reject(()=>bills.Delete(id));});
    Check("Hủy / xóa hóa đơn cùng chi tiết",()=>{bills.Finish(other,true);Assert(sql.List("Ban","B002").Rows[0]["TrangThai"].ToString()=="Trống");bills.Delete(other);Assert(sql.List("HoaDon",other).Rows.Count==0&&sql.List("ChiTietHoaDon",other).Rows.Count==0);});
    Check("Không thanh toán hóa đơn rỗng",()=>{var empty=bills.Create("B010","NV001");Reject(()=>bills.Finish(empty,false));bills.Finish(empty,true);bills.Delete(empty);});
    Check("Nhân viên sai rollback lập hóa đơn",()=>{Reject(()=>bills.Create("B010","BADNV"));Assert(sql.List("Ban","B010").Rows[0]["TrangThai"].ToString()=="Trống");});
    Check("SQL FOR XML PATH",()=>{var x=XDocument.Parse(sql.MenuXml());Assert(x.Root!.Name=="DanhSachMon"&&x.Root.Elements("Mon").Count()==15);});
    Check("SQL lọc khoảng giá thật",()=>Assert(sql.List("Mon",minPrice:25000,maxPrice:30000).Rows.Count==3));
    Check("Bàn chưa có hóa đơn không đặt Có khách",()=>Reject(()=>sql.Save("Ban",Values("Ban",("MaBan","B010"),("TenBan","Bàn 10"),("TrangThai","Có khách")),"B010")));
    Check("SQL → XML: WriteXml + XSD + LINQ + XSLT",()=>{xml.Export(sql.Snapshot(),"");Assert(xml.Validate(xml.Read().Content).Count==0&&xml.Report().Total==355000m&&xml.Transform("invoices",id).Contains(id));});
    Check("XML → SQL gộp cập nhật / thêm bản ghi",()=>{var m=RowValues(xml.List("Mon","M015").Rows[0],"Mon");m["DonGia"]=23000m;xml.Save("Mon",m,"M015","dom",xml.Version);xml.Save("Mon",Values("Mon",("MaMon","XMLSQL"),("TenMon","Món từ XML"),("MaLoai","L001"),("DonGia","29000"),("TrangThai","Đang bán")),null,"linq",xml.Version);sql.Import(xml.Snapshot(),false);Assert(sql.List("Mon","XMLSQL").Rows.Count==1&&sql.List("Mon","M015").Rows[0].Field<decimal>("DonGia")==23000m);});
    Check("XML → SQL đồng bộ phản ánh xóa và giữ TaiKhoan",()=>{xml.Delete("Mon","XMLSQL","dom",xml.Version);sql.Import(xml.Snapshot(),true);Assert(sql.List("Mon","XMLSQL").Rows.Count==0&&sql.Login("admin","12345")?.Role=="Admin");});
    Check("XML → SQL lỗi nghiệp vụ rollback toàn bộ",()=>{var before=sql.Snapshot().GetXml();var bad=xml.Snapshot();bad.Tables["HoaDon"]!.Rows[0]["TongTien"]=1m;Reject(()=>sql.Import(bad,true));Assert(sql.Snapshot().GetXml()==before);});
    Check("XML → SQL lỗi FK rollback toàn bộ",()=>{var before=sql.Snapshot().GetXml();var bad=xml.Snapshot();bad.Tables["Mon"]!.Rows[0]["MaLoai"]="L999";Reject(()=>sql.Import(bad,true));Assert(sql.Snapshot().GetXml()==before);});
    CafeIntegrity.Ensure(sql.Snapshot());

    // Khởi chạy ứng dụng thật với cookie/SQL authentication; chỉ override database và ContentRoot fixture.
    var start=new ProcessStartInfo("dotnet"){WorkingDirectory=fixture,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true};
    start.ArgumentList.Add(Path.Combine(project,"bin","Debug","net10.0","QLCafeXML.dll"));start.ArgumentList.Add("--contentRoot");start.ArgumentList.Add(fixture);start.ArgumentList.Add("--urls");start.ArgumentList.Add("http://127.0.0.1:5091");
    start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";start.Environment["ConnectionStrings__QLCAFE"]=settings.ConnectionString;
    host=Process.Start(start)!;
    var hostLog=new List<string>();var logGate=new object();
    host.OutputDataReceived+=(_,e)=>{if(e.Data!=null)lock(logGate)hostLog.Add(e.Data);};host.ErrorDataReceived+=(_,e)=>{if(e.Data!=null)lock(logGate)hostLog.Add(e.Data);};host.BeginOutputReadLine();host.BeginErrorReadLine();
    using var handler=new HttpClientHandler{CookieContainer=new CookieContainer(),AllowAutoRedirect=true};using var client=new HttpClient(handler){BaseAddress=new Uri("http://127.0.0.1:5091"),Timeout=TimeSpan.FromSeconds(20)};
    var ready=false;for(var attempt=0;attempt<30;attempt++){try{using var r=await client.GetAsync("/Account/Login");if(r.IsSuccessStatusCode){ready=true;break;}}catch(HttpRequestException){}await Task.Delay(200);}
    Assert(ready,"Ứng dụng kiểm thử không khởi động");
    string Get(string path){var response=client.GetAsync(path).GetAwaiter().GetResult();var html=response.Content.ReadAsStringAsync().GetAwaiter().GetResult();Assert(response.IsSuccessStatusCode,$"HTTP {response.StatusCode}: {path}");return html;}
    string Hidden(string html,string name){var m=Regex.Match(html,$"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]*)\"");Assert(m.Success,"Thiếu trường "+name);return WebUtility.HtmlDecode(m.Groups[1].Value);}
    HttpResponseMessage Post(string path,Dictionary<string,string> body,string form){body["__RequestVerificationToken"]=Hidden(form,"__RequestVerificationToken");return client.PostAsync(path,new FormUrlEncodedContent(body)).GetAwaiter().GetResult();}
    Check("HTTP đăng nhập SQL và dashboard thật",()=>{var login=Get("/Account/Login");using var r=Post("/Account/Login",new(){{"username","admin"},{"password","12345"}},login);var h=r.Content.ReadAsStringAsync().GetAwaiter().GetResult();Assert(r.IsSuccessStatusCode&&r.RequestMessage!.RequestUri!.AbsolutePath=="/"&&h.Contains("Tổng quan quán Cafe"));});
    foreach(var route in new[]{"/Catalog?entity=Mon","/Catalog?entity=LoaiMon","/Catalog?entity=NhanVien","/Catalog?entity=Ban","/Invoices","/Invoices/Detail/HD001","/Xml","/Xml/Report","/Home/Guide"})Check("HTTP SQL route "+route,()=>Get(route));
    Check("HTTP CRUD SQL qua form thật",()=>{var form=Get("/Catalog/Edit?entity=Mon");using var r=Post("/Catalog/Save",new(){{"entity","Mon"},{"source","sql"},{"engine","dom"},{"MaMon","HTTPDB"},{"TenMon","Món HTTP SQL"},{"MaLoai","L001"},{"DonGia","27000"},{"TrangThai","Đang bán"}},form);Assert(r.IsSuccessStatusCode&&sql.List("Mon","HTTPDB").Rows.Count==1);var edit=Get("/Catalog/Edit?entity=Mon&id=HTTPDB");using var u=Post("/Catalog/Save",new(){{"entity","Mon"},{"source","sql"},{"engine","dom"},{"originalId","HTTPDB"},{"MaMon","HTTPDB"},{"TenMon","Đã sửa HTTP"},{"MaLoai","L001"},{"DonGia","28000"},{"TrangThai","Đang bán"}},edit);Assert(u.IsSuccessStatusCode&&sql.List("Mon","HTTPDB").Rows[0].Field<decimal>("DonGia")==28000m);var list=Get("/Catalog?entity=Mon");using var d=Post("/Catalog/Delete",new(){{"entity","Mon"},{"source","sql"},{"engine","dom"},{"id","HTTPDB"}},list);Assert(d.IsSuccessStatusCode&&sql.List("Mon","HTTPDB").Rows.Count==0);});
    string httpId="";
    foreach(var entity in new[]{"LoaiMon","NhanVien","Ban"})
    Check("HTTP CRUD SQL đủ biểu mẫu "+entity,()=>
    {
        var schema=CafeSchema.Get(entity);
        var body=new Dictionary<string,string>{{"entity",entity},{"source","sql"},{"engine","dom"},{schema.Key,"FORMTEST"},{schema.Fields[1].Name,"Kiểm thử biểu mẫu"}};
        if(entity=="Ban")body["TrangThai"]="Trống";
        var form=Get("/Catalog/Edit?entity="+entity);
        using var added=Post("/Catalog/Save",body,form);
        Assert(added.IsSuccessStatusCode&&sql.List(entity,"FORMTEST").Rows.Count==1);
        form=Get("/Catalog/Edit?entity="+entity+"&id=FORMTEST");body["originalId"]="FORMTEST";body[schema.Fields[1].Name]="Biểu mẫu đã sửa";
        using var updated=Post("/Catalog/Save",body,form);
        Assert(updated.IsSuccessStatusCode&&sql.List(entity,"FORMTEST").Rows[0][schema.Fields[1].Name].ToString()=="Biểu mẫu đã sửa");
        form=Get("/Catalog?entity="+entity);
        using var deleted=Post("/Catalog/Delete",new(){{"entity",entity},{"source","sql"},{"engine","dom"},{"id","FORMTEST"}},form);
        Assert(deleted.IsSuccessStatusCode&&sql.List(entity,"FORMTEST").Rows.Count==0);
    });
    Check("HTTP lập hóa đơn / thêm / sửa / bỏ món",()=>{var form=Get("/Invoices");using var r=Post("/Invoices/Create",new(){{"maBan","B010"},{"maNV","NV001"}},form);Assert(r.IsSuccessStatusCode);httpId=r.RequestMessage!.RequestUri!.Segments.Last();var detail=Get("/Invoices/Detail/"+httpId);using var add=Post("/Invoices/Line",new(){{"id",httpId},{"maMon","M002"},{"soLuong","2"},{"add","true"}},detail);Assert(add.IsSuccessStatusCode&&bills.Detail(httpId).Header.Field<decimal>("TongTien")==50000m);detail=Get("/Invoices/Detail/"+httpId);using var update=Post("/Invoices/Line",new(){{"id",httpId},{"maMon","M002"},{"soLuong","3"}},detail);Assert(update.IsSuccessStatusCode&&bills.Detail(httpId).Header.Field<decimal>("TongTien")==75000m);detail=Get("/Invoices/Detail/"+httpId);using var remove=Post("/Invoices/RemoveLine",new(){{"id",httpId},{"maMon","M002"}},detail);Assert(remove.IsSuccessStatusCode&&bills.Detail(httpId).Header.Field<decimal>("TongTien")==0m);});
    Check("HTTP chi tiết đồ uống gọi món vào hóa đơn",()=>{var form=Get("/Catalog/Detail/M001");Assert(form.Contains("name=\"soLuong\"")&&form.Contains(httpId),"Trang chi tiết thiếu form gọi món");using var add=Post("/Invoices/Line",new(){{"id",httpId},{"maMon","M001"},{"soLuong","2"},{"add","true"}},form);Assert(add.IsSuccessStatusCode&&bills.Detail(httpId).Header.Field<decimal>("TongTien")==40000m);form=Get("/Invoices/Detail/"+httpId);using var remove=Post("/Invoices/RemoveLine",new(){{"id",httpId},{"maMon","M001"}},form);Assert(remove.IsSuccessStatusCode&&bills.Detail(httpId).Header.Field<decimal>("TongTien")==0m);});
    Check("HTTP hủy / xóa hóa đơn",()=>{var form=Get("/Invoices/Detail/"+httpId);using var cancel=Post("/Invoices/Finish",new(){{"id",httpId},{"cancel","true"}},form);Assert(cancel.IsSuccessStatusCode&&bills.Detail(httpId).Header["TrangThai"].ToString()=="Đã hủy");form=Get("/Invoices/Detail/"+httpId);using var delete=Post("/Invoices/Delete",new(){{"id",httpId}},form);Assert(delete.IsSuccessStatusCode&&sql.List("HoaDon",httpId).Rows.Count==0);});
    Check("HTTP SQL → XML → SQL + XSD + HTML",()=>{var form=Get("/Xml");using var e=Post("/Xml/Export",new(){{"version",Hidden(form,"version")}},form);Assert(e.IsSuccessStatusCode&&xml.Validate(xml.Read().Content).Count==0,"Xuất SQL → XML qua HTTP thất bại");form=Get("/Xml");using var i=Post("/Xml/Import",new(){{"version",Hidden(form,"version")},{"replace","false"},{"confirmed","true"}},form);Assert(i.IsSuccessStatusCode&&WebUtility.HtmlDecode(i.Content.ReadAsStringAsync().GetAwaiter().GetResult()).Contains("Đã gộp XML"),"Nhập XML → SQL qua HTTP thất bại");Assert(Get("/Xml/Html?type=invoices&data=HD001").Contains("HD001"),"HTML XSLT thiếu hóa đơn");});
    Check("HTTP đăng xuất chặn dashboard",()=>{var form=Get("/");using var r=Post("/Account/Logout",new(),form);Assert(r.RequestMessage!.RequestUri!.AbsolutePath=="/Account/Login");});
    Check("Database QLCAFE gốc được giữ nguyên",()=>Assert(actual.Snapshot().GetXml()==actualBefore));
    lock(logGate)File.WriteAllLines(Path.Combine(fixture,"host.log"),hostLog);
}
finally
{
    if(host!=null){if(!host.HasExited){host.Kill(true);host.WaitForExit(5000);}host.Dispose();}
    if(created)
    {
        // Chỉ xóa database tên được sinh bởi công cụ này, không dùng tên từ người dùng.
        Assert(Regex.IsMatch(database,@"^QLCAFE_Verify_[a-f0-9]{32}$"));
        master.ChangeDatabase("master");SqlConnection.ClearAllPools();
        using var drop=new SqlCommand($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];",master);drop.ExecuteNonQuery();
        Console.WriteLine("Đã dọn database kiểm thử; QLCAFE gốc giữ nguyên.");
    }
}
Console.WriteLine($"SQL + HTTP RESULT: {passed} passed, {failed} failed");
Environment.ExitCode=failed==0?0:1;
public class FixtureEnvironment(string root):IWebHostEnvironment
{
    public string ApplicationName{get;set;}="SqlVerification";public string EnvironmentName{get;set;}="Development";public string ContentRootPath{get;set;}=root;public IFileProvider ContentRootFileProvider{get;set;}=new PhysicalFileProvider(root);public string WebRootPath{get;set;}=Path.Combine(root,"wwwroot");public IFileProvider WebRootFileProvider{get;set;}=new PhysicalFileProvider(Path.Combine(root,"wwwroot"));
}
