using Unity.Burst;
using Unity.Entities;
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
            void Execute(ref LocalTransform pose, ref PhysicsVelocity velocity, in SuikaItem item) {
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
            foreach (var (gain, entity) in SystemAPI.Query<ScoreEvent>().WithEntityAccess()) {
                commands.DestroyEntity(entity);
                if (!playing) continue;
                score.Value += gain.Amount;
                run.Merges++;
                effects.Add(new VaultFx {
                    Position = gain.Position, Amount = gain.Amount, Tier = gain.Tier, Chain = gain.ChainDepth
                });
                if (gain.ChainDepth == 2) run.Combos++;
            }
            if (!playing) return;
            score.Value += (config.NextSpawnIndex - run.Drops) * config.DropPoints;
            run.Drops = config.NextSpawnIndex;
            SystemAPI.SetSingleton(score);
            SystemAPI.SetSingleton(run);
        }
    }
}
