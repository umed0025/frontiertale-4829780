using System;
using System.IO;
using FrontierTale.Modding;
using UnityEngine;
using V.Framework;

namespace FrontierTaleJapanese
{
    /// <summary>
    /// MOD の入口。言語が日本語の時だけ、訳文とフォントを差し替える。
    /// </summary>
    public sealed class JapaneseMod : GameMod
    {
        internal const string LogPrefix = "[FrontierTaleJapanese] ";
        private const string OverridesFile = "ja_JP.overrides.json";
        private const string HardcodedFile = "ja_JP.hardcoded.json";
        private const uint TranslatedBuild = 27112553;

        private readonly Action<GameLanguage> onLanguageChanged;
        private TextOverrides texts;
        private HardcodedTexts hardcoded;
        private FontReplacer fonts;
        private bool renotifyPending;
        private bool renotifying;

        public JapaneseMod()
        {
            onLanguageChanged = OnLanguageChanged;
        }

        public override void Load(ModContext context)
        {
            EventManager.RegisterNotify(EnumConfig.EventNotify.LocalizationLanguageChanged, onLanguageChanged);
            WarnIfOtherBuild();
            try
            {
                texts = new TextOverrides(Path.Combine(context.Folder, OverridesFile));
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "訳文を読み込めませんでした: " + ex);
            }
            try
            {
                hardcoded = new HardcodedTexts(Path.Combine(context.Folder, HardcodedFile));
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "画面の文字の訳を読み込めませんでした: " + ex);
            }
            try
            {
                fonts = new FontReplacer(Path.Combine(Application.persistentDataPath, "ModData", "umed0025.frontiertale-japanese"));
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "フォントを準備できませんでした: " + ex);
            }
            Apply(Singleton<LocalizationManager>.Instance.CurrentLanguage);
        }

        public override void OnFrame()
        {
            fonts?.OnFrame();
            try
            {
                hardcoded?.OnFrame();
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + "画面の文字を置き換えられませんでした: " + ex);
                hardcoded = null;
            }
            if (renotifyPending)
            {
                // ゲームの画面は、この MOD より先に言語切り替えの通知を受けて古い訳文で描き直している。
                // 差し替えた訳文で描き直させるため、次のフレームで通知をもう一度送る。
                renotifyPending = false;
                renotifying = true;
                try
                {
                    EventManager.Notify(EnumConfig.EventNotify.LocalizationLanguageChanged,
                        Singleton<LocalizationManager>.Instance.CurrentLanguage);
                }
                finally
                {
                    renotifying = false;
                }
            }
        }

        public override void Unload()
        {
            EventManager.RemoveNotify(EnumConfig.EventNotify.LocalizationLanguageChanged, onLanguageChanged);
            fonts?.Restore();
            hardcoded?.Restore();
        }

        private void OnLanguageChanged(GameLanguage language)
        {
            if (renotifying)
            {
                return;
            }
            if (Apply(language))
            {
                renotifyPending = true;
            }
        }

        // 訳文を差し替えた時は true を返す。
        private bool Apply(GameLanguage language)
        {
            bool japanese = language == GameLanguage.Japanese;
            bool replaced = false;
            if (japanese && texts != null)
            {
                try
                {
                    replaced = texts.Apply();
                }
                catch (Exception ex)
                {
                    Debug.LogError(LogPrefix + "訳文を差し替えられませんでした: " + ex);
                }
            }
            if (hardcoded != null)
            {
                try
                {
                    hardcoded.SetActive(japanese);
                }
                catch (Exception ex)
                {
                    Debug.LogError(LogPrefix + "画面の文字を置き換えられませんでした: " + ex);
                }
            }
            if (fonts != null)
            {
                try
                {
                    fonts.SetActive(japanese);
                }
                catch (Exception ex)
                {
                    Debug.LogError(LogPrefix + "フォントを切り替えられませんでした: " + ex);
                }
            }
            return replaced;
        }

        private static void WarnIfOtherBuild()
        {
            try
            {
                uint build = (uint)Steamworks.SteamApps.GetAppBuildId();
                if (build != TranslatedBuild)
                {
                    Debug.LogWarning(LogPrefix + "訳文はビルド " + TranslatedBuild + " 用です。今のビルドは " + build
                        + " のため、追加・変更された文章が古い訳のままになることがあります。");
                }
            }
            catch (Exception)
            {
                // Steam を通さずに起動した時はビルド ID を読めない。訳文の差し替えには影響しない。
            }
        }
    }
}
