using Stashcraft.Core.Storage;

namespace Stashcraft.Infrastructure.Sqlite;

public sealed class SqliteStashRepository(SqliteDatabase database) : IStashRepository
{
    private const string FindStorage = """
        SELECT storages.id FROM storages
        JOIN characters ON characters.id = storages.character_id
        JOIN storage_kinds ON storage_kinds.id = storages.kind_id
        WHERE characters.content_id = ? AND storage_kinds.key = ? AND storages.game_ref = ?
        """;

    private static readonly Dictionary<StorageKind, string> Keys = new()
    {
        [StorageKind.Bags] = "bags",
        [StorageKind.Saddlebag] = "saddlebag",
        [StorageKind.PremiumSaddlebag] = "premium_saddlebag",
        [StorageKind.Retainer] = "retainer",
        [StorageKind.FreeCompanyChest] = "fc_chest",
    };

    private static readonly Dictionary<string, StorageKind> Kinds = Keys.ToDictionary(pair => pair.Value, pair => pair.Key);

    public IReadOnlyList<StashStorage> Load(ulong contentId)
    {
        using var connection = database.Open();
        var stacks = connection.Query(
            """
            SELECT storage_id, item_id, is_hq, quantity, bag, slot FROM stacks
            JOIN storages ON storages.id = stacks.storage_id
            JOIN characters ON characters.id = storages.character_id
            WHERE characters.content_id = ?
            ORDER BY storage_id, bag, slot
            """,
            row => (
                StorageId: row.ReadLong(0),
                Stack: new ItemStack((uint)row.ReadLong(1), row.ReadBool(2), row.ReadInt(3), new VisibleSlot(row.ReadInt(4), row.ReadInt(5)))),
            contentId)
            .ToLookup(row => row.StorageId, row => row.Stack);

        return connection.Query(
            """
            SELECT storages.id, storage_kinds.key, game_ref, name, last_read_at FROM storages
            JOIN characters ON characters.id = storages.character_id
            JOIN storage_kinds ON storage_kinds.id = storages.kind_id
            WHERE characters.content_id = ?
            """,
            row => new StashStorage(
                new StorageId(Kinds[row.ReadText(1)], row.ReadText(2)),
                row.ReadText(3),
                row.ReadTime(4),
                [.. stacks[row.ReadLong(0)]]),
            contentId);
    }

    public void Save(ulong contentId, uint homeWorldId, StashStorage storage)
    {
        ArgumentNullException.ThrowIfNull(storage);

        using var connection = database.Open();
        connection.InTransaction(() =>
        {
            connection.Execute(
                """
                INSERT INTO characters (content_id, home_world_id) VALUES (?, ?)
                ON CONFLICT (content_id) DO UPDATE SET home_world_id = excluded.home_world_id
                """,
                contentId,
                homeWorldId);
            connection.Execute(
                """
                INSERT INTO storages (character_id, kind_id, game_ref, name, last_read_at)
                SELECT characters.id, storage_kinds.id, ?, ?, ? FROM characters, storage_kinds
                WHERE characters.content_id = ? AND storage_kinds.key = ?
                ON CONFLICT (character_id, kind_id, game_ref)
                DO UPDATE SET name = excluded.name, last_read_at = excluded.last_read_at
                """,
                storage.Id.GameRef,
                storage.Name,
                storage.LastReadAt?.ToUnixTimeSeconds(),
                contentId,
                Keys[storage.Id.Kind]);

            var id = connection.Query(FindStorage, row => row.ReadLong(0), contentId, Keys[storage.Id.Kind], storage.Id.GameRef).Single();
            connection.Execute("DELETE FROM stacks WHERE storage_id = ?", id);
            connection.ExecuteMany(
                "INSERT INTO stacks (storage_id, bag, slot, item_id, is_hq, quantity) VALUES (?, ?, ?, ?, ?, ?)",
                storage.Stacks.Select(stack => new object?[]
                {
                    id, stack.Location.Bag, stack.Location.Slot, stack.ItemId, stack.IsHighQuality, stack.Quantity,
                }));
        });
    }

    public void Remove(ulong contentId, StorageId storage)
    {
        ArgumentNullException.ThrowIfNull(storage);

        using var connection = database.Open();
        connection.Execute($"DELETE FROM storages WHERE id = ({FindStorage})", contentId, Keys[storage.Kind], storage.GameRef);
    }
}
