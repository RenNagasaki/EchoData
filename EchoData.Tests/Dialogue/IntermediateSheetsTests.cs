using EchoData.Dialogue;

namespace EchoData.Tests.Dialogue;

public class IntermediateSheetsTests
{
    [Fact]
    public void All_EqualsHarvestTableInOrder()
    {
        var expected = new (string Name, int[] Columns, bool Subrows)[]
        {
            ("GilShop", [3, 4], false),
            ("Warp", [2, 3, 4], false),
            ("FateShop", [3, 4, 5, 6, 7, 8, 9, 10, 11], false),
            ("SpecialShop", [2043, 2044], false),
            ("TripleTriad", [20, 21, 22, 23, 24], false),
            ("PreHandler", [4, 5], false),
            ("SwitchTalkVariation", [3], true),
        };

        var actual = IntermediateSheets.All.Select(s => (s.Name, s.Columns.ToArray(), s.Subrows)).ToArray();

        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Name, actual[i].Name);
            Assert.Equal(expected[i].Columns, actual[i].Item2);
            Assert.Equal(expected[i].Subrows, actual[i].Subrows);
        }
    }
}
