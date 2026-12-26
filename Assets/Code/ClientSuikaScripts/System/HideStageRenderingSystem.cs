using Suika.UI;
using Unity.Entities;
using Unity.Rendering;

namespace SuikaScripts
{
    /// <summary>
    /// DockStage paints over the whole frame, so stop Entities Graphics drawing what nobody sees.
    /// Prefabs are tagged too, so spawned coins start hidden without a structural change.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup), OrderLast = true)]
    public partial struct HideStageRenderingSystem : ISystem
    {
        EntityQuery _visible;

        public void OnCreate(ref SystemState state) {
            _visible = new EntityQueryBuilder(Unity.Collections.Allocator.Temp)
                .WithAll<MaterialMeshInfo>()
                .WithNone<DisableRendering>()
                .WithOptions(EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities)
                .Build(ref state);
            state.RequireForUpdate<SuikaGameState>();
            state.RequireForUpdate(_visible);
        }

        public void OnUpdate(ref SystemState state) {
            state.EntityManager.AddComponent<DisableRendering>(_visible);
        }
    }
}
