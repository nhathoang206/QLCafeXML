using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public class AccountSecurityService(SqlCafeService sql)
{
    private readonly PasswordHasher<string> hasher = new();
    private static readonly string DummyHash = new PasswordHasher<string>().HashPassword("dummy", Guid.NewGuid().ToString());

    public AccountIdentity? Authenticate(string username, string password)
    {
        using var connection = sql.Connect();
        using var command = new SqlCommand("SELECT TenDangNhap,Quyen,MatKhauHash,Khoa,SecurityStamp,MaNV FROM TaiKhoan WHERE TenDangNhap=@user", connection);
        command.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = username;
        AccountIdentity? identity = null;
        string hash = DummyHash;
        bool locked = true;
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                hash = reader.IsDBNull(2) ? DummyHash : reader.GetString(2);
                locked = reader.GetBoolean(3);
                identity = new(reader.GetString(0), reader.GetString(1), reader.GetGuid(4).ToString(), reader.IsDBNull(5) ? null : reader.GetString(5));
            }
        }
        var result = hasher.VerifyHashedPassword(username, hash, password);
        if (locked || result == PasswordVerificationResult.Failed || identity?.Role is not ("Admin" or "NhanVien"))
            return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            using var rehash = new SqlCommand("UPDATE TaiKhoan SET MatKhauHash=@hash WHERE TenDangNhap=@user AND SecurityStamp=@stamp", connection);
            rehash.Parameters.Add("@hash", SqlDbType.NVarChar, 512).Value = hasher.HashPassword(identity.User, password);
            rehash.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = identity.User;
            rehash.Parameters.Add("@stamp", SqlDbType.UniqueIdentifier).Value = Guid.Parse(identity.Stamp);
            rehash.ExecuteNonQuery();
        }
        return identity;
    }

    public bool IsCurrent(string username, string stamp, string role)
    {
        if (!Guid.TryParse(stamp, out var value))
            return false;
        using var connection = sql.Connect();
        using var command = new SqlCommand("SELECT COUNT(*) FROM TaiKhoan WHERE TenDangNhap=@user AND SecurityStamp=@stamp AND Quyen=@role AND Khoa=0", connection);
        command.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = username;
        command.Parameters.Add("@stamp", SqlDbType.UniqueIdentifier).Value = value;
        command.Parameters.Add("@role", SqlDbType.NVarChar, 20).Value = role;
        return (int)command.ExecuteScalar()! == 1;
    }

    public DataTable List()
    {
        using var connection = sql.Connect();
        using var command = new SqlCommand("SELECT TenDangNhap,Quyen,Khoa,MaNV FROM TaiKhoan ORDER BY TenDangNhap", connection);
        var result = new DataTable();
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(result);
        return result;
    }

    public static void ValidatePassword(string password)
    {
        if (password.Length < 8 || password.Length > 100 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new CafeException("Mật khẩu phải từ 8 đến 100 ký tự, có chữ và số.");
    }

    public void Save(string actor, string username, string role, bool locked, string? employee, string? password, bool create)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(username, @"^[A-Za-z0-9_.-]{3,50}$"))
            throw new CafeException("Tên đăng nhập gồm 3–50 chữ, số, dấu chấm, gạch ngang hoặc gạch dưới.");
        if (role is not ("Admin" or "NhanVien"))
            throw new CafeException("Quyền tài khoản không hợp lệ.");
        if (create || !string.IsNullOrEmpty(password))
            ValidatePassword(password ?? "");
        using var connection = sql.Connect();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        // Khóa tập quản trị viên để hai phiên không thể đồng thời khóa quản trị viên cuối cùng.
        using (var admins = new SqlCommand("SELECT TenDangNhap FROM TaiKhoan WITH(UPDLOCK,HOLDLOCK) WHERE Quyen=N'Admin' AND Khoa=0", connection, transaction))
        using (var reader = admins.ExecuteReader())
        {
            var names = new List<string>();
            while (reader.Read())
                names.Add(reader.GetString(0));
            if ((locked || role != "Admin") && names.Count == 1 && names[0].Equals(username, StringComparison.OrdinalIgnoreCase))
                throw new CafeException("Phải giữ ít nhất một quản trị viên hoạt động.");
        }
        using var command = new SqlCommand(create
            ? "INSERT TaiKhoan(TenDangNhap,MatKhau,Quyen,MatKhauHash,Khoa,MaNV) VALUES(@user,N'!HASHED!',@role,@hash,@locked,@employee)"
            : "UPDATE TaiKhoan SET Quyen=@role,Khoa=@locked,MaNV=@employee,MatKhauHash=COALESCE(@hash,MatKhauHash),SecurityStamp=NEWID() WHERE TenDangNhap=@user", connection, transaction);
        command.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = username;
        command.Parameters.Add("@role", SqlDbType.NVarChar, 20).Value = role;
        command.Parameters.Add("@locked", SqlDbType.Bit).Value = locked;
        command.Parameters.Add("@employee", SqlDbType.NVarChar, 10).Value = string.IsNullOrWhiteSpace(employee) ? DBNull.Value : employee;
        command.Parameters.Add("@hash", SqlDbType.NVarChar, 512).Value = string.IsNullOrEmpty(password) ? DBNull.Value : hasher.HashPassword(username, password);
        if (command.ExecuteNonQuery() != 1)
            throw new CafeException("Tài khoản không tồn tại.");
        SqlCafeService.WriteAudit(connection, transaction, actor, create ? "Account.Create" : "Account.Update", username, "Cập nhật quyền, trạng thái hoặc mật khẩu tài khoản.");
        transaction.Commit();
    }

    public void ChangePassword(string username, string current, string replacement)
    {
        var identity = Authenticate(username, current) ?? throw new CafeException("Mật khẩu hiện tại không đúng.");
        ValidatePassword(replacement);
        using var connection = sql.Connect();
        using var transaction = connection.BeginTransaction();
        using var command = new SqlCommand("UPDATE TaiKhoan SET MatKhauHash=@hash,MatKhau=N'!HASHED!',SecurityStamp=NEWID() WHERE TenDangNhap=@user AND SecurityStamp=@stamp AND Khoa=0", connection, transaction);
        command.Parameters.Add("@hash", SqlDbType.NVarChar, 512).Value = hasher.HashPassword(username, replacement);
        command.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = username;
        command.Parameters.Add("@stamp", SqlDbType.UniqueIdentifier).Value = Guid.Parse(identity.Stamp);
        if (command.ExecuteNonQuery() != 1)
            throw new CafeException("Tài khoản đã thay đổi. Hãy đăng nhập lại.");
        SqlCafeService.WriteAudit(connection, transaction, username, "Account.Password", username, "Đổi mật khẩu và kết thúc các phiên đăng nhập cũ.");
        transaction.Commit();
    }
}
