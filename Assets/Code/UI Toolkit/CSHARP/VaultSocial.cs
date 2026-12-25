using System;
using System.Threading.Tasks;
using Suika.Scripts.Core;
using Unity.Services.Friends;
using UnityEngine;
using UnityEngine.UIElements;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        bool friendsReady;

        bool OnlinePage(string title) {
            Clear();
            Text(title, 58, 34, Gold);
            ActionButton("Back", 811, Home);
            if (profile.Online) return true;
            Text("Sign in from the login screen to play online.", 400, 23, Cream, 90);
            return false;
        }

        async void Rankings(int offset) {
            if (!OnlinePage("Global leaderboard")) return;
            int ticket = page;
            var notice = Text("Loading scores…", 120, 20, Teal);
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
                    () => Start = new Request { seed = metadata.seed, competitive = true, target = (int)row.Score });
                button.enableRichText = false;
                button.SetEnabled(metadata != null && metadata.seed != 0 && metadata.version == rules.RulesVersion);
            }
            if (offset > 0) Box(ActionButton("Previous", 0, () => Rankings(offset - 6)), 60, 708, 190, 60);
            if (scores.Results.Count == 6) Box(ActionButton("Next", 0, () => Rankings(offset + 6)), 288, 708, 190, 60);
        }

        void Duels() => LoadDuels("list", "");

        async void LoadDuels(string action, string opponent) {
            if (!OnlinePage("Duels")) return;
            int ticket = page;
            var notice = Text("Checking the vault…", 118, 18, Teal, 64);
            ActionButton("Find a match", 192, () => LoadDuels("find", ""), true);
            ActionButton("Friends", 269, () => FriendsPage());
            ActionButton("Refresh & retry uploads", 730, Duels);
            try {
                await profile.Sync();
                if (ticket != page) return;
                var matches = await profile.Matches(action, rules.RulesVersion, opponent);
                if (ticket != page) return;
                notice.text = matches.Length == 0 ? "Find a rival or invite a friend." : "Select an open duel to play.";
                if (profile.pending.Count > 0) notice.text = "Some results are waiting to sync.";
                var list = ListArea(355, 354);
                foreach (var match in matches) {
                    string title = match.mine < 0 ? "Play" : match.mine.ToString();
                    title += "   /   " + (match.theirs < 0 ? "Waiting" : match.theirs.ToString());
                    if (match.expired) title = "Expired";
                    else if (match.bonus > 0) title += $"   +{match.bonus} bank";
                    else if (match.mine >= 0 && match.theirs >= 0)
                        title += match.mine == match.theirs ? "   Tie" : match.mine > match.theirs ? "   Won" : "   Lost";
                    if (!string.IsNullOrEmpty(match.opponent))
                        title = match.opponent.Substring(0, Math.Min(6, match.opponent.Length)) + "    " + title;
                    var button = Row(list, title, () => Start = new Request {
                        id = match.id, seed = match.seed, target = match.theirs, competitive = true
                    });
                    button.SetEnabled(!match.expired && match.mine < 0 && match.version == rules.RulesVersion &&
                        !profile.pending.Exists(result => result.id == match.id));
                }
            }
            catch (Exception ex) {
                Debug.LogWarning(ex.Message);
                if (ticket == page) notice.text = "Duel service unavailable. Refresh to retry.";
            }
        }

        ScrollView ListArea(float top, float height) {
            var list = new ScrollView();
            Box(list, 50, top, 440, height);
            frame.Add(list);
            return list;
        }

        static Button Row(ScrollView list, string title, Action action) {
            var button = new Button(action) { text = title, enableRichText = false };
            button.style.height = 60;
            button.style.flexShrink = 0;
            button.style.fontSize = 19;
            button.style.backgroundColor = (Color)new Color32(32, 54, 77, 255);
            button.style.color = Cream;
            list.Add(button);
            return button;
        }

        async void FriendsPage(string add = "") {
            if (!OnlinePage("Friends")) return;
            int ticket = page;
            var status = Text("Loading friends…", 120, 18, Teal);
            ActionButton("Copy my player ID", 186, () => {
                GUIUtility.systemCopyBuffer = profile.player;
                status.text = "ID copied";
            });
            var input = new TextField("Player ID");
            input.style.fontSize = 18;
            input.style.color = Cream;
            Box(input, 62, 272, 416, 50);
            frame.Add(input);
            ActionButton("Send friend request", 340, () => FriendsPage(input.value.Trim()));
            try {
                var service = FriendsService.Instance;
                if (!friendsReady) {
                    await service.InitializeAsync();
                    friendsReady = true;
                }
                if (!string.IsNullOrEmpty(add)) await service.AddFriendAsync(add);
                await service.ForceRelationshipsRefreshAsync();
                if (ticket != page) return;
                status.text = string.IsNullOrEmpty(add) ? "Invite a friend to a same-seed duel." : "Request processed";
                var list = ListArea(425, 364);
                foreach (var relation in service.IncomingFriendRequests) {
                    string id = relation.Member.Id;
                    Row(list, "Accept   " + id, () => FriendsPage(id));
                }
                foreach (var relation in service.Friends) {
                    string id = relation.Member.Id;
                    Row(list, "Duel   " + id, () => LoadDuels("invite", id));
                }
            }
            catch (Exception ex) {
                Debug.LogWarning(ex.Message);
                if (ticket == page) status.text = "Check your connection and player ID.";
            }
        }
    }
}
