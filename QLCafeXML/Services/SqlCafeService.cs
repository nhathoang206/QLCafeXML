using System.Data;
using Microsoft.Data.SqlClient;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public partial class SqlCafeService(IConfiguration config)
{
    public SqlConnection Connect()
    {
        var c = new SqlConnection(config.GetConnectionString("QLCAFE") ?? throw new CafeException("Chưa cấu hình ConnectionStrings:QLCAFE."));
        try
        {
            c.Open();
            return c;
        }
        catch { c.Dispose(); throw; }
    }
    public virtual DataTable List(string name, string? search = null, string? status = null, string? category = null, decimal? minPrice = null, decimal? maxPrice = null)
    {
        CafeSchema.ValidatePriceRange(minPrice, maxPrice);
        var e = CafeSchema.Get(name);
        using var c = Connect();
        var clauses = new List<string>();
        using var cmd = c.CreateCommand();
        if (!string.IsNullOrWhiteSpace(search))
        {
            clauses.Add("(" + string.Join(" OR ", e.Fields.Where(f => f.Type == typeof(string)).Select(f => $"[{f.Name}] LIKE @q ESCAPE '~'")) + ")");
            cmd.Parameters.Add("@q", SqlDbType.NVarChar, 400).Value = "%" + search.Replace("~", "~~").Replace("%", "~%").Replace("_", "~_").Replace("[", "~[") + "%";
        }
        if (!string.IsNullOrEmpty(status) && e.Fields.Any(f => f.Name == "TrangThai"))
        {
            clauses.Add("[TrangThai]=@status");
            cmd.Parameters.Add("@status", SqlDbType.NVarChar, 50).Value = status;
        }
        if (!string.IsNullOrEmpty(category) && name == "Mon")
        {
            clauses.Add("[MaLoai]=@category");
            cmd.Parameters.Add("@category", SqlDbType.NVarChar, 10).Value = category;
        }
        if (name == "Mon")
        {
            foreach (var item in new[] { (Name: "minPrice", Value: minPrice, Operator: ">="), (Name: "maxPrice", Value: maxPrice, Operator: "<=") })
            {
                if (!item.Value.HasValue)
                    continue;
                clauses.Add($"[DonGia] {item.Operator} @{item.Name}");
                var parameter = cmd.Parameters.Add("@" + item.Name, SqlDbType.Decimal);
                parameter.Precision = 18;
                parameter.Scale = 0;
                parameter.Value = item.Value.Value;
            }
        }
        cmd.CommandText = $"SELECT {e.Columns} FROM [{name}]" + (clauses.Count > 0 ? " WHERE " + string.Join(" AND ", clauses) : "") + " ORDER BY " + (name == "HoaDon" ? "[NgayLap] DESC" : "[" + e.Key + "]");
        var dt = new DataTable(name);
        using var da = new SqlDataAdapter(cmd);
        da.Fill(dt);
        return dt;
    }
    public (string User, string Role)? Login(string user, string password)
    {
        var account = new AccountSecurityService(this).Authenticate(user, password);
        return account is null ? null : (account.User, account.Role);
    }
    public virtual DataSet Snapshot()
    {
        using var c = Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        var ds = ReadSnapshot(c, tx);
        tx.Commit();
        return ds;
    }
    public string MenuXml()
    {
        using var c = Connect();
        using var cmd = new SqlCommand("SELECT MaMon,TenMon,MaLoai,DonGia,MoTa,HinhAnh,TrangThai FROM Mon FOR XML PATH('Mon'), ROOT('DanhSachMon')", c);
        using var reader = cmd.ExecuteXmlReader();
        var doc = new System.Xml.XmlDocument { XmlResolver = null };
        doc.Load(reader);
        return doc.OuterXml;
    }
    internal static void AddParameters(SqlCommand cmd, Entity e, IDictionary<string, object?> values)
    {
        foreach (var f in e.Fields)
        {
            var p = cmd.Parameters.Add("@" + f.Name, f.Type == typeof(string) ? SqlDbType.NVarChar : f.Type == typeof(bool) ? SqlDbType.Bit : f.Type == typeof(int) ? SqlDbType.Int : f.Type == typeof(decimal) ? SqlDbType.Decimal : f.Name == "NgaySinh" ? SqlDbType.Date : f.Name == "NgayThanhToan" ? SqlDbType.DateTime2 : SqlDbType.DateTime);
            if (f.Type == typeof(string))
                p.Size = f.Length;
            if (f.Type == typeof(decimal))
            {
                p.Precision = 18;
                p.Scale = 0;
            }
            p.Value = (values.TryGetValue(f.Name, out var value) ? value : null) ?? DBNull.Value;
        }
    }
    internal static int Insert(SqlConnection c, SqlTransaction tx, Entity e, IDictionary<string, object?> values)
    {
        using var cmd = new SqlCommand($"INSERT INTO [{e.Name}] ({e.Columns}) VALUES ({string.Join(",", e.Fields.Select(f => "@" + f.Name))})", c, tx);
        AddParameters(cmd, e, values);
        return cmd.ExecuteNonQuery();
    }
    public void Save(string name, Dictionary<string, object?> values, string? originalId, string actor = "system")
    {
        var e = CafeSchema.Get(name);
        if (!e.Editable)
            throw new CafeException("Vui lòng dùng chức năng quản lý hóa đơn.");
        using var c = Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        if (name == "Ban")
        {
            using var check = new SqlCommand("SELECT COUNT(*) FROM HoaDon WITH (UPDLOCK,HOLDLOCK) WHERE MaBan=@id AND TrangThai=N'Chưa thanh toán'", c, tx);
            check.Parameters.Add("@id", SqlDbType.NVarChar, 10).Value = values[e.Key]!;
            var active = Convert.ToInt32(check.ExecuteScalar());
            if (active > 0 && !Equals(values["TrangThai"], "Có khách"))
                throw new CafeException("Bàn có hóa đơn đang mở, trạng thái phải là Có khách.");
            if (active == 0 && Equals(values["TrangThai"], "Có khách"))
                throw new CafeException("Hãy lập hóa đơn để sử dụng bàn. Bàn chưa có hóa đơn không thể đặt trạng thái Có khách.");
        }
        if (originalId == null)
            Insert(c, tx, e, values);
        else
        {
            if (!Equals(values[e.Key], originalId))
                throw new CafeException("Không được thay đổi mã khi sửa.");
            using var cmd = new SqlCommand($"UPDATE [{name}] SET {string.Join(",", e.Fields.Where(f => f.Name != e.Key).Select(f => $"[{f.Name}]=@{f.Name}"))} WHERE [{e.Key}]=@{e.Key}", c, tx);
            AddParameters(cmd, e, values);
            if (cmd.ExecuteNonQuery() != 1)
                throw new CafeException("Bản ghi đã bị xóa, hãy tải lại danh sách.");
        }
        WriteAudit(c, tx, actor, originalId == null ? "Catalog.Create" : "Catalog.Update", name + "/" + values[e.Key], "Cập nhật danh mục SQL.");
        tx.Commit();
    }
    public void Delete(string name, string id, string actor = "system")
    {
        if (string.IsNullOrEmpty(id) || !System.Text.RegularExpressions.Regex.IsMatch(id, @"^[A-Za-z0-9_-]{1,10}$"))
            throw new CafeException("Mã cần xóa không hợp lệ.");
        var e = CafeSchema.Get(name);
        if (!e.Editable)
            throw new CafeException("Danh mục không hỗ trợ xóa trực tiếp.");
        using var c = Connect();
        using var tx = c.BeginTransaction();
        using var cmd = new SqlCommand($"DELETE FROM [{name}] WHERE [{e.Key}]=@id", c, tx);
        cmd.Parameters.Add("@id", SqlDbType.NVarChar, 10).Value = id;
        if (cmd.ExecuteNonQuery() != 1)
            throw new CafeException("Không tìm thấy bản ghi cần xóa.");
        WriteAudit(c, tx, actor, "Catalog.Delete", name + "/" + id, "Xóa bản ghi danh mục SQL.");
        tx.Commit();
    }
    public void Import(DataSet ds, bool replace, string? expectedVersion = null, string actor = "system")
    {
        ds = ds.Copy();
        NormalizeLegacyPayments(ds);
        CafeIntegrity.Ensure(ds);
        using var c = Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        var before = ReadSnapshot(c, tx);
        if (expectedVersion != null && Version(before) != expectedVersion)
            throw new CafeException("Dữ liệu SQL đã thay đổi sau khi xem trước. Hãy xem trước lại để tránh ghi đè dữ liệu mới.");
        using (var backup = new SqlCommand("INSERT DataBackups(Id,Actor,Reason,XmlContent) VALUES(@id,@actor,@reason,@xml)", c, tx))
        {
            backup.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.NewGuid();
            backup.Parameters.Add("@actor", SqlDbType.NVarChar, 50).Value = actor;
            backup.Parameters.Add("@reason", SqlDbType.NVarChar, 100).Value = replace ? "Trước đồng bộ toàn bộ XML" : "Trước gộp XML";
            backup.Parameters.Add("@xml", SqlDbType.NVarChar, -1).Value = before.GetXml();
            backup.ExecuteNonQuery();
        }
        // Lưu đúng thứ tự FK; mọi thay đổi rollback nếu một bản ghi lỗi.
        if (replace)
        foreach (var e in CafeSchema.Entities.Reverse().Where(e => e.Name != "NhanVien"))
        {
            using var del = new SqlCommand($"DELETE FROM [{e.Name}]", c, tx);
            del.ExecuteNonQuery();
        }
        foreach (var e in CafeSchema.Entities)
            foreach (DataRow row in ds.Tables[e.Name]!.Rows)
            {
                var values = e.Fields.ToDictionary(f => f.Name, f => row[f.Name] == DBNull.Value ? null : (object?)row[f.Name]);
                if (!replace || e.Name == "NhanVien")
                {
                    var keys = e.Name == "ChiTietHoaDon" ? new[] { "MaHD", "MaMon" } : new[] { e.Key };
                    using var update = new SqlCommand($"UPDATE [{e.Name}] SET {string.Join(",", e.Fields.Where(f => !keys.Contains(f.Name)).Select(f => $"[{f.Name}]=@{f.Name}"))} WHERE {string.Join(" AND ", keys.Select(k => $"[{k}]=@{k}"))}", c, tx);
                    AddParameters(update, e, values);
                    if (update.ExecuteNonQuery() > 0)
                        continue;
                }
                Insert(c, tx, e, values);
            }
        if (replace)
        {
            var employeeIds = new List<string>();
            using (var read = new SqlCommand("SELECT MaNV FROM NhanVien", c, tx))
            using (var reader = read.ExecuteReader())
            while (reader.Read())
                employeeIds.Add(reader.GetString(0));
            foreach (var id in employeeIds.Where(id => ds.Tables["NhanVien"]!.Rows.Find(id) == null))
            {
                using var delete = new SqlCommand("DELETE FROM NhanVien WHERE MaNV=@id", c, tx);
                delete.Parameters.Add("@id", SqlDbType.NVarChar, 10).Value = id;
                delete.ExecuteNonQuery();
            }
        }
        // Dữ liệu giữ lại trong chế độ gộp cũng phải thỏa nghiệp vụ.
        var final = CafeSchema.EmptyDataSet();
        foreach (var e in CafeSchema.Entities)
        {
            using var cmd = new SqlCommand($"SELECT {e.Columns} FROM [{e.Name}]", c, tx);
            using var da = new SqlDataAdapter(cmd);
            da.Fill(final.Tables[e.Name]!);
        }
        CafeIntegrity.Ensure(final);
        WriteAudit(c, tx, actor, "Xml.Import", "QLCAFE", replace ? "Đồng bộ toàn bộ từ XML; đã sao lưu dữ liệu trước thay đổi." : "Gộp XML; đã sao lưu dữ liệu trước thay đổi.");
        tx.Commit();
    }
}
