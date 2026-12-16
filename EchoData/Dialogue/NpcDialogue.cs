using System.Collections.Generic;

namespace EchoData.Dialogue;

/// <summary>Result of <see cref="INpcDialogueLookup.GetLines"/>.</summary>
public sealed class NpcDialogue
{
    /// <summary>Creates a result.</summary>
    /// <param name="npcFound">Whether the ENpcBase row exists.</param>
    /// <param name="lines">Lines with unique row keys.</param>
    /// <param name="unresolvedRefs">ENpcData values that led to no line source, distinct, in ENpcData order.</param>
    /// <param name="diagnostics">Data problems, distinct, each prefixed by its kind.</param>
    public NpcDialogue(bool npcFound, IReadOnlyList<DialogueLine> lines, IReadOnlyList<uint> unresolvedRefs, IReadOnlyList<string> diagnostics)
    {
        NpcFound = npcFound;
        Lines = lines;
        UnresolvedRefs = unresolvedRefs;
        Diagnostics = diagnostics;
    }

    /// <summary>True when the ENpcBase row exists and its sheet is usable.</summary>
    public bool NpcFound { get; }

    /// <summary>
    /// Raw lines, ordered by ENpcData column, then sheet row and column; row keys are unique. Callers
    /// evaluate the texts and drop lines that evaluate to empty.
    /// </summary>
    public IReadOnlyList<DialogueLine> Lines { get; }

    /// <summary>ENpcData values with no known handler, no matching row or a missing target sheet.</summary>
    public IReadOnlyList<uint> UnresolvedRefs { get; }

    /// <summary>
    /// Data problems for logging. Prefixes: "sheet:" (unusable sheet or language), "column:" (column out of
    /// range or neither UInt32 nor Int32), "link:" (ignored linked value).
    /// </summary>
    public IReadOnlyList<string> Diagnostics { get; }
}
