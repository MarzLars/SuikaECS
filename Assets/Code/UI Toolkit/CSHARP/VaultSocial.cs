using System;
using System.Threading.Tasks;
using Suika.Scripts.Core;
using Unity.Services.Friends;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        bool friendsReady;

        bool OnlinePage(string title, VaultSky.Scene look = VaultSky.Scene.Rival) {
            Page(title, look);
            ActionButton("Back", 811, Home);
            if (profile.Online) return true;
            Text("Sign in from the login screen to play online.", 400, 23, Cream, 90);
            return false;
        }

        async void Rankings(int offset) {
            if (!OnlinePage("Global leaderboard")) return;
            int ticket = page;
            var notice = Text("Loading scores…", 120, 20, Soft);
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
                    () => LoadDuels("challenge", metadata.id));
                button.SetEnabled(!string.IsNullOrEmpty(metadata?.id) && metadata.seed != 0 && metadata.version == rules.RulesVersion);
            }
            if (offset > 0) Box(ActionButton("Previous", 0, () => Rankings(offset - 6)), 60, 708, 190, 60);
            if (scores.Results.Count == 6) Box(ActionButton("Next", 0, () => Rankings(offset + 6)), 288, 708, 190, 60);
        }

        void Duels() => LoadDuels("list", "");

        async void LoadDuels(string action, string opponent) {
            if (!OnlinePage("Seeded multiplayer")) return;
            int ticket = page;
            var notice = Text(action == "list" ? "Loading rounds…" : "Finding a seed…", 118, 19, Soft, 66);
            var find = ActionButton("FIND A MATCH", 198, () => LoadDuels("find", ""), true);
            find.SetEnabled(action == "list");
            Pulse(find);
            Box(ActionButton("Friends", 0, () => FriendsPage()), 60, 276, 202, 58);
            Box(ActionButton("PostBox", 0, PostBox), 276, 276, 204, 58);
            Text("YOUR ROUNDS", 353, 18, Spray, 35);
            Text("Each defense earns 1.5x your score in PostBox.", 654, 18, Soft, 62);
            ActionButton("Refresh & retry uploads", 730, Duels);
            try {
                await profile.Sync();
                if (ticket != page) return;
                var matches = await profile.Matches(action, rules.RulesVersion, opponent);
                if (ticket != page) return;
                if (action != "list") {
                    if (matches.Length != 1 || matches[0].format != 3)
                        throw new InvalidOperationException("Update the VaultDuels endpoint.");
                    ShowChallenge(matches[0]);
                    return;
                }
                notice.text = "Beat a score for 2x cash. All other finishes pay 1x.";
                if (profile.pending.Count > 0) notice.text = "Some results are waiting to sync.";
                var list = ListArea(394, 254);
                if (matches.Length == 0) Text("Finish a round to publish your first score.", 464, 19, Soft, 68);
                foreach (var match in matches) {
                    if (match.expired || match.format != 3) continue;
                    if (match.invitation) {
                        Row(list, $"INVITE   •   Beat {match.theirs:N0}   >", () => LoadDuels("challenge", match.id));
                    } else if (match.mine < 0) {
                        var title = match.theirs < 0 ? "New seed   •   1x" : $"Beat {match.theirs:N0}   •   2x";
                        Row(list, "PLAY    " + title + "   >", () => ShowChallenge(match))
                            .SetEnabled(!profile.pending.Exists(r => r.id == match.id));
                    } else {
                        var line = new Label($"{(match.direct ? "Friends" : "Published")}   •   {match.mine:N0} pts    +{Cash(match.payout)}");
                        line.style.color = Cream;
                        line.style.fontSize = 19;
                        line.style.unityTextAlign = TextAnchor.MiddleCenter;
                        line.style.backgroundColor = Well;
                        line.style.height = 52;
                        line.style.flexShrink = 0;
                        line.style.marginBottom = 7;
                        list.Add(line);
                    }
                }
            }
            catch (Exception ex) {
                Debug.LogWarning(ex.Message);
                if (ticket != page) return;
                find.SetEnabled(true);
                notice.text = action == "challenge" ? "Score expired or already played. Find a new match." :
                    "Could not load matches. Tap Refresh to retry.";
            }
        }

        void ShowChallenge(VaultMatch match) {
            Page(match.theirs < 0 ? "Fresh seed" : "Rival found", VaultSky.Scene.Rival);
            var hasTarget = match.theirs >= 0;
            Token(frame, hasTarget ? 5 : 2, 270, 213, 120);
            Text(hasTarget ? "SCORE TO BEAT" : match.direct ? "SET A SCORE FOR YOUR FRIEND" : "NO RIVAL AVAILABLE", 292, 19, Spray);
            Heading(hasTarget ? match.theirs.ToString("N0") : "1x CASH", 342, 55, 82);
            Text(hasTarget ? "Beat this score for double cash. A tie or loss still earns your score in cash." :
                "Earn your score in cash and publish the round for other players to challenge.", 438, 22, Cream, 104);
            Text($"Seed  {match.seed}", 559, 18, Soft);
            var play = ActionButton(hasTarget ? "PLAY FOR 2x" : "PLAY FOR 1x", 654, () => {
                Start = new Request { id = match.id, seed = match.seed, competitive = true, target = match.theirs };
            }, true);
            play.SetEnabled(!profile.pending.Exists(r => r.id == match.id));
            Pulse(play);
            ActionButton("Back to matches", 756, Duels);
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

        async void FriendsPage(string add = "") {
            if (!OnlinePage("Friends")) return;
            int ticket = page;
            var status = Text("Loading friends…", 120, 18, Soft);
            ActionButton("Copy my player ID", 186, () => {
                GUIUtility.systemCopyBuffer = profile.player;
                status.text = "ID copied";
            });
            var input = new TextField("Player ID");
            input.style.fontSize = 18;
            input.labelElement.style.color = Cream;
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
