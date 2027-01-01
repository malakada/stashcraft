using SQLitePCL;

namespace Stashcraft.Infrastructure.Sqlite;

/// <summary>
/// One open connection. This stands in for Microsoft.Data.Sqlite, which can't be unloaded from the game.
/// </summary>
public sealed class SqliteConnection : IDisposable
{
    private readonly sqlite3 handle;

    internal SqliteConnection(sqlite3 handle) => this.handle = handle;

    /// <summary>Runs one statement. Use <c>?</c> for each value, and never build values into the text.</summary>
    public void Execute(string sql, params ReadOnlySpan<object?> values)
    {
        using var statement = Prepare(sql, values);
        while (Step(statement))
        {
            // Some statements, such as PRAGMA, return rows that nobody asked for.
        }
    }

    public IReadOnlyList<T> Query<T>(string sql, Func<SqliteRow, T> read, params ReadOnlySpan<object?> values)
    {
        ArgumentNullException.ThrowIfNull(read);

        using var statement = Prepare(sql, values);
        var rows = new List<T>();
        while (Step(statement))
            rows.Add(read(new SqliteRow(statement)));
        return rows;
    }

    public void Dispose() => handle.Dispose();

    internal void Check(int result)
    {
        if (result != raw.SQLITE_OK)
            throw Failure(result);
    }

    private sqlite3_stmt Prepare(string sql, ReadOnlySpan<object?> values)
    {
        Check(raw.sqlite3_prepare_v2(handle, sql, out var statement));
        try
        {
            if (raw.sqlite3_bind_parameter_count(statement) != values.Length)
                throw new ArgumentException("The statement needs a different number of values.", nameof(values));

            for (var i = 0; i < values.Length; i++)
                Check(Bind(statement, i + 1, values[i]));
            return statement;
        }
        catch
        {
            statement.Dispose();
            throw;
        }
    }

    private static int Bind(sqlite3_stmt statement, int index, object? value) => value switch
    {
        null => raw.sqlite3_bind_null(statement, index),
        bool flag => raw.sqlite3_bind_int(statement, index, flag ? 1 : 0),
        int number => raw.sqlite3_bind_int(statement, index, number),
        uint number => raw.sqlite3_bind_int64(statement, index, number),
        long number => raw.sqlite3_bind_int64(statement, index, number),
        string text => raw.sqlite3_bind_text(statement, index, text),
        _ => throw new ArgumentException($"SQLite values can't be a {value.GetType().Name}.", nameof(value)),
    };

    private bool Step(sqlite3_stmt statement) => raw.sqlite3_step(statement) switch
    {
        raw.SQLITE_ROW => true,
        raw.SQLITE_DONE => false,
        var result => throw Failure(result),
    };

    private SqliteException Failure(int result) =>
        new(result, raw.sqlite3_errmsg(handle).utf8_to_string());
}
