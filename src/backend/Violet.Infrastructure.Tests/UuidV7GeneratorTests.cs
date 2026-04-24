using FluentAssertions;
using Violet.Infrastructure.Persistence.Identity;
using Xunit;

namespace Violet.Infrastructure.Tests;

/// <summary>
/// Verifies <see cref="UuidV7Generator"/> satisfies RFC 9562 — correct
/// version nibble, correct variant bits, and (within a single timestamp tick)
/// monotonic-enough ordering to preserve index locality.
/// </summary>
public class UuidV7GeneratorTests
{
    [Fact]
    public void NewId_Sets_Version_Nibble_To_7()
    {
        var generator = new UuidV7Generator();

        for (var i = 0; i < 100; i++)
        {
            var id = generator.NewId();
            var bytes = id.ToByteArray();
            // Guid.ToByteArray serializes the first three fields little-endian,
            // so the version nibble sits at byte 7 in that layout.
            var versionNibble = bytes[7] >> 4;
            versionNibble.Should().Be(0x7, "UUIDv7 requires the version nibble to be 7");
        }
    }

    [Fact]
    public void NewId_Sets_Variant_Bits_To_Rfc4122()
    {
        var generator = new UuidV7Generator();

        for (var i = 0; i < 100; i++)
        {
            var id = generator.NewId();
            var bytes = id.ToByteArray();
            // Byte 8 in the RFC byte order holds the variant in its top bits;
            // Guid.ToByteArray leaves bytes 8-15 in RFC order.
            var variant = bytes[8] >> 6;
            variant.Should().Be(0b10, "RFC 4122 variant requires the top two bits to be 10");
        }
    }

    [Fact]
    public void Ids_Generated_In_Same_Millisecond_Preserve_Timestamp_Prefix()
    {
        // Pin a single timestamp so the 48-bit millisecond prefix is identical
        // across all ids in this batch — this is the property index locality depends on.
        var timestamp = DateTimeOffset.UtcNow;

        var ids = new Guid[1000];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = UuidV7Generator.CreateVersion7(timestamp);
        }

        // The timestamp prefix lives in the first 6 bytes of the RFC form,
        // which Guid.ToByteArray reorders per .NET layout. We instead compare
        // the ids' canonical string prefixes, which ARE big-endian.
        var expectedPrefix = ids[0].ToString("N")[..12];
        foreach (var id in ids)
        {
            id.ToString("N")[..12].Should().Be(expectedPrefix,
                "every id created for the same Unix-ms timestamp must share the 48-bit prefix");
        }

        // And the ids themselves must all be distinct — the random tail prevents collisions.
        ids.Distinct().Should().HaveCount(1000);
    }

    [Fact]
    public void Ids_Generated_Across_Time_Are_Ordinal_Increasing()
    {
        // Sanity: generating ids across advancing timestamps preserves ordering
        // when compared by their canonical (big-endian) string form.
        var a = UuidV7Generator.CreateVersion7(DateTimeOffset.UnixEpoch.AddMilliseconds(1_700_000_000_000));
        var b = UuidV7Generator.CreateVersion7(DateTimeOffset.UnixEpoch.AddMilliseconds(1_700_000_000_001));
        string.CompareOrdinal(a.ToString("N"), b.ToString("N")).Should().BeLessThan(0);
    }
}
