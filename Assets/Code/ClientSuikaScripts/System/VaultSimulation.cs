using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;
using Suika.UI;

namespace SuikaScripts
{
    [BurstCompile]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PhysicsSystemGroup))]
    [UpdateBefore(typeof(SuikaMergeSystem))]
    public partial struct VaultPlaneSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state) {
            state.Dependency = new ProjectBodies().ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        partial struct ProjectBodies : IJobEntity
        {
            // Bounds a diverging solver before its values overflow.
            const float MaxSpeed = 20f, MaxSpin = 30f;

            void Execute(ref LocalTransform pose, ref PhysicsVelocity velocity, in SuikaItem item) {
                // A non-finite body corrupts the broadphase tree and takes the process down,
                // so repair it here, before the next physics step reads it.
                if (!math.all(math.isfinite(pose.Position)) || !math.all(math.isfinite(pose.Rotation.value)) ||
                    !math.all(math.isfinite(velocity.Linear)) || !math.all(math.isfinite(velocity.Angular))) {
                    if (!math.all(math.isfinite(pose.Position))) pose.Position = new float3(0f, 8f, 0f);
                    pose.Rotation = quaternion.identity;
                    velocity = default;
                    UnityEngine.Debug.Log("[Vault] repaired a non-finite body");
                }

                float speed = math.length(velocity.Linear), spin = math.length(velocity.Angular);
                if (speed > MaxSpeed) velocity.Linear *= MaxSpeed / speed;
                if (spin > MaxSpin) velocity.Angular *= MaxSpin / spin;
                if (item.CanMerge == 0) return;
                pose.Position.z = 0;
                velocity.Linear.z = 0;
                velocity.Angular.x = velocity.Angular.y = 0;
            }
        }
    }

    [UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
    [UpdateBefore(typeof(EndSimulationEntityCommandBufferSystem))]
    public partial struct VaultScoreSystem : ISystem
    {
        public void OnCreate(ref SystemState state) {
            state.RequireForUpdate<VaultRun>();
        }

        public void OnUpdate(ref SystemState state) {
            var config = SystemAPI.GetSingleton<SuikaGameConfig>();
            var run = SystemAPI.GetSingleton<VaultRun>();
            var score = SystemAPI.GetSingleton<SuikaScore>();
            var playing = SystemAPI.GetSingleton<SuikaGameState>().State == GameState.Playing;
            var commands = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>()
                .CreateCommandBuffer(state.WorldUnmanaged);
            var effects = SystemAPI.GetSingletonBuffer<VaultFx>();
            bool wazoo = false;
            foreach (var (gain, entity) in SystemAPI.Query<ScoreEvent>().WithEntityAccess()) {
                commands.DestroyEntity(entity);
                if (!playing) continue;
                score.Value += gain.Amount;
                run.Merges++;
                effects.Add(new VaultFx {
                    Position = gain.Position, Amount = gain.Amount, Tier = gain.Tier, Chain = gain.ChainDepth
                });
                if (gain.ChainDepth == 2) run.Combos++;

                wazoo |= gain.Wazoo;
                if (run.SprayLeft > 0f) {
                    // Merges keep the spray going, up to the configured maximum.
                    run.SprayLeft = math.min(run.SprayLeft + config.WomboSecondsPerMerge,
                        config.WomboMaxSeconds - run.SprayElapsed);
                }
                else if (gain.ChainDepth >= config.WomboChain) {
                    run.SprayLeft = config.WomboSeconds;
                    run.SprayElapsed = run.SprayPending = 0f;
                    effects.Add(new VaultFx { Position = gain.Position, Kind = VaultFxKind.Wombo });
                }
            }
            if (!playing) return;
            if (wazoo) PopBoard(ref state, commands, effects, ref score);
            score.Value += (config.NextSpawnIndex - run.Drops) * config.DropPoints;
            run.Drops = config.NextSpawnIndex;
            SystemAPI.SetSingleton(score);
            SystemAPI.SetSingleton(run);
        }

        /// <summary>Money Wazoo: cashes out every coin on the board and turns it into dust.</summary>
        void PopBoard(ref SystemState state, EntityCommandBuffer commands, DynamicBuffer<VaultFx> effects,
            ref SuikaScore score) {
            var tiers = SystemAPI.GetSingletonBuffer<SuikaPrefabTierBuffer>(true);
            effects.Add(new VaultFx { Kind = VaultFxKind.Wazoo });
            foreach (var (item, pose, entity) in SystemAPI.Query<RefRO<SuikaItem>, RefRO<LocalTransform>>()
                         .WithNone<DropperPreviewTag>().WithEntityAccess()) {
                // Non-mergeable items are already dust.
                if (item.ValueRO.CanMerge == 0) continue;
                score.Value += tiers[item.ValueRO.Tier].CashOutValue;
                effects.Add(new VaultFx {
                    Position = pose.ValueRO.Position, Tier = item.ValueRO.Tier, Kind = VaultFxKind.Popped
                });
                commands.DestroyEntity(entity);
            }

            // A popped coin may still be holding the drop gate shut.
            var owner = SystemAPI.GetSingletonEntity<SuikaGameConfig>();
            commands.RemoveComponent<DropperSpawnBlocked>(owner);
            commands.SetComponentEnabled<DropperPreviewReady>(owner, true);
        }
    }

    /// <summary>Wombo Combo: sprays small coins out of the dropper until the timer runs out.</summary>
    [UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
    [UpdateAfter(typeof(VaultScoreSystem))]
    [UpdateBefore(typeof(EndSimulationEntityCommandBufferSystem))]
    public partial struct VaultSpraySystem : ISystem
    {
        const int SmallTiers = 2;
        const int MaxLiveItems = 150;
        const int MaxSpawnsPerFrame = 2;
        /// <summary>Well below the floor. Anything here has left the case for good.</summary>
        const float KillHeight = -5f;

        float _nextLog, _worstFrame;

        public void OnCreate(ref SystemState state) {
            state.RequireForUpdate<VaultRun>();
            state.RequireForUpdate<SuikaPrefabTierBuffer>();
            state.RequireForUpdate<DropperSpawnPoint>();
        }

        public void OnUpdate(ref SystemState state) {
            if (SystemAPI.GetSingleton<SuikaGameState>().State != GameState.Playing) return;
            var run = SystemAPI.GetSingleton<VaultRun>();

            // Escaped or non-finite bodies stretch the broadphase tree, so remove them.
            var cleanup = new EntityCommandBuffer(Allocator.Temp);
            int coins = 0, dust = 0, removed = 0;
            foreach (var (item, pose, entity) in SystemAPI.Query<RefRO<SuikaItem>, RefRO<LocalTransform>>()
                         .WithNone<DropperPreviewTag>().WithEntityAccess()) {
                var position = pose.ValueRO.Position;
                if (!math.all(math.isfinite(position)) || position.y < KillHeight) {
                    cleanup.DestroyEntity(entity);
                    removed++;
                }
                else if (item.ValueRO.CanMerge != 0) coins++;
                else dust++;
            }
            cleanup.Playback(state.EntityManager);
            cleanup.Dispose();

            // Written to Editor.log as it happens, so the last lines survive a native crash.
            _worstFrame = math.max(_worstFrame, UnityEngine.Time.unscaledDeltaTime);
            if (removed > 0 || (UnityEngine.Time.unscaledTime >= _nextLog && (run.SprayLeft > 0f || dust > 0))) {
                UnityEngine.Debug.Log($"[Vault] coins={coins} dust={dust} removed={removed} " +
                                      $"spray={run.SprayLeft:0.0}s worstFrame={_worstFrame * 1000f:0}ms");
                _nextLog = UnityEngine.Time.unscaledTime + 0.5f;
                _worstFrame = 0f;
            }

            if (run.SprayLeft <= 0f) return;

            var config = SystemAPI.GetSingleton<SuikaGameConfig>();
            var commands = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>()
                .CreateCommandBuffer(state.WorldUnmanaged);
            var tiers = SystemAPI.GetSingletonBuffer<SuikaPrefabTierBuffer>(true);
            var point = SystemAPI.GetSingleton<DropperSpawnPoint>();
            float delta = SystemAPI.Time.DeltaTime;

            run.SprayLeft = math.max(0f, run.SprayLeft - delta);
            run.SprayElapsed += delta;
            // A slow frame must not dump a stack of overlapping coins, and the board has a ceiling.
            run.SprayPending = math.min(run.SprayPending + delta * config.SprayPerSecond,
                math.max(0, math.min(MaxSpawnsPerFrame, MaxLiveItems - coins)));

            // Spray coins leave the seeded drop sequence and drop score untouched.
            for (; run.SprayPending >= 1f; run.SprayPending--) {
                var random = Random.CreateFromIndex(config.Seed + (uint)run.Sprayed++);
                byte tier = (byte)random.NextInt(math.min(SmallTiers, tiers.Length));
                if (!DropperSpawnSequenceService.TryGetTierDefinition(tiers, tier, out var definition) ||
                    definition.PrefabEntity == Entity.Null)
                    continue;

                var coin = commands.Instantiate(definition.PrefabEntity);
                commands.SetComponent(coin, new SuikaColorOverride { Value = definition.Color });
                commands.SetComponent(coin, LocalTransform.FromPositionRotationScale(
                    point.Position + new float3(random.NextFloat(-0.25f, 0.25f), 0f, 0f),
                    quaternion.identity, definition.Scale));
                commands.RemoveComponent<PostTransformMatrix>(coin);
                commands.SetComponent(coin, new SuikaItem {
                    Tier = tier, Shape = definition.Shape, SpawnIndex = config.NextSpawnIndex, CanMerge = 1
                });
                commands.SetComponent(coin, new PhysicsVelocity {
                    Linear = new float3(random.NextFloat(-3f, 3f), random.NextFloat(-6f, -2f), 0f)
                });
            }

            SystemAPI.SetSingleton(run);
        }
    }
}
