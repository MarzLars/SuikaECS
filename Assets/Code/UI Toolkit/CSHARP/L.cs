using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Suika.UI
{
    /// <summary>Looks up player-facing text in Resources/Lang. Missing keys fall back to English.</summary>
    public static class L
    {
        /// <summary>Languages with a table, and what each calls itself.</summary>
        static readonly (string Code, string Name)[] Languages = {
            ("en", "English"), ("nb", "Norsk"), ("es", "Español"), ("de", "Deutsch"), ("fr", "Français")
        };
        const string Key = "NightVault.language";

        static Dictionary<string, string> table;
        static string code;

        /// <summary>The player's choice, or the device's language when they have made none.</summary>
        public static string Language {
            get {
                if (code != null) return code;
                code = PlayerPrefs.GetString(Key, "");
                if (IndexOf(code) < 0) code = DeviceLanguage();
                return code;
            }
        }

        public static string LanguageName => Languages[IndexOf(Language)].Name;

        public static void NextLanguage() {
            code = Languages[(IndexOf(Language) + 1) % Languages.Length].Code;
            table = null;
            PlayerPrefs.SetString(Key, code);
            PlayerPrefs.Save();
        }

        static int IndexOf(string wanted) => Array.FindIndex(Languages, language => language.Code == wanted);

        static string DeviceLanguage() => Application.systemLanguage switch {
            SystemLanguage.Norwegian => "nb",
            SystemLanguage.Spanish => "es",
            SystemLanguage.German => "de",
            SystemLanguage.French => "fr",
            _ => "en"
        };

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
            if (Language != "en") Read(Language, result);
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
