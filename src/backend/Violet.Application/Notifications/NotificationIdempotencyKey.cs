using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Violet.Domain.Enums;

namespace Violet.Application.Notifications;

/// <summary>
/// Deterministic idempotency-key derivation for outbound notifications.
/// Plan-002 T14.
/// </summary>
/// <remarks>
/// Same inputs → same key, so a Hangfire retry of the same logical send
/// produces the same provider-side dedup hint. Hashing keeps the key short
/// enough for any provider's header limits and removes any accidental
/// information leakage from the template-data values.
/// </remarks>
public static class NotificationIdempotencyKey
{
    public static string Compute(
        Guid userId,
        Channel channel,
        string templateId,
        IReadOnlyDictionary<string, string> templateData,
        DateTime scheduledForUtc)
    {
        var sb = new StringBuilder(256);
        sb.Append(userId.ToString("N")).Append('|');
        sb.Append((int)channel).Append('|');
        sb.Append(templateId).Append('|');
        sb.Append(scheduledForUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        sb.Append('|');
        foreach (var pair in templateData.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            sb.Append(pair.Key).Append('=').Append(pair.Value).Append(';');
        }
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
