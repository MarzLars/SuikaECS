using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Suika.UI
{
    /// <summary>Looks up player-facing text in Resources/Lang. Missing keys fall back to English.</summary>
    public static class L
    {
        /// <summary>Languages with a table. Add the two-letter code here when its file exists.</summary>
        static readonly string[] Languages = { "en" };

        static Dictionary<string, string> table;

        public static string T(string key) {
            table ??= Load();
            if (table.TryGetValue(key, out var value)) return value;
            Debug.LogWarning("Missing text: " + key);
            return key;
        }

        public static string F(string key, params object[] values) => string.Format(T(key), values);

        public static string Money(long amount) => F("money", amount.ToString("N0"));

        /// <summary>Replaces every "@key" text in a UXML tree with its translation.</summary>
        public static void Localize(VisualElement root) =>
            root?.Query<TextElement>().ForEach(element => {
                if (element.text is { Length: > 1 } text && text[0] == '@') element.text = T(text.Substring(1));
            });

        static Dictionary<string, string> Load() {
            var result = new Dictionary<string, string>();
            Read("en", result);
            var code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (code != "en" && Array.IndexOf(Languages, code) >= 0) Read(code, result);
            return result;
        }

        static void Read(string code, Dictionary<string, string> into) {
            var asset = Resources.Load<TextAsset>("Lang/" + code);
            if (!asset) return;
            foreach (var raw in asset.text.Split('\n')) {
                var line = raw.TrimEnd('\r');
                int split = line.IndexOf('=');
                if (split <= 0 || line[0] == '#') continue;
                into[line.Substring(0, split)] = line.Substring(split + 1).Replace("\\n", "\n");
            }
        }
    }
}
