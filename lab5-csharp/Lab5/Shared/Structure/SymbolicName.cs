namespace Sysprog.Shared.Structure;

public record SymbolicName(string Name, int? Address, IReadOnlyList<int> PendingReferences)
{
    public bool IsDefined => Address.HasValue;
}
