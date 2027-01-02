using SQLitePCL;

namespace Stashcraft.Infrastructure.Sqlite;

/// <summary>The current row of a query. Only valid while it's being read.</summary>
public readonly ref struct SqliteRow
{
    private readonly sqlite3_stmt statement;

    internal SqliteRow(sqlite3_stmt statement) => this.statement = statement;

    public bool IsNull(int column) => raw.sqlite3_column_type(statement, column) == raw.SQLITE_NULL;

    public bool ReadBool(int column) => ReadInt(column) != 0;

    public int ReadInt(int column) => raw.sqlite3_column_int(statement, column);

    public long ReadLong(int column) => raw.sqlite3_column_int64(statement, column);

    public string ReadText(int column) => raw.sqlite3_column_text(statement, column).utf8_to_string();

    /// <summary>A time saved as whole seconds since 1970, or null.</summary>
    public DateTimeOffset? ReadTime(int column) =>
        IsNull(column) ? null : DateTimeOffset.FromUnixTimeSeconds(ReadLong(column));
}
