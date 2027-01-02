namespace Stashcraft.Core;

/// <summary>One way of doing something that the player can pick by name, such as where stock is read from.</summary>
public interface IAdapter
{
    /// <summary>What settings save. Never changes.</summary>
    string Key { get; }

    string DisplayName { get; }

    bool IsAvailable { get; }
}

/// <summary>Every adapter of one kind. The first is built in, always works, and stands in for any that's missing.</summary>
public sealed class AdapterRegistry<T>
    where T : class, IAdapter
{
    private readonly HashSet<string> reportedMissing = [];

    public AdapterRegistry(T builtIn, params IReadOnlyList<T> others)
    {
        BuiltIn = builtIn;
        All = [builtIn, .. others];
        if (All.DistinctBy(adapter => adapter.Key).Count() != All.Count)
            throw new ArgumentException("Two adapters have the same key.", nameof(others));
    }

    /// <summary>Raised once for each chosen adapter that turns out to be missing, with its key.</summary>
    public event Action<string>? FellBack;

    public T BuiltIn { get; }

    public IReadOnlyList<T> All { get; }

    public T Choose(string? key)
    {
        if (key is null)
            return BuiltIn;
        if (All.FirstOrDefault(adapter => adapter.Key == key) is { IsAvailable: true } chosen)
            return chosen;

        if (reportedMissing.Add(key))
            FellBack?.Invoke(key);
        return BuiltIn;
    }
}
