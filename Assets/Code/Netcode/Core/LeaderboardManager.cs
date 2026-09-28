using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using Logger = Suika.Scripts.Utilities.Logger;

namespace Suika.Scripts.Core
{
    /// <summary>
    /// Handles global leaderboard submission and queries through Unity Leaderboards.
    /// </summary>
    public sealed class LeaderboardManager
    {
        public const string DefaultLeaderboardId = "Suika";

        readonly GameManagerUGS m_GameManagerUGS;
        readonly SeedManager m_SeedManager;

        public event Action<LeaderboardScoresPage> GlobalLeaderboardUpdated;

        public LeaderboardManager(GameManagerUGS gameManagerUGS, SeedManager seedManager)
        {
            m_GameManagerUGS = gameManagerUGS ?? throw new ArgumentNullException(nameof(gameManagerUGS));
            m_SeedManager = seedManager ?? throw new ArgumentNullException(nameof(seedManager));
            m_GameManagerUGS.MatchComplete += NotifyRunCompleted;
        }

        public int LastKnownSeed => m_SeedManager.LastSeed;

        public void NotifyRunCompleted(int score, int seed)
        {
            _ = SubmitScoreAsync(score, seed);
        }

        public async Task<LeaderboardEntry> SubmitScoreAsync(int score, int seed)
        {
            if (m_GameManagerUGS.IsOfflineMode)
            {
                Logger.LogDemo("Leaderboard submission skipped (Offline Mode).");
                return null;
            }

            try
            {
                EnsureAuthenticated();

                var result = await LeaderboardsService.Instance.AddPlayerScoreAsync(
                    DefaultLeaderboardId,
                    score,
                    new AddPlayerScoreOptions
                    {
                        Metadata = new { seed }
                    });

                Logger.LogDemo($"Leaderboard submitted. Rank={result.Rank} Score={result.Score}");
                return result;
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"Leaderboard score submission failed: {ex.Message}");
                return null;
            }
        }

        public async Task<LeaderboardScoresPage> GetGlobalLeaderboardAsync(int limit = 50, int offset = 0)
        {
            if (m_GameManagerUGS.IsOfflineMode || 
                UnityServices.State != ServicesInitializationState.Initialized || 
                !AuthenticationService.Instance.IsSignedIn)
            {
                return null;
            }

            try
            {
                // In some versions of Unity 6, LeaderboardsService.Instance may throw 
                // "The Leaderboards service has not been initialized" even if UnityServices.State is Initialized.
                // This is a known race condition when accessed immediately after initialization.
                var scores = await LeaderboardsService.Instance.GetScoresAsync(
                    DefaultLeaderboardId,
                    new GetScoresOptions
                    {
                        Limit = limit,
                        Offset = offset,
                        IncludeMetadata = true
                    });

                GlobalLeaderboardUpdated?.Invoke(scores);
                return scores;
            }
            catch (Exception ex)
            {
                // Check if it's the specific "not initialized" error and log a more helpful message
                if (ex.Message.Contains("not been initialized"))
                {
                    Logger.LogWarning("Leaderboards service is still initializing internally. Please try again in a moment.");
                }
                else
                {
                    Logger.LogWarning($"Leaderboards service failed: {ex.Message}");
                }
                return null;
            }
        }

        static void EnsureAuthenticated()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                throw new InvalidOperationException("Unity Services must be initialized before leaderboard calls.");

            if (!AuthenticationService.Instance.IsSignedIn)
                throw new InvalidOperationException("Unity Authentication sign-in required before leaderboard calls.");
        }
    }
}
