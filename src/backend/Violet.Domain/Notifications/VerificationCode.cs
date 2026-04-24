using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Notifications;

/// <summary>
/// Short-lived hashed verification code emitted during the channel-address
/// verification flow (initially SMS; the same shape is reused for any future
/// out-of-band verifier — email confirm, etc). Plan-002 T27 / T28.
/// </summary>
/// <remarks>
/// <para>
/// The plaintext 6-digit code is never persisted; only its SHA-256 hash is.
/// The aggregate carries the candidate <see cref="Address"/> being verified
/// (so the confirm step can update the binding without trusting client input)
/// plus the attempt count and TTL.
/// </para>
/// </remarks>
public sealed class VerificationCode : Entity, IOwnedByUser
{
    /// <summary>Maximum confirm attempts before the code is considered burned.</summary>
    public const int MaxAttempts = 5;

    private VerificationCode()
    {
    }

    private VerificationCode(
        Guid ownerId,
        Channel channel,
        string address,
        string codeHash,
        DateTime expiresUtc)
    {
        OwnerId = ownerId;
        Channel = channel;
        Address = address;
        CodeHash = codeHash;
        ExpiresUtc = expiresUtc;
        Attempts = 0;
        IsConsumed = false;
    }

    public Guid OwnerId { get; private set; }

    public Channel Channel { get; private set; }

    /// <summary>Candidate address (E.164 phone, etc) being proven.</summary>
    public string Address { get; private set; } = string.Empty;

    /// <summary>Lower-case hex SHA-256 of the plaintext code.</summary>
    public string CodeHash { get; private set; } = string.Empty;

    public DateTime ExpiresUtc { get; private set; }

    public int Attempts { get; private set; }

    public bool IsConsumed { get; private set; }

    public static VerificationCode Issue(
        Guid ownerId,
        Channel channel,
        string address,
        string codeHash,
        DateTime expiresUtc)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        if (string.IsNullOrWhiteSpace(address))
        {
            throw new ArgumentException("Address is required.", nameof(address));
        }
        if (string.IsNullOrWhiteSpace(codeHash))
        {
            throw new ArgumentException("Hashed code is required.", nameof(codeHash));
        }
        return new VerificationCode(ownerId, channel, address, codeHash, expiresUtc);
    }

    /// <summary>
    /// Records a confirm attempt and returns true on success. The aggregate
    /// keeps track of attempt count regardless of correctness so the rate-limit
    /// rule can rely on the row.
    /// </summary>
    public bool TryConfirm(string candidateHash, DateTime nowUtc)
    {
        Attempts += 1;
        if (IsConsumed || nowUtc >= ExpiresUtc || Attempts > MaxAttempts)
        {
            return false;
        }
        if (!string.Equals(candidateHash, CodeHash, StringComparison.Ordinal))
        {
            return false;
        }
        IsConsumed = true;
        return true;
    }
}
