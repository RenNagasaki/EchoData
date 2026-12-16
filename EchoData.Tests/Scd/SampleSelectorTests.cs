using EchoData.Scd;

namespace EchoData.Tests.Scd;

public class SampleSelectorTests
{
    private static readonly double[] Lengths = { 9, 3, 7, 12, 5, 4, 15, 6 };

    [Fact]
    public void PicksShortestAndLongest_ForTwo()
    {
        var r = SampleSelector.PickDiverse(Lengths, 2, x => x);
        Assert.Equal(new double[] { 3, 15 }, r);
    }

    [Fact]
    public void SpreadsEvenly_ForThree()
    {
        // sorted: 3 4 5 6 7 9 12 15 → indices 0, round(3.5)=4, 7
        var r = SampleSelector.PickDiverse(Lengths, 3, x => x);
        Assert.Equal(new double[] { 3, 7, 15 }, r);
    }

    [Fact]
    public void One_ReturnsMedian()
    {
        Assert.Equal(new double[] { 7 }, SampleSelector.PickDiverse(Lengths, 1, x => x));
    }

    [Fact]
    public void FewerClipsThanN_ReturnsAllSorted()
    {
        Assert.Equal(new double[] { 2, 8 }, SampleSelector.PickDiverse(new double[] { 8, 2 }, 3, x => x));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveN_ReturnsEmpty(int n) =>
        Assert.Empty(SampleSelector.PickDiverse(Lengths, n, x => x));

    [Fact]
    public void Empty_ReturnsEmpty() =>
        Assert.Empty(SampleSelector.PickDiverse(Array.Empty<double>(), 3, x => x));

    [Fact]
    public void Deterministic()
    {
        Assert.Equal(SampleSelector.PickDiverse(Lengths, 3, x => x), SampleSelector.PickDiverse(Lengths, 3, x => x));
    }
}
