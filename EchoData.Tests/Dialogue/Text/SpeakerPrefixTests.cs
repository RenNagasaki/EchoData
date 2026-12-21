using EchoData.Dialogue;
using Lumina.Text;
using Lumina.Text.Expressions;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace EchoData.Tests.Dialogue.Text;

public class SpeakerPrefixTests
{
    private static SheetTextForms Evaluate(string macroString) =>
        SheetTextEvaluator.Evaluate(ReadOnlySeString.FromMacroString(macroString));

    [Theory]
    [InlineData("(-A-)text")]
    [InlineData("(-A-) text")]
    [InlineData("  (-A-)text ")]
    [InlineData("(- A -)text")]
    public void LeadingPrefix_IsSplitOffAsSpeaker(string text)
    {
        Assert.Equal(new SheetTextForms("text", "text", null, "A", "A"), Evaluate(text));
    }

    [Fact]
    public void PlayerNameInPrefix_BecomesPlaceholderSpeaker()
    {
        Assert.Equal(new SheetTextForms("Hi", "Hi", null, "<pc>", "<pc>"), Evaluate("(-<string(gstr1)>-)Hi"));
    }

    [Fact]
    public void GenderedPrefix_GivesOneSpeakerPerGender()
    {
        Assert.Equal(
            new SheetTextForms("Hi mit Heldin", "Hi mit Held", null, "Heldin", "Held"),
            Evaluate("(-<if(gnum4,Heldin,Held)>-)Hi mit <if(gnum4,Heldin,Held)>"));
    }

    [Fact]
    public void PrefixEmptyForMale_GivesFemaleSpeakerOnly()
    {
        Assert.Equal(new SheetTextForms("Hi", "Hi", null, "Heldin", null), Evaluate("(-<if(gnum4,Heldin,)>-)Hi"));
    }

    [Fact]
    public void PrefixClosedInALaterTextPayload_KeepsTheMacrosBetween()
    {
        Assert.Equal(
            new SheetTextForms("Rest f", "Rest m", null, "A<pc>B", "A<pc>B"),
            Evaluate("(-A<string(gstr1)>B-)Rest <if(gnum4,f,m)>"));
    }

    [Fact]
    public void EmptyPrefix_GivesNoSpeaker()
    {
        Assert.Equal(new SheetTextForms("Hi", "Hi", null), Evaluate("(--)Hi"));
    }

    [Fact]
    public void PrefixWithoutRest_LeavesBothFormsEmpty()
    {
        Assert.Equal(new SheetTextForms("", "", null, "A", "A"), Evaluate("(-A-)"));
    }

    [Fact]
    public void PrefixEndsAtTheFirstClose()
    {
        Assert.Equal(new SheetTextForms("x-)y", "x-)y", null, "A", "A"), Evaluate("(-A-)x-)y"));
    }

    [Fact]
    public void UnclosedPrefix_StaysInTheText()
    {
        Assert.Equal(new SheetTextForms("(-Alles gut", "(-Alles gut", null, PrefixUnclosed: true), Evaluate("(-Alles gut"));
    }

    [Fact]
    public void UnclosedPrefixWithUnsupportedMacro_IsUnsupported()
    {
        Assert.Equal(new SheetTextForms(null, null, "Switch", PrefixUnclosed: true), Evaluate("(-A <switch(gnum71,a,b)>"));
    }

    [Fact]
    public void UnsupportedMacroOnlyInPrefix_KeepsTheTextWithoutSpeaker()
    {
        Assert.Equal(
            new SheetTextForms("Hi", "Hi", null, PrefixUnsupportedReason: "Switch"),
            Evaluate("(-A <switch(gnum71,a,b)>-)Hi"));
    }

    [Fact]
    public void UnsupportedMacroInRest_MakesTheRowUnsupported()
    {
        Assert.Equal(new SheetTextForms(null, null, "Switch"), Evaluate("(-A-)Hi <switch(gnum71,a,b)>"));
    }

    [Theory]
    [InlineData("Hi (-A-) there", "Hi (-A-) there")]
    [InlineData("<if(gnum4,a,b)>(-A-)x", "a(-A-)x")]
    public void PrefixNotAtTheStartOfTheFirstTextPayload_IsNotDetected(string text, string female)
    {
        Assert.Equal(female, Evaluate(text).Female);
        Assert.Null(Evaluate(text).FemaleSpeaker);
    }

    [Fact]
    public void PrefixProducedByAMacro_IsNotDetected()
    {
        var builder = new SeStringBuilder().BeginMacro(MacroCode.If);
        builder.BeginUnaryExpression(ExpressionType.GlobalNumber).AppendUIntExpression(4).EndExpression();
        builder.BeginStringExpression().Append("(-A-)x").EndExpression();
        builder.BeginStringExpression().Append("(-B-)y").EndExpression();
        builder.EndMacro();

        Assert.Equal(new SheetTextForms("(-A-)x", "(-B-)y", null), SheetTextEvaluator.Evaluate(builder.ToReadOnlySeString()));
    }
}
