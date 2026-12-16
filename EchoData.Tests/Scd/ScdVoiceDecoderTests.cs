using EchoData.Scd;
using EchoData.Tests.Support;

namespace EchoData.Tests.Scd;

public class ScdVoiceDecoderTests
{
    [Fact]
    public void AdpcmEntry_DecodesToMono24k_WithDurationPreserved()
    {
        var original = AdpcmTestEncoder.Sine(22050, 300, 1.0);
        var blocks = AdpcmTestEncoder.EncodeMono(original, 512);
        var bytes = new ScdTestBuilder().AddAdpcm(1, 22050, 512, blocks).Build();

        var result = ScdVoiceDecoder.DecodeFirstVoice(bytes);

        Assert.True(result.Success, result.Error);
        Assert.Equal(0, result.SkippedEntries);
        var voice = result.Voice!;
        Assert.Equal(1, voice.Channels);
        Assert.Equal(24000, voice.SampleRate);
        Assert.InRange(voice.Seconds, 1.0, 1.05);   // padded to full blocks
    }

    [Fact]
    public void CustomTargetRate_IsHonoured()
    {
        var blocks = AdpcmTestEncoder.EncodeMono(AdpcmTestEncoder.Sine(22050, 300, 0.2), 256);
        var result = ScdVoiceDecoder.DecodeFirstVoice(new ScdTestBuilder().AddAdpcm(1, 22050, 256, blocks).Build(), 16000);
        Assert.Equal(16000, result.Voice!.SampleRate);
    }

    [Fact]
    public void FirstAdpcmEntryWins_OthersAreCountedOnlyBeforeIt()
    {
        var blocks = AdpcmTestEncoder.EncodeMono(AdpcmTestEncoder.Sine(22050, 300, 0.1), 256);
        var bytes = new ScdTestBuilder().AddRaw(0).AddOgg().AddAdpcm(1, 22050, 256, blocks).AddOgg().Build();

        var result = ScdVoiceDecoder.DecodeFirstVoice(bytes);

        Assert.True(result.Success);
        Assert.Equal(2, result.SkippedEntries);
    }

    [Fact]
    public void MalformedScd_ReturnsError_InsteadOfThrowing()
    {
        var result = ScdVoiceDecoder.DecodeFirstVoice(new byte[64]);
        Assert.False(result.Success);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void InvalidAdpcmFormat_ReturnsError()
    {
        // blockAlign 7 is too small for a mono MS-ADPCM block.
        var bytes = new ScdTestBuilder().AddAdpcm(1, 22050, 7, new byte[14]).Build();
        var result = ScdVoiceDecoder.DecodeFirstVoice(bytes);
        Assert.False(result.Success);
        Assert.NotNull(result.Error);
    }
}
