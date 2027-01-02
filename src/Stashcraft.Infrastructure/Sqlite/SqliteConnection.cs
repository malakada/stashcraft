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

    /// <summary>Runs one statement once for each set of values. Use it inside a transaction.</summary>
    public void ExecuteMany(string sql, IEnumerable<object?[]> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        sqlite3_stmt? statement = null;
        try
        {
            foreach (var values in rows)
            {
                if (statement is null)
                {
                    statement = Prepare(sql, values);
                }
                else
                {
                    Check(raw.sqlite3_reset(statement));
                    BindAll(statement, values);
                }

                while (Step(statement))
                {
                    // Nobody asked for the rows.
                }
            }
        }
        finally
        {
            statement?.Dispose();
        }
    }

    /// <summary>Saves everything the work does, or nothing if it throws.</summary>
    public void InTransaction(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);

        Execute("BEGIN IMMEDIATE");
        try
        {
            work();
            Execute("COMMIT");
        }
        catch
        {
            // SQLite rolls back by itself after some errors, and a second rollback would hide the first error.
            if (raw.sqlite3_get_autocommit(handle) == 0)
                Execute("ROLLBACK");
            throw;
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
            BindAll(statement, values);
            return statement;
        }
        catch
        {
            statement.Dispose();
            throw;
        }
    }

    private void BindAll(sqlite3_stmt statement, ReadOnlySpan<object?> values)
    {
        if (raw.sqlite3_bind_parameter_count(statement) != values.Length)
            throw new ArgumentException("The statement needs a different number of values.", nameof(values));

        for (var i = 0; i < values.Length; i++)
            Check(Bind(statement, i + 1, values[i]));
    }

    private static int Bind(sqlite3_stmt statement, int index, object? value) => value switch
    {
        null => raw.sqlite3_bind_null(statement, index),
        bool flag => raw.sqlite3_bind_int(statement, index, flag ? 1 : 0),
        int number => raw.sqlite3_bind_int(statement, index, number),
        uint number => raw.sqlite3_bind_int64(statement, index, number),
        long number => raw.sqlite3_bind_int64(statement, index, number),
        ulong number => raw.sqlite3_bind_int64(statement, index, unchecked((long)number)),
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
