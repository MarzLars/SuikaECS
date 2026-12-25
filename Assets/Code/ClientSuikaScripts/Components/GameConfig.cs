using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace SuikaScripts
{
    public struct SuikaGameConfig : IComponentData
    {
        public uint Seed;
        public int NextSpawnIndex;
        public int RulesVersion;
        public int SpawnTierCount;
        public int DropPoints;
        public int BadgeCombos;
        public int ShardsPerCombo;
        public int PreviewCost;
        public int FastDropCost;
        public float FastDropSpeed;
        public int WomboChain;
        public float WomboSeconds;
        public float WomboSecondsPerMerge;
        public float WomboMaxSeconds;
        public float SprayPerSecond;
    }

    public struct VaultRun : IComponentData
    {
        public int Drops;
        public int Merges;
        public int Combos;
        public int CashOut;
        public bool FastDrop;
        public bool Preview;
        public bool Competitive;
        public int Target;
        public int StartFrame;
        /// <summary>Seconds left in the Wombo Combo spray. Overflow is ignored while above zero.</summary>
        public float SprayLeft;
        public float SprayElapsed;
        public float SprayPending;
        public int Sprayed;
    }

    public enum VaultFxKind : byte
    {
        Merge,
        Wombo,
        Wazoo,
        Popped
    }

    /// <summary>Scored merges waiting for the UI to present them. The UI clears this each frame.</summary>
    [InternalBufferCapacity(8)]
    public struct VaultFx : IBufferElementData
    {
        public float3 Position;
        public int Amount;
        public byte Tier;
        public byte Chain;
        public VaultFxKind Kind;
    }

    public struct SuikaPopConfigBuffer : IBufferElementData
    {
        public int SphereCount;
        public Entity SpherePrefabEntity;
        public float SphereSize;
        public float Radius;
        public float SleepDelaySeconds;

        public static SuikaPopConfigBuffer Default => new() {
            SphereCount = 8,
            SpherePrefabEntity = Entity.Null,
            SphereSize = 1f,
            Radius = 0.6f,
            SleepDelaySeconds = 3f
        };
    }

    [MaterialProperty("_BaseColor")]
    public struct SuikaColorOverride : IComponentData
    {
        public float4 Value;
    }

    /// <summary>
    ///     Buffer containing all prefab tier definitions.
    ///     This allows flexible, data-driven configuration of any number of tiers.
    /// </summary>
    public struct SuikaPrefabTierBuffer : IBufferElementData
    {
        public byte Tier;
        public byte Shape;
        public Entity PrefabEntity;
        public float Scale;
        public float4 Color;
        public int ScoreValue;
        public int CashOutValue;
        public byte BurstOnMerge;
        public int BurstConfigIndex;
    }

    public struct DropperSpawnPoint : IComponentData
    {
        public float3 Position;
    }

    public struct DropperAimConfig : IComponentData
    {
        public float MoveSpeed;
        public float MinX;
        public float MaxX;
    }

    public struct DropperInitialSpawnRequest : IComponentData
    {
        public int Count;
    }

    public struct DropperStressTestConfig : IComponentData
    {
        public byte Enabled;
        public float SpawnIntervalSeconds;
        public float TimeSinceLastSpawnSeconds;
        public int SpawnCountPerInterval;
    }

    public struct DropperRaycastVisualConfig : IComponentData
    {
        public float MaxDistance;
        public int LayerMask;
    }

    public struct DropperPreviewEntity : IComponentData
    {
        public Entity Value;
    }

    public struct DropperPreviewState : IComponentData
    {
        public byte Tier;
        public byte Shape;
    }

    public struct DropperPreviewReady : IComponentData, IEnableableComponent
    { }

    public struct DropperPreviewTag : IComponentData
    { }

// When an item is spawned we add DroppedAwaitCollision to it so systems can wait
// for its first collision before allowing further drops.
    public struct DroppedAwaitCollision : IComponentData
    {
        public Entity OwnerConfigEntity;
    }

// Marker on the config entity to block further spawn until collision occurs.
    public struct DropperSpawnBlocked : IComponentData
    { }
}