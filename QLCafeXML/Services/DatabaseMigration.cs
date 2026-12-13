using System.Data;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public static class DatabaseMigration
{
    public static void Apply(IConfiguration configuration, string contentRoot)
    {
        using var connection = new SqlCafeService(configuration).Connect();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        using (var gate = new SqlCommand("DECLARE @r int; EXEC @r=sp_getapplock @Resource=N'QLCafeXML.Upgrade', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51000, N'Đang nâng cấp ở phiên khác.', 1;", connection, transaction))
            gate.ExecuteNonQuery();

        bool applied = false;
        using (var exists = new SqlCommand("SELECT OBJECT_ID(N'dbo.SchemaVersions',N'U')", connection, transaction))
            if (exists.ExecuteScalar() != DBNull.Value)
            {
                using var version = new SqlCommand("SELECT COUNT(*) FROM dbo.SchemaVersions WHERE VersionNumber=2", connection, transaction);
                applied = (int)version.ExecuteScalar()! > 0;
            }
        DataSet? before = null;
        if (!applied)
        {
            before = new DataSet("NewDataSet");
            foreach (var entity in CafeSchema.Entities)
            {
                using var select = new SqlCommand($"SELECT * FROM [{entity.Name}] ORDER BY [{entity.Key}]" + (entity.Name == "ChiTietHoaDon" ? ",[MaMon]" : ""), connection, transaction);
                using var adapter = new SqlDataAdapter(select);
                adapter.Fill(before, entity.Name);
            }
        }

        var script = File.ReadAllText(Path.Combine(contentRoot, "Sql", "UpgradeV2.sql"));
        foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(batch))
                continue;
            using var command = new SqlCommand(batch, connection, transaction) { CommandTimeout = 60 };
            command.ExecuteNonQuery();
        }

        var legacy = new List<(string User, string Password)>();
        using (var read = new SqlCommand("SELECT TenDangNhap, MatKhau FROM TaiKhoan WITH(UPDLOCK,HOLDLOCK) WHERE MatKhauHash IS NULL", connection, transaction))
        using (var reader = read.ExecuteReader())
            while (reader.Read())
                legacy.Add((reader.GetString(0), reader.GetString(1)));

        var hasher = new PasswordHasher<string>();
        foreach (var account in legacy)
        {
            using var update = new SqlCommand("UPDATE TaiKhoan SET MatKhauHash=@hash, MatKhau=N'!HASHED!' WHERE TenDangNhap=@user", connection, transaction);
            update.Parameters.Add("@hash", SqlDbType.NVarChar, 512).Value = hasher.HashPassword(account.User, account.Password);
            update.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = account.User;
            update.ExecuteNonQuery();
        }
        if (before != null)
        {
            using var backup = new SqlCommand("INSERT DataBackups(Id,Actor,Reason,XmlContent) VALUES(@id,N'migration',N'Trước nâng cấp V2',@xml)", connection, transaction);
            backup.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.NewGuid();
            backup.Parameters.Add("@xml", SqlDbType.NVarChar, -1).Value = before.GetXml();
            backup.ExecuteNonQuery();
            SqlCafeService.WriteAudit(connection, transaction, "migration", "Database.Upgrade", "QLCAFE", "Nâng cấp V2; sao lưu dữ liệu nghiệp vụ trước thay đổi; chuyển mật khẩu sang hash.");
        }
        transaction.Commit();
    }
}
