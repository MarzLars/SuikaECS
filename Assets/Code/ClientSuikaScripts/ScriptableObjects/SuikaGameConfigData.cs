using System;
using UnityEngine;

namespace SuikaScripts
{
    /// <summary>
    ///     ScriptableObject configuration for Suika game prefabs and their properties.
    ///     Inspired by Unity.DotsUISample's QuestData pattern.
    ///     The order of elements in the PrefabDefinitions array determines the tier (index 0 = tier 0, etc.)
    /// </summary>
    [CreateAssetMenu(fileName = "SuikaGameConfig", menuName = "Suika/Game Config")]
    public sealed class SuikaGameConfigData : ScriptableObject
    {
        [Min(1)] public int RulesVersion = 2;
        [Min(1)] public int SpawnTierCount = 3;
        [Min(0)] public int DropPoints = 1;
        [Min(1)] public int BadgeCombos = 10;
        [Min(0)] public int ShardsPerCombo = 1;
        [Min(1)] public int PreviewCost = 1;
        [Min(1)] public int FastDropCost = 5;
        [Min(0)] public float FastDropSpeed = 6f;

        [Header("Wombo Combo")]
        [Tooltip("Merge chain length that starts the coin spray.")] [Min(2)] public int WomboChain = 3;
        [Min(0.5f)] public float WomboSeconds = 5f;
        [Tooltip("Time each merge adds while spraying.")] [Min(0)] public float WomboSecondsPerMerge = 0.1f;
        [Tooltip("Longest a spray can last, bonus time included.")] [Min(0.5f)] public float WomboMaxSeconds = 10f;
        [Min(1)] public float SprayPerSecond = 30f;

        [Header("Prefab Definitions (Order determines tier level)")]
        [Tooltip("Array of prefab definitions. Tier is determined by array index (0-based).")]
        public SuikaPrefabDefinition[] PrefabDefinitions = Array.Empty<SuikaPrefabDefinition>();

        [Header("Burst Bubble Configurations")]
        [Tooltip("Reusable burst presets that can be selected by prefab tiers with BurstOnMerge enabled.")]
        public SuikaPopConfig[] BurstBubbleConfigs = Array.Empty<SuikaPopConfig>();
    }

    /// <summary>
    ///     Defines properties for a single prefab tier.
    ///     Tier is determined by the array index in SuikaGameConfigData.PrefabDefinitions
    /// </summary>
    [Serializable]
    public sealed class SuikaPrefabDefinition
    {
        [Tooltip("The prefab to spawn for this tier")]
        public GameObject Prefab;

        [Tooltip("Shape type: 0 = Sphere, 1 = Cylinder")] [Range(0, 1)]
        public byte Shape = DropperSpawnSequenceService.SphereShape;

        public float Scale = 0.5f;

        [Tooltip("Color for this tier. Requires a Material with _BaseColor support.")]
        public Color Color = Color.white;

        [Tooltip("Score points awarded when this tier merges")] [Min(0)]
        public int ScoreValue;
        [Tooltip("Zero uses the tier score.")] [Min(0)] public int CashOutValue;

        [Tooltip(
            "If enabled, merging two items of this tier spawns the burst spheres instead of normal merge promotion.")]
        public bool BurstOnMerge;

        [Tooltip("Index into Burst Configurations. Used only when BurstOnMerge is enabled.")] [Min(0)]
        public int PoppedBubbleConfigIndex;
    }

    [Serializable]
    public sealed class SuikaPopConfig
    {
        [Tooltip("Friendly label for identifying this burst configuration in the inspector.")]
        public string Name = "PoppedBubble";

        [Tooltip("How many non-mergeable spheres this burst spawns.")] [Min(0)]
        public int SphereCount = 8;

        [Tooltip("Optional custom sphere prefab for this burst. If empty, a sphere tier prefab is used.")]
        public GameObject SpherePrefab;

        [Tooltip("Multiplier applied to burst sphere size when spawned.")] [Min(0.01f)]
        public float SphereSize = 1f;

        [Tooltip("Radius around the merge point where burst spheres are spawned.")] [Min(0f)]
        public float Radius = 0.6f;

        [Tooltip("Seconds after spawn before burst spheres are forced into sleep behavior.")] [Min(0f)]
        public float SleepDelaySeconds = 3f;
    }
}