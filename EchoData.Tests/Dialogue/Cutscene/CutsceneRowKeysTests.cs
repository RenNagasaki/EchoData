using EchoData.Dialogue;

namespace EchoData.Tests.Dialogue.Cutscene;

public class CutsceneRowKeysTests
{
    [Theory]
    [InlineData("TEXT_KINGBA401_04836_RAHOLLJA_000_000", "RAHOLLJA")]
    [InlineData("TEXT_VOICEMAN_05400_000010_ALPHINAUD", "ALPHINAUD")]
    [InlineData("TEXT_KINGRA101_04960_000180_METEM_000_117", "METEM")]
    [InlineData("TEXT_VOICEMAN_06101_000040_ENDSINGER_NONE_VOICE", "ENDSINGER")]
    [InlineData("TEXT_MANWIL005_00550_000030_THANCRED", "THANCRED")]
    [InlineData("TEXT_X_1__Bob_", "Bob")]
    [InlineData("TEXT_X_1_NONE_VOICE", null)]
    [InlineData("TEXT_VOICEMAN_05400_003330_SYSTEM_NONE_VOICE", null)]
    [InlineData("TEXT_CLSALC001_00190_SYS_022", null)]
    [InlineData("TEXT_CLSPGL020_00533_SYSTEM_000_50", null)]
    [InlineData("TEXT_JOBDRK580_02063_QIB_001_SIDURGU_BATTLETALK_02", null)]
    [InlineData("TEXT_X_1_000_001", null)]
    [InlineData("TEXT_X_1_system", "system")]
    [InlineData("TEXT_X_1", null)]
    [InlineData("", null)]
    public void KeySpeaker_IsTheOnlyNonDigitTokenAfterTheThird(string sheetKey, string? speaker)
    {
        Assert.Equal(speaker, CutsceneRowKeys.KeySpeaker(sheetKey));
    }
}
