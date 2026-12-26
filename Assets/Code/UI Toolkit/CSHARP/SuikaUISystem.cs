using Code.InputHandling;
using SuikaScripts;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;
using Suika.Scripts.Core;
using System;

namespace Suika.UI
{
    public sealed class SuikaPanelRoot : MonoBehaviour
    {
        PanelRenderer _panelRenderer;
        public VisualElement RootElement { get; private set; }
        public VisualTreeAsset LeaderboardEntryTemplate;

        void OnEnable() {
            _panelRenderer = GetComponent<PanelRenderer>();
            if (_panelRenderer != null) _panelRenderer.RegisterUIReloadCallback(OnUIReload);
        }

        void OnDisable() {
            if (_panelRenderer != null) _panelRenderer.UnregisterUIReloadCallback(OnUIReload);
            RootElement = null;
        }

        void OnUIReload(PanelRenderer renderer, VisualElement rootElement, int version) {
            _panelRenderer = renderer;
            RootElement = rootElement;
        }
    }

    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class SuikaUISystem : SystemBase
    {
        SuikaPanelRoot panel;
        VaultView view;
        EntityQuery pieces, previews, losses;
        VaultProfile profile;
        string matchId;
        EndlessRun endless;

        protected override void OnCreate() {
            RequireForUpdate<SuikaGameConfig>();
            RequireForUpdate<DropperSpawnPoint>();
            pieces = GetEntityQuery(ComponentType.ReadOnly<SuikaItem>(), ComponentType.Exclude<DropperPreviewTag>());
            previews = GetEntityQuery(typeof(DropperPreviewTag));
            losses = GetEntityQuery(typeof(GameOverEvent));
        }

        protected override void OnUpdate() {
            if (!panel) {
                var renderer = GameObject.Find("UIDocument")?.GetComponent<PanelRenderer>();
                if (!renderer) return;
                panel = renderer.GetComponent<SuikaPanelRoot>() ?? renderer.gameObject.AddComponent<SuikaPanelRoot>();
            }
            var root = panel.RootElement;
            if (root?.panel == null) return;
            var config = SystemAPI.GetSingleton<SuikaGameConfig>();
            var state = SystemAPI.GetSingleton<SuikaGameState>();
            if (view == null || view.Root != root || state.State == GameState.Init) {
                // The player can change account between visits to this scene.
                endless?.Close();
                endless = null;
                profile = VaultProfile.Load();
                view = new VaultView(root, profile, config);
                SystemAPI.SetSingleton(new SuikaGameState { State = GameState.Start });
                return;
            }
            view.Resize();
            if (view.Leave || view.Start != null) {
                var request = view.Start;
                view.Start = null;
                view.Leave = false;
                ResetBoard();
                endless?.Close();
                endless = null;
                if (request == null) {
                    SystemAPI.SetSingleton(new SuikaGameState { State = GameState.Start });
                    view.LeaveRun();
                    return;
                }
                config.NextSpawnIndex = 0;
                config.Seed = request.seed;
                matchId = request.id;
                SystemAPI.SetSingleton(config);
                var freshRun = new VaultRun {
                    Competitive = request.competitive,
                    Target = request.target,
                    Preview = request.competitive || profile.preview,
                    FastDrop = !request.competitive && profile.fast && profile.fastEnabled,
                    StartFrame = UnityEngine.Time.frameCount
                };
                SystemAPI.SetSingleton(freshRun);
                SystemAPI.SetSingleton(new SuikaScore());
                SystemAPI.SetSingleton(new SuikaGameState { State = GameState.Playing });
                GameInput.Calibrate();
                SystemAPI.GetSingletonBuffer<VaultFx>().Clear();
                if (!freshRun.Competitive) endless = request.continuation ?? new EndlessRun(request.seed);
                view.Play(freshRun, endless);
                return;
            }
            if (state.State != GameState.Playing) return;
            var score = SystemAPI.GetSingleton<SuikaScore>();
            var run = SystemAPI.GetSingleton<VaultRun>();
            var tiers = SystemAPI.GetSingletonBuffer<SuikaPrefabTierBuffer>(true);
            // Resolve overflow before accepting a button press from the same frame.
            bool overflow = !losses.IsEmptyIgnoreFilter;
            bool cashing = !overflow && !run.Competitive && view.CashRequested;
            view.CashRequested = false;
            if (overflow) {
                SystemAPI.SetSingleton(new SuikaGameState { State = GameState.GameOver });
                // Price the board before it is cleared, in case an ad saves the pot.
                EndlessRun salvage = null;
                if (!run.Competitive && endless != null && view.CanSalvage) {
                    long left = 0;
                    foreach (var item in SystemAPI.Query<RefRO<SuikaItem>>().WithNone<DropperPreviewTag>())
                        if (item.ValueRO.CanMerge != 0) left += tiers[item.ValueRO.Tier].CashOutValue;
                    if (endless.Overflow(endless.Total(run, score.Value, left), run.Combos)) salvage = endless;
                }
                if (!run.Competitive) score.Value = 0;
                SystemAPI.SetSingleton(score);
                ResetBoard();
                if (salvage == null) endless?.Close();
                endless = null;
                if (run.Competitive) profile.Complete(run, score.Value, config, matchId);
                view.Results(run, score.Value, matchId, salvage);
                return;
            }

            var point = SystemAPI.GetSingleton<DropperSpawnPoint>();
            var owner = SystemAPI.GetSingletonEntity<SuikaGameConfig>();
            foreach (var tier in tiers) view.SetSize(tier.Tier, tier.Scale);
            view.BeginFrame(config, run, point.Position.x,
                EntityManager.IsComponentEnabled<DropperPreviewReady>(owner));
            long remaining = 0;
            float countdown = float.PositiveInfinity;
            foreach (var (item, pose, entity) in SystemAPI.Query<RefRO<SuikaItem>,
                         RefRO<Unity.Transforms.LocalTransform>>().WithNone<DropperPreviewTag>().WithEntityAccess()) {
                var data = item.ValueRO;
                if (!run.Competitive && data.CanMerge != 0)
                    remaining += tiers[data.Tier].CashOutValue;
                var position = pose.ValueRO.Position;
                bool warning = SystemAPI.HasComponent<SuikaGameOverWarning>(entity);
                if (warning) {
                    var timer = SystemAPI.GetComponent<SuikaGameOverWarning>(entity);
                    // A coin that is only falling past the line is not a warning yet.
                    warning = timer.FlashElapsedSeconds >= 0.9f;
                    if (warning)
                        countdown = Mathf.Min(countdown, timer.SecondsRemaining);
                }
                var turn = pose.ValueRO.Rotation.value;
                float degrees = -2 * Mathf.Rad2Deg * Mathf.Atan2(turn.z, turn.w);
                view.Piece(entity, data, position.x, position.y,
                    data.CanMerge == 0 ? pose.ValueRO.Scale : tiers[data.Tier].Scale, degrees, warning, cashing);
            }
            var merges = SystemAPI.GetSingletonBuffer<VaultFx>();
            foreach (var merge in merges) view.Merge(merge);
            merges.Clear();
            long total = endless?.Total(run, score.Value, remaining) ?? score.Value;
            view.EndFrame(countdown, total, run, endless);
            if (!cashing || endless == null || !endless.Stop(total, run.Combos)) return;

            // Freeze the choice before resetting physics. Only Bank can credit this pot.
            SystemAPI.SetSingleton(new SuikaGameState { State = GameState.GameOver });
            ResetBoard();
            view.PlayCashOut(endless);
            endless = null;
        }

        void ResetBoard() {
            // Destroy roots individually so LinkedEntityGroup also removes child renderers.
            using var items = pieces.ToEntityArray(Unity.Collections.Allocator.Temp);
            foreach (var item in items) EntityManager.DestroyEntity(item);
            using var ghosts = previews.ToEntityArray(Unity.Collections.Allocator.Temp);
            foreach (var ghost in ghosts) EntityManager.DestroyEntity(ghost);
            EntityManager.DestroyEntity(losses);
            var owner = SystemAPI.GetSingletonEntity<SuikaGameConfig>();
            EntityManager.RemoveComponent<DropperSpawnBlocked>(owner);
            EntityManager.RemoveComponent<DropperInitialSpawnRequest>(owner);
            EntityManager.SetComponentEnabled<DropperPreviewReady>(owner, true);
            SystemAPI.SetSingleton(new DropperPreviewEntity());
            var point = SystemAPI.GetSingleton<DropperSpawnPoint>();
            point.Position.x = 0;
            SystemAPI.SetSingleton(point);
        }
    }
}
