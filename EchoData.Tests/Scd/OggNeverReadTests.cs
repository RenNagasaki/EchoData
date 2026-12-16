using EchoData.Scd;
using EchoData.Tests.Support;

namespace EchoData.Tests.Scd;

/// <summary>
/// Guard rail from the plan (§5.4): OGG entries are skipped without reading their payload, and the
/// library contains no decryption code.
/// </summary>
public class OggNeverReadTests
{
    private static readonly byte[] Blocks = AdpcmTestEncoder.EncodeMono(AdpcmTestEncoder.Sine(22050, 300, 0.2), 36);

    [Fact]
    public void Guard_Itself_ThrowsOnForbiddenRead()
    {
        var builder = new ScdTestBuilder().AddOgg();
        var source = new GuardedByteSource(builder.Build(), builder.BodyRanges);
        Assert.Throws<ForbiddenReadException>(() => source.Read(builder.BodyRanges[0].Start + 3, new byte[1], 0, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ParseAndDecode_NeverTouchOggBody(bool littleEndian)
    {
        var builder = new ScdTestBuilder().AddOgg().AddAdpcm(1, 22050, 36, Blocks).AddOgg(1024);
        if (!littleEndian) builder.BigEndian();
        var bytes = builder.Build();
        var oggBodies = new[] { builder.BodyRanges[0], builder.BodyRanges[2] };

        var file = ScdFile.Parse(new GuardedByteSource(bytes, oggBodies));
        Assert.Equal(new[] { ScdCodec.Ogg, ScdCodec.MsAdpcm, ScdCodec.Ogg }, file.Entries.Select(e => e.Codec));

        var result = ScdVoiceDecoder.DecodeFirstVoice(new GuardedByteSource(bytes, oggBodies));
        Assert.True(result.Success, result.Error);
        Assert.Equal(1, result.SkippedEntries);
    }

    [Fact]
    public void OggOnlyFile_YieldsNoVoice_AndReadsNoPayload()
    {
        var builder = new ScdTestBuilder().AddOgg().AddOgg();
        var bytes = builder.Build();

        var result = ScdVoiceDecoder.DecodeFirstVoice(new GuardedByteSource(bytes, builder.BodyRanges));

        Assert.False(result.Success);
        Assert.Null(result.Error);
        Assert.Equal(2, result.SkippedEntries);
    }

    [Fact]
    public void Library_HasNoOggEntryOrDecryptionTypes()
    {
        var forbidden = new[] { "ogg", "crypt", "xor", "vorbis" };
        var offenders = typeof(ScdFile).Assembly.GetTypes()
            .Where(t => forbidden.Any(f => t.Name.Contains(f, StringComparison.OrdinalIgnoreCase)))
            .Select(t => t.FullName)
            .ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void Library_HasNoMembersNamedLikeDecryption()
    {
        var forbidden = new[] { "crypt", "xor", "vorbis" };
        var offenders = typeof(ScdFile).Assembly.GetTypes()
            .SelectMany(t => t.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
                                          | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
                                          | System.Reflection.BindingFlags.DeclaredOnly))
            .Where(m => forbidden.Any(f => m.Name.Contains(f, StringComparison.OrdinalIgnoreCase)))
            .Select(m => $"{m.DeclaringType?.Name}.{m.Name}")
            .ToList();
        Assert.Empty(offenders);
    }
}
