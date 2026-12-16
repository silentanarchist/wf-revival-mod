using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Il2Cpp;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WarpforgeRevival
{
    /// <summary>
    /// Part of Settings > Mod > Export card art (0.15.38): the small pictures the game draws on a card besides its
    /// frame and art, for the Card Creator's preview (claude/card-icons-export.md):
    ///   card-icons/energy.png, armour.png      the cost and armour badges, without the number
    ///   card-icons/rarity-1.png … rarity-4.png the rarity gems (1 Common … 4 Legendary)
    ///   card-icons/keyword-&lt;id&gt;.png        each keyword's icon in rules text (the game's inline text sprites
    ///                                          "Atlas_trait_icon_&lt;id&gt;"; id = the Card_Trait/&lt;id&gt; text term)
    /// Badges and gems are taken from the game's card picture (BasicCardUI: a card on screen, else the loaded
    /// template) and drawn at the size they have on a card in the export's frame scale (the 684 x 960 crop of the
    /// 1024 x 1024 frame texture). Where each is drawn goes into export.json as "icons": {name: {x, y, w, h}}
    /// (centre and size, frame coordinates, y down), and the keyword icons' height as "keywordIconHeight".
    /// </summary>
    internal static class CardArtIcons
    {
        internal delegate byte[] Reader(Texture tex, Rect part, int width, int height);

        private sealed class Place { public float X, Y, W, H; }

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static float keywordHeight;

        /// <summary>Writes the icons through <paramref name="put"/>; returns the "icons" object for export.json
        /// (or null) and the number of pictures written.</summary>
        internal static (string json, int count, float keywordHeight) Export(Reader read, Action<string, byte[]> put, int frameX, int frameTop)
        {
            int count = 0;
            keywordHeight = 0;
            var places = new SortedDictionary<string, Place>(StringComparer.Ordinal);
            try { count += Badges(read, put, frameX, frameTop, places); }
            catch (Exception e) { RevivalMod.Log.Warning("[art export] card icons (badges): " + e.Message); }
            try { count += Keywords(read, put, frameX, frameTop, places); }
            catch (Exception e) { RevivalMod.Log.Warning("[art export] card icons (keywords): " + e.Message); }
            if (places.Count == 0) return (null, count, keywordHeight);
            var sb = new StringBuilder("{\n");
            bool first = true;
            foreach (var kv in places)
            {
                if (!first) sb.Append(",\n");
                first = false;
                var p = kv.Value;
                sb.Append("    \"").Append(kv.Key).Append("\": {\"x\": ").Append(R(p.X)).Append(", \"y\": ").Append(R(p.Y))
                  .Append(", \"w\": ").Append(R(p.W)).Append(", \"h\": ").Append(R(p.H)).Append('}');
            }
            sb.Append("\n  }");
            return (sb.ToString(), count, keywordHeight);
        }

        private static string R(float v) => Math.Round(v, 1).ToString(Inv);

        /// <summary>A card picture to measure: one on screen if there is one, else the loaded template.</summary>
        private static BasicCardUI FindCard()
        {
            BasicCardUI template = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<BasicCardUI>()))
            {
                var c = o.TryCast<BasicCardUI>();
                if ((object)c == null || (object)c.card2DController == null || !Ui.Alive(c.card2DController.frame)) continue;
                if (c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy) return c;
                template ??= c;
            }
            return template;
        }

        /// <summary>Maps a part of the card onto the export's frame: the frame Image shows its sprite's rect of the
        /// frame texture, so a point on the card is a point on that texture.</summary>
        private sealed class FrameMap
        {
            private readonly RectTransform frameRt;
            private readonly Rect spriteRect;
            private readonly float k;
            private readonly int fx, ft;

            internal FrameMap(Image frame, int frameX, int frameTop)
            {
                frameRt = frame.rectTransform;
                var s = frame.sprite;
                if (Ui.Alive(s) && Ui.Alive(s.texture)) { spriteRect = s.rect; k = s.texture.width / 1024f; }
                else { spriteRect = new Rect(0, 0, 1024, 1024); k = 1f; }      // no sprite: the frame Image is the whole texture
                fx = frameX; ft = frameTop;
            }

            internal Place Of(RectTransform rt)
            {
                var c = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
                rt.GetWorldCorners(c);
                var a = frameRt.InverseTransformPoint(c[0]);
                var b = frameRt.InverseTransformPoint(c[2]);
                var fr = frameRt.rect;
                float u0 = (a.x - fr.xMin) / fr.width, u1 = (b.x - fr.xMin) / fr.width;
                float v0 = (a.y - fr.yMin) / fr.height, v1 = (b.y - fr.yMin) / fr.height;
                // texture pixels (bottom-up) in 1024 scale, then the export's frame (top-down)
                float x0 = (spriteRect.x + u0 * spriteRect.width) / k, x1 = (spriteRect.x + u1 * spriteRect.width) / k;
                float y0 = 1024f - (spriteRect.y + v1 * spriteRect.height) / k, y1 = 1024f - (spriteRect.y + v0 * spriteRect.height) / k;
                return new Place { X = (x0 + x1) / 2 - fx, Y = (y0 + y1) / 2 - ft, W = Math.Abs(x1 - x0), H = Math.Abs(y1 - y0) };
            }

            /// <summary>Frame pixels per unit of the frame Image's own rect (for text sizes).</summary>
            internal float PixelsPerUnit => spriteRect.height / k / frameRt.rect.height;
            internal RectTransform Rt => frameRt;
        }

        private static int Badges(Reader read, Action<string, byte[]> put, int frameX, int frameTop, SortedDictionary<string, Place> places)
        {
            var card = FindCard();
            if ((object)card == null) { RevivalMod.Log.Warning("[art export] no card picture loaded: no badges or rarity gems (open the Collection once and export again)"); return 0; }
            var map = new FrameMap(card.card2DController.frame, frameX, frameTop);
            RevivalMod.Log.Msg($"[art export] card icons measured on {(card.gameObject.scene.IsValid() ? "a card on screen" : "the card template")} '{card.gameObject.name}'");
            int count = 0;

            // the rarity gems: the Image the game sets, one sprite per tier
            var rarity = card.cardRarityHolderController;
            if ((object)rarity != null && Ui.Alive(rarity.cardRarityRenderer) && rarity.rarityLevelSprites != null)
            {
                var m = map.Of(rarity.cardRarityRenderer.rectTransform);
                var p = Box("rarity");
                var sprites = rarity.rarityLevelSprites;
                for (int i = 0; i < sprites.Length && i < 4; i++)
                    if (Icon(read, put, $"card-icons/rarity-{i + 1}.png", sprites[i], p)) count++;
                places["rarity"] = p;
                RevivalMod.Log.Msg($"[art export] rarity: measured ({m.X:0}, {m.Y:0}) {m.W:0} x {m.H:0}; written {p.W:0} x {p.H:0} at its own aspect");
            }
            else RevivalMod.Log.Warning("[art export] the card has no rarity gem Image");

            // the cost and armour badges: the picture behind the number. (Health, melee and ranged are part of the
            // frames: 0.15.38 wrote a whole-card overlay for them, so they are no longer written, 0.15.39.)
            foreach (var (name, ctl) in new[] { ("energy", card.costCountersController), ("armour", card.armourCountersController) })
            {
                var img = BadgeImage(ctl);
                if ((object)img == null) { RevivalMod.Log.Msg($"[art export] {name}: no badge picture found"); continue; }
                var m = map.Of(img.rectTransform);
                var p = Box(name);
                if (Icon(read, put, $"card-icons/{name}.png", img.sprite, p)) { count++; places[name] = p; }
                RevivalMod.Log.Msg($"[art export] {name}: badge '{img.gameObject.name}' sprite '{img.sprite.name}' {img.sprite.rect.width:0} x {img.sprite.rect.height:0}; measured ({m.X:0}, {m.Y:0}) {m.W:0} x {m.H:0}; written {p.W:0} x {p.H:0}");
            }
            return count;
        }

        /// <summary>The largest Image with a picture under a stat counter's containers (null when it has none).</summary>
        private static Image BadgeImage(CardTextCountersController ctl)
        {
            if ((object)ctl == null) return null;
            Image best = null; float area = 0;
            void Look(GameObject go)
            {
                if (!Ui.Alive(go)) return;
                foreach (var img in go.GetComponentsInChildren<Image>(true))
                {
                    if (!Ui.Alive(img) || !Ui.Alive(img.sprite)) continue;
                    var r = img.rectTransform.rect;
                    float a = Math.Abs(r.width * r.height);
                    if (a > area) { area = a; best = img; }
                }
            }
            var containers = ctl.containers;
            if (containers != null) foreach (var c in containers) if ((object)c != null) Look(c.container);
            if ((object)best == null) Look(ctl.gameObject);
            return best;
        }

        /// <summary>Where the game draws each badge on an official card (centre and size, frame coordinates), as the
        /// Card Creator measured them (claude/card-icons-export.md). 0.15.39: used instead of the size and place mapped
        /// from the card on screen, which came out squashed and about 130 px to the right in 0.15.38.</summary>
        private static Place Box(string name) => name switch
        {
            "energy" => new Place { X = 572, Y = 285, W = 128, H = 128 },
            "armour" => new Place { X = 606, Y = 789, W = 100, H = 112 },
            _ => new Place { X = 342, Y = 920, W = 74, H = 74 },        // the rarity gem
        };

        /// <summary>A sprite drawn as large as fits in <paramref name="p"/> at the sprite's own shape (never stretched),
        /// written as PNG; <paramref name="p"/>'s size becomes the size written.</summary>
        private static bool Icon(Reader read, Action<string, byte[]> put, string name, Sprite s, Place p)
        {
            if (!Ui.Alive(s) || !Ui.Alive(s.texture)) return false;
            var tr = s.textureRect;
            float aspect = tr.height > 0 ? tr.width / tr.height : 1f;
            float fw = p.W, fh = p.H;
            if (fw / Math.Max(1f, fh) > aspect) fw = fh * aspect; else fh = fw / Math.Max(0.01f, aspect);
            p.W = fw; p.H = fh;
            int w = Math.Max(1, (int)Math.Round(fw)), h = Math.Max(1, (int)Math.Round(fh));
            var rgba = read(s.texture, s.textureRect, w, h);
            put(name, ImageEncoders.Png(rgba, w, h, 4));
            return true;
        }

        private const string TraitPrefix = "Atlas_trait_icon_";

        /// <summary>The keyword icons the rules text shows ("&lt;sprite name=Atlas_trait_icon_slay&gt;"), from the game's
        /// text sprite sheets, drawn as tall as the rules text's letters on a card.</summary>
        private static int Keywords(Reader read, Action<string, byte[]> put, int frameX, int frameTop, SortedDictionary<string, Place> places)
        {
            var assets = new List<TMP_SpriteAsset>();
            void Add(TMP_SpriteAsset a)
            {
                if (!Ui.Alive(a) || assets.Exists(x => x.Pointer == a.Pointer)) return;
                assets.Add(a);
                var fb = a.fallbackSpriteAssets;
                if (fb != null) for (int i = 0; i < fb.Count; i++) Add(fb[i]);
            }
            try { Add(TMP_Settings.defaultSpriteAsset); } catch { }
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<TMP_SpriteAsset>())) Add(o.TryCast<TMP_SpriteAsset>());

            // how tall the rules text is on a card, in frame pixels
            float height = 0;
            var card = FindCard();
            if ((object)card != null && (object)card.cardTextsController != null)
            {
                var texts = card.cardTextsController.descriptionTexts;
                var map = new FrameMap(card.card2DController.frame, frameX, frameTop);
                if (texts != null) foreach (var t in texts)
                    {
                        if (!Ui.Alive(t)) continue;
                        // the text's own units to the frame Image's units, then to frame pixels
                        float scale = t.transform.lossyScale.y / Math.Max(1e-6f, map.Rt.lossyScale.y);
                        height = t.fontSize * scale * map.PixelsPerUnit;
                        RevivalMod.Log.Msg($"[art export] rules text: font size {t.fontSize:0.#}, {height:0.#} px on the frame");
                        break;
                    }
            }
            if (height <= 0) height = 28;

            var done = new HashSet<string>(StringComparer.Ordinal);
            int count = 0;
            foreach (var a in assets)
            {
                var sheet = a.spriteSheet;
                var table = a.spriteCharacterTable;
                if (!Ui.Alive(sheet) || table == null) continue;
                for (int i = 0; i < table.Count; i++)
                {
                    var ch = table[i];
                    if ((object)ch == null || string.IsNullOrEmpty(ch.name) || !ch.name.StartsWith(TraitPrefix, StringComparison.Ordinal)) continue;
                    string id = ch.name.Substring(TraitPrefix.Length);
                    if (id.Length == 0 || !done.Add(id)) continue;
                    var g = ch.glyph;
                    if ((object)g == null) continue;
                    var gr = g.glyphRect;
                    if (gr.width <= 0 || gr.height <= 0) continue;
                    int h = Math.Max(1, (int)Math.Round(height * Math.Max(0.1f, ch.scale) * Math.Max(0.1f, g.scale)));
                    int w = Math.Max(1, (int)Math.Round(h * (float)gr.width / gr.height));
                    var rgba = read(sheet, new Rect(gr.x, gr.y, gr.width, gr.height), w, h);
                    put($"card-icons/keyword-{id}.png", ImageEncoders.Png(rgba, w, h, 4));
                    count++;
                }
            }
            if (count > 0) keywordHeight = height;
            RevivalMod.Log.Msg($"[art export] keyword icons: {count} from {assets.Count} text sprite sheet(s), {height:0.#} px tall");
            return count;
        }
    }
}
