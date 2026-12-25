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
        public string opponent;
        public bool expired;
    }

    [Serializable]
    internal sealed class VaultProfile
    {
        public int best;
        public long balance;
        public int shards;
        public bool badge;
        public bool preview;
        public bool fast;
        public bool fastEnabled;
        public bool motion = true;
        public bool invert;
        public float sensitivity = 0.7f;
        public List<VaultResult> pending = new();
        public List<string> settled = new();

        [NonSerialized] public string player;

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
            return data;
        }

        public void Save() {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public void Complete(VaultRun run, int score, SuikaGameConfig config, string matchId) {
            best = Math.Max(best, score);
            balance += score;
            shards += run.Combos * config.ShardsPerCombo;
            badge |= run.Combos >= config.BadgeCombos;
            if (player != "offline" && !run.FastDrop) {
                pending.Add(new VaultResult {
                    id = matchId, score = score, seed = config.Seed, version = config.RulesVersion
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
                        if (!string.IsNullOrEmpty(result.id)) {
                            await Matches("finish", result.version, result.id, result.score, result.seed);
                            result.id = "";
                            Save();
                        }
                        if (!result.published) {
                            await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardManager.DefaultLeaderboardId,
                                result.score, new AddPlayerScoreOptions {
                                    Metadata = new { result.seed, result.version }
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

        public async Task<VaultMatch[]> Matches(string action, int version, string id = "", int score = 0, uint seed = 0) {
            if (!Online) throw new InvalidOperationException("Sign in to play online.");
            var args = new Dictionary<string, object> {
                ["action"] = action, ["version"] = version, ["id"] = id,
                ["score"] = score, ["seed"] = seed
            };
            var matches = await CloudCodeService.Instance.CallEndpointAsync<VaultMatch[]>("VaultDuels", args);
            foreach (var match in matches) {
                if (match.bonus <= 0 || settled.Contains(match.id)) continue;
                settled.Add(match.id);
                balance += match.bonus;
                Save();
            }
            return matches;
        }
    }
}
