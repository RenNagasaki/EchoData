namespace EchoData.Dialogue;

/// <summary>Row key and script sheet name formats shared with the plugins.</summary>
public static class DialogueRowKeys
{
    /// <summary>ENpcData handler type of quests (value = Quest row id).</summary>
    public const ushort QuestHandlerType = 0x0001;

    /// <summary>ENpcData handler type of guildleve assignments (value = GuildleveAssignment row id).</summary>
    public const ushort GuildleveAssignmentHandlerType = 0x0006;

    /// <summary>ENpcData handler type of DefaultTalk (row id = the full value).</summary>
    public const ushort DefaultTalkHandlerType = 0x0009;

    /// <summary>ENpcData handler type of CustomTalk (value = CustomTalk row id).</summary>
    public const ushort CustomTalkHandlerType = 0x000B;

    /// <summary>Root folder of quest script sheets.</summary>
    public const string QuestSheetRoot = "quest";

    /// <summary>Root folder of CustomTalk script sheets.</summary>
    public const string CustomTalkSheetRoot = "custom";

    /// <summary>Sheet name of DefaultTalk.</summary>
    public const string DefaultTalkSheetName = "DefaultTalk";

    /// <summary>Sheet name of GuildleveAssignmentTalk.</summary>
    public const string GuildleveAssignmentTalkSheetName = "GuildleveAssignmentTalk";

    /// <summary>First Quest row id; the script folder counts from here.</summary>
    public const uint QuestRowIdBase = 0x10000;

    /// <summary>Mask for the entry part of a handler value.</summary>
    public const uint EventEntryMask = 0xFFFF;

    /// <summary>Entries per script sheet folder.</summary>
    public const uint SheetDirectorySize = 100;

    /// <summary>Text column of script sheets (column 0 is the text key).</summary>
    public const int ScriptSheetTextColumn = 1;

    /// <summary><c>quest/&lt;NNN&gt;/&lt;questId&gt;</c> with NNN = (row - base) / 100.</summary>
    /// <param name="questRowId">Quest row id (ENpcData value).</param>
    /// <param name="questId">Quest.Id text.</param>
    public static string QuestSheetName(uint questRowId, string questId) =>
        $"{QuestSheetRoot}/{Directory(questRowId - QuestRowIdBase)}/{questId}";

    /// <summary><c>custom/&lt;NNN&gt;/&lt;name&gt;</c> with NNN = (row &amp; 0xFFFF) / 100.</summary>
    /// <param name="customTalkRowId">CustomTalk row id (ENpcData value).</param>
    /// <param name="name">CustomTalk.Name text.</param>
    public static string CustomTalkSheetName(uint customTalkRowId, string name) =>
        $"{CustomTalkSheetRoot}/{Directory(customTalkRowId & EventEntryMask)}/{name}";

    /// <summary><c>&lt;sheet&gt;/&lt;row&gt;</c> for a script sheet row.</summary>
    /// <param name="sheetName">Script sheet name.</param>
    /// <param name="row">Row id in that sheet.</param>
    public static string ScriptRowKey(string sheetName, uint row) => $"{sheetName}/{row}";

    /// <summary><c>DefaultTalk/&lt;row&gt;/&lt;column&gt;</c>; every Text column is its own Talk box.</summary>
    /// <param name="row">DefaultTalk row id.</param>
    /// <param name="column">Index into DefaultTalk.Text.</param>
    public static string DefaultTalkRowKey(uint row, int column) => $"{DefaultTalkSheetName}/{row}/{column}";

    /// <summary><c>GuildleveAssignmentTalk/&lt;row&gt;/&lt;index&gt;</c>; every Talk entry is its own Talk box.</summary>
    /// <param name="row">GuildleveAssignmentTalk row id (GuildleveAssignment.AssignmentTalk, not the ENpcData value).</param>
    /// <param name="index">Index into GuildleveAssignmentTalk.Talk.</param>
    public static string GuildleveAssignmentTalkRowKey(uint row, int index) =>
        $"{GuildleveAssignmentTalkSheetName}/{row}/{index}";

    private static string Directory(uint entry) => (entry / SheetDirectorySize).ToString("D3");
}
