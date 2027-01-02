using Stashcraft.Core.Pricing;

namespace Stashcraft.Infrastructure.Sqlite;

public sealed class SqlitePriceRepository(SqliteDatabase database) : IPriceRepository
{
    private const string InScope = """
        JOIN price_checks ON price_checks.id = price_check_id
        JOIN market_scopes ON market_scopes.id = price_checks.scope_id
        WHERE market_scopes.kind = ? AND market_scopes.game_ref = ?
        """;

    public IReadOnlyList<PriceCheck> Load(MarketScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        using var connection = database.Open();
        var kind = Key(scope.Kind);
        var listings = connection.Query(
            $"SELECT price_check_id, world_id, is_hq, unit_price, listings.quantity FROM listings {InScope}",
            row => (Check: row.ReadLong(0), Listing: new Listing((uint)row.ReadLong(1), row.ReadBool(2), row.ReadLong(3), row.ReadInt(4))),
            kind,
            scope.GameRef).ToLookup(row => row.Check, row => row.Listing);
        var sales = connection.Query(
            $"SELECT price_check_id, sold_on, is_hq, unit_price, sale_count, daily_sales.quantity FROM daily_sales {InScope}",
            row => (Check: row.ReadLong(0), Sale: new DailySales(
                DateOnly.FromDayNumber(row.ReadInt(1)), row.ReadBool(2), row.ReadLong(3), row.ReadInt(4), row.ReadInt(5))),
            kind,
            scope.GameRef).ToLookup(row => row.Check, row => row.Sale);
        var worlds = connection.Query(
            $"SELECT price_check_id, world_id, updated_at FROM world_updates {InScope}",
            row => (Check: row.ReadLong(0), World: (uint)row.ReadLong(1), At: DateTimeOffset.FromUnixTimeSeconds(row.ReadLong(2))),
            kind,
            scope.GameRef).ToLookup(row => row.Check);

        return connection.Query(
            """
            SELECT price_checks.id, item_id, buyer_count, last_success_at, last_attempt_at, last_attempt_ok FROM price_checks
            JOIN market_scopes ON market_scopes.id = price_checks.scope_id
            WHERE market_scopes.kind = ? AND market_scopes.game_ref = ?
            """,
            row => new PriceCheck(
                (uint)row.ReadLong(1),
                scope,
                row.ReadTime(3),
                DateTimeOffset.FromUnixTimeSeconds(row.ReadLong(4)),
                row.ReadBool(5),
                new MarketSnapshot(
                    row.ReadInt(2),
                    [.. listings[row.ReadLong(0)]],
                    [.. sales[row.ReadLong(0)]],
                    worlds[row.ReadLong(0)].ToDictionary(world => world.World, world => world.At))),
            kind,
            scope.GameRef);
    }

    public void Save(IReadOnlyList<PriceCheck> checks)
    {
        ArgumentNullException.ThrowIfNull(checks);

        using var connection = database.Open();
        connection.InTransaction(() =>
        {
            foreach (var check in checks)
                Save(connection, check);
        });
    }

    private static void Save(SqliteConnection connection, PriceCheck check)
    {
        var kind = Key(check.Scope.Kind);
        connection.Execute("INSERT OR IGNORE INTO market_scopes (kind, game_ref) VALUES (?, ?)", kind, check.Scope.GameRef);
        var scopeId = connection.Query("SELECT id FROM market_scopes WHERE kind = ? AND game_ref = ?", row => row.ReadLong(0), kind, check.Scope.GameRef)[0];
        connection.Execute(
            """
            INSERT INTO price_checks (item_id, scope_id, last_attempt_at, last_attempt_ok) VALUES (?, ?, ?, ?)
            ON CONFLICT (item_id, scope_id)
            DO UPDATE SET last_attempt_at = excluded.last_attempt_at, last_attempt_ok = excluded.last_attempt_ok
            """,
            check.ItemId,
            scopeId,
            check.LastAttemptAt.ToUnixTimeSeconds(),
            check.LastAttemptOk);
        if (!check.LastAttemptOk)
            return;

        var id = connection.Query("SELECT id FROM price_checks WHERE item_id = ? AND scope_id = ?", row => row.ReadLong(0), check.ItemId, scopeId)[0];
        connection.Execute(
            "UPDATE price_checks SET buyer_count = ?, last_success_at = ? WHERE id = ?",
            check.Market.BuyerCount,
            check.LastSuccessAt?.ToUnixTimeSeconds(),
            id);
        connection.Execute("DELETE FROM listings WHERE price_check_id = ?", id);
        connection.Execute("DELETE FROM daily_sales WHERE price_check_id = ?", id);
        connection.Execute("DELETE FROM world_updates WHERE price_check_id = ?", id);
        connection.ExecuteMany(
            "INSERT INTO listings (price_check_id, world_id, is_hq, unit_price, quantity) VALUES (?, ?, ?, ?, ?)",
            check.Market.Listings.Select(listing => new object?[] { id, listing.WorldId, listing.IsHighQuality, listing.UnitPrice, listing.Quantity }));
        connection.ExecuteMany(
            "INSERT INTO daily_sales (price_check_id, sold_on, is_hq, unit_price, sale_count, quantity) VALUES (?, ?, ?, ?, ?, ?)",
            check.Market.Sales.Select(sale => new object?[] { id, sale.SoldOn.DayNumber, sale.IsHighQuality, sale.UnitPrice, sale.SaleCount, sale.Quantity }));
        connection.ExecuteMany(
            "INSERT INTO world_updates (price_check_id, world_id, updated_at) VALUES (?, ?, ?)",
            check.Market.WorldUpdatedAt.Select(world => new object?[] { id, world.Key, world.Value.ToUnixTimeSeconds() }));
    }

    private static string Key(MarketScopeKind kind) => kind switch
    {
        MarketScopeKind.World => "world",
        MarketScopeKind.DataCenter => "data_center",
        _ => "region",
    };
}
