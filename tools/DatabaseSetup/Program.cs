using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using QLCafeXML.Services;
var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../QLCafeXML"));
var config=new ConfigurationBuilder().AddJsonFile(Path.Combine(root,"appsettings.json")).AddJsonFile(Path.Combine(root,"appsettings.Development.json"),true).AddJsonFile(Path.Combine(root,"appsettings.Local.json"),true).AddEnvironmentVariables().Build();
var connection=config.GetConnectionString("QLCAFE")??throw new Exception("Chưa cấu hình ConnectionStrings:QLCAFE.");
var settings=new SqlConnectionStringBuilder(connection);
if(settings.InitialCatalog!="QLCAFE")throw new Exception("Công cụ này chỉ tạo database QLCAFE theo SQL gốc.");
try{
    if(args.Contains("--create")){
        settings.InitialCatalog="master";using var master=new SqlConnection(settings.ConnectionString);master.Open();
        using var check=new SqlCommand("SELECT DB_ID(N'QLCAFE')",master);
        if(check.ExecuteScalar()!=DBNull.Value)Console.WriteLine("QLCAFE đã tồn tại: giữ nguyên database, không chạy lại CREATE/INSERT.");
        else{
            var original=File.ReadAllText(Path.Combine(root,"tài liệu Công Nghệ XML","Quanlyquancafe.sql"),Encoding.UTF8);
            var start=original.IndexOf("CREATE DATABASE QLCAFE;",StringComparison.Ordinal);
            if(start<0)throw new Exception("Không tìm thấy CREATE DATABASE trong SQL gốc.");
            // Bỏ toàn bộ phần DROP DATABASE / SINGLE_USER của SQL gốc.
            var batches=Regex.Split(original[start..],@"^\s*GO\s*$",RegexOptions.Multiline|RegexOptions.IgnoreCase);
            foreach(var batch in batches.Where(b=>!string.IsNullOrWhiteSpace(b))){using var cmd=new SqlCommand(batch,master){CommandTimeout=60};cmd.ExecuteNonQuery();}
            Console.WriteLine("Đã tạo QLCAFE từ SQL gốc: 7 bảng, views, procedures và dữ liệu mẫu.");
        }
    }
    if(args.Contains("--upgrade")||args.Contains("--create")){DatabaseMigration.Apply(config,root);Console.WriteLine("SQL V2: nâng cấp cấu trúc và mật khẩu thành công.");}
    var sql=new SqlCafeService(config);
    using(var c=sql.Connect())Console.WriteLine("Kết nối SQL thành công: "+c.DataSource+" / "+c.Database);
    
    var snapshot=sql.Snapshot();foreach(System.Data.DataTable t in snapshot.Tables)Console.WriteLine($"{t.TableName}: {t.Rows.Count} bản ghi");
    Console.WriteLine("CHECK PASSED: kết nối và đọc dữ liệu QLCAFE.");
}catch(Exception ex){Console.Error.WriteLine("DATABASE CHECK FAILED: "+ex.Message);Console.Error.WriteLine("Kiểm tra SQL Server và cấu hình ConnectionStrings:QLCAFE. Có thể đặt ConnectionStrings__QLCAFE qua biến môi trường.");Environment.ExitCode=1;}
