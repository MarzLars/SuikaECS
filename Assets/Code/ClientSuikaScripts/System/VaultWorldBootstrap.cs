using Unity.Entities;
using UnityEngine;

/// <summary>
/// Gives the default world its systems when startup left it empty.
/// Netcode for GameObjects' UnifiedBootstrap reports the default world as handled without adding any systems,
/// so subscenes never stream in and MergeGame stays blank. Does nothing once the systems exist.
/// </summary>
static class VaultWorldBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void EnsureSystems()
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated || world.GetExistingSystemManaged<InitializationSystemGroup>() != null)
            return;

        DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world,
            DefaultWorldInitialization.GetAllSystemTypeIndices(WorldSystemFilterFlags.Default));
        if (!ScriptBehaviourUpdateOrder.IsWorldInCurrentPlayerLoop(world))
            ScriptBehaviourUpdateOrder.AppendWorldToCurrentPlayerLoop(world);
    }
}
