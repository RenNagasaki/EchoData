using System.Collections.Generic;

namespace EchoData.Dialogue;

internal sealed record IntermediateSheet(string Name, IReadOnlyList<int> Columns, bool Subrows);

// Columns linking an intermediate row (row id = full ENpcData value) to DefaultTalk rows: Echokraut's
// harvest, corrected against game data 2026-12-16 (Int32 and UInt32 columns occur).
internal static class IntermediateSheets
{
    public static IReadOnlyList<IntermediateSheet> All { get; } =
    [
        new("GilShop", [3, 4], false),
        new("Warp", [2, 3, 4], false),
        new("FateShop", [3, 4, 5, 6, 7, 8, 9, 10, 11], false),
        new("SpecialShop", [2043, 2044], false),
        new("TripleTriad", [20, 21, 22, 23, 24], false),
        new("PreHandler", [4, 5], false),
        new("SwitchTalkVariation", [3], true),
    ];
}
