using System.Security.Cryptography;
using Violet.Domain.Abstractions;

namespace Violet.Infrastructure.Persistence.Identity;

/// <summary>
/// Produces RFC 9562 UUIDv7 values (48-bit Unix-ms prefix, version nibble
/// <c>0x7</c>, RFC 4122 variant bits, random tail). Time-ordered so they
/// preserve index locality in clustered stores, unlike UUIDv4. Thread-safe.
/// </summary>
/// <remarks>
/// The runtime SDK on this machine is .NET 9, which ships
/// <c>Guid.CreateVersion7()</c>, but the TFM is <c>net8.0</c> where the BCL
/// does not expose it. This implementation is a ~30-line polyfill suitable
/// for production traffic — random bytes come from
/// <see cref="RandomNumberGenerator"/>, which is cryptographically strong
/// and thread-safe.
/// </remarks>
public sealed class UuidV7Generator : IGuidGenerator
{
    /// <inheritdoc />
    public Guid NewId() => CreateVersion7(DateTimeOffset.UtcNow);

    /// <summary>Test seam — lets callers pin the timestamp prefix.</summary>
    internal static Guid CreateVersion7(DateTimeOffset timestamp)
    {
        Span<byte> bytes = stackalloc byte[16];

        // 48-bit big-endian Unix milliseconds prefix.
        var unixMs = timestamp.ToUnixTimeMilliseconds();
        bytes[0] = (byte)((unixMs >> 40) & 0xFF);
        bytes[1] = (byte)((unixMs >> 32) & 0xFF);
        bytes[2] = (byte)((unixMs >> 24) & 0xFF);
        bytes[3] = (byte)((unixMs >> 16) & 0xFF);
        bytes[4] = (byte)((unixMs >> 8) & 0xFF);
        bytes[5] = (byte)(unixMs & 0xFF);

        // 10 random bytes for the remainder.
        RandomNumberGenerator.Fill(bytes[6..]);

        // Set version (upper 4 bits of byte 6) to 0x7.
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x70);
        // Set variant (upper 2 bits of byte 8) to 0b10 (RFC 4122).
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        // The big-endian byte layout above is the "network" / RFC form. The
        // Guid(byte[]) constructor expects a mixed-endian layout on little-endian
        // platforms, so route through Guid.Parse on the canonical string form
        // to stay host-neutral. This is the same trick the .NET 9 implementation
        // uses internally.
        return new Guid(
            (uint)((bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3]),
            (ushort)((bytes[4] << 8) | bytes[5]),
            (ushort)((bytes[6] << 8) | bytes[7]),
            bytes[8], bytes[9], bytes[10], bytes[11],
            bytes[12], bytes[13], bytes[14], bytes[15]);
    }
}
