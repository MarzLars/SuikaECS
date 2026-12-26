using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using UnityEngine.UIElements;

namespace Suika.UI
{
    public sealed class LeaderboardScreen : UIScreen
    {
        ScrollView m_LeaderboardList;
        Label m_StatusLabel;
        Button m_CloseButton;
        VisualTreeAsset m_EntryTemplate;

        public static LeaderboardScreen Instantiate(VisualElement parentElement, VisualTreeAsset entryTemplate) {
            var screen = CreateInstance<LeaderboardScreen>();
            screen.RootElement = parentElement;
            screen.m_EntryTemplate = entryTemplate;

            if (screen.RootElement != null) {
                screen.m_LeaderboardList = screen.RootElement.Q<ScrollView>("leaderboard__list");
                screen.m_StatusLabel = screen.RootElement.Q<Label>("leaderboard__status-label");
                screen.m_CloseButton = screen.RootElement.Q<Button>("leaderboard__close-button");

                if (screen.m_CloseButton != null) {
                    screen.m_CloseButton.clicked += screen.Hide;
                }
                screen.RootElement.style.display = DisplayStyle.None;
            }
            return screen;
        }

        [Serializable]
        private sealed class EntryMetadata {
            public uint seed;
        }

        public void SetStatus(string message, bool visible = true) {
            if (m_StatusLabel == null) return;
            m_StatusLabel.text = message;
            m_StatusLabel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Populate(LeaderboardScoresPage scores) {
            if (m_LeaderboardList == null) {
                Debug.LogError("[LeaderboardScreen] ScrollView 'leaderboard__list' is missing in UI!");
                return;
            }
            m_LeaderboardList.Clear();
            SetStatus("", false);

            if (scores == null || scores.Results == null || scores.Results.Count == 0) {
                SetStatus("No scores found yet.");
                return;
            }

            if (m_EntryTemplate == null) {
                m_EntryTemplate = Resources.Load<VisualTreeAsset>("LeaderboardEntry");
            }

            if (m_EntryTemplate == null) {
                SetStatus("UI Error: Entry template missing.");
                Debug.LogError("[LeaderboardScreen] LeaderboardEntry template is missing! Cannot populate scores.");
                return;
            }

            foreach (var entry in scores.Results) {
                var entryElement = m_EntryTemplate.Instantiate();
                if (entryElement == null) continue;

                var nameLabel = entryElement.Q<Label>("entry__name");
                var scoreLabel = entryElement.Q<Label>("entry__score");
                var challengeButton = entryElement.Q<Button>("entry__challenge-button");

                if (nameLabel != null) {
                    nameLabel.text = entry.PlayerName ?? "Anonymous";
                }
                if (scoreLabel != null) {
                    scoreLabel.text = ((int)entry.Score).ToString();
                }

                int scoreToBeat = (int)entry.Score;
                uint seed = 0;
                if (!string.IsNullOrEmpty(entry.Metadata)) {
                    try {
                        var meta = JsonUtility.FromJson<EntryMetadata>(entry.Metadata);
                        seed = meta.seed;
                    } catch (Exception) { /* ignore malformed metadata */ }
                }

                if (challengeButton != null) {
                    challengeButton.clicked += () => OnChallenge(scoreToBeat, seed);
                }

                m_LeaderboardList.Add(entryElement);
            }
        }

        void OnChallenge(int score, uint seed) {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world is not { IsCreated: true }) return;

            var entityManager = world.EntityManager;
            var entity = entityManager.CreateEntity();
            entityManager.AddComponentData(entity, new ChallengeEvent { ScoreToBeat = score, Seed = seed });
            entityManager.AddComponentData(entity, new Event());
            
            Hide();
        }
}
}
