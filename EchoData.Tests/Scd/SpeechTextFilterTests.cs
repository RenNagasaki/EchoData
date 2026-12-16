using EchoData.Scd;

namespace EchoData.Tests.Scd;

/// <summary>Cases ported from Echokraut commit 5f876ee (VoiceSampleExtractorTests).</summary>
public class SpeechTextFilterTests
{
    [Theory]
    [InlineData("...")]
    [InlineData("!?")]
    [InlineData("……")]
    [InlineData("。。。")]
    [InlineData("?!?!")]
    public void RejectsPurePunctuation(string text)
    {
        Assert.False(SpeechTextFilter.IsSpeech(text, "EN"));
        Assert.False(SpeechTextFilter.IsSpeech(text, "JA"));
    }

    [Theory]
    [InlineData("Hahaha!")]
    [InlineData("Wahaha")]
    [InlineData("Heeheehee")]
    [InlineData("Noooo")]
    [InlineData("Aaaah!")]
    [InlineData("haha")]
    public void RejectsRepeatedCharOrSyllableNoises(string text) =>
        Assert.False(SpeechTextFilter.IsSpeech(text, "EN"));

    [Theory]
    [InlineData("*sigh*")]
    [InlineData("[laughter]")]
    [InlineData("(He sighs deeply and looks away)")]
    public void RejectsBracketedSoundDescription(string text) =>
        Assert.False(SpeechTextFilter.IsSpeech(text, "EN"));

    [Theory]
    [InlineData("Ha ha ha ha")]
    [InlineData("Ho ho ho!")]
    [InlineData("He he he")]
    public void RejectsSpacedOutLaughs(string text) =>
        Assert.False(SpeechTextFilter.IsSpeech(text, "EN"));

    [Theory]
    [InlineData("Hmph.")]
    [InlineData("Yes.")]
    [InlineData("I see.")]
    [InlineData("I trust you.")]
    public void RejectsShortLines_EN(string text) =>
        Assert.False(SpeechTextFilter.IsSpeech(text, "EN"));

    [Theory]
    [InlineData("Thank you for coming.")]
    [InlineData("She speaks so softly, yet carries great resolve.")]
    [InlineData("Ha, that was unexpected.")]
    [InlineData("I see eels in the water.")]
    public void AcceptsRealLines_EN(string text) =>
        Assert.True(SpeechTextFilter.IsSpeech(text, "EN"));

    [Theory]
    [InlineData("Ich verstehe.", false)]
    [InlineData("Ich verstehe das.", true)]
    [InlineData("Das ist eine gute Idee.", true)]
    public void GermanWordThreshold(string text, bool expected) =>
        Assert.Equal(expected, SpeechTextFilter.IsSpeech(text, "de"));

    [Theory]
    [InlineData("Je comprends cela.", false)]
    [InlineData("Je comprends très bien.", true)]
    public void FrenchWordThreshold(string text, bool expected) =>
        Assert.Equal(expected, SpeechTextFilter.IsSpeech(text, "FR"));

    [Theory]
    [InlineData("あいうえお", false)]
    [InlineData("あいうえおかき", false)]
    [InlineData("あいうえおかきく", true)]
    [InlineData("これは普通の会話の文章です。", true)]
    public void JapaneseCharThreshold(string text, bool expected)
    {
        Assert.Equal(expected, SpeechTextFilter.IsSpeech(text, "JA"));
        Assert.Equal(expected, SpeechTextFilter.IsSpeech(text, "jp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void RejectsBlank(string? text) =>
        Assert.False(SpeechTextFilter.IsSpeech(text, "EN"));

    [Fact]
    public void UnknownOrMissingLanguage_UsesEnglishThreshold()
    {
        Assert.False(SpeechTextFilter.IsSpeech("I trust you.", null));
        Assert.True(SpeechTextFilter.IsSpeech("Thank you for coming.", "xx"));
    }
}
