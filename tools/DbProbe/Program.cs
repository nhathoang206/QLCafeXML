using System.Text.Json;
using Microsoft.Data.SqlClient;
var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../QLCafeXML"));
using var local=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"appsettings.Local.json")));
var value=local.RootElement.GetProperty("ConnectionStrings").GetProperty("QLCAFE").GetString();
var original=new SqlConnectionStringBuilder(value);
foreach(var server in new[]{original.DataSource,"tcp:127.0.0.1,1433","tcp:127.0.0.1,49163"})
{
    var settings=new SqlConnectionStringBuilder(value){DataSource=server,ConnectTimeout=2};
    try
    {
        using var connection=new SqlConnection(settings.ConnectionString);connection.Open();
        using var command=new SqlCommand("SELECT DB_NAME(),(SELECT COUNT(*) FROM Mon),(SELECT COUNT(*) FROM HoaDon)",connection);
        using var reader=command.ExecuteReader();reader.Read();
        Console.WriteLine($"CONNECTED {server}; database={reader.GetString(0)}; mon={reader.GetInt32(1)}; hoaDon={reader.GetInt32(2)}");
    }
    catch(SqlException exception){Console.WriteLine($"UNAVAILABLE {server}; SQL error {exception.Number}");}
}
