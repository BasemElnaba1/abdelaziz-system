using System.Text.Json;

namespace HossamFullAuth.Services.Project;

/// <summary>
/// Keeps the existing Project.ElectricityAndWaterAcoount column compatible with
/// legacy single values while allowing the same column to hold multiple values.
/// </summary>
public static class ProjectUtilityAccountCodec
{
    public static bool TrySerialize(
        IReadOnlyList<string>? accounts,
        out string serializedValue)
    {
        if (accounts == null || accounts.Count == 0 || accounts.Any(string.IsNullOrWhiteSpace))
        {
            serializedValue = string.Empty;
            return false;
        }

        var normalizedAccounts = accounts
            .Select(account => account.Trim())
            .ToList();

        // Keep newly saved single-account projects readable by legacy code paths.
        serializedValue = normalizedAccounts.Count == 1
            ? normalizedAccounts[0]
            : JsonSerializer.Serialize(normalizedAccounts);
        return true;
    }

    public static List<string> Deserialize(string? storedValue)
    {
        if (string.IsNullOrWhiteSpace(storedValue))
        {
            return [string.Empty];
        }

        var trimmedValue = storedValue.Trim();
        if (trimmedValue.StartsWith('['))
        {
            try
            {
                var accounts = JsonSerializer.Deserialize<List<string>>(trimmedValue);
                if (accounts is { Count: > 0 } && accounts.All(account => !string.IsNullOrWhiteSpace(account)))
                {
                    return accounts.Select(account => account.Trim()).ToList();
                }
            }
            catch (JsonException)
            {
                // A legacy account number may begin with '['; keep it as one value.
            }
        }

        return [trimmedValue];
    }
}
