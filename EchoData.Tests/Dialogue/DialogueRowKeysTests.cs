using EchoData.Dialogue;

namespace EchoData.Tests.Dialogue;

public class DialogueRowKeysTests
{
    [Fact]
    public void QuestSheetName_CountsFolderFromQuestBase()
    {
        Assert.Equal("quest/003/SubWil064_00389", DialogueRowKeys.QuestSheetName(0x10000 + 389, "SubWil064_00389"));
    }

    [Fact]
    public void CustomTalkSheetName_UsesEntryPartForFolder()
    {
        Assert.Equal("custom/003/CtsAbc_00327", DialogueRowKeys.CustomTalkSheetName(0x000B0000 + 327, "CtsAbc_00327"));
    }

    [Theory]
    [InlineData(0u, "000")]
    [InlineData(7u, "000")]
    [InlineData(99u, "000")]
    [InlineData(100u, "001")]
    [InlineData(1234u, "012")]
    public void Directory_IsEntryDividedByHundredWithThreeDigits(uint entry, string directory)
    {
        Assert.Equal($"quest/{directory}/X", DialogueRowKeys.QuestSheetName(0x10000 + entry, "X"));
        Assert.Equal($"custom/{directory}/X", DialogueRowKeys.CustomTalkSheetName(0x000B0000 + entry, "X"));
    }

    [Fact]
    public void ScriptRowKey_AppendsRow()
    {
        Assert.Equal("quest/003/SubWil064_00389/12", DialogueRowKeys.ScriptRowKey("quest/003/SubWil064_00389", 12));
    }

    [Fact]
    public void DefaultTalkRowKey_HasRowAndColumn()
    {
        Assert.Equal("DefaultTalk/390/2", DialogueRowKeys.DefaultTalkRowKey(390, 2));
    }

    [Fact]
    public void GuildleveAssignmentTalkRowKey_HasTalkRowAndIndex()
    {
        Assert.Equal("GuildleveAssignmentTalk/7/4", DialogueRowKeys.GuildleveAssignmentTalkRowKey(7, 4));
    }

    [Fact]
    public void Constants_MatchEchosyncLineCandidateSource()
    {
        Assert.Equal((ushort)0x0001, DialogueRowKeys.QuestHandlerType);
        Assert.Equal((ushort)0x0009, DialogueRowKeys.DefaultTalkHandlerType);
        Assert.Equal((ushort)0x000B, DialogueRowKeys.CustomTalkHandlerType);
        Assert.Equal("quest", DialogueRowKeys.QuestSheetRoot);
        Assert.Equal("custom", DialogueRowKeys.CustomTalkSheetRoot);
        Assert.Equal("DefaultTalk", DialogueRowKeys.DefaultTalkSheetName);
        Assert.Equal(0x10000u, DialogueRowKeys.QuestRowIdBase);
        Assert.Equal(0xFFFFu, DialogueRowKeys.EventEntryMask);
        Assert.Equal(100u, DialogueRowKeys.SheetDirectorySize);
        Assert.Equal(1, DialogueRowKeys.ScriptSheetTextColumn);
    }
}
