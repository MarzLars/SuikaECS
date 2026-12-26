using System;
using SuikaScripts;

namespace Suika.UI
{
    // Owned by one Endless attempt. Never serialized into a profile or sent to multiplayer.
    internal sealed class EndlessRun
    {
        public enum Perk { Drop, Merge, Combo, Board, Score }
        enum Phase { Playing, Choosing, Overflowed, Closed }

        readonly Random random;
        readonly Perk[] deck = (Perk[])Enum.GetValues(typeof(Perk));
        readonly int[] levels = new int[Enum.GetValues(typeof(Perk)).Length];
        Phase phase;

        public int Round { get; private set; } = 1;
        public long Stash { get; private set; }
        public long Combos { get; private set; }
        public int Purchases { get; private set; }
        public decimal Multiplier { get; private set; } = 1m;
        public long BlockSize { get; private set; } = 10;
        public decimal BlockBonus => Round == 1 ? .1m : BlockSize / 10m;
        public decimal NextMultiplier => 1m + (Stash / BlockSize) * BlockBonus;

        public EndlessRun(uint seed) => random = new Random(unchecked((int)seed));
        public int Level(Perk perk) => levels[(int)perk];
        public Perk Offer(int index) => deck[index];

        // Freeze the bonus on departure. Only new earnings (including perks) get multiplied.
        public long Total(VaultRun board, int score, long remaining) {
            long earned = score + remaining
                + (long)board.Drops * Level(Perk.Drop)
                + 3L * board.Merges * Level(Perk.Merge)
                + 12L * board.Combos * Level(Perk.Combo)
                + remaining * Level(Perk.Board) / 2
                + (long)score * Level(Perk.Score) / 4;
            if (earned <= 0) return Stash;
            // Large late-run bonuses can exceed both the wallet and decimal multiplication range.
            if (Multiplier >= (long.MaxValue - Stash) / (decimal)earned) return long.MaxValue;
            return Stash + (long)(earned * Multiplier);
        }

        public bool CanStop(long total) => phase == Phase.Playing && total > Stash;

        public bool Stop(long total, int combos) {
            if (!CanStop(total)) return false;
            phase = Phase.Choosing;
            Stash = total;
            Purchases = 0;
            Combos += combos;
            for (int i = 0; i < 3; i++) {
                int j = random.Next(i, deck.Length);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
            return true;
        }

        // The board overflowed. The pot can still be saved, but the run cannot go on.
        public bool Overflow(long total, int combos) {
            if (phase != Phase.Playing || total <= 0) return false;
            phase = Phase.Overflowed;
            Stash = total;
            Combos += combos;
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
            return Math.Min(Stash / 3 + (Stash % 3 == 0 ? 0 : 1), cost * (1L + Level(perk)));
        }

        public bool Buy(Perk perk) {
            if (phase != Phase.Choosing || Array.IndexOf(deck, perk, 0, 3) < 0) return false;
            long cost = Price(perk);
            if (cost <= 0 || cost > Stash) return false;
            Stash -= cost;
            levels[(int)perk]++;
            Purchases++;
            return true;
        }

        public bool Continue() {
            if (phase != Phase.Choosing) return false;
            Multiplier = NextMultiplier;
            // $10, $10, $100, $1,000 ... stop at the largest representable power of ten.
            if (Round >= 2 && BlockSize <= long.MaxValue / 10) BlockSize *= 10;
            Round++;
            phase = Phase.Playing;
            return true;
        }

        public long TakeCash() {
            if (phase is not (Phase.Choosing or Phase.Overflowed)) return 0;
            long amount = Stash;
            Close();
            return amount;
        }

        public void Close() {
            phase = Phase.Closed;
            Stash = 0;
            Multiplier = 1m;
            Purchases = 0;
            Array.Clear(levels, 0, levels.Length);
        }
    }
}
