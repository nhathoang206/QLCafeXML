using System.Data;
using Microsoft.Data.SqlClient;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public class InvoiceService(SqlCafeService sql, IHttpContextAccessor? http = null)
{
    private string Actor => http?.HttpContext?.User.Identity?.Name ?? "system";
    static SqlCommand Cmd(SqlConnection c, SqlTransaction tx, string text, params (string Name, object Value)[] args)
    {
        var cmd = new SqlCommand(text, c, tx);
        foreach (var (name, value) in args)
        {
            if (value is string s)
            {
                if (name != "@status" && !System.Text.RegularExpressions.Regex.IsMatch(s, @"^[A-Za-z0-9_\-]{1,10}$"))
                {
                    cmd.Dispose();
                    throw new CafeException("Mã hóa đơn, bàn, nhân viên hoặc món phải có từ 1 đến 10 ký tự chữ, số, dấu gạch ngang hoặc gạch dưới.");
                }
                cmd.Parameters.Add(name, SqlDbType.NVarChar, name == "@status" ? 50 : 10).Value = s;
            }
            else
                cmd.Parameters.AddWithValue(name, value);
        }
        return cmd;
    }
    static void CheckOpen(SqlConnection c, SqlTransaction tx, string id)
    {
        using var cmd = Cmd(c, tx, "SELECT TrangThai FROM HoaDon WITH(UPDLOCK,HOLDLOCK) WHERE MaHD=@id", ("@id", id));
        var status = cmd.ExecuteScalar() as string;
        if (status == null)
            throw new CafeException("Hóa đơn không tồn tại.");
        if (status != "Chưa thanh toán")
            throw new CafeException("Chỉ được thay đổi hóa đơn chưa thanh toán.");
    }
    public string Create(string table, string employee)
    {
        if (string.IsNullOrWhiteSpace(table) || string.IsNullOrWhiteSpace(employee))
            throw new CafeException("Vui lòng chọn bàn và nhân viên.");
        using var c = sql.Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        using (var cmd = Cmd(c, tx, "SELECT TrangThai FROM Ban WITH(UPDLOCK,HOLDLOCK) WHERE MaBan=@id", ("@id", table)))
        {
            var status = cmd.ExecuteScalar() as string;
            if (status == null)
                throw new CafeException("Bàn không tồn tại.");
            if (status == "Có khách")
                throw new CafeException("Bàn đang có khách.");
        }
        using (var cmd = Cmd(c, tx, "SELECT COUNT(*) FROM HoaDon WITH(UPDLOCK,HOLDLOCK) WHERE MaBan=@id AND TrangThai=N'Chưa thanh toán'", ("@id", table)))
            if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                throw new CafeException("Bàn đã có hóa đơn đang mở.");
        // Không dùng số lượng bản ghi để sinh mã (xóa một hóa đơn không gây trùng mã).
        using var ids = Cmd(c, tx, "SELECT MaHD FROM HoaDon WITH(UPDLOCK,HOLDLOCK)");
        var used = new HashSet<string>();
        using (var r = ids.ExecuteReader())
        while (r.Read())
            used.Add(r.GetString(0));
        var next = 1;
        while (used.Contains($"HD{next:000}"))
            next++;
        var id = $"HD{next:000}";
        if (id.Length > 10)
            throw new CafeException("Đã hết mã hóa đơn.");
        SqlCafeService.Insert(c, tx, CafeSchema.Get("HoaDon"), new Dictionary<string, object?> { { "MaHD", id }, { "MaBan", table }, { "MaNV", employee }, { "NgayLap", CafeClock.Now }, { "TongTien", 0m }, { "TrangThai", "Chưa thanh toán" }, { "NgayThanhToanUocTinh", false } });
        using (var update = Cmd(c, tx, "UPDATE Ban SET TrangThai=N'Có khách' WHERE MaBan=@id", ("@id", table)))
            update.ExecuteNonQuery();
        SqlCafeService.WriteAudit(c, tx, Actor, "Invoice.Create", id, "Mở hóa đơn tại bàn " + table);
        tx.Commit();
        return id;
    }
    public InvoiceDetail Detail(string id)
    {
        var headers = sql.List("HoaDon");
        var hd = headers.AsEnumerable().FirstOrDefault(r => r.Field<string>("MaHD") == id) ?? throw new CafeException("Hóa đơn không tồn tại.");
        var all = sql.List("ChiTietHoaDon");
        var lines = all.Clone();
        foreach (var r in all.AsEnumerable().Where(r => r.Field<string>("MaHD") == id))
            lines.ImportRow(r);
        return new(hd, lines, sql.List("Mon"), sql.List("Ban"), sql.List("NhanVien"));
    }
    public void SetLine(string id, string mon, int qty, bool add = false)
    {
        if (qty <= 0 || qty > 10000)
            throw new CafeException("Số lượng phải từ 1 đến 10.000.");
        using var c = sql.Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        CheckOpen(c, tx, id);
        using var menu = Cmd(c, tx, "SELECT DonGia,TrangThai FROM Mon WHERE MaMon=@mon", ("@mon", mon));
        decimal price;
        using (var r = menu.ExecuteReader())
        {
            if (!r.Read())
                throw new CafeException("Món không tồn tại.");
            price = r.GetDecimal(0);
            if (r.IsDBNull(1) || r.GetString(1) != "Đang bán")
                throw new CafeException("Món hiện không bán.");
        }
        using var existing = Cmd(c, tx, "SELECT SoLuong,DonGia FROM ChiTietHoaDon WHERE MaHD=@id AND MaMon=@mon", ("@id", id), ("@mon", mon));
        var found = false;
        using (var r = existing.ExecuteReader())
        {
            if (r.Read())
            {
                found = true;
                if (add)
                    qty += r.GetInt32(0);
                price = r.GetDecimal(1);
            }
        }
        if (qty > 10000)
            throw new CafeException("Tổng số lượng món tối đa 10.000.");
        if (found)
        {
            using var cmd = Cmd(c, tx, "UPDATE ChiTietHoaDon SET SoLuong=@qty,ThanhTien=@amount WHERE MaHD=@id AND MaMon=@mon", ("@qty", qty), ("@amount", qty * price), ("@id", id), ("@mon", mon));
            cmd.ExecuteNonQuery();
        }
        else
            SqlCafeService.Insert(c, tx, CafeSchema.Get("ChiTietHoaDon"), new Dictionary<string, object?> { { "MaHD", id }, { "MaMon", mon }, { "SoLuong", qty }, { "DonGia", price }, { "ThanhTien", qty * price } });
        Recalculate(c, tx, id);
        SqlCafeService.WriteAudit(c, tx, Actor, "Invoice.Line", id, $"Món {mon}; số lượng {qty}.");
        tx.Commit();
    }
    static void Recalculate(SqlConnection c, SqlTransaction tx, string id)
    {
        using var cmd = Cmd(c, tx, "UPDATE HoaDon SET TongTien=(SELECT COALESCE(SUM(ThanhTien),0) FROM ChiTietHoaDon WHERE MaHD=@id) WHERE MaHD=@id", ("@id", id));
        cmd.ExecuteNonQuery();
    }
    public void RemoveLine(string id, string mon)
    {
        using var c = sql.Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        CheckOpen(c, tx, id);
        using (var cmd = Cmd(c, tx, "DELETE FROM ChiTietHoaDon WHERE MaHD=@id AND MaMon=@mon", ("@id", id), ("@mon", mon)))
        if (cmd.ExecuteNonQuery() != 1)
            throw new CafeException("Chi tiết hóa đơn không tồn tại.");
        Recalculate(c, tx, id);
        SqlCafeService.WriteAudit(c, tx, Actor, "Invoice.RemoveLine", id, "Bỏ món " + mon);
        tx.Commit();
    }
    public void Finish(string id, bool cancel, string method = "Tiền mặt", decimal? cash = null)
    {
        using var c = sql.Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        CheckOpen(c, tx, id);
        Recalculate(c, tx, id);
        if (!cancel)
        {
            using var check = Cmd(c, tx, "SELECT TongTien FROM HoaDon WHERE MaHD=@id", ("@id", id));
            var total = Convert.ToDecimal(check.ExecuteScalar());
            if (total <= 0)
                throw new CafeException("Hóa đơn phải có món và tổng tiền lớn hơn 0 trước khi thanh toán.");
            if (method is not ("Tiền mặt" or "Chuyển khoản"))
                throw new CafeException("Phương thức thanh toán không hợp lệ.");
            if (cash.HasValue && (cash < 0 || cash != decimal.Truncate(cash.Value) || cash > 999999999999999999m))
                throw new CafeException("Tiền khách đưa không hợp lệ.");
            if (method == "Tiền mặt" && (cash ?? total) < total)
                throw new CafeException("Tiền khách đưa chưa đủ thanh toán hóa đơn.");
            using var payment = new SqlCommand("UPDATE HoaDon SET TrangThai=N'Đã thanh toán',NgayThanhToan=CASE WHEN @date>=CONVERT(datetime2(7),NgayLap) THEN @date ELSE CONVERT(datetime2(7),NgayLap) END,NgayThanhToanUocTinh=0,PhuongThucThanhToan=@method,TienKhachDua=@cash WHERE MaHD=@id", c, tx);
            payment.Parameters.Add("@date", SqlDbType.DateTime2).Value = CafeClock.Now;
            payment.Parameters.Add("@method", SqlDbType.NVarChar, 20).Value = method;
            var cashParameter = payment.Parameters.Add("@cash", SqlDbType.Decimal);
            cashParameter.Precision = 18;
            cashParameter.Scale = 0;
            cashParameter.Value = method == "Tiền mặt" ? (object)(cash ?? total) : DBNull.Value;
            payment.Parameters.Add("@id", SqlDbType.NVarChar, 10).Value = id;
            payment.ExecuteNonQuery();
        }
        using (var update = Cmd(c, tx, "UPDATE HoaDon SET TrangThai=@status WHERE MaHD=@id", ("@status", cancel ? "Đã hủy" : "Đã thanh toán"), ("@id", id)))
        {
            update.Parameters["@status"].Size = 50;
            update.ExecuteNonQuery();
        }
        using (var update = Cmd(c, tx, "UPDATE Ban SET TrangThai=N'Trống' WHERE MaBan=(SELECT MaBan FROM HoaDon WHERE MaHD=@id)", ("@id", id)))
            update.ExecuteNonQuery();
        SqlCafeService.WriteAudit(c, tx, Actor, cancel ? "Invoice.Cancel" : "Invoice.Pay", id, cancel ? "Hủy hóa đơn và giải phóng bàn." : "Thanh toán bằng " + method);
        tx.Commit();
    }
    public void ChangeHeader(string id, string table, string employee)
    {
        using var c = sql.Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        CheckOpen(c, tx, id);
        using var old = Cmd(c, tx, "SELECT MaBan FROM HoaDon WHERE MaHD=@id", ("@id", id));
        var oldTable = (string)old.ExecuteScalar()!;
        if (oldTable != table)
        {
            using var check = Cmd(c, tx, "SELECT TrangThai FROM Ban WITH(UPDLOCK,HOLDLOCK) WHERE MaBan=@table", ("@table", table));
            var status = check.ExecuteScalar() as string;
            if (status == null || status == "Có khách")
                throw new CafeException("Bàn mới không tồn tại hoặc đang có khách.");
            using var active = Cmd(c, tx, "SELECT COUNT(*) FROM HoaDon WHERE MaBan=@table AND TrangThai=N'Chưa thanh toán'", ("@table", table));
            if (Convert.ToInt32(active.ExecuteScalar()) > 0)
                throw new CafeException("Bàn mới có hóa đơn đang mở.");
            using var release = Cmd(c, tx, "UPDATE Ban SET TrangThai=N'Trống' WHERE MaBan=@table", ("@table", oldTable));
            release.ExecuteNonQuery();
            using var occupy = Cmd(c, tx, "UPDATE Ban SET TrangThai=N'Có khách' WHERE MaBan=@table", ("@table", table));
            occupy.ExecuteNonQuery();
        }
        using var update = Cmd(c, tx, "UPDATE HoaDon SET MaBan=@table,MaNV=@employee WHERE MaHD=@id", ("@table", table), ("@employee", employee), ("@id", id));
        update.ExecuteNonQuery();
        SqlCafeService.WriteAudit(c, tx, Actor, "Invoice.Header", id, $"Chuyển sang bàn {table}, nhân viên {employee}.");
        tx.Commit();
    }
    public void Delete(string id)
    {
        using var c = sql.Connect();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        using (var check = Cmd(c, tx, "SELECT TrangThai FROM HoaDon WITH(UPDLOCK,HOLDLOCK) WHERE MaHD=@id", ("@id", id)))
        {
            var status = check.ExecuteScalar() as string;
            if (status == null)
                throw new CafeException("Hóa đơn không tồn tại.");
            if (status != "Đã hủy")
                throw new CafeException("Chỉ được xóa hóa đơn đã hủy để bảo toàn doanh thu.");
        }
        using (var lines = Cmd(c, tx, "DELETE FROM ChiTietHoaDon WHERE MaHD=@id", ("@id", id)))
            lines.ExecuteNonQuery();
        using (var header = Cmd(c, tx, "DELETE FROM HoaDon WHERE MaHD=@id", ("@id", id)))
            header.ExecuteNonQuery();
        SqlCafeService.WriteAudit(c, tx, Actor, "Invoice.Delete", id, "Xóa hóa đơn đã hủy.");
        tx.Commit();
    }
}
