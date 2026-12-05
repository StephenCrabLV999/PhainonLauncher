using System;
using System.Linq;

namespace Phainon
{
    internal static class SettingsGroups222
    {
        internal sealed record Group(string Key, string Title, string Icon, string[] Items);
        internal static readonly Group[] All = {
            new("appearance", "主题设置", "\uE790", new[] { "theme", "text", "home", "wallpaper", "icon", "motion" }),
            new("games", "游戏与启动", "\uE7FC", new[] { "paths", "launch", "keys" }),
            new("system", "系统与性能", "\uE9D9", new[] { "language", "performance" }),
            new("data", "数据管理", "\uE8F1", new[] { "storage" }),
            new("updates", "软件更新", "\uE895", new[] { "updates" }),
            new("about", "关于与帮助", "\uE946", new[] { "version" })
        };
        internal static Group For(string key) => All.Single(group => group.Items.Contains(key));
    }
}
