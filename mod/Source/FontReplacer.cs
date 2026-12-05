using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace FrontierTaleJapanese
{
    /// <summary>
    /// ゲームの Microsoft YaHei のフォント資産から日本語の文字を外し、予備フォントの先頭に入れた
    /// Noto Sans JP で表示させる。TextMeshPro は、フォントに無い文字を予備フォントの一覧の順に探すため。
    /// </summary>
    internal sealed class FontReplacer
    {
        private const string FontResource = "FrontierTaleJapanese.NotoSansJP-Regular.otf";
        private const string LicenseResource = "FrontierTaleJapanese.OFL.txt";
        private const string FontFileName = "NotoSansJP-Regular.otf";
        private const string LicenseFileName = "OFL.txt";
        private const string TargetFamily = "Microsoft YaHei";
        private const int RescanInterval = 120;

        // 日本語フォントで置き換える範囲。ラテン文字と数字は元のフォントのまま。
        private static readonly (uint First, uint Last)[] JapaneseRanges =
        {
            (0x2010, 0x206F), // 一般句読点（―‥…“” など）
            (0x2190, 0x21FF), // 矢印
            (0x2460, 0x24FF), // 丸数字
            (0x25A0, 0x25FF), // 図形（■□▲○ など）
            (0x2600, 0x26FF), // その他の記号（★☆ など）
            (0x3000, 0x30FF), // 和文の句読点・かな
            (0x3400, 0x4DBF), // CJK 統合漢字拡張 A
            (0x4E00, 0x9FFF), // CJK 統合漢字
            (0xF900, 0xFAFF), // CJK 互換漢字
            (0xFF00, 0xFFEF), // 全角・半角形
        };

        private sealed class Patched
        {
            public TMP_FontAsset Asset;
            public Dictionary<uint, TMP_Character> Removed;
            public List<TMP_FontAsset> OriginalFallbacks;
            public AtlasPopulationMode OriginalMode;
        }

        private readonly Dictionary<TMP_FontAsset, Patched> patched = new Dictionary<TMP_FontAsset, Patched>();
        private readonly string fontPath;
        private readonly HashSet<uint> coverage;
        private TMP_FontAsset japaneseFont;
        private bool active;
        private int frame;
        private int lastFontCount = -1;

        public FontReplacer(string folder)
        {
            Directory.CreateDirectory(folder);
            fontPath = Extract(FontResource, Path.Combine(folder, FontFileName));
            // 書き出したフォントの隣にライセンスを置く（SIL Open Font License 1.1 の条件）。
            Extract(LicenseResource, Path.Combine(folder, LicenseFileName));
            coverage = FontCoverage.Read(fontPath);
            Debug.Log(JapaneseMod.LogPrefix + "フォントを読み込みます: " + fontPath + "（収録 " + coverage.Count + " 文字）");
        }

        public void SetActive(bool value)
        {
            if (value == active)
            {
                return;
            }
            active = value;
            if (value)
            {
                lastFontCount = -1;
                int count = PatchAll(Resources.FindObjectsOfTypeAll<TMP_FontAsset>());
                Debug.Log(JapaneseMod.LogPrefix + "日本語フォントに切り替えました（対象 " + count + " 個）");
            }
            else
            {
                RestoreAll();
                Debug.Log(JapaneseMod.LogPrefix + "元のフォントに戻しました");
            }
            RefreshTexts();
        }

        public void OnFrame()
        {
            // フォント資産は、起動の後やシーンの読み込み直しで読み込まれる。時々数え直して、新しいものに当てる。
            if (!active || ++frame % RescanInterval != 0)
            {
                return;
            }
            TMP_FontAsset[] assets = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            if (assets.Length != lastFontCount)
            {
                lastFontCount = assets.Length;
                if (PatchAll(assets) > 0)
                {
                    RefreshTexts();
                }
            }
        }

        public void Restore()
        {
            active = false;
            RestoreAll();
            RefreshTexts();
        }

        private int PatchAll(TMP_FontAsset[] assets)
        {
            int count = 0;
            foreach (TMP_FontAsset asset in assets)
            {
                if (asset == null || asset == japaneseFont || patched.ContainsKey(asset)
                    || asset.faceInfo.familyName != TargetFamily)
                {
                    continue;
                }
                if (japaneseFont == null)
                {
                    japaneseFont = CreateJapaneseFont(asset);
                }
                Patch(asset);
                count++;
            }
            return count;
        }

        private TMP_FontAsset CreateJapaneseFont(TMP_FontAsset template)
        {
            // 縁取りの太さが元のフォントと同じ比率になるよう、文字の大きさと余白を合わせる。
            int pointSize = Mathf.Max(32, Mathf.RoundToInt(template.faceInfo.pointSize));
            int padding = Mathf.Max(5, template.atlasPadding);
            var font = new Font(fontPath);
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, pointSize, padding, GlyphRenderMode.SDFAA,
                4096, 4096, AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: true);
            if (asset == null)
            {
                throw new InvalidOperationException("フォント資産を作れませんでした: " + fontPath);
            }
            asset.name = "Noto Sans JP (FrontierTaleJapanese)";
            Debug.Log(JapaneseMod.LogPrefix + "フォント資産を作りました（大きさ " + pointSize + "、余白 " + padding + "、元: " + template.name + "）");
            return asset;
        }

        private void Patch(TMP_FontAsset asset)
        {
            var entry = new Patched
            {
                Asset = asset,
                Removed = new Dictionary<uint, TMP_Character>(),
                OriginalFallbacks = asset.fallbackFontAssetTable == null
                    ? null
                    : new List<TMP_FontAsset>(asset.fallbackFontAssetTable),
                OriginalMode = asset.atlasPopulationMode,
            };

            Dictionary<uint, TMP_Character> table = asset.characterLookupTable;
            if (table != null)
            {
                foreach (uint unicode in new List<uint>(table.Keys))
                {
                    if (IsJapanese(unicode) && coverage.Contains(unicode))
                    {
                        entry.Removed[unicode] = table[unicode];
                        table.Remove(unicode);
                    }
                }
            }

            var fallbacks = new List<TMP_FontAsset> { japaneseFont };
            if (entry.OriginalFallbacks != null)
            {
                fallbacks.AddRange(entry.OriginalFallbacks);
            }
            asset.fallbackFontAssetTable = fallbacks;

            // 動的なフォント資産は、無い文字を自分の元フォントから足してしまうため、静的にしておく。
            if (asset.atlasPopulationMode == AtlasPopulationMode.Dynamic)
            {
                asset.atlasPopulationMode = AtlasPopulationMode.Static;
            }

            patched[asset] = entry;
            Debug.Log(JapaneseMod.LogPrefix + asset.name + ": " + entry.Removed.Count + " 文字を日本語フォントに回しました");
        }

        private void RestoreAll()
        {
            foreach (Patched entry in patched.Values)
            {
                if (entry.Asset == null)
                {
                    continue;
                }
                Dictionary<uint, TMP_Character> table = entry.Asset.characterLookupTable;
                if (table != null)
                {
                    foreach (KeyValuePair<uint, TMP_Character> pair in entry.Removed)
                    {
                        table[pair.Key] = pair.Value;
                    }
                }
                entry.Asset.fallbackFontAssetTable = entry.OriginalFallbacks;
                entry.Asset.atlasPopulationMode = entry.OriginalMode;
            }
            patched.Clear();
        }

        private static void RefreshTexts()
        {
            foreach (TMP_Text text in Resources.FindObjectsOfTypeAll<TMP_Text>())
            {
                if (text == null || !text.gameObject.scene.IsValid())
                {
                    continue;
                }
                text.havePropertiesChanged = true;
                text.SetAllDirty();
            }
        }

        private static bool IsJapanese(uint unicode)
        {
            foreach ((uint first, uint last) in JapaneseRanges)
            {
                if (unicode >= first && unicode <= last)
                {
                    return true;
                }
            }
            return false;
        }

        // DLL に埋め込んだファイルを書き出す。同じ大きさのファイルがあれば書き出さない。
        private static string Extract(string resource, string path)
        {
            using (Stream source = typeof(FontReplacer).Assembly.GetManifestResourceStream(resource))
            {
                if (source == null)
                {
                    throw new FileNotFoundException(resource);
                }
                if (File.Exists(path) && new FileInfo(path).Length == source.Length)
                {
                    return path;
                }
                string temp = path + ".tmp";
                using (FileStream target = File.Create(temp))
                {
                    source.CopyTo(target);
                }
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(temp, path);
            }
            return path;
        }
    }
}
