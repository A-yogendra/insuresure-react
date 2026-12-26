namespace InsureSure.Core.Policies;

/// <summary>Human-readable identifiers. Uniqueness is guaranteed by unique indexes in the database.</summary>
public static class ReferenceNumbers
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Policy(DateOnly date, Random rng) => $"POL-{date:yyyyMMdd}-{Suffix(rng)}";
    public static string Claim(DateOnly date, Random rng) => $"CLM-{date:yyyyMMdd}-{Suffix(rng)}";
    public static string Transaction(Random rng) => $"SIM{Suffix(rng)}{Suffix(rng)}";

    private static string Suffix(Random rng) => new(Enumerable.Range(0, 6).Select(_ => Alphabet[rng.Next(Alphabet.Length)]).ToArray());
}
