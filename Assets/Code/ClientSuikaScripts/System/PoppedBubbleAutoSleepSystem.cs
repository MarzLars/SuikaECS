using Unity.Burst;
using Unity.Entities;
using Unity.Physics;
using Unity.Physics.Systems;

namespace SuikaScripts
{
    /// <summary>
    ///     Takes settled burst dust out of the physics world. It stays on the board, drawn but not simulated.
    /// </summary>
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateBefore(typeof(PhysicsSystemGroup))]
    [BurstCompile]
    public partial struct PoppedBubbleAutoSleepSystem : ISystem
    {
        public void OnCreate(ref SystemState state) {
            // Require a command buffer that runs at the beginning of the fixed-step so we
            // can apply static transitions before the physics simulation runs.
            state.RequireForUpdate<BeginFixedStepSimulationEntityCommandBufferSystem.Singleton>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state) {
            float deltaTime = SystemAPI.Time.DeltaTime;

            var ecbSingleton = SystemAPI.GetSingleton<BeginFixedStepSimulationEntityCommandBufferSystem.Singleton>();
            var ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged).AsParallelWriter();

            // Transitioning entities to static by removing velocity/mass components using ECB
            state.Dependency = new PoppedBubbleSleepJob {
                DeltaTime = deltaTime,
                ECB = ecb
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        [WithAll(typeof(PhysicsVelocity))] // Only process spheres that are currently dynamic
        partial struct PoppedBubbleSleepJob : IJobEntity
        {
            const float RestSpeed = 0.4f, MaxExtraSeconds = 3f;
            public float DeltaTime;
            public EntityCommandBuffer.ParallelWriter ECB;

            void Execute(Entity entity, [ChunkIndexInQuery] int chunkIndex, ref PoppedBubbleSleepTimer timer,
                in PhysicsVelocity velocity) {
                if (timer.IsSleeping != 0)
                    return;

                timer.SecondsRemaining -= DeltaTime;
                if (timer.SecondsRemaining > 0f)
                    return;

                // Wait for the piece to come to rest, so it does not hang in mid-air, but not forever.
                if (timer.SecondsRemaining > -MaxExtraSeconds &&
                    Unity.Mathematics.math.lengthsq(velocity.Linear) > RestSpeed * RestSpeed)
                    return;

                timer.IsSleeping = 1;
                ECB.RemoveComponent<PhysicsWorldIndex>(chunkIndex, entity);
                ECB.RemoveComponent<PhysicsVelocity>(chunkIndex, entity);
            }
        }
    }
}