using SQLitePCL;

namespace Stashcraft.Infrastructure.Sqlite;

/// <summary>Opens connections to one database file, with the settings every connection needs.</summary>
public sealed class SqliteDatabase(string path)
{
    private const int BusyWaitMilliseconds = 5000;

    static SqliteDatabase() => Batteries_V2.Init();

    public static string EngineVersion => raw.sqlite3_libversion().utf8_to_string();

    public SqliteConnection Open()
    {
        var result = raw.sqlite3_open_v2(path, out var handle, raw.SQLITE_OPEN_READWRITE | raw.SQLITE_OPEN_CREATE, null);
        var connection = new SqliteConnection(handle);
        try
        {
            connection.Check(result);
            connection.Check(raw.sqlite3_busy_timeout(handle, BusyWaitMilliseconds));
            connection.Execute("PRAGMA foreign_keys = ON");
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
