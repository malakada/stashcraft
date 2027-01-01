using Dalamud.Plugin.Services;
using Stashcraft.Infrastructure.Sqlite;

namespace Stashcraft.Diagnostics;

/// <summary>Runs the SQLite check off the game's thread, and records a clean unload on the way out.</summary>
internal sealed class DatabaseCheck : IDisposable
{
    private static readonly TimeSpan UnloadWait = TimeSpan.FromSeconds(5);

    private readonly SqliteCheck check;
    private readonly IPluginLog log;
    private readonly Task<bool> load;
    private volatile string status = "Opening";

    public DatabaseCheck(SqliteCheck check, IPluginLog log)
    {
        this.check = check;
        this.log = log;
        load = Task.Run(RecordLoad);
    }

    public string Status => status;

    public void Dispose()
    {
        try
        {
            if (load.Wait(UnloadWait) && load.Result)
                check.RecordUnload();
        }
        catch (Exception error)
        {
            log.Error(error, "The SQLite check couldn't record the unload");
        }
    }

    private bool RecordLoad()
    {
        try
        {
            var result = check.RecordLoad();
            status = $"SQLite {result.Version} works. Foreign keys {(result.ForeignKeysOn ? "on" : "OFF")}. "
                + $"Loads: {result.Loads}. Clean unloads: {result.CleanUnloads}.";
            log.Information("SQLite check: {Status}", status);
            return true;
        }
        catch (Exception error)
        {
            status = $"SQLite failed: {error.Message}";
            log.Error(error, "The SQLite check failed");
            return false;
        }
    }
}
