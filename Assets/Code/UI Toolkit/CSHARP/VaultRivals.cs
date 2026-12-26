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

            var cabinet = new VaultPanel(VaultPanel.Style.Cabinet);
            Box(cabinet, 8, 58, 524, 700);
            frame.Add(cabinet);
            var inside = new VaultPanel(VaultPanel.Style.Recess);
            Box(inside, 18, 132, 488, 550);
            cabinet.Add(inside);

            var plaque = new VaultPanel(VaultPanel.Style.Plaque);
            Box(plaque, 84, 22, 372, 66);
            frame.Add(plaque);
            var engraving = Text(L.T("box.plaque"), 26, 34, Brown, 58);
            Marker(engraving);

            // Key tags hang from the cabinet and choose the wall.
            string[] tags = { L.T("box.rivals"), L.T("box.friends"), L.T("box.rounds") };
            for (int i = 0; i < tags.Length; i++) {
                var target = (Shelf)i;
                bool active = target == shelf;
                var tag = new VaultButton(() => {
                    if (!roomBusy && target != shelf) Turn(() => Room(target));
                }, tags[i], active ? Primary : Ocean, 18);
                Box(tag, 32 + i * 161, 92, 154, 60);
                frame.Add(tag);
            }
            roomNotice = Text("", 156, 17, Soft, 36);

            var back = new VaultButton(() => Back(Home), L.T("box.lobby"), Ocean, 20);
            Box(back, 20, 836, 128, 62);
            frame.Add(back);
            var post = new VaultButton(() => Turn(PostBox), L.T("post.title"), Ocean, 20);
            Box(post, 392, 836, 128, 62);
            frame.Add(post);

            dial = new VaultDial(SpinDial);
            Box(dial, 189, 758, 162, 162);
            frame.Add(dial);
            var caption = Text(L.T("box.spin"), 918, 19, Gold, 30);
            Outline(caption, 1.5f, Brown);
            Pulse(dial);
            dial.SetEnabled(profile.Online);
            if (profile.Online) return true;
            roomNotice.text = L.T("box.closed");
            Text(L.T("box.signIn"), 400, 23, Cream, 90);
            return false;
        }

        async void Room(Shelf shelf, string add = "") {
            if (!RoomShell(shelf)) return;
            int ticket = page;
            roomNotice.text = L.T("box.unlocking");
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
                roomNotice.text = L.T("box.stuck");
                Box(ActionButton(L.T("box.retry"), 0, () => Turn(() => Room(shelf))), 130, 420, 280, 64);
            }
        }

        void Shelves() {
            shelves = new ScrollView(ScrollViewMode.Vertical);
            shelves.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Box(shelves, 32, 196, 480, 538);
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
            roomNotice.text = L.T(holders.Count == 0 ? "box.none" : "box.pick");
            var invitations = holders.FindAll(h => h.Match.direct);
            holders.RemoveAll(h => h.Match.direct);
            if (invitations.Count > 0) AddShelf(L.T("box.sent"), "", Hot, invitations);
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
            var header = new VaultPanel(VaultPanel.Style.Rail, ink);
            header.style.height = 38;
            header.style.flexShrink = 0;
            header.style.marginBottom = 7;
            if (tier >= 0) Token(header, tier, 26, 19, 32);
            Label Tag(string value, TextAnchor side) {
                var label = new Label(value) { pickingMode = PickingMode.Ignore };
                Inset(label, tier >= 0 ? 50 : 20, 0, 22, 3);
                Access.Size(label, 18);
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
            if (refused) roomNotice.text = L.T("box.badId");
            else if (!string.IsNullOrEmpty(add)) roomNotice.text = L.T("box.requested");
        }

        void FillFriendWall(List<string> friends, List<string> requests, VaultMatch[] rivals) {
            Shelves();
            roomNotice.text = L.T(friends.Count == 0 ? "box.handKey" : "box.openFriend");
            var holders = friends.ConvertAll(id => {
                var holder = HolderOf(id, Array.Find(rivals, m => m.opponent == id && m.format == 3));
                holder.Friend = true;
                return holder;
            });
            if (requests.Count > 0) {
                var grid = AddShelf(L.T("box.knocking"), "", Hot, new List<Holder>());
                foreach (var id in requests)
                    grid.Add(new VaultBox(() => Turn(() => Room(Shelf.Friends, id)), atlas,
                        profile.Known(id).Name, -1, L.T("box.letIn")));
            }
            AddTiers(holders);
            var empty = holders.FindAll(h => h.Score < 0);
            var last = AddShelf(L.T(empty.Count > 0 ? "box.noScore" : "box.spare"), "", Soft, empty);
            last.Add(new VaultBox(() => Turn(AddFriendPage), atlas, L.T("box.newFriend"), -1, L.T("box.add")));
        }

        void AddFriendPage() {
            if (!RoomShell(Shelf.Friends)) return;
            Text(L.T("box.cutKey"), 214, 30, Gold);
            Text(L.T("box.swap"), 268, 20, Cream, 90);
            ActionButton(L.T("box.copy"), 384, () => {
                GUIUtility.systemCopyBuffer = profile.player;
                roomNotice.text = L.T("box.copied");
            });
            var input = new TextField(L.T("box.friendId"));
            Access.Size(input, 18);
            input.labelElement.style.color = Cream;
            Box(input, 62, 478, 416, 50);
            frame.Add(input);
            ActionButton(L.T("box.sendKey"), 552, () => {
                string id = input.value.Trim();
                if (id.Length == 0) roomNotice.text = L.T("box.pasteFirst");
                else Turn(() => Room(Shelf.Friends, id));
            }, true);
            ActionButton(L.T("box.backFriends"), 644, () => Back(() => Room(Shelf.Friends)));
        }

        void FillRounds(VaultMatch[] rounds) {
            Shelves();
            roomNotice.text = L.T(profile.pending.Count > 0 ? "box.syncing" : "box.holdOff");
            int shown = 0;
            foreach (var match in rounds) {
                // Invitations already have their own shelf on the rivals wall.
                if (match.expired || match.format != 3 || match.invitation) continue;
                shown++;
                if (match.mine < 0) {
                    string goal = match.theirs < 0 ? L.T("box.freshGoal") : L.F("box.beatGoal", match.theirs.ToString("N0"));
                    Row(shelves, L.F("box.resume", goal), () => Turn(() => ShowSlip(match)))
                        .SetEnabled(!profile.pending.Exists(r => r.id == match.id));
                    continue;
                }
                var tier = ScoreTier.All[ScoreTier.Of(match.mine)];
                var line = new Label(L.F("box.line", tier.Name, match.mine.ToString("N0"), Cash(match.payout)));
                line.style.color = tier.Ink;
                Access.Size(line, 19);
                line.style.unityTextAlign = TextAnchor.MiddleCenter;
                line.style.backgroundColor = Well;
                line.style.height = 52;
                line.style.flexShrink = 0;
                line.style.marginBottom = 7;
                shelves.Add(line);
            }
            if (shown == 0) Text(L.T("box.first"), 400, 20, Soft, 68);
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
            if (notice != null) notice.text = L.T("box.opening");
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
            if (notice != null) notice.text = L.T("box.gone");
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
            roomNotice.text = L.T("box.listening");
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
                    roomNotice.text = L.T("box.jammed");
                    return;
                }
                int index = wall.FindIndex(w => w.holder.Id == found.opponent);
                Light(index < 0 ? null : wall[index].box);
                roomNotice.text = L.T(found.theirs < 0 ? "box.emptyFound" : "box.click");
                Haptics.Medium();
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
            var box = new VaultPanel(VaultPanel.Style.Cabinet);
            Box(box, 10, 34, 520, 880);
            frame.Add(box);
            var dark = new VaultPanel(VaultPanel.Style.Recess);
            Inset(dark, 38, 38, 38, 38);
            box.Add(dark);
            var paper = new VaultPanel(VaultPanel.Style.Slip);
            Box(paper, 50, 78, 440, height);
            paper.style.rotate = new Rotate(-1.2f);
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
            string rival = duel && !string.IsNullOrEmpty(match.opponent) ? profile.Known(match.opponent).Name : L.T("box.aRival");
            int tier = duel ? ScoreTier.Of(match.theirs) : -1;
            Slip(duel ? L.F("box.heldBy", rival.ToUpper()) : L.T("box.empty"), tier, 546);
            if (!duel) Token(frame, 1, 270, 196, 120);
            Ink(L.T(duel ? "box.toBeat" : match.direct ? "box.setFriend" : "box.leaveFirst"), 270, 20);
            var score = Ink(duel ? match.theirs.ToString("N0") : "?", 300, 66, 80);
            Access.Size(score, Mathf.Min(66, 560 / score.text.Length));
            if (duel) {
                Ink(L.F("box.shelf", ScoreTier.All[tier].Name), 380, 19);
                Ink(L.F("box.atLeast", Cash(ScoreTier.Payout(match.theirs + 1, true))), 424, 23);
                Ink(L.T("box.stillPays"), 458, 16);
            }
            else Ink(L.T("box.defend"), 414, 18, 60);
            Ink(TierLine(), 498, 15, 56);
            Ink(L.F("box.seed", match.seed), 556, 15);
            var play = ActionButton(L.T(duel ? "box.crack" : "box.set"), 640, () =>
                Go(Cut.Doors, () => Start = new Request {
                    id = match.id, seed = match.seed, competitive = true, target = match.theirs
                }, SeededScene(rival, match.theirs), 1.5f), true);
            play.SetEnabled(!profile.pending.Exists(r => r.id == match.id));
            Pulse(play);
            ActionButton(L.T("box.backBoxes"), 742, () => Back(Duels));
        }

        static string TierLine() {
            // Skip the base tier: everything below the first bonus simply pays 1x.
            var parts = new List<string>();
            for (int i = 1; i < ScoreTier.All.Length; i++)
                parts.Add($"{ScoreTier.All[i].Floor:N0}+ = {ScoreTier.All[i].Multiplier}");
            return string.Join("  •  ", parts.GetRange(0, 3)) + "\n" + string.Join("  •  ", parts.GetRange(3, 2));
        }

        void FriendSlip(Holder friend) {
            Slip(friend.Name.ToUpper(), friend.Score >= 0 ? ScoreTier.Of(friend.Score) : 1, 400);
            roomNotice = Ink(friend.Score >= 0 ? L.F("box.shelf", ScoreTier.All[ScoreTier.Of(friend.Score)].Name) : L.T("box.noScore"), 270, 20);
            var score = Ink(friend.Score >= 0 ? friend.Score.ToString("N0") : "?", 300, 60, 76);
            Access.Size(score, Mathf.Min(60, 560 / score.text.Length));
            Ink(L.T(friend.Match != null ? "box.open" : "box.noOpen"), 390, 18, 60);
            var beat = ActionButton(L.T("box.beatThis"), 520, () => Accept("challenge", friend.Match.id), true);
            beat.SetEnabled(friend.Match != null);
            ActionButton(L.T("box.private"), 616, () => Accept("invite", friend.Id));
            ActionButton(L.T("box.backFriends"), 742, () => Back(() => Room(Shelf.Friends)));
        }
    }

    /// <summary>A deposit box: nameplate, score and tier lock on a door that swings on its left hinge.</summary>
    internal sealed class VaultBox : Button
    {
        readonly VaultPanel door;

        public VaultBox(Action action, Texture2D atlas, string holder, int score, string label = null) : base(action) {
            text = "";
            int tier = ScoreTier.Of(score);
            var edge = score < 0 ? Shade(Steel, .25f) : ScoreTier.All[tier].Ink;
            var s = style;
            s.width = 146;
            s.height = 134;
            s.marginLeft = s.marginRight = 4;
            s.marginTop = 0;
            s.marginBottom = 9;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.backgroundColor = Color.black;
            Border(this, 0, Color.clear);
            Round(this, 9);

            var prize = new VaultToken(atlas);
            prize.Face(tier, 78);
            prize.Place(74, 64);
            Add(prize);

            door = new VaultPanel(VaultPanel.Style.Locker, edge);
            Inset(door, 0, 0, 0, 0);
            door.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(50));
            door.usageHints = UsageHints.DynamicTransform;
            Add(door);

            Label Line(VisualElement parent, string value, float size, Color color) {
                var line = new Label(value) { pickingMode = PickingMode.Ignore, enableRichText = false };
                Access.Size(line, size);
                line.style.color = color;
                line.style.unityTextAlign = TextAnchor.MiddleCenter;
                // Nameplates are too low for the marker.
                if (size > 16) Marker(line);
                line.style.whiteSpace = WhiteSpace.NoWrap;
                line.style.overflow = Overflow.Hidden;
                parent.Add(line);
                return line;
            }
            var plate = new VaultPanel(VaultPanel.Style.Plaque);
            Box(plate, 14, 11, 118, 27);
            door.Add(plate);
            Inset(Line(plate, holder, Mathf.Min(16, 165f / Mathf.Max(1, holder.Length)), Brown), 1, 0, 1, 0);
            string value = label ?? (score < 0 ? L.T("box.new") : score.ToString("N0"));
            var number = Line(door, value, Mathf.Min(27, 190f / value.Length), Cream);
            Box(number, 14, 42, 120, 36);
            Outline(number, 1.5f, Brown);
            var keyhole = Shape(Brown, 21);
            Box(keyhole, 53, 81, 42, 42);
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

        public void Glow(bool on) => door.Lit = on;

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
