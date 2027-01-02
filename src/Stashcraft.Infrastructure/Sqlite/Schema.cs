namespace Stashcraft.Infrastructure.Sqlite;

/// <summary>Brings the database file up to date. Each migration runs once, in order, and is never edited after a release.</summary>
public static class Schema
{
    private static readonly string[][] Migrations =
    [
        [
            "CREATE TABLE storage_kinds (id INTEGER PRIMARY KEY, key TEXT NOT NULL UNIQUE)",
            """
            INSERT INTO storage_kinds (key)
            VALUES ('bags'), ('saddlebag'), ('premium_saddlebag'), ('retainer'), ('fc_chest')
            """,
            """
            CREATE TABLE characters (
                id INTEGER PRIMARY KEY,
                content_id INTEGER NOT NULL UNIQUE,
                home_world_id INTEGER NOT NULL)
            """,
            """
            CREATE TABLE storages (
                id INTEGER PRIMARY KEY,
                character_id INTEGER NOT NULL REFERENCES characters (id) ON DELETE CASCADE,
                kind_id INTEGER NOT NULL REFERENCES storage_kinds (id),
                game_ref TEXT NOT NULL DEFAULT '',
                name TEXT NOT NULL DEFAULT '',
                last_read_at INTEGER,
                UNIQUE (character_id, kind_id, game_ref))
            """,
            """
            CREATE TABLE stacks (
                storage_id INTEGER NOT NULL REFERENCES storages (id) ON DELETE CASCADE,
                bag INTEGER NOT NULL,
                slot INTEGER NOT NULL,
                item_id INTEGER NOT NULL,
                is_hq INTEGER NOT NULL CHECK (is_hq IN (0, 1)),
                quantity INTEGER NOT NULL CHECK (quantity > 0),
                PRIMARY KEY (storage_id, bag, slot)) WITHOUT ROWID
            """,
            """
            CREATE TABLE market_scopes (
                id INTEGER PRIMARY KEY,
                kind TEXT NOT NULL CHECK (kind IN ('world', 'data_center', 'region')),
                game_ref TEXT NOT NULL,
                UNIQUE (kind, game_ref))
            """,
            """
            CREATE TABLE price_checks (
                id INTEGER PRIMARY KEY,
                item_id INTEGER NOT NULL,
                scope_id INTEGER NOT NULL REFERENCES market_scopes (id) ON DELETE CASCADE,
                buyer_count INTEGER NOT NULL DEFAULT 0,
                last_success_at INTEGER,
                last_attempt_at INTEGER NOT NULL,
                last_attempt_ok INTEGER NOT NULL CHECK (last_attempt_ok IN (0, 1)),
                UNIQUE (item_id, scope_id))
            """,
            """
            CREATE TABLE world_updates (
                price_check_id INTEGER NOT NULL REFERENCES price_checks (id) ON DELETE CASCADE,
                world_id INTEGER NOT NULL,
                updated_at INTEGER NOT NULL,
                PRIMARY KEY (price_check_id, world_id)) WITHOUT ROWID
            """,
            """
            CREATE TABLE listings (
                id INTEGER PRIMARY KEY,
                price_check_id INTEGER NOT NULL REFERENCES price_checks (id) ON DELETE CASCADE,
                world_id INTEGER NOT NULL,
                is_hq INTEGER NOT NULL CHECK (is_hq IN (0, 1)),
                unit_price INTEGER NOT NULL,
                quantity INTEGER NOT NULL)
            """,
            "CREATE INDEX listings_by_price_check ON listings (price_check_id)",
            """
            CREATE TABLE daily_sales (
                price_check_id INTEGER NOT NULL REFERENCES price_checks (id) ON DELETE CASCADE,
                sold_on INTEGER NOT NULL,
                is_hq INTEGER NOT NULL CHECK (is_hq IN (0, 1)),
                unit_price INTEGER NOT NULL,
                sale_count INTEGER NOT NULL,
                quantity INTEGER NOT NULL,
                PRIMARY KEY (price_check_id, sold_on, is_hq, unit_price)) WITHOUT ROWID
            """,
        ],
    ];

    public static int LatestVersion => Migrations.Length;

    public static void Update(SqliteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        using var connection = database.Open();
        connection.Execute("PRAGMA journal_mode = WAL");
        connection.InTransaction(() =>
        {
            connection.Execute("CREATE TABLE IF NOT EXISTS schema_migrations (version INTEGER PRIMARY KEY, applied_at INTEGER NOT NULL)");
            var version = connection.Query("SELECT COALESCE(MAX(version), 0) FROM schema_migrations", row => row.ReadInt(0))[0];
            if (version > LatestVersion)
                throw new SqliteException("This database was made by a newer version of Stashcraft.");

            for (; version < LatestVersion; version++)
            {
                foreach (var statement in Migrations[version])
                    connection.Execute(statement);
                connection.Execute("INSERT INTO schema_migrations VALUES (?, ?)", version + 1, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            }
        });
    }
}
