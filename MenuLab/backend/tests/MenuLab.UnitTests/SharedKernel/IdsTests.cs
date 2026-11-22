using MenuLab.SharedKernel;

namespace MenuLab.UnitTests.SharedKernel;

public class IdsTests
{
    [Fact]
    public void New_ids_are_version_7()
    {
        Assert.Equal(7, Ids.New().Version);
    }

    [Fact]
    public void Ids_created_later_sort_after_earlier_ones()
    {
        var start = DateTimeOffset.UtcNow;
        var ids = Enumerable.Range(0, 100).Select(i => Ids.New(start.AddMilliseconds(i))).ToList();

        var sorted = ids.OrderBy(id => id.ToString("N"), StringComparer.Ordinal).ToList();

        Assert.Equal(ids, sorted);
    }

    [Fact]
    public void Ids_are_unique()
    {
        var ids = Enumerable.Range(0, 10_000).Select(_ => Ids.New()).ToHashSet();
        Assert.Equal(10_000, ids.Count);
    }
}
