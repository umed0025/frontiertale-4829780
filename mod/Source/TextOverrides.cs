using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using UnityEngine;
using V.Framework;

namespace FrontierTaleJapanese
{
    /// <summary>
    /// ゲームが読み込んだ日本語の辞書（LocalizationManager.localizedTexts）のうち、
    /// 改訳したキーの値を書き換える。ゲームのファイルは変更しない。
    /// </summary>
    internal sealed class TextOverrides
    {
        private static readonly FieldInfo TextsField =
            typeof(LocalizationManager).GetField("localizedTexts", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly Dictionary<string, string> overrides;
        private Dictionary<string, string> lastApplied;

        public TextOverrides(string path)
        {
            if (TextsField == null)
            {
                throw new MissingFieldException(nameof(LocalizationManager), "localizedTexts");
            }
            overrides = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(path))
                ?? throw new InvalidDataException(path);
            Debug.Log(JapaneseMod.LogPrefix + "訳文を読み込みました（" + overrides.Count + " キー）");
        }

        /// <summary>今の辞書に訳文を書き込む。書き込んだ時は true を返す。</summary>
        public bool Apply()
        {
            var texts = TextsField.GetValue(Singleton<LocalizationManager>.Instance) as Dictionary<string, string>;
            if (texts == null || ReferenceEquals(texts, lastApplied))
            {
                return false;
            }
            int applied = 0;
            int missing = 0;
            foreach (KeyValuePair<string, string> pair in overrides)
            {
                // ゲームの更新で無くなったキーは足さない。
                if (texts.ContainsKey(pair.Key))
                {
                    texts[pair.Key] = pair.Value;
                    applied++;
                }
                else
                {
                    missing++;
                }
            }
            lastApplied = texts;
            Debug.Log(JapaneseMod.LogPrefix + "訳文を差し替えました（" + applied + " キー、ゲームに無いキー " + missing + "）");
            return true;
        }
    }
}
