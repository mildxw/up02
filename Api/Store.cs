using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using Row = System.Collections.Generic.Dictionary<string, object>;

class Store : IDisposable
{
    readonly SqliteConnection db = new("Data Source=market.db;Foreign Keys=True");
    public Store() => db.Open();
    public void Dispose() => db.Dispose();
    SqliteCommand Command(string sql, object[] args)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("@p" + i, args[i] ?? DBNull.Value);
        return c;
    }
    public int Run(string sql, params object[] args)
    {
        using var c = Command(sql, args);
        return c.ExecuteNonQuery();
    }
    public List<Row> Rows(string sql, params object[] args)
    {
        using var c = Command(sql, args);
        using var r = c.ExecuteReader();
        var result = new List<Row>();
        while (r.Read())
        {
            var row = new Row();
            for (int i = 0; i < r.FieldCount; i++) row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
            result.Add(row);
        }
        return result;
    }
    public static string Hash(string password, byte[] salt = null)
    {
        salt ??= RandomNumberGenerator.GetBytes(16);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(salt) + "." + Convert.ToBase64String(key);
    }
    public void Init()
    {
        Run(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.sql")));
        if (Rows("SELECT id FROM Users WHERE admin=1").Count == 0)
        {
            var password = Environment.GetEnvironmentVariable("GMWOG_ADMIN_PASSWORD");
            if (string.IsNullOrWhiteSpace(password))
            {
                password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
                if (!Console.IsOutputRedirected)
                    Console.WriteLine("admin | " + password + "  (сохраните пароль, он показывается один раз)");
            }
            Run("INSERT INTO Users(login,hash,admin) VALUES('admin',@p0,1)", Hash(password));
        }
    }
    public object Snapshot(long u, bool admin)
    {
        return new
        {
            categories = Rows("SELECT * FROM Categories ORDER BY name"),
            points = Rows("SELECT * FROM Points WHERE active=1 OR @p0", admin),
            products = Rows(@"SELECT p.*, (SELECT round(avg(rating),1) FROM Reviews WHERE product=p.id) rating,
                EXISTS(SELECT 1 FROM Favorites WHERE user=@p0 AND product=p.id) fav,
                coalesce((SELECT qty FROM Cart WHERE user=@p0 AND product=p.id),0) qty FROM Products p ORDER BY p.id", u),
            reviews = Rows("SELECT r.id,login,product,rating,body FROM Reviews r JOIN Users u ON r.user=u.id ORDER BY r.id DESC"),
            orders = Rows("SELECT o.*,login FROM Orders o JOIN Users u ON u.id=o.user WHERE o.user=@p0 OR @p1 ORDER BY o.created DESC, o.id DESC", u, admin),
            lines = Rows("SELECT l.* FROM Lines l JOIN Orders o ON o.id=l.sale WHERE o.user=@p0 OR @p1", u, admin)
        };
    }
}
