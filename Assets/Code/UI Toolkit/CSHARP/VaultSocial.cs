using System;
using Suika.Scripts.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        bool OnlinePage(string title, VaultSky.Scene look = VaultSky.Scene.Rival) {
            Page(title, look);
            ActionButton("Back", 811, () => Back(Home));
            if (profile.Online) return true;
            Text("Sign in from the login screen to play online.", 400, 23, Cream, 90);
            return false;
        }

        async void Rankings(int offset) {
            if (!OnlinePage("Global leaderboard")) return;
            int ticket = page;
            roomBusy = false;
            var notice = Text("Loading scores…", 120, 20, Soft);
            roomNotice = notice;
            if (!GameSystemLocator.TryGet<LeaderboardManager>(out var manager)) {
                notice.text = "Leaderboard unavailable";
                return;
            }
            var scores = await manager.GetGlobalLeaderboardAsync(6, offset);
            if (page != ticket) return;
            if (scores == null) {
                notice.text = "Could not load scores. Try again later.";
                return;
            }
            notice.text = scores.Results.Count == 0 ? "No scores yet" : "Choose a score to play its sequence";
            int index = 0;
            foreach (var row in scores.Results) {
                VaultResult metadata = null;
                try {
                    if (!string.IsNullOrEmpty(row.Metadata))
                        metadata = JsonUtility.FromJson<VaultResult>(row.Metadata);
                } catch (ArgumentException) { }
                string name = row.PlayerName ?? "Guest";
                if (name.Length > 14) name = name.Substring(0, 14);
                var button = ActionButton($"#{row.Rank + 1}    {name}     {row.Score:N0}", 186 + index++ * 81,
                    () => Accept("challenge", metadata.id));
                Token(button, ScoreTier.Of((int)row.Score), 34, 28, 40);
                button.SetEnabled(!string.IsNullOrEmpty(metadata?.id) && metadata.seed != 0 && metadata.version == rules.RulesVersion);
            }
            if (offset > 0) Box(ActionButton("Previous", 0, () => Back(() => Rankings(offset - 6))), 60, 708, 190, 60);
            if (scores.Results.Count == 6) Box(ActionButton("Next", 0, () => Turn(() => Rankings(offset + 6))), 288, 708, 190, 60);
        }

        ScrollView ListArea(float top, float height) {
            var list = new ScrollView();
            Box(list, 50, top, 440, height);
            frame.Add(list);
            return list;
        }

        static Button Row(ScrollView list, string title, Action action) {
            var button = new VaultButton(action, title, Ocean, 19);
            button.style.height = 60;
            button.style.flexShrink = 0;
            button.style.marginBottom = 8;
            list.Add(button);
            return button;
        }
    }
}
