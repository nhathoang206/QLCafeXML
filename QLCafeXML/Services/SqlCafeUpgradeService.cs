using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public partial class SqlCafeService
{
    public virtual (DataTable Table, int Total) ListPage(string name, string? search, string? status, string? category, decimal? minPrice, decimal? maxPrice, string sort, int page, int pageSize)
    {
        CafeSchema.ValidatePriceRange(minPrice, maxPrice);
        var entity = CafeSchema.Get(name);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        var conditions = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            conditions.Add("(" + string.Join(" OR ", entity.Fields.Where(f => f.Type == typeof(string)).Select(f => $"[{f.Name}] LIKE @q ESCAPE '~'")) + ")");
            command.Parameters.Add("@q", SqlDbType.NVarChar, 400).Value = "%" + search.Replace("~", "~~").Replace("%", "~%").Replace("_", "~_").Replace("[", "~[") + "%";
        }
        if (!string.IsNullOrEmpty(status) && entity.Fields.Any(f => f.Name == "TrangThai"))
        {
            conditions.Add("TrangThai=@status");
            command.Parameters.Add("@status", SqlDbType.NVarChar, 50).Value = status;
        }
        if (name == "Mon")
        {
            if (!string.IsNullOrEmpty(category))
            {
                conditions.Add("MaLoai=@category");
                command.Parameters.Add("@category", SqlDbType.NVarChar, 10).Value = category;
            }
            foreach (var item in new[] { (Name: "min", Value: minPrice, Operator: ">="), (Name: "max", Value: maxPrice, Operator: "<=") })
                if (item.Value.HasValue)
                {
                    conditions.Add($"DonGia {item.Operator} @{item.Name}");
                    var parameter = command.Parameters.Add("@" + item.Name, SqlDbType.Decimal);
                    parameter.Precision = 18;
                    parameter.Scale = 0;
                    parameter.Value = item.Value.Value;
                }
        }
        var where = conditions.Count == 0 ? "" : " WHERE " + string.Join(" AND ", conditions);
        var order = name == "Mon" ? sort switch
        {
            "price-up" => "DonGia ASC,TenMon ASC,MaMon ASC",
            "price-down" => "DonGia DESC,TenMon ASC,MaMon ASC",
            "name" => "TenMon ASC,MaMon ASC",
            _ => "MaMon ASC"
        } : $"[{entity.Key}] ASC";
        command.Parameters.Add("@skip", SqlDbType.Int).Value = (Math.Clamp(page, 1, 100000) - 1) * pageSize;
        command.Parameters.Add("@take", SqlDbType.Int).Value = Math.Clamp(pageSize, 1, 100);
        command.CommandText = $"SELECT COUNT(*) FROM [{name}]{where}; SELECT {entity.Columns} FROM [{name}]{where} ORDER BY {order} OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;";
        var result = new DataSet();
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(result);
        return (result.Tables[1], Convert.ToInt32(result.Tables[0].Rows[0][0]));
    }

    public static string Version(DataSet data) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data.GetXml())));

    internal static DataSet ReadSnapshot(SqlConnection connection, SqlTransaction transaction)
    {
        var result = CafeSchema.EmptyDataSet();
        foreach (var entity in CafeSchema.Entities)
        {
            var order = entity.Name == "ChiTietHoaDon" ? "[MaHD],[MaMon]" : $"[{entity.Key}]";
            using var command = new SqlCommand($"SELECT {entity.Columns} FROM [{entity.Name}] ORDER BY {order}", connection, transaction);
            using var adapter = new SqlDataAdapter(command);
            adapter.Fill(result.Tables[entity.Name]!);
        }
        return result;
    }

    internal static void WriteAudit(SqlConnection connection, SqlTransaction transaction, string actor, string action, string resource, string detail)
    {
        using var command = new SqlCommand("INSERT AuditLog(Actor,ActionName,Resource,Detail) VALUES(@actor,@action,@resource,@detail)", connection, transaction);
        command.Parameters.Add("@actor", SqlDbType.NVarChar, 50).Value = actor;
        command.Parameters.Add("@action", SqlDbType.NVarChar, 60).Value = action;
        command.Parameters.Add("@resource", SqlDbType.NVarChar, 100).Value = resource;
        command.Parameters.Add("@detail", SqlDbType.NVarChar, 1000).Value = detail;
        command.ExecuteNonQuery();
    }

    public SyncPreview PreviewImport(DataSet incoming, string xmlVersion, bool replace)
    {
        incoming = incoming.Copy();
        NormalizeLegacyPayments(incoming);
        CafeIntegrity.Ensure(incoming);
        var current = Snapshot();
        var changes = new List<SyncChange>();
        foreach (var entity in CafeSchema.Entities)
        {
            var before = current.Tables[entity.Name]!;
            var after = incoming.Tables[entity.Name]!;
            object[] Keys(DataRow row) => after.PrimaryKey.Select(key => row[key.ColumnName]).ToArray();
            foreach (DataRow row in after.Rows)
            {
                var keys = Keys(row);
                var existing = before.Rows.Find(keys);
                var fields = existing == null ? entity.Fields.Select(f => f.Label) : entity.Fields.Where(f => !Equals(existing[f.Name], row[f.Name])).Select(f => f.Label);
                if (existing == null || fields.Any())
                    changes.Add(new(entity.Title, string.Join(" / ", keys), existing == null ? "Thêm" : "Sửa", string.Join(", ", fields)));
            }
            if (replace)
                foreach (DataRow row in before.Rows)
                    if (after.Rows.Find(Keys(row)) == null)
                        changes.Add(new(entity.Title, string.Join(" / ", Keys(row)), "Xóa", "Bản ghi không có trong XML."));
        }
        return new(xmlVersion, Version(current), replace, changes);
    }

    internal static void NormalizeLegacyPayments(DataSet data)
    {
        foreach (DataRow row in data.Tables["HoaDon"]!.Rows)
        {
            if (row.IsNull("NgayThanhToanUocTinh"))
                row["NgayThanhToanUocTinh"] = false;
            if (row.Field<string>("TrangThai") == "Đã thanh toán" && row.IsNull("NgayThanhToan"))
            {
                row["NgayThanhToan"] = row["NgayLap"];
                row["NgayThanhToanUocTinh"] = true;
            }
        }
    }

    public DataTable Audit(int page = 1)
    {
        using var connection = Connect();
        using var command = new SqlCommand("SELECT Id,CreatedAt,Actor,ActionName,Resource,Detail FROM AuditLog ORDER BY Id DESC OFFSET @skip ROWS FETCH NEXT 50 ROWS ONLY", connection);
        command.Parameters.Add("@skip", SqlDbType.Int).Value = (Math.Clamp(page, 1, 10000) - 1) * 50;
        var result = new DataTable();
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(result);
        return result;
    }

    public DataTable Backups()
    {
        using var connection = Connect();
        using var command = new SqlCommand("SELECT TOP(100) Id,CreatedAt,Actor,Reason FROM DataBackups ORDER BY CreatedAt DESC", connection);
        var result = new DataTable();
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(result);
        return result;
    }

    public string DownloadBackup(Guid id)
    {
        using var connection = Connect();
        using var command = new SqlCommand("SELECT XmlContent FROM DataBackups WHERE Id=@id", connection);
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        return command.ExecuteScalar() as string ?? throw new CafeException("Bản sao lưu không tồn tại.");
    }
}
