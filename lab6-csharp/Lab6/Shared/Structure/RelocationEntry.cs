namespace Sysprog.Shared.Structure;
public record RelocationEntry(int Address, string? ExternalReference, string Section);
