using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Phainon
{
    internal static class L10n
    {
        private static Dictionary<string, string> words = new();
        private static List<(Regex Pattern, string Value)> templates = new();
        private static readonly string systemLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        internal static string Preference { get; private set; } = "system";
        internal static string Language { get; private set; } = "zh-CN";
        internal static bool Chinese => Language == "zh-CN";
        internal static string FileKey => Language == "en-US" ? "english" : Language == "ja-JP" ? "japanese" : Language == "ko-KR" ? "korean" : "chinese";
        internal static string[] Codes => new[] { "system", "zh-CN", "en-US", "ja-JP", "ko-KR" };
        internal static string[] Names => new[] { "跟随系统", "简体中文", "English", "日本語", "한국어" };
        internal static void Initialize(string preference)
        {
            Preference = Codes.Contains(preference) ? preference : "system";
            string code = Preference == "system" ? systemLanguage : Preference;
            Language = code.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en-US" : code.StartsWith("ja", StringComparison.OrdinalIgnoreCase) ? "ja-JP" : code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) ? "ko-KR" : "zh-CN";
            string file = Path.Combine(AppContext.BaseDirectory, "Assets", "Locales", FileKey + ".json");
            words = !Chinese && File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? new() : new();
            templates = words.Where(p => Regex.IsMatch(p.Key, @"\{\d+\}")).OrderByDescending(p => Regex.Replace(p.Key, @"\{\d+\}", "").Length).Select(p =>
            {
                string pattern = "^" + string.Concat(Regex.Split(p.Key, @"(\{\d+\})").Select(part => Regex.IsMatch(part, @"^\{\d+\}$") ? "(.+?)" : Regex.Escape(part))) + "$";
                return (new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(30)), p.Value);
            }).ToList();
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(Language); CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(Language);
        }
        internal static string T(string source)
        {
            if (string.IsNullOrEmpty(source) || Chinese) return source ?? "";
            if (words.TryGetValue(source, out var exact)) return exact;
            foreach (var item in templates)
            {
                var match = item.Pattern.Match(source); if (!match.Success) continue;
                return string.Format(CultureInfo.CurrentCulture, item.Value, match.Groups.Cast<Group>().Skip(1).Select(g => (object)T(g.Value)).ToArray());
            }
            if (source.Contains('\n')) return string.Join("\n", source.Split('\n').Select(T));
            if (source.Contains(" · ")) return string.Join(" · ", source.Split(" · ").Select(T));
            return source;
        }
        internal static string Font => Language == "ja-JP" ? "Yu Gothic UI" : Language == "ko-KR" ? "Malgun Gothic" : !Chinese ? "Segoe UI Variable, Segoe UI" : App.Window?.State.ClearTextEnabled == true || !File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "SDK_SC_Web.ttf")) ? "Microsoft YaHei UI" : "ms-appx:///Assets/SDK_SC_Web.ttf#SDK_SC_Web";
    }
}
