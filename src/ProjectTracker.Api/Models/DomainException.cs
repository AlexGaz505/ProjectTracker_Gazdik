namespace ProjectTracker.Api.Models;

// Вспомогательное исключение, не отдельная предметная сущность.
public sealed class DomainException(string message) : Exception(message);

internal static class Rules
{
    public static string Text(string? value, string field, int maxLength)
    {
        value = value?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
            throw new DomainException($"{field}: требуется от 1 до {maxLength} символов.");
        return value;
    }
}
