namespace Stashcraft.Infrastructure.Sqlite;

public sealed record SqliteCheckResult(string Version, bool ForeignKeysOn, int Loads, int CleanUnloads);

/// <summary>
/// Milestone 0 only: shows that SQLite works inside Dalamud, by counting loads and unloads in a file of its own.
/// Milestone 2 replaces it with the real database.
/// </summary>
public sealed class SqliteCheck(SqliteDatabase database)
{
    public SqliteCheckResult RecordLoad()
    {
        using var connection = database.Open();
        connection.Execute("CREATE TABLE IF NOT EXISTS loads (id INTEGER PRIMARY KEY, unloaded INTEGER NOT NULL DEFAULT 0)");
        connection.Execute("INSERT INTO loads DEFAULT VALUES");
        return new SqliteCheckResult(
            SqliteDatabase.EngineVersion,
            ReadInt(connection, "PRAGMA foreign_keys") == 1,
            ReadInt(connection, "SELECT COUNT(*) FROM loads"),
            ReadInt(connection, "SELECT COUNT(*) FROM loads WHERE unloaded = 1"));
    }

    public void RecordUnload()
    {
        using var connection = database.Open();
        connection.Execute("UPDATE loads SET unloaded = 1 WHERE id = (SELECT MAX(id) FROM loads)");
    }

    private static int ReadInt(SqliteConnection connection, string sql) => connection.Query(sql, row => row.ReadInt(0)).Single();
}
