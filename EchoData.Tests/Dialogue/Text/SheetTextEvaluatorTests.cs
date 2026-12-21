using EchoData.Dialogue;
using Lumina.Text;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace EchoData.Tests.Dialogue.Text;

public class SheetTextEvaluatorTests
{
    private static SheetTextForms Evaluate(string macroString) =>
        SheetTextEvaluator.Evaluate(ReadOnlySeString.FromMacroString(macroString));

    private static SheetTextForms Evaluate(SeStringBuilder builder) =>
        SheetTextEvaluator.Evaluate(builder.ToReadOnlySeString());

    private static SeStringBuilder EmptyMacro(SeStringBuilder builder, MacroCode code) =>
        builder.BeginMacro(code).EndMacro();

    [Theory]
    [InlineData("mit <if(gnum4,Heldin,Helden)>.", "mit Heldin.", "mit Helden.")]
    [InlineData("a<if([gnum4==0],il,elle)>b", "aelleb", "ailb")]
    [InlineData("a<if([gnum4!=0],x,y)>b", "axb", "ayb")]
    [InlineData("<if(gnum4,<if(gnum4,x,y)>,z)>", "x", "z")]
    [InlineData("<if(gnum4,her,him)> and <if(gnum4,her,his)>", "her and her", "him and his")]
    [InlineData("a<if(gnum4,x)>b", "axb", "ab")]
    public void GenderConditions_PickBranchPerGender(string text, string female, string male)
    {
        Assert.Equal(new SheetTextForms(female, male, null), Evaluate(text));
    }

    [Fact]
    public void If_IntegerBranch_RendersDecimal()
    {
        var builder = new SeStringBuilder().Append("n=").BeginMacro(MacroCode.If);
        builder.BeginUnaryExpression(Lumina.Text.Expressions.ExpressionType.GlobalNumber).AppendUIntExpression(4).EndExpression();
        builder.AppendIntExpression(12).AppendIntExpression(345).EndMacro();

        Assert.Equal(new SheetTextForms("n=12", "n=345", null), Evaluate(builder));
    }

    [Fact]
    public void IfPcGender_SecondExpressionIsMaleThirdIsFemale()
    {
        var builder = new SeStringBuilder().Append("Hello ").BeginMacro(MacroCode.IfPcGender);
        builder.BeginUnaryExpression(Lumina.Text.Expressions.ExpressionType.ObjectParameter).AppendUIntExpression(1).EndExpression();
        builder.BeginStringExpression().Append("sir").EndExpression();
        builder.BeginStringExpression().Append("madam").EndExpression();
        builder.EndMacro().Append("!");

        Assert.Equal(new SheetTextForms("Hello madam!", "Hello sir!", null), Evaluate(builder));
    }

    [Fact]
    public void IfPcGender_IntegerAndMissingBranch()
    {
        var builder = new SeStringBuilder().Append("x").BeginMacro(MacroCode.IfPcGender);
        builder.BeginUnaryExpression(Lumina.Text.Expressions.ExpressionType.ObjectParameter).AppendUIntExpression(1).EndExpression();
        builder.AppendIntExpression(7);
        builder.EndMacro().Append("y");

        Assert.Equal(new SheetTextForms("xy", "x7y", null), Evaluate(builder));
    }

    [Theory]
    [InlineData("Hi <string(gstr1)>!")]
    [InlineData("Hi <split(<string(gstr1)>, ,1)>!")]
    [InlineData("Hi <split(<string(gstr1)>, ,2)>!")]
    [InlineData("Hi <split(<string(gstr1)>, ,3)>!")]
    public void PlayerNameMacros_BecomePlaceholder(string text)
    {
        Assert.Equal(new SheetTextForms("Hi <pc>!", "Hi <pc>!", null), Evaluate(text));
    }

    [Fact]
    public void PcName_BecomesPlaceholder()
    {
        var builder = new SeStringBuilder().Append("Hi ").BeginMacro(MacroCode.PcName);
        builder.BeginUnaryExpression(Lumina.Text.Expressions.ExpressionType.ObjectParameter).AppendUIntExpression(1).EndExpression();
        builder.EndMacro().Append("!");

        Assert.Equal(new SheetTextForms("Hi <pc>!", "Hi <pc>!", null), Evaluate(builder));
    }

    [Fact]
    public void Split_OfOtherString_IsUnsupported()
    {
        Assert.Equal(new SheetTextForms(null, null, "Split"), Evaluate("Hi <split(<string(gstr2)>, ,1)>!"));
    }

    [Fact]
    public void SpacingAndHyphenMacros_AreDropped()
    {
        var builder = new SeStringBuilder().Append("a");
        EmptyMacro(builder, MacroCode.NonBreakingSpace).Append("...");
        EmptyMacro(builder, MacroCode.Hyphen).Append("b");
        EmptyMacro(builder, MacroCode.SoftHyphen).Append("c");

        Assert.Equal(new SheetTextForms("a...bc", "a...bc", null), Evaluate(builder));
    }

    [Fact]
    public void Ruby_KeepsBaseTextOnly()
    {
        var builder = new SeStringBuilder().Append("\u4eca\u65e5\u306f").BeginMacro(MacroCode.Ruby);
        builder.BeginStringExpression().Append("\u5149").EndExpression();
        builder.BeginStringExpression().Append("\u3072\u304b\u308a").EndExpression();
        builder.EndMacro().Append("\u3002");

        Assert.Equal(new SheetTextForms("\u4eca\u65e5\u306f\u5149\u3002", "\u4eca\u65e5\u306f\u5149\u3002", null), Evaluate(builder));
    }

    [Fact]
    public void FormattingMacros_Vanish()
    {
        var builder = new SeStringBuilder().Append("a ");
        builder.BeginMacro(MacroCode.Color).AppendUIntExpression(0xFF0000FF).EndMacro();
        builder.BeginMacro(MacroCode.EdgeColorType).AppendUIntExpression(60).EndMacro();
        builder.Append("red");
        builder.BeginMacro(MacroCode.EdgeColorType).AppendUIntExpression(0).EndMacro();
        builder.BeginMacro(MacroCode.Color).AppendNullaryExpression(Lumina.Text.Expressions.ExpressionType.StackColor).EndMacro();
        builder.BeginMacro(MacroCode.Italic).AppendUIntExpression(1).EndMacro();
        builder.Append(" word");
        builder.BeginMacro(MacroCode.Wait).AppendUIntExpression(1).EndMacro();

        Assert.Equal(new SheetTextForms("a red word", "a red word", null), Evaluate(builder));
    }

    [Fact]
    public void NewLine_CollapsesAway()
    {
        var builder = new SeStringBuilder().Append("one ");
        EmptyMacro(builder, MacroCode.NewLine).Append("two");
        EmptyMacro(builder, MacroCode.NewLine).Append("three");

        Assert.Equal(new SheetTextForms("one twothree", "one twothree", null), Evaluate(builder));
    }

    [Theory]
    [InlineData("a<if([gnum11<12],a,b)>b", "If")]
    [InlineData("a<switch(gnum71,a,b)>b", "Switch")]
    [InlineData("a<string(gstr55)>b", "String")]
    [InlineData("<if(gnum4,<switch(gnum71,a,b)>,z)>", "Switch")]
    [InlineData("<if(gnum4,z,<switch(gnum71,a,b)>)>", "Switch")]
    public void OtherStateDependentMacros_AreUnsupported(string text, string reason)
    {
        Assert.Equal(new SheetTextForms(null, null, reason), Evaluate(text));
    }

    [Fact]
    public void DeNoun_IsUnsupported()
    {
        var builder = new SeStringBuilder().Append("den ").BeginMacro(MacroCode.DeNoun);
        builder.BeginStringExpression().Append("Item").EndExpression();
        builder.AppendIntExpression(1).AppendIntExpression(5530).AppendIntExpression(1).AppendIntExpression(4);
        builder.EndMacro();

        Assert.Equal(new SheetTextForms(null, null, "DeNoun"), Evaluate(builder));
    }
}
