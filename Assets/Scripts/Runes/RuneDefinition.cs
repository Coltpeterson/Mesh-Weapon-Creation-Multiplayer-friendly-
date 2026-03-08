using System;
using System.Collections.Generic;
using MeshWeaponSystem;
using UnityEngine;

namespace MeshWeaponSystem.Runes
{
    /// <summary>
    /// Represents the type/category of a rune.
    /// Extend this enum when the rune system is implemented.
    /// </summary>
    public enum RuneType
    {
        None = 0,

        // --- Elemental ---
        Fire    = 10,
        Ice     = 11,
        Thunder = 12,
        Earth   = 13,
        Wind    = 14,

        // --- Physical ---
        Sharpness  = 20,
        Durability = 21,
        Weight     = 22,

        // --- Magical ---
        Enchant = 30,
        Curse   = 31,
        Ward    = 32
    }

    /// <summary>
    /// A single rune slot that can be carved into a mesh chunk.
    ///
    /// Runes are a <b>future feature</b>: this class defines the data model and
    /// serialisation contract so that <see cref="MeshWeaponSystem.MeshSystem.MeshChunkData"/>
    /// can already store rune IDs without requiring any gameplay logic to be in place.
    ///
    /// When the rune system is implemented, add behaviour here (visual FX trigger,
    /// stat modifier application, cooldown management, etc.).
    /// </summary>
    [Serializable]
    public sealed class RuneDefinition
    {
        // ---------------------------------------------------------------------------
        // Identity
        // ---------------------------------------------------------------------------

        /// <summary>Unique identifier for this rune instance (GUID string).</summary>
        public string runeId;

        /// <summary>Category / type of this rune.</summary>
        public RuneType runeType;

        /// <summary>Human-readable name.</summary>
        public string displayName;

        // ---------------------------------------------------------------------------
        // Property modifiers (future use)
        // ---------------------------------------------------------------------------

        /// <summary>Additive modifier applied to the chunk's hardness stat.</summary>
        [Tooltip("Additive hardness modifier (future use).")]
        public float hardnessModifier;

        /// <summary>Additive modifier applied to the chunk's weight/density.</summary>
        [Tooltip("Additive density modifier (future use).")]
        public float densityModifier;

        /// <summary>
        /// Scalar multiplier applied to elemental damage dealt with this chunk.
        /// 1.0 = no change; 2.0 = double elemental damage.
        /// </summary>
        [Tooltip("Elemental damage multiplier (future use).")]
        public float elementalMultiplier;

        // ---------------------------------------------------------------------------
        // Visual / spatial placement on the chunk
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Normalised position on the chunk's mesh surface where the rune glyph
        /// should be rendered (0,0,0 = origin; future use).
        /// </summary>
        public MeshWeaponSystem.MeshSystem.SerializableVector3 surfacePosition;

        // ---------------------------------------------------------------------------
        // Constructors
        // ---------------------------------------------------------------------------

        public RuneDefinition()
        {
            runeId              = Guid.NewGuid().ToString();
            runeType            = RuneType.None;
            displayName         = "Unnamed Rune";
            hardnessModifier    = 0f;
            densityModifier     = 0f;
            elementalMultiplier = 1f;
            surfacePosition     = new MeshWeaponSystem.MeshSystem.SerializableVector3(Vector3.zero);
        }

        public RuneDefinition(RuneType type, string name) : this()
        {
            runeType    = type;
            displayName = name;
        }

        public override string ToString() =>
            $"Rune[{runeType}] \"{displayName}\" id={StringUtils.ShortId(runeId)}";
    }

    // ---------------------------------------------------------------------------
    // Registry / lookup table
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Static registry of default rune templates.
    /// Use <see cref="CreateDefault"/> to get a pre-configured starting point for a
    /// rune of a given type.
    /// </summary>
    public static class RuneRegistry
    {
        private static readonly Dictionary<RuneType, RuneDefinition> s_Defaults =
            new Dictionary<RuneType, RuneDefinition>
            {
                { RuneType.Fire,        new RuneDefinition(RuneType.Fire,        "Fire Rune")        { elementalMultiplier = 1.5f } },
                { RuneType.Ice,         new RuneDefinition(RuneType.Ice,         "Ice Rune")         { elementalMultiplier = 1.5f } },
                { RuneType.Thunder,     new RuneDefinition(RuneType.Thunder,     "Thunder Rune")     { elementalMultiplier = 1.5f } },
                { RuneType.Earth,       new RuneDefinition(RuneType.Earth,       "Earth Rune")       { densityModifier = 500f } },
                { RuneType.Wind,        new RuneDefinition(RuneType.Wind,        "Wind Rune")        { densityModifier = -300f } },
                { RuneType.Sharpness,   new RuneDefinition(RuneType.Sharpness,   "Sharpness Rune")   { hardnessModifier = 2f } },
                { RuneType.Durability,  new RuneDefinition(RuneType.Durability,  "Durability Rune")  { hardnessModifier = 1f } },
                { RuneType.Weight,      new RuneDefinition(RuneType.Weight,      "Weight Rune")      { densityModifier = 1000f } },
                { RuneType.Enchant,     new RuneDefinition(RuneType.Enchant,     "Enchant Rune") },
                { RuneType.Curse,       new RuneDefinition(RuneType.Curse,       "Curse Rune") },
                { RuneType.Ward,        new RuneDefinition(RuneType.Ward,        "Ward Rune") },
            };

        /// <summary>
        /// Returns a new <see cref="RuneDefinition"/> based on the default template for
        /// <paramref name="type"/>, or a blank definition if no template exists.
        /// </summary>
        public static RuneDefinition CreateDefault(RuneType type)
        {
            if (s_Defaults.TryGetValue(type, out RuneDefinition template))
            {
                // Return a fresh copy so callers can customise it freely.
                return new RuneDefinition(template.runeType, template.displayName)
                {
                    hardnessModifier    = template.hardnessModifier,
                    densityModifier     = template.densityModifier,
                    elementalMultiplier = template.elementalMultiplier
                };
            }
            return new RuneDefinition(type, type.ToString());
        }

        /// <summary>All rune types that have registered default templates.</summary>
        public static IEnumerable<RuneType> RegisteredTypes => s_Defaults.Keys;
    }
}
