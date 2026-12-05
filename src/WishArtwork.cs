using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Phainon
{
    internal sealed class WishArtwork
    {
        internal static readonly Lazy<WishArtwork> Shared = new Lazy<WishArtwork>(() => new WishArtwork());
        private readonly ZipArchive archive;
        private readonly Dictionary<string, Item> ids = new Dictionary<string, Item>(StringComparer.Ordinal);
        private readonly ILookup<string, Item> names;
        private readonly Dictionary<string, ImageSource> images = new Dictionary<string, ImageSource>(StringComparer.Ordinal);
        private readonly Queue<string> imageOrder = new Queue<string>();

        public sealed class Item
        {
            public string game { get; set; }
            public string kind { get; set; }
            public string id { get; set; }
            public int rank { get; set; }
            public string[] names { get; set; }
            public string image { get; set; }
            public string availableAfter { get; set; }
            internal DateTime AvailableAfter;
            public string DisplayName { get { return names[0]; } }
        }

        public sealed class Catalog
        {
            public Item[] items { get; set; }
        }

        private WishArtwork()
        {
            archive = new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("Phainon.WishArtwork"),
                ZipArchiveMode.Read);
            using (var reader = new StreamReader(archive.GetEntry("catalog.json").Open()))
            {
                var items = new JavaScriptSerializer().Deserialize<Catalog>(reader.ReadToEnd()).items;
                foreach (var item in items)
                {
                    if (!string.IsNullOrEmpty(item.availableAfter))
                        item.AvailableAfter = DateTime.ParseExact(item.availableAfter, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    ids.Add(item.game + "/" + item.id, item);
                }
                names = items.SelectMany(item => item.names.Select(name => new { Item = item, Name = NameKey(item.game, name) }))
                    .ToLookup(entry => entry.Name, entry => entry.Item, StringComparer.Ordinal);
            }
        }

        private static string NameKey(string game, string name)
        {
            return game + "/" + name.Normalize(NormalizationForm.FormKC).Trim().ToUpperInvariant();
        }

        internal IEnumerable<Item> RailItems()
        {
            DateTime now = DateTime.Now;
            return ids.Values.Where(item => item.game == "hsr" && item.AvailableAfter <= now)
                .OrderBy(item => item.DisplayName, StringComparer.CurrentCulture);
        }

        internal Item Match(Game game, WishArchive.Pull pull)
        {
            return Match(game, pull, DateTime.Now);
        }

        internal Item Match(Game game, WishArchive.Pull pull, DateTime now)
        {
            string key = game.IsRail ? "hsr" : "gi";
            Item item;
            if (ids.TryGetValue(key + "/" + pull.ItemId, out item)) return item.AvailableAfter <= now ? item : null;
            if (pull.ItemId.Length > 0 || pull.Name.Length == 0) return null;
            var candidates = names[NameKey(key, pull.Name)].Where(entry => entry.AvailableAfter <= now).Distinct().ToArray();
            if (candidates.Length == 1) return candidates[0];
            string kind = pull.ItemType;
            candidates = candidates.Where(entry => entry.kind == "character"
                ? kind == "角色" || kind == "Character" || kind == "キャラクター"
                : kind == "武器" || kind == "Weapon" || kind == "光锥" || kind == "光錐" || kind == "Light Cone").ToArray();
            return candidates.Length == 1 ? candidates[0] : null;
        }

        internal DateTime? NextUnlock(Game game, DateTime now)
        {
            string key = game.IsRail ? "hsr" : "gi";
            return ids.Values.Where(item => item.game == key && item.AvailableAfter > now)
                .Select(item => (DateTime?)item.AvailableAfter).Min();
        }

        internal ImageSource Image(Item item)
        {
            if (item == null || item.AvailableAfter > DateTime.Now || string.IsNullOrEmpty(item.image)) return null;
            ImageSource result;
            if (images.TryGetValue(item.image, out result)) return result;
            var entry = archive.GetEntry(item.image);
            if (entry == null) return null;
            using (Stream stream = entry.Open())
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                bytes.Position = 0;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 96;
                image.StreamSource = bytes;
                image.EndInit();
                image.Freeze();
                images.Add(item.image, image);
                imageOrder.Enqueue(item.image);
                if (imageOrder.Count > 128) images.Remove(imageOrder.Dequeue());
                return image;
            }
        }
    }
}
