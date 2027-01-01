namespace Stashcraft.Infrastructure.Sqlite;

public sealed class SqliteException : Exception
{
    public SqliteException()
    {
    }

    public SqliteException(string message)
        : base(message)
    {
    }

    public SqliteException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public SqliteException(int code, string message)
        : base($"SQLite error {code}: {message}") => Code = code;

    public int Code { get; }
}
