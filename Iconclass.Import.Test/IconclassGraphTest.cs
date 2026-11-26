using Iconclass.Core.Data;
using System.Collections.Generic;
using System.Linq;

namespace Iconclass.Import.Test;

public sealed class IconclassGraphTest
{
    // expected canonical parents, verified against iconclass.org
    [Theory]
    [InlineData("11HH", new[] { "11", "11H" }, "11")]
    [InlineData("25FF", new[] { "25", "25F" }, "25")]
    [InlineData("11DD31", new[] { "11D31", "11DD3" }, "11DD3")]
    [InlineData("31AA25", new[] { "31A25", "31AA2" }, "31AA2")]
    [InlineData("25FF23(LION)", new[] { "25F23(LION)", "25FF23(...)" },
        "25FF23(...)")]
    [InlineData("25GG3(...)", new[] { "25G3(...)", "25G3(PEAR-TREE)",
        "25G3(PLUM-TREE)", "25GG3" }, "25GG3")]
    [InlineData("71H7", new[] { "71H" }, "71H")]
    public void SelectPrimaryParent_Ok(string child, string[] parents,
        string expected)
    {
        Assert.Equal(expected,
            IconclassGraph.SelectPrimaryParent(child, parents));
    }

    [Fact]
    public void ComputeDepths_Chain_Ok()
    {
        Dictionary<int, int?> parents = new()
        {
            [1] = null,
            [2] = 1,
            [3] = 2,
            [4] = 1
        };
        Dictionary<int, short> depths = IconclassGraph.ComputeDepths(
            parents, parents.Keys);
        Assert.Equal(1, depths[1]);
        Assert.Equal(2, depths[2]);
        Assert.Equal(3, depths[3]);
        Assert.Equal(2, depths[4]);
    }

    [Fact]
    public void ComputeClosure_Dag_ShortestDistances()
    {
        // 1 → 2 → 3 → 4, and 1 → 4 (secondary)
        IcoEdge[] edges =
        [
            new(1, 2, 1, true),
            new(2, 3, 1, true),
            new(3, 4, 1, true),
            new(1, 4, 2, false)
        ];
        List<IcoClosureRow> rows = IconclassGraph.ComputeClosure(
            [1, 2, 3, 4], edges);

        Assert.Equal(4 + 3 + 2 + 1, rows.Count);
        Assert.Equal(1, rows.Single(r => r.AncestorId == 1 &&
            r.DescendantId == 4).Distance);
        Assert.Equal(0, rows.Single(r => r.AncestorId == 3 &&
            r.DescendantId == 3).Distance);
        Assert.Equal(2, rows.Single(r => r.AncestorId == 2 &&
            r.DescendantId == 4).Distance);
    }
}
