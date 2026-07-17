using WorkLogger.Models.Redmine;   // TicketNode の実際の namespace に合わせて
using WorkLogger.Services;          // TicketHierarchy の namespace に合わせて
using Xunit;

namespace WorkLogger.Tests.Services;

public class TicketHierarchyTests
{
    // 根1 ─ 子2（うち1つが孫を持つ）という最小ツリー
    private static TicketHierarchy BuildSample() => new(new[]
    {
        new TicketNode(1, "根",   null),
        new TicketNode(2, "子A",  1),
        new TicketNode(3, "子B",  1),
        new TicketNode(4, "孫A1", 2),
    });

    [Fact]
    public void GetRoots_ParentIdがnullのノードだけ返す()
    {
        var sut = BuildSample();

        var roots = sut.GetRoots().ToList();

        Assert.Single(roots);
        Assert.Equal(1, roots[0].Id);
    }

    [Fact]
    public void GetChildren_直下の子だけ返す_孫は含めない()
    {
        var sut = BuildSample();

        var children = sut.GetChildren(1).Select(n => n.Id).OrderBy(x => x).ToList();

        Assert.Equal(new[] { 2, 3 }, children);
    }

    [Fact]
    public void HasChildren_子ありはtrue_リーフはfalse()
    {
        var sut = BuildSample();

        Assert.True(sut.HasChildren(1));   // 根
        Assert.True(sut.HasChildren(2));   // 子A（孫あり）
        Assert.False(sut.HasChildren(3));  // 子B（リーフ）
        Assert.False(sut.HasChildren(4));  // 孫A1（リーフ）
    }

    [Fact]
    public void 空入力_GetRootsは空_例外を投げない()
    {
        var sut = new TicketHierarchy(Array.Empty<TicketNode>());

        Assert.Empty(sut.GetRoots());
        Assert.False(sut.HasChildren(999));
    }
}