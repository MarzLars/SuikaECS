using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Friends;
using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;
using Random = UnityEngine.Random;

namespace Suika.UI
{
    // Matchmaking happens in the box room. Every player is a deposit box, shelved by score tier.
    // The dial picks a box at random. Opening one shows the slip with the score to beat.
    internal sealed partial class VaultView
    {
        enum Shelf { Rivals, Friends, Rounds }

        /// <summary>A box on the wall. An id without a match can be invited but not challenged.</summary>
        sealed class Holder
        {
            public string Id, Name;
            public int Score = -1;
            public VaultMatch Match;
            public bool Friend;
        }

        bool friendsReady;
        const float SpinTime = 1.3f;
        readonly List<(Holder holder, VaultBox box)> wall = new();
        ScrollView shelves;
        Label roomNotice;
        VaultDial dial;
        bool roomBusy;

        void Duels() => Room(Shelf.Rivals);

        /// <summary>Draws the room and its fixtures. Returns false when the player is offline.</summary>
        bool RoomShell(Shelf shelf) {
            Clear();
            Arrive("Boxes " + shelf, VaultSky.Scene.Rival);
            wall.Clear();
            roomBusy = false;
            shelves = null;
            dial = null;

            var cabinet = Shape(Steel, 8);
            Box(cabinet, 14, 62, 512, 690);
            Border(cabinet, 5, Brown);
            frame.Add(cabinet);
            var inside = Shape(Shade(Steel, -.62f), 4);
            Inset(inside, 9, 92, 9, 9);
            cabinet.Add(inside);
            for (int i = 0; i < 4; i++) {
                var rivet = Shape(Brass, 7);
                Box(rivet, i % 2 == 0 ? 8 : 480, i < 2 ? 8 : 662, 13, 13);
                cabinet.Add(rivet);
            }

            var plaque = Shape(Brass, 5);
            Box(plaque, 96, 26, 348, 62);
            Border(plaque, 4, Shade(Brass, -.45f));
            frame.Add(plaque);
            var engraving = Text("DEPOSIT BOXES", 28, 30, Brown, 58);
            Marker(engraving);

            // Key tags hang from the cabinet and choose the wall.
            string[] tags = { "RIVALS", "FRIENDS", "MY ROUNDS" };
            for (int i = 0; i < tags.Length; i++) {
                var target = (Shelf)i;
                bool active = target == shelf;
                var tag = new VaultButton(() => {
                    if (!roomBusy && target != shelf) Turn(() => Room(target));
                }, tags[i], active ? Primary : Ocean, 18);
                Box(tag, 32 + i * 161, 98, 154, 50);
                frame.Add(tag);
            }
            roomNotice = Text("", 156, 17, Soft, 36);

            var back = new VaultButton(() => Back(Home), "Lobby", Ocean, 20);
            Box(back, 20, 836, 128, 62);
            frame.Add(back);
            var post = new VaultButton(() => Turn(PostBox), "PostBox", Ocean, 20);
            Box(post, 392, 836, 128, 62);
            frame.Add(post);

            dial = new VaultDial(SpinDial);
            Box(dial, 189, 758, 162, 162);
            frame.Add(dial);
            var caption = Text("SPIN FOR A RIVAL", 918, 19, Gold, 30);
            Outline(caption, 1.5f, Brown);
            Pulse(dial);
            dial.SetEnabled(profile.Online);
            if (profile.Online) return true;
            roomNotice.text = "The box room is closed.";
            Text("Sign in from Account in the lobby to challenge other players.", 400, 23, Cream, 90);
            return false;
        }

        async void Room(Shelf shelf, string add = "") {
            if (!RoomShell(shelf)) return;
            int ticket = page;
            roomNotice.text = "Unlocking the shelves…";
            try {
                await profile.Sync();
                if (ticket != page) return;
                switch (shelf) {
                    case Shelf.Rivals: {
                        var matches = await profile.Matches("rivals", rules.RulesVersion);
                        await profile.LookUp(Array.ConvertAll(matches, m => m.opponent));
                        if (ticket == page) FillRivals(matches);
                        break;
                    }
                    case Shelf.Friends:
                        await FillFriends(ticket, add);
                        break;
                    default: {
                        var rounds = await profile.Matches("list", rules.RulesVersion);
                        if (ticket == page) FillRounds(rounds);
                        break;
                    }
                }
            }
            catch (Exception ex) {
                Debug.LogWarning(ex.Message);
                if (ticket != page) return;
                roomNotice.text = "The shelves are stuck.";
                Box(ActionButton("Try again", 0, () => Turn(() => Room(shelf))), 130, 420, 280, 64);
            }
        }

        void Shelves() {
            shelves = new ScrollView(ScrollViewMode.Vertical);
            shelves.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Box(shelves, 32, 196, 480, 538);
            // Slim brass rail. The default one is wide enough to push a box off each row.
            var rail = shelves.verticalScroller;
            rail.lowButton.style.display = rail.highButton.style.display = DisplayStyle.None;
            rail.style.width = rail.slider.style.width = 14;
            rail.style.minWidth = rail.slider.style.minWidth = 14;
            rail.style.backgroundColor = Brown;
            Border(rail, 0, Color.clear);
            rail.slider.style.marginTop = rail.slider.style.marginBottom = 0;
            foreach (var part in rail.Query(className: "unity-base-slider__tracker").ToList())
                part.style.display = DisplayStyle.None;
            foreach (var part in rail.Query(className: "unity-base-slider__dragger").ToList()) {
                part.style.width = 10;
                part.style.left = 2;
                part.style.backgroundColor = Brass;
                Border(part, 0, Color.clear);
            }
            frame.Add(shelves);
        }

        Holder HolderOf(string id, VaultMatch match) {
            var known = profile.Known(id);
            return new Holder {
                Id = id, Match = match, Name = known.Name,
                Score = match != null ? match.theirs : known.Best
            };
        }

        void FillRivals(VaultMatch[] matches) {
            Shelves();
            var holders = new List<Holder>();
            foreach (var match in matches)
                if (match.format == 3 && match.theirs >= 0) holders.Add(HolderOf(match.opponent, match));
            roomNotice.text = holders.Count == 0 ? "No boxes to crack yet. Spin to set the first score."
                : "Pick a box. Higher shelves pay more per point.";
            var invitations = holders.FindAll(h => h.Match.direct);
            holders.RemoveAll(h => h.Match.direct);
            if (invitations.Count > 0) AddShelf("SENT TO YOU", "", Hot, invitations);
            AddTiers(holders);
        }

        void AddTiers(List<Holder> holders) {
            for (int tier = ScoreTier.All.Length - 1; tier >= 0; tier--) {
                int group = tier;
                var members = holders.FindAll(h => h.Score >= 0 && ScoreTier.Of(h.Score) == group);
                if (members.Count == 0) continue;
                members.Sort((a, b) => b.Score.CompareTo(a.Score));
                var info = ScoreTier.All[tier];
                AddShelf($"{info.Name}  {info.Floor:N0}+", info.Bonus, info.Ink, members, tier);
            }
        }

        VisualElement AddShelf(string title, string note, Color ink, List<Holder> holders, int tier = -1) {
            var header = Shape(Brown, 4);
            header.style.height = 38;
            header.style.flexShrink = 0;
            header.style.marginBottom = 7;
            header.style.borderLeftWidth = 6;
            header.style.borderLeftColor = ink;
            if (tier >= 0) Token(header, tier, 26, 19, 32);
            Label Tag(string value, TextAnchor side) {
                var label = new Label(value) { pickingMode = PickingMode.Ignore };
                Inset(label, tier >= 0 ? 50 : 14, 0, 12, 0);
                label.style.fontSize = 18;
                label.style.color = ink;
                label.style.unityTextAlign = side;
                Marker(label);
                header.Add(label);
                return label;
            }
            Tag(title, TextAnchor.MiddleLeft);
            Tag(note, TextAnchor.MiddleRight);
            shelves.Add(header);

            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.flexShrink = 0;
            grid.style.marginBottom = 8;
            shelves.Add(grid);
            foreach (var holder in holders) {
                VaultBox box = null;
                box = new VaultBox(() => OpenBox(holder, box), atlas, holder.Name, holder.Score);
                grid.Add(box);
                wall.Add((holder, box));
            }
            return grid;
        }

        async Task FillFriends(int ticket, string add) {
            var service = FriendsService.Instance;
            if (!friendsReady) {
                await service.InitializeAsync();
                friendsReady = true;
            }
            bool refused = false;
            if (!string.IsNullOrEmpty(add)) {
                try { await service.AddFriendAsync(add); }
                catch (Exception ex) {
                    Debug.LogWarning(ex.Message);
                    refused = true;
                }
            }
            await service.ForceRelationshipsRefreshAsync();
            var names = new Dictionary<string, string>();
            foreach (var relation in service.Friends)
                names[relation.Member.Id] = relation.Member.Profile?.Name;
            var requests = new Dictionary<string, string>();
            foreach (var relation in service.IncomingFriendRequests)
                requests[relation.Member.Id] = relation.Member.Profile?.Name;
            var rivals = await profile.Matches("rivals", rules.RulesVersion);
            await profile.LookUp(new List<string>(names.Keys));
            if (ticket != page) return;
            profile.Remember(names);
            profile.Remember(requests);
            FillFriendWall(new List<string>(names.Keys), new List<string>(requests.Keys), rivals);
            if (refused) roomNotice.text = "That player ID did not work.";
            else if (!string.IsNullOrEmpty(add)) roomNotice.text = "Friend request processed.";
        }

        void FillFriendWall(List<string> friends, List<string> requests, VaultMatch[] rivals) {
            Shelves();
            roomNotice.text = friends.Count == 0 ? "Hand a key to a friend to fill this wall."
                : "Open a friend's box to beat or challenge them.";
            var holders = friends.ConvertAll(id => {
                var holder = HolderOf(id, Array.Find(rivals, m => m.opponent == id && m.format == 3));
                holder.Friend = true;
                return holder;
            });
            if (requests.Count > 0) {
                var grid = AddShelf("KNOCKING", "", Hot, new List<Holder>());
                foreach (var id in requests)
                    grid.Add(new VaultBox(() => Turn(() => Room(Shelf.Friends, id)), atlas,
                        profile.Known(id).Name, -1, "LET IN"));
            }
            AddTiers(holders);
            var empty = holders.FindAll(h => h.Score < 0);
            var last = AddShelf(empty.Count > 0 ? "NO SCORE YET" : "SPARE BOX", "", Soft, empty);
            last.Add(new VaultBox(() => Turn(AddFriendPage), atlas, "New friend", -1, "+ ADD"));
        }

        void AddFriendPage() {
            if (!RoomShell(Shelf.Friends)) return;
            Text("CUT A NEW KEY", 214, 30, Gold);
            Text("Swap player IDs with a friend. They get a box on your wall once both of you accept.", 268, 20, Cream, 90);
            ActionButton("Copy my player ID", 384, () => {
                GUIUtility.systemCopyBuffer = profile.player;
                roomNotice.text = "ID copied";
            });
            var input = new TextField("Friend's ID");
            input.style.fontSize = 18;
            input.labelElement.style.color = Cream;
            Box(input, 62, 478, 416, 50);
            frame.Add(input);
            ActionButton("SEND THE KEY", 552, () => {
                string id = input.value.Trim();
                if (id.Length == 0) roomNotice.text = "Paste a player ID first.";
                else Turn(() => Room(Shelf.Friends, id));
            }, true);
            ActionButton("Back to friends", 644, () => Back(() => Room(Shelf.Friends)));
        }

        void FillRounds(VaultMatch[] rounds) {
            Shelves();
            roomNotice.text = profile.pending.Count > 0 ? "Some results are waiting to sync."
                : "Hold off a challenger to earn 1.5x in PostBox.";
            int shown = 0;
            foreach (var match in rounds) {
                // Invitations already have their own shelf on the rivals wall.
                if (match.expired || match.format != 3 || match.invitation) continue;
                shown++;
                if (match.mine < 0) {
                    string goal = match.theirs < 0 ? "Fresh seed" : $"Beat {match.theirs:N0}";
                    Row(shelves, $"RESUME   •   {goal}   >", () => Turn(() => ShowSlip(match)))
                        .SetEnabled(!profile.pending.Exists(r => r.id == match.id));
                    continue;
                }
                var tier = ScoreTier.All[ScoreTier.Of(match.mine)];
                var line = new Label($"{tier.Name}   •   {match.mine:N0} pts    +{Cash(match.payout)}");
                line.style.color = tier.Ink;
                line.style.fontSize = 19;
                line.style.unityTextAlign = TextAnchor.MiddleCenter;
                line.style.backgroundColor = Well;
                line.style.height = 52;
                line.style.flexShrink = 0;
                line.style.marginBottom = 7;
                shelves.Add(line);
            }
            if (shown == 0) Text("Finish a round to leave your first score on the wall.", 400, 20, Soft, 68);
        }

        void OpenBox(Holder holder, VaultBox box) {
            if (roomBusy) return;
            if (holder.Friend) {
                roomBusy = true;
                Swing(box, () => Turn(() => FriendSlip(holder)));
                return;
            }
            Accept("challenge", holder.Match.id, box);
        }

        /// <summary>Asks the server for an attempt while the box swings open, then shows its slip.</summary>
        async void Accept(string action, string id, VaultBox box = null) {
            if (roomBusy) return;
            roomBusy = true;
            int ticket = page;
            var notice = roomNotice;
            if (notice != null) notice.text = "Opening the box…";
            var opening = new TaskCompletionSource<bool>();
            if (box != null) Swing(box, () => opening.TrySetResult(true));
            else opening.SetResult(true);
            VaultMatch match = null;
            try { match = One(await profile.Matches(action, rules.RulesVersion, id)); }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            // Let the door finish either way, or a fast refusal would leave it swinging open.
            await opening.Task;
            if (ticket != page) return;
            if (match != null) {
                Turn(() => ShowSlip(match));
                return;
            }
            roomBusy = false;
            box?.Swing(0);
            if (notice != null) notice.text = "That box is no longer open.";
        }

        static VaultMatch One(VaultMatch[] matches) => matches.Length == 1 && matches[0].format == 3
            ? matches[0] : throw new InvalidOperationException("Update the VaultDuels endpoint.");

        /// <summary>Opens a box door. The page is left alone if the player walks away first.</summary>
        void Swing(VaultBox box, Action opened) {
            float start = Time.unscaledTime;
            bool done = false;
            tickers.Add(() => {
                if (done) return;
                float t = Mathf.Clamp01((Time.unscaledTime - start) / .38f);
                box.Swing(1 - (1 - t) * (1 - t));
                if (t < 1) return;
                done = true;
                opened();
            });
        }

        /// <summary>Spins the dial while the server picks, running a light over the boxes until it stops.</summary>
        async void SpinDial() {
            if (roomBusy) return;
            roomBusy = true;
            var spinner = dial;
            float start = Time.unscaledTime, next = 0;
            VaultMatch found = null;
            bool failed = false, settled = false;
            VaultBox lit = null;
            void Light(VaultBox box) {
                lit?.Glow(false);
                lit = box;
                lit?.Glow(true);
            }
            roomNotice.text = "Listening for the click…";
            tickers.Add(() => {
                if (settled) return;
                float t = Time.unscaledTime - start;
                bool ready = (found != null || failed) && t >= SpinTime;
                // Reverse direction like a real combination.
                spinner.Turn = 300 * Mathf.Sin(t * 3.4f) + 90 * t;
                if (!ready) {
                    if (Time.unscaledTime < next || wall.Count == 0) return;
                    next = Time.unscaledTime + .07f + .06f * Mathf.Min(t, 2);
                    Light(wall[Random.Range(0, wall.Count)].box);
                    return;
                }
                settled = true;
                if (failed) {
                    Light(null);
                    roomBusy = false;
                    roomNotice.text = "The dial jammed. Spin again.";
                    return;
                }
                int index = wall.FindIndex(w => w.holder.Id == found.opponent);
                Light(index < 0 ? null : wall[index].box);
                roomNotice.text = found.theirs < 0 ? "An empty box. Set the first score." : "Click!";
                if (lit == null) {
                    Turn(() => ShowSlip(found));
                    return;
                }
                shelves.ScrollTo(lit);
                Swing(lit, () => Turn(() => ShowSlip(found)));
            });
            try { found = One(await profile.Matches("find", rules.RulesVersion)); }
            catch (Exception ex) {
                Debug.LogWarning(ex.Message);
                failed = true;
            }
        }

        /// <summary>The paper slip found inside an opened box.</summary>
        void Slip(string title, int tier, float height) {
            Clear();
            Arrive(title, VaultSky.Scene.Rival);
            roomBusy = false;
            var box = Shape(Steel, 8);
            Box(box, 14, 40, 512, 868);
            Border(box, 6, Brass);
            frame.Add(box);
            var dark = Shape(Color.black, 4);
            Inset(dark, 14, 14, 14, 14);
            box.Add(dark);
            var paper = Shape(Paper, 3);
            Box(paper, 50, 78, 440, height);
            paper.style.rotate = new Rotate(-1.2f);
            Border(paper, 2, Shade(Paper, -.35f));
            frame.Add(paper);
            if (tier >= 0) Token(frame, tier, 270, 196, 132);
            Ink(title, 92, 23);
        }

        Label Ink(string value, float y, int size, float height = 36) {
            var label = Text(value, y, size, Brown, height);
            Box(label, 72, y, 396, height);
            Marker(label);
            label.style.rotate = new Rotate(-1.2f);
            return label;
        }

        void ShowSlip(VaultMatch match) {
            bool duel = match.theirs >= 0;
            string rival = duel && !string.IsNullOrEmpty(match.opponent) ? profile.Known(match.opponent).Name : "A rival";
            int tier = duel ? ScoreTier.Of(match.theirs) : -1;
            Slip(duel ? $"HELD BY {rival.ToUpperInvariant()}" : "EMPTY BOX", tier, 520);
            if (!duel) Token(frame, 1, 270, 196, 120);
            Ink(duel ? "SCORE TO BEAT" : match.direct ? "SET A SCORE FOR YOUR FRIEND" : "LEAVE THE FIRST SCORE", 270, 20);
            var score = Ink(duel ? match.theirs.ToString("N0") : "?", 300, 66, 80);
            score.style.fontSize = Mathf.Min(66, 560 / score.text.Length);
            if (duel) {
                Ink($"{ScoreTier.All[tier].Name} SHELF", 380, 19);
                Ink($"Beat it: at least {Cash(ScoreTier.Payout(match.theirs + 1, true))}", 424, 23);
                Ink("Fall short and your score still pays", 458, 16);
            }
            else Ink("Your score pays by its tier. Defend it for 1.5x.", 414, 18, 60);
            Ink(TierLine(), 498, 15, 56);
            Ink($"Seed {match.seed}", 556, 15);
            var play = ActionButton(duel ? "CRACK IT FOR 2x" : "SET THE SCORE", 640, () =>
                Go(Cut.Doors, () => Start = new Request {
                    id = match.id, seed = match.seed, competitive = true, target = match.theirs
                }, SeededScene(rival, match.theirs), 1.5f), true);
            play.SetEnabled(!profile.pending.Exists(r => r.id == match.id));
            Pulse(play);
            ActionButton("Back to the boxes", 742, () => Back(Duels));
        }

        static string TierLine() {
            // Skip the base tier: everything below the first bonus simply pays 1x.
            var parts = new List<string>();
            for (int i = 1; i < ScoreTier.All.Length; i++)
                parts.Add($"{ScoreTier.All[i].Floor:N0}+ = {ScoreTier.All[i].Bonus.Replace(" cash", "")}");
            return string.Join("  •  ", parts.GetRange(0, 3)) + "\n" + string.Join("  •  ", parts.GetRange(3, 2));
        }

        void FriendSlip(Holder friend) {
            Slip(friend.Name.ToUpperInvariant(), friend.Score >= 0 ? ScoreTier.Of(friend.Score) : 1, 400);
            roomNotice = Ink(friend.Score >= 0 ? $"{ScoreTier.All[ScoreTier.Of(friend.Score)].Name} SHELF" : "NO SCORE YET", 270, 20);
            var score = Ink(friend.Score >= 0 ? friend.Score.ToString("N0") : "?", 300, 60, 76);
            score.style.fontSize = Mathf.Min(60, 560 / score.text.Length);
            Ink(friend.Match != null ? "This score is open. Beat it for double."
                : "No open score for you. Send a fresh seed.", 390, 18, 60);
            var beat = ActionButton("BEAT THIS SCORE", 520, () => Accept("challenge", friend.Match.id), true);
            beat.SetEnabled(friend.Match != null);
            ActionButton("Send a private challenge", 616, () => Accept("invite", friend.Id));
            ActionButton("Back to friends", 742, () => Back(() => Room(Shelf.Friends)));
        }
    }

    /// <summary>A deposit box: nameplate, score and tier lock on a door that swings on its left hinge.</summary>
    internal sealed class VaultBox : Button
    {
        readonly VisualElement door;
        readonly Color edge;

        public VaultBox(Action action, Texture2D atlas, string holder, int score, string label = null) : base(action) {
            text = "";
            int tier = ScoreTier.Of(score);
            edge = score < 0 ? Shade(Steel, .25f) : ScoreTier.All[tier].Ink;
            var s = style;
            s.width = 146;
            s.height = 134;
            s.marginLeft = s.marginRight = 4;
            s.marginTop = 0;
            s.marginBottom = 9;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.backgroundColor = Color.black;
            Border(this, 3, Brown);
            Round(this, 5);

            var prize = new VaultToken(atlas);
            prize.Face(tier, 78);
            prize.Place(74, 64);
            Add(prize);

            door = Shape(Steel, 3);
            Inset(door, 0, 0, 0, 0);
            Border(door, 3, edge);
            door.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(50));
            door.usageHints = UsageHints.DynamicTransform;
            Add(door);

            Label Line(VisualElement parent, string value, float size, Color color) {
                var line = new Label(value) { pickingMode = PickingMode.Ignore, enableRichText = false };
                line.style.fontSize = size;
                line.style.color = color;
                line.style.unityTextAlign = TextAnchor.MiddleCenter;
                // Nameplates are too low for the marker.
                if (size > 16) Marker(line);
                line.style.whiteSpace = WhiteSpace.NoWrap;
                line.style.overflow = Overflow.Hidden;
                parent.Add(line);
                return line;
            }
            var plate = Shape(Brass, 2);
            Box(plate, 9, 8, 116, 27);
            Border(plate, 2, Shade(Brass, -.45f));
            door.Add(plate);
            Inset(Line(plate, holder, Mathf.Min(16, 165f / Mathf.Max(1, holder.Length)), Brown), 1, 0, 1, 0);
            string value = label ?? (score < 0 ? "NEW" : score.ToString("N0"));
            var number = Line(door, value, Mathf.Min(27, 190f / value.Length), Cream);
            Box(number, 4, 40, 126, 36);
            Outline(number, 1.5f, Brown);
            var keyhole = Shape(Brown, 21);
            Box(keyhole, 46, 79, 42, 42);
            Border(keyhole, 3, Brass);
            door.Add(keyhole);
            if (score >= 0) {
                var badge = new VaultToken(atlas);
                badge.Face(tier, 30);
                badge.Place(18, 18);
                keyhole.Add(badge);
            }
            else {
                var slot = Shape(Brass, 2);
                Box(slot, 15, 7, 6, 22);
                keyhole.Add(slot);
            }
            RegisterCallback<PointerEnterEvent>(_ => Glow(true));
            RegisterCallback<PointerLeaveEvent>(_ => Glow(false));
            RegisterCallback<FocusInEvent>(_ => Glow(true));
            RegisterCallback<FocusOutEvent>(_ => Glow(false));
        }

        public void Glow(bool on) {
            Border(door, on ? 5 : 3, on ? Color.white : edge);
            door.style.backgroundColor = on ? Shade(Steel, .18f) : Steel;
        }

        /// <summary>0 is shut, 1 is open.</summary>
        public void Swing(float open) =>
            door.style.scale = new Scale(new Vector3(Mathf.Lerp(1, .09f, open), 1, 1));
    }

    /// <summary>The combination dial that finds a random rival.</summary>
    internal sealed class VaultDial : Button
    {
        readonly VisualElement knob;
        public float Turn { set => knob.style.rotate = new Rotate(value); }

        public VaultDial(Action action) : base(action) {
            text = "";
            var s = style;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            Border(this, 6, Brass);
            Round(this, 81);
            s.backgroundColor = Brown;
            knob = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            Inset(knob, 0, 0, 0, 0);
            knob.generateVisualContent += Draw;
            Add(knob);
            var pointer = Shape(Pointer, 2);
            Box(pointer, 71, -4, 8, 20);
            Add(pointer);
            RegisterCallback<PointerEnterEvent>(_ => Border(this, 6, Color.white));
            RegisterCallback<PointerLeaveEvent>(_ => Border(this, 6, Brass));
            RegisterCallback<FocusInEvent>(_ => Border(this, 6, Color.white));
            RegisterCallback<FocusOutEvent>(_ => Border(this, 6, Brass));
        }

        static readonly Color Pointer = new Color32(255, 32, 138, 255);

        void Draw(MeshGenerationContext context) {
            var pen = context.painter2D;
            var middle = knob.contentRect.center;
            float radius = knob.contentRect.width / 2;
            for (int i = 0; i < 40; i++) {
                float a = i * Mathf.PI / 20;
                var way = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                pen.lineWidth = i % 5 == 0 ? 4 : 2;
                pen.strokeColor = i == 0 ? Pointer : Cream;
                pen.BeginPath();
                pen.MoveTo(middle + way * radius * .93f);
                pen.LineTo(middle + way * radius * (i % 5 == 0 ? .74f : .82f));
                pen.Stroke();
            }
            void Disc(float r, Color color) {
                pen.fillColor = color;
                pen.BeginPath();
                pen.Arc(middle, radius * r, 0, 360);
                pen.Fill();
            }
            Disc(.64f, Shade(Brass, -.4f));
            Disc(.56f, Brass);
            pen.lineWidth = radius * .16f;
            pen.strokeColor = Brown;
            pen.BeginPath();
            pen.MoveTo(middle + new Vector2(0, -radius * .5f));
            pen.LineTo(middle + new Vector2(0, radius * .5f));
            pen.Stroke();
            Disc(.2f, Shade(Brass, .3f));
        }
    }
}
