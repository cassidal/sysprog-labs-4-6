namespace Sysprog.Shared.Structure;

public record SymbolicName(string Name, int? Address, IReadOnlyList<int> PendingReferences, bool External, string Section)
{
    public bool IsDefined => Address.HasValue;
}
