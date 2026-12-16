using System.IO;
using EchoData.Scd;
using EchoData.Tests.Support;

namespace EchoData.Tests.Scd;

public class ScdFileTests
{
    private static readonly byte[] TwoBlocks = Enumerable.Range(0, 2 * 36).Select(i => (byte)i).ToArray();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parse_ReadsEntryHeaders_InBothByteOrders(bool littleEndian)
    {
        var builder = new ScdTestBuilder().AddAdpcm(1, 22050, 36, TwoBlocks);
        if (!littleEndian) builder.BigEndian();

        var file = ScdFile.Parse(builder.Build());

        Assert.Equal(littleEndian, file.IsLittleEndian);
        var e = Assert.Single(file.Entries);
        Assert.Equal(ScdCodec.MsAdpcm, e.Codec);
        Assert.True(e.IsDecodable);
        Assert.Equal(1, e.ChannelCount);
        Assert.Equal(22050, e.Frequency);
        Assert.Equal(TwoBlocks.Length, e.DataSize);
        Assert.Equal(builder.HeaderOffsets[0], e.HeaderOffset);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadAdpcm_ReturnsFormatAndBlocks(bool littleEndian)
    {
        var builder = new ScdTestBuilder().AddAdpcm(2, 44100, 72, TwoBlocks);
        if (!littleEndian) builder.BigEndian();
        var file = ScdFile.Parse(builder.Build());

        var clip = file.ReadAdpcm(file.Entries[0]);

        Assert.Equal(2, clip.Channels);
        Assert.Equal(44100, clip.SampleRate);
        Assert.Equal(72, clip.BlockAlign);
        Assert.Equal(4, clip.BitsPerSample);
        Assert.Equal(TwoBlocks, clip.Data);
    }

    [Fact]
    public void ReadAdpcm_SkipsAuxChunks()
    {
        var file = ScdFile.Parse(new ScdTestBuilder().AddAdpcm(1, 32000, 36, TwoBlocks, auxChunks: 2).Build());

        var clip = file.ReadAdpcm(file.Entries[0]);

        Assert.Equal(32000, clip.SampleRate);
        Assert.Equal(TwoBlocks, clip.Data);
    }

    [Fact]
    public void Parse_RejectsBadMagic()
    {
        var bytes = new ScdTestBuilder().AddAdpcm(1, 22050, 36, TwoBlocks).Build();
        bytes[0] = (byte)'X';
        Assert.Throws<InvalidDataException>(() => ScdFile.Parse(bytes));
    }

    [Fact]
    public void Parse_RejectsUnknownVersion()
    {
        var bytes = new ScdTestBuilder().Version(7).AddAdpcm(1, 22050, 36, TwoBlocks).Build();
        Assert.Throws<InvalidDataException>(() => ScdFile.Parse(bytes));
    }

    [Fact]
    public void Parse_RejectsTinyBuffer()
    {
        Assert.Throws<InvalidDataException>(() => ScdFile.Parse(new byte[8]));
    }

    [Fact]
    public void Parse_RejectsEntryOffsetOutsideBuffer()
    {
        var builder = new ScdTestBuilder().AddAdpcm(1, 22050, 36, TwoBlocks);
        var bytes = builder.Build();
        // Entry table starts at 0x50; point entry 0 far past the end.
        ScdTestBuilder.Int32(bytes.Length + 100, true).CopyTo(bytes, 0x50);
        Assert.Throws<InvalidDataException>(() => ScdFile.Parse(bytes));
    }

    [Fact]
    public void Parse_RejectsTruncatedFile()
    {
        var bytes = new ScdTestBuilder().AddAdpcm(1, 22050, 36, TwoBlocks).Build();
        Assert.Throws<InvalidDataException>(() => ScdFile.Parse(bytes.Take(0x40).ToArray()));
    }

    [Fact]
    public void ReadAdpcm_RejectsDataSizeBeyondBuffer_WithoutHugeAllocation()
    {
        var file = ScdFile.Parse(new ScdTestBuilder().AddAdpcm(1, 22050, 36, TwoBlocks, dataSizeOverride: int.MaxValue).Build());
        Assert.Throws<InvalidDataException>(() => file.ReadAdpcm(file.Entries[0]));
    }

    [Fact]
    public void ReadAdpcm_RefusesOggEntry()
    {
        var file = ScdFile.Parse(new ScdTestBuilder().AddOgg().Build());
        var e = Assert.Single(file.Entries);
        Assert.Equal(ScdCodec.Ogg, e.Codec);
        Assert.False(e.IsDecodable);
        Assert.Throws<InvalidOperationException>(() => file.ReadAdpcm(e));
    }

    [Fact]
    public void ReadAdpcm_RefusesEntryOfAnotherFile()
    {
        var bytes = new ScdTestBuilder().AddAdpcm(1, 22050, 36, TwoBlocks).Build();
        var a = ScdFile.Parse(bytes);
        var b = ScdFile.Parse(bytes);
        Assert.Throws<ArgumentException>(() => a.ReadAdpcm(b.Entries[0]));
    }

    [Theory]
    [InlineData(0x00)]
    [InlineData(0x01)]
    [InlineData(0x0B)]
    public void UnknownOrEmptyCodec_IsNotDecodable(int codec)
    {
        var file = ScdFile.Parse(new ScdTestBuilder().AddRaw(codec).Build());
        Assert.Equal(ScdCodec.None, file.Entries[0].Codec);
        Assert.Equal(codec, file.Entries[0].RawCodec);
        Assert.Throws<InvalidOperationException>(() => file.ReadAdpcm(file.Entries[0]));
    }

    [Fact]
    public void AdpcmEntryWithZeroDataSize_IsNotDecodable()
    {
        var file = ScdFile.Parse(new ScdTestBuilder().AddAdpcm(1, 22050, 36, TwoBlocks, dataSizeOverride: 0).Build());
        Assert.Equal(ScdCodec.None, file.Entries[0].Codec);
    }
}
