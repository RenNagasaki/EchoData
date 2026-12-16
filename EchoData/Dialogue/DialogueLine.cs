using Lumina.Text.ReadOnly;

namespace EchoData.Dialogue;

/// <summary>One candidate line of an NPC.</summary>
/// <param name="RowKey">Language-independent key, see <see cref="DialogueRowKeys"/>.</param>
/// <param name="Text">Raw text with unevaluated macros (player name, gender).</param>
/// <param name="SourceRef">The ENpcData value the line was reached from.</param>
public sealed record DialogueLine(string RowKey, ReadOnlySeString Text, uint SourceRef);
