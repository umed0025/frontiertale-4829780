using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;

namespace FrontierTaleJapanese
{
    /// <summary>
    /// 言語ファイルにキーが無く、画面の部品に簡体字中国語のまま書かれている文字を、日本語に置き換える。
    /// ゲームはこれらの文字を言語ファイルから引かないため、表示中の TextMeshPro の文字を直接書き換える。
    /// </summary>
    internal sealed class HardcodedTexts
    {
        private const int RescanInterval = 30;

        private readonly Dictionary<string, string> table;
        // 書き換えた部品と、書き換える前の文字。日本語以外に切り替えた時に戻すため。
        private readonly Dictionary<TMP_Text, string> replaced = new Dictionary<TMP_Text, string>();
        private readonly HashSet<string> logged = new HashSet<string>();
        private bool active;
        private int frame;

        public HardcodedTexts(string path)
        {
            table = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(path))
                ?? new Dictionary<string, string>();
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
                Scan();
            }
            else
            {
                Restore();
            }
        }

        public void OnFrame()
        {
            // 画面は開いた時に作られるため、時々探し直す。
            if (active && ++frame % RescanInterval == 0)
            {
                Scan();
            }
        }

        public void Restore()
        {
            foreach (KeyValuePair<TMP_Text, string> pair in replaced)
            {
                // 置き換えた後にゲームが別の文字を入れた部品は、そのままにする。
                if (pair.Key != null && table.TryGetValue(pair.Value, out string japanese) && pair.Key.text == japanese)
                {
                    pair.Key.text = pair.Value;
                }
            }
            replaced.Clear();
            active = false;
        }

        private void Scan()
        {
            foreach (TMP_Text text in Object.FindObjectsOfType<TMP_Text>(true))
            {
                string current = text.text;
                if (current != null && table.TryGetValue(current, out string japanese))
                {
                    replaced[text] = current;
                    text.text = japanese;
                    if (logged.Add(current))
                    {
                        Debug.Log(JapaneseMod.LogPrefix + "画面の文字を置き換えました: " + current + " → " + japanese);
                    }
                }
            }
        }
    }
}
