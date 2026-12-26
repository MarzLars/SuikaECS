using System;
using SuikaScripts;

namespace Suika.UI
{
    // Owned by one Endless attempt. Never serialized into a profile or sent to multiplayer.
    internal sealed class EndlessRun
    {
        public enum Perk { Drop, Merge, Combo, Board, Score }
        enum Phase { Playing, Choosing, Closed }

        readonly Random random;
        readonly Perk[] deck = (Perk[])Enum.GetValues(typeof(Perk));
        readonly int[] levels = new int[Enum.GetValues(typeof(Perk)).Length];
        Phase phase;

        public int Round { get; private set; } = 1;
        public long Stash { get; private set; }
        public long Combos { get; private set; }
        public Perk LastPick { get; private set; }

        public EndlessRun(uint seed) => random = new Random(unchecked((int)seed));
        public int Level(Perk perk) => levels[(int)perk];
        public Perk Offer(int index) => deck[index];

        // All percentages use just this board's base values. Carry never earns interest.
        public long Total(VaultRun board, int score, long remaining) {
            long earned = score + remaining
                + (long)board.Drops * Level(Perk.Drop)
                + 3L * board.Merges * Level(Perk.Merge)
                + 12L * board.Combos * Level(Perk.Combo)
                + remaining * Level(Perk.Board) / 2
                + (long)score * Level(Perk.Score) / 4;
            return Stash + earned;
        }

        public bool CanStop(long total) => phase == Phase.Playing && total > Stash;

        public bool Stop(long total, int combos) {
            if (!CanStop(total)) return false;
            phase = Phase.Choosing;
            Stash = total;
            Combos += combos;
            for (int i = 0; i < 3; i++) {
                int j = random.Next(i, deck.Length);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
            return true;
        }

        public long Price(Perk perk) {
            // Limit prices on small pots so even a first-drop stop offers a choice.
            int cost = perk switch {
                Perk.Drop => 6,
                Perk.Merge => 8,
                Perk.Combo => 10,
                Perk.Board => 12,
                _ => 15
            };
            return Math.Min((Stash + 2) / 3, (long)cost * (1 + Level(perk)));
        }

        public bool Buy(Perk perk) {
            if (phase != Phase.Choosing || Array.IndexOf(deck, perk, 0, 3) < 0) return false;
            long cost = Price(perk);
            if (cost <= 0 || cost > Stash) return false;
            Stash -= cost;
            levels[(int)perk]++;
            LastPick = perk;
            Round++;
            phase = Phase.Playing;
            return true;
        }

        public long TakeCash() {
            if (phase != Phase.Choosing) return 0;
            long amount = Stash;
            Close();
            return amount;
        }

        public void Close() {
            phase = Phase.Closed;
            Stash = 0;
            Array.Clear(levels, 0, levels.Length);
        }
    }
}
