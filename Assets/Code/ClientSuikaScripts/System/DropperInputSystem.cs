using Code.InputHandling;
using Suika.UI;
using Unity.Entities;
using Unity.Mathematics;

namespace SuikaScripts
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(DropperSpawnSystem))]
    public partial struct DropperInputSystem : ISystem
    {
        public void OnCreate(ref SystemState state) {
            state.RequireForUpdate<SuikaGameState>();
            state.RequireForUpdate<SuikaGameConfig>();
            state.RequireForUpdate<DropperSpawnPoint>();
            state.RequireForUpdate<DropperAimConfig>();
            state.RequireForUpdate<EndSimulationEntityCommandBufferSystem.Singleton>();
        }

        public void OnUpdate(ref SystemState state) {
            if (SystemAPI.GetSingleton<Suika.UI.SuikaGameState>().State != Suika.UI.GameState.Playing ||
                UnityEngine.Time.frameCount <= SystemAPI.GetSingleton<VaultRun>().StartFrame + 1)
                return;

            var ecb = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>()
                .CreateCommandBuffer(state.WorldUnmanaged);

            float moveX = GameInput.GetMoveX();
            bool pointer = GameInput.ConsumePointer(out float aim, out bool drop);
            float deltaTime = SystemAPI.Time.DeltaTime;

            foreach (var (spawnPoint, aimConfig) in
                     SystemAPI.Query<RefRW<DropperSpawnPoint>, RefRO<DropperAimConfig>>())
                if (pointer)
                    spawnPoint.ValueRW.Position.x = math.lerp(aimConfig.ValueRO.MinX, aimConfig.ValueRO.MaxX, aim);
                else if (math.abs(moveX) > 0.001f) {
                    float nextX = spawnPoint.ValueRO.Position.x + moveX * aimConfig.ValueRO.MoveSpeed * deltaTime;
                    spawnPoint.ValueRW.Position.x = math.clamp(nextX, aimConfig.ValueRO.MinX, aimConfig.ValueRO.MaxX);
                }

            if (!drop && !GameInput.DropPressedThisFrame())
                return;

            if (SystemAPI.GetSingleton<VaultRun>().SprayLeft > 0f)
                return;

            var configEntity = SystemAPI.GetSingletonEntity<SuikaGameConfig>();
            if (SystemAPI.HasComponent<DropperInitialSpawnRequest>(configEntity))
                return;

            if (SystemAPI.HasComponent<DropperSpawnBlocked>(configEntity))
                return;

            ecb.AddComponent(configEntity, new DropperInitialSpawnRequest {
                Count = 1
            });
            SystemAPI.SetComponentEnabled<DropperPreviewReady>(configEntity, false);

            // Immediately destroy current preview entity so no visual residue remains during drop action.
            if (SystemAPI.TryGetSingletonEntity<DropperSpawnPoint>(out var spawnPointEntity))
                if (SystemAPI.HasComponent<DropperPreviewEntity>(spawnPointEntity)) {
                    var previewRef = SystemAPI.GetComponent<DropperPreviewEntity>(spawnPointEntity);
                    if (previewRef.Value != Entity.Null) {
                        ecb.DestroyEntity(previewRef.Value);
                        ecb.SetComponent(spawnPointEntity, new DropperPreviewEntity { Value = Entity.Null });
                    }
                }
        }
    }
}