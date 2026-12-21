using EchoData.Dialogue;

namespace EchoData.Tests.Dialogue.Text;

public class DialogueTextTests
{
    private static readonly PlayerName Alisa = PlayerName.FromFull("Alisa Rhyne");

    [Theory]
    [InlineData("Well met, Alisa Rhyne!", "Well met, <pc>!")]
    [InlineData("Ah, Rhyne. And Alisa.", "Ah, <pc>. And <pc>.")]
    [InlineData("Alisa Rhyne, Alisa and Rhyne", "<pc>, <pc> and <pc>")]
    [InlineData("Alisa\nRhyne", "AlisaRhyne")]
    [InlineData("Alisas book", "Alisas book")]
    [InlineData("Rhyne2 is here", "Rhyne2 is here")]
    [InlineData("MyAlisa", "MyAlisa")]
    [InlineData("(Alisa)", "(<pc>)")]
    [InlineData("Alisa_", "<pc>_")]
    [InlineData("Alisa Rhyne\u3055\u3093\u3001\u3088\u3046\u3053\u305D\u3002Rhyne\u69D8", "<pc>\u3055\u3093\u3001\u3088\u3046\u3053\u305D\u3002<pc>\u69D8")]
    [InlineData("  The Adven\u00ADturers'\r\n Guild \t awaits\u00AD   you.  ", "The Adventurers' Guild awaits you.")]
    [InlineData(" \r\n\u00AD ", "")]
    [InlineData("nicht ver-\rnachlaessigen", "nicht vernachlaessigen")]
    [InlineData("Die Un-\rpuenktlichkeit", "Die Unpuenktlichkeit")]
    [InlineData("Sil'dih-\r\nRuinen", "Sil'dih-Ruinen")]
    [InlineData("Ende -", "Ende -")]
    [InlineData("Ende-\r", "Ende")]
    [InlineData("ist?\rEinfach", "ist?Einfach")]
    public void Normalize_MatchesEchosyncLineIdentity(string text, string expected)
    {
        Assert.Equal(expected, DialogueText.Normalize(text, Alisa));
    }

    [Fact]
    public void Normalize_NameWithoutLastName_ReplacesOnlyFirstName()
    {
        Assert.Equal("Hello, <pc>. Hello Rhyne.", DialogueText.Normalize("Hello, Alisa. Hello Rhyne.", PlayerName.FromFull("Alisa")));
    }

    [Fact]
    public void Collapse_NonBreakingSpaceJoinsWhitespaceRun()
    {
        Assert.Equal("a b", DialogueText.Collapse("a\u00A0 b"));
    }

    [Fact]
    public void FromFull_TrimsPartsAndKeepsFullAsGiven()
    {
        Assert.Equal(new PlayerName("  Alisa   Rhyne ", "Alisa", "Rhyne"), PlayerName.FromFull("  Alisa   Rhyne "));
    }

    [Fact]
    public void FromFull_WithoutSpace_HasEmptyLastName()
    {
        Assert.Equal(new PlayerName(" Alisa ", "Alisa", ""), PlayerName.FromFull(" Alisa "));
    }
}
