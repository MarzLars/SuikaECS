using System;
using UnityEngine;

namespace Suika.UI
{
    /// <summary>
    /// Groups scores and sets how much cash each point is worth. Index matches the treasure art.
    /// The server pays from its own copy in VaultDuels.js; the Cloud Code tests compare the two.
    /// </summary>
    internal static class ScoreTier
    {
        public readonly struct Info
        {
            readonly string id;
            public string Name => L.T("tier." + id);
            public readonly int Floor, Percent;
            public readonly Color Ink;

            public Info(string name, int floor, int percent, Color ink) {
                id = name;
                Floor = floor;
                Percent = percent;
                Ink = ink;
            }

            public string Multiplier => $"{Percent / 100f:0.##}x".Replace(',', '.');
            public string Bonus => L.F("tier.bonus", $"{Percent / 100f:0.##}".Replace(',', '.'));
        }

        public static readonly Info[] All = {
            new("STAR", 0, 100, new Color32(255, 122, 48, 255)),
            new("LOCK", 100, 125, new Color32(170, 200, 218, 255)),
            new("SKULL", 250, 150, new Color32(255, 200, 24, 255)),
            new("EMERALD", 500, 200, new Color32(46, 235, 142, 255)),
            new("CROWN", 1000, 250, new Color32(255, 64, 142, 255)),
            new("DIAMOND", 2000, 300, new Color32(96, 240, 255, 255))
        };

        public static int Of(int score) {
            int tier = All.Length - 1;
            while (tier > 0 && score < All[tier].Floor) tier--;
            return tier;
        }

        public static long Payout(int score, bool win) =>
            (win ? 2L : 1L) * Math.Max(0, score) * All[Of(score)].Percent / 100;
    }
}
