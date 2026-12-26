using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Suika.Scripts.Core;
using SuikaScripts;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;

namespace Suika.UI
{
    [Serializable]
    internal sealed class VaultResult
    {
        public string id;
        public uint seed;
        public int version;
        public int score;
        public bool published;
        public string receipt;
        public bool confirmed;
    }

    [Serializable]
    internal sealed class VaultMatch
    {
        public string id;
        public uint seed;
        public int version;
        public int mine;
        public int theirs;
        public long bonus;
        public int format;
        public long payout;
        public bool invitation;
        public bool direct;
        public string opponent;
        public bool expired;
    }

    [Serializable]
    internal sealed class VaultProfile
    {
        public int best;
        public long balance;
        public int shards; // Legacy save field, consumed once on load.
        public bool badge;
        public bool preview;
        public bool fast;
        public bool fastEnabled;
        public bool motion = true;
        public bool invert;
        public bool calm;
        public float sensitivity = 0.7f;
        public List<VaultResult> pending = new();
        public List<string> settled = new();
        public List<string> claimReceipts = new();
        [NonSerialized] public VaultMatch[] mail = Array.Empty<VaultMatch>();
        [NonSerialized] public string lastRound;
        [NonSerialized] public long lastPayout;
        [NonSerialized] public bool lastExpired;
        [NonSerialized] Task refreshingMail;
        [NonSerialized] public bool mailUnavailable;

        [NonSerialized] public string player;
        [NonSerialized] readonly Dictionary<string, (string Name, int Best)> people = new();

        [NonSerialized] bool syncing;
        string Key => "NightVault.v2." + player;
        public bool Online => player != "offline" && UnityServices.State == ServicesInitializationState.Initialized &&
            AuthenticationService.Instance.IsSignedIn && AuthenticationService.Instance.PlayerId == player;

        public static VaultProfile Load() {
            var data = new VaultProfile { player = "offline" };
            if (GameSystemLocator.TryGet<GameManagerUGS>(out var manager) && !manager.IsOfflineMode &&
                UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn)
                data.player = AuthenticationService.Instance.PlayerId;
            if (PlayerPrefs.HasKey(data.Key))
                JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(data.Key), data);
            else if (data.player == "offline")
                data.best = new LocalStorageSystem().LoadPlayerData()?.HighScore ?? 0;
            if (data.shards > 0) {
                data.balance += data.shards;
                data.shards = 0;
                data.Save();
            }
            return data;
        }

        public void Save() {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public long BankEndless(EndlessRun run, int badgeCombos) {
            long payout = run.TakeCash();
            if (payout <= 0) return 0;
            balance = Math.Min(balance, long.MaxValue - payout) + payout;
            best = Math.Max(best, (int)Math.Min(int.MaxValue, payout));
            badge |= run.Combos >= badgeCombos;
            Save();
            return payout;
        }

        public void Complete(VaultRun run, int score, SuikaGameConfig config, string matchId) {
            if (!run.Competitive) return;
            best = Math.Max(best, score);
            badge |= run.Combos >= config.BadgeCombos;
            if (player != "offline") {
                lastRound = null;
                lastPayout = 0;
                lastExpired = false;
                pending.Add(new VaultResult {
                    id = matchId, score = score, seed = config.Seed, version = config.RulesVersion,
                    receipt = Guid.NewGuid().ToString("N")
                });
            }
            Save();
            _ = Sync();
        }

        public async Task RefreshBest() {
            if (!Online) return;
            try {
                var row = await LeaderboardsService.Instance.GetPlayerScoreAsync(LeaderboardManager.DefaultLeaderboardId);
                if (row != null && row.Score > best) {
                    best = (int)row.Score;
                    Save();
                }
            }
            catch (Exception ex) {
                Debug.LogWarning("Using the local best: " + ex.Message);
            }
        }

        public async Task Sync() {
            if (!Online || syncing) return;
            syncing = true;
            try {
                for (int i = 0; i < pending.Count;) {
                    var result = pending[i];
                    try {
                        if (!result.confirmed && !string.IsNullOrEmpty(result.id)) {
                            if (string.IsNullOrEmpty(result.receipt)) {
                                result.receipt = Guid.NewGuid().ToString("N");
                                Save();
                            }
                            var rows = await Matches("finish", result.version, result.id + ":" + result.receipt,
                                result.score, result.seed);
                            var round = Array.Find(rows, r => r.id == result.id && r.format == 3);
                            if (round == null) throw new InvalidOperationException("Score confirmation missing.");
                            lastRound = result.id;
                            lastExpired = round.expired && round.mine < 0;
                            if (lastExpired) {
                                pending.RemoveAt(i);
                                Save();
                                continue;
                            }
                            lastPayout = round.payout;
                            Credit("round:" + round.id, round.payout);
                            result.confirmed = true;
                            Save();
                        }
                        if (!result.published) {
                            await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardManager.DefaultLeaderboardId,
                                result.score, new AddPlayerScoreOptions {
                                    Metadata = new { result.seed, result.version, result.id }
                                });
                            result.published = true;
                            Save();
                        }
                        pending.RemoveAt(i);
                        Save();
                    }
                    catch (Exception ex) {
                        Debug.LogWarning("Result queued: " + ex.Message);
                        i++;
                    }
                }

            }
            finally { syncing = false; }
        }

        /// <summary>Name and best score of a player seen this session. Best is -1 until known.</summary>
        public (string Name, int Best) Known(string id) {
            if (people.TryGetValue(id ?? "", out var person)) return person;
            return (string.IsNullOrEmpty(id) ? "Guest" : "Guest " + id.Substring(Math.Max(0, id.Length - 4)), -1);
        }

        public void Remember(Dictionary<string, string> names) {
            foreach (var (id, name) in names)
                if (!string.IsNullOrEmpty(name)) people[id] = (ShortName(name), Known(id).Best);
        }

        // Unity appends #1234 to player names.
        static string ShortName(string name) {
            int tag = name.LastIndexOf('#');
            return tag > 0 ? name.Substring(0, tag) : name;
        }

        /// <summary>Reads names and best scores. Boxes still work with guest names when this fails.</summary>
        public async Task LookUp(IEnumerable<string> ids) {
            const int batch = 50;
            var missing = new List<string>(new HashSet<string>(ids));
            missing.RemoveAll(id => string.IsNullOrEmpty(id) || Known(id).Best >= 0);
            for (int i = 0; i < missing.Count; i += batch) {
                try {
                    var found = await LeaderboardsService.Instance.GetScoresByPlayerIdsAsync(
                        LeaderboardManager.DefaultLeaderboardId, missing.GetRange(i, Math.Min(batch, missing.Count - i)));
                    foreach (var row in found.Results)
                        people[row.PlayerId] = (string.IsNullOrEmpty(row.PlayerName) ? Known(row.PlayerId).Name
                            : ShortName(row.PlayerName), (int)row.Score);
                }
                catch (Exception ex) {
                    Debug.LogWarning("Names unavailable: " + ex.Message);
                    return;
                }
            }
        }

        public async Task<VaultMatch[]> Matches(string action, int version, string id = "", int score = 0, uint seed = 0) {
            if (!Online) throw new InvalidOperationException("Sign in to play online.");
            var args = new Dictionary<string, object> {
                ["action"] = action, ["version"] = version, ["id"] = id,
                ["score"] = score, ["seed"] = seed
            };
            return await CloudCodeService.Instance.CallEndpointAsync<VaultMatch[]>("VaultDuels", args);
        }

        bool Credit(string key, long amount) {
            if (amount <= 0 || settled.Contains(key)) return false;
            settled.Add(key);
            balance = Math.Min(balance, long.MaxValue - amount) + amount;
            return true;
        }

        public Task RefreshMail(int version) {
            if (!Online) return Task.CompletedTask;
            if (refreshingMail == null || refreshingMail.IsCompleted) refreshingMail = ReadMail(version);
            return refreshingMail;
        }

        async Task ReadMail(int version) {
            try {
                // Resolve an interrupted claim with the same receipt before refreshing the badge.
                foreach (var token in claimReceipts.ToArray()) await Redeem(token, version);
                mail = await Matches("inbox", version);
                mailUnavailable = false;
            }
            catch (Exception ex) {
                mailUnavailable = true;
                Debug.LogWarning("PostBox unavailable: " + ex.Message);
            }
        }

        public async Task<long> Claim(string id, int version) {
            var token = claimReceipts.Find(t => t.StartsWith(id + ":", StringComparison.Ordinal));
            if (token == null) {
                token = id + ":" + Guid.NewGuid().ToString("N");
                claimReceipts.Add(token);
                Save();
            }
            return await Redeem(token, version);
        }

        async Task<long> Redeem(string token, int version) {
            var rows = await Matches("claim", version, token);
            string id = token.Split(':')[0];
            var reward = Array.Find(rows, r => r.id == id);
            long paid = reward != null && Credit("mail:" + id, reward.bonus) ? reward.bonus : 0;
            claimReceipts.Remove(token);
            mail = Array.FindAll(mail, r => r.id != id);
            Save();
            return paid;
        }
    }
}
