using System.Linq;

namespace Phainon
{
    internal sealed record NavigationPage(int Id, string Name, string Glyph);

    internal static class NavigationPages
    {
        internal static readonly NavigationPage[] All =
        {
            new(0, "启动器", "\uE80F"), new(1, "插件", "\uEA86"),
            new(2, "抽卡分析", "\uE9D9"), new(3, "游玩时长", "\uE823"),
            new(4, "工具箱", "\uEC7A"), new(5, "设置", "\uE713")
        };

        internal static NavigationPage[] ForMode(bool minimal) =>
            All.Where(page => !minimal || page.Id < 2 || page.Id == 5).ToArray();
    }
}
