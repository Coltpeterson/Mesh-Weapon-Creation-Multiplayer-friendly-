using System;
using UnityEngine;

namespace MeshWeaponSystem.MeshSystem
{
    /// <summary>
    /// Enumerates all supported material types.
    /// Each entry maps to a <see cref="MaterialDefinition"/> that supplies
    /// the colour, texture path, density, and hardness used by the rest of the system.
    /// Add new entries here when new materials are introduced.
    /// </summary>
    public enum MaterialType
    {
        Unknown = 0,
        Wood    = 1,
        Stone   = 2,
        Iron    = 3,
        Steel   = 4,
        Gold    = 5,
        Crystal = 6,
        Bone    = 7
    }

    /// <summary>
    /// Immutable description of a single material.
    /// Instances are created by <see cref="MaterialDefinitionTable"/> and should not
    /// be modified at runtime.
    /// </summary>
    [Serializable]
    public sealed class MaterialDefinition
    {
        [Tooltip("Human-readable name shown in UI and debug output.")]
        public string displayName;

        [Tooltip("Base albedo colour used when no texture is present.")]
        public Color baseColor;

        /// <summary>
        /// Resource-relative path used to load the material from Resources.
        /// E.g. \"Materials/Iron\" would load Assets/Resources/Materials/Iron.mat
        /// Leave empty to fall back to a plain colour material.
        /// </summary>
        [Tooltip("Path inside a Resources folder for the Unity Material asset.")]
        public string resourcePath;

        /// <summary>Mass per cubic unit (kg/m³), used for weight calculations.</summary>
        [Tooltip("Density in kg/m³.")]
        public float density;

        /// <summary>
        /// Mohs-scale-like hardness value (0–10).
        /// Higher values resist cutting / deformation more.
        /// </summary>
        [Range(0f, 10f)]
        [Tooltip("Hardness on an arbitrary 0–10 scale.")]
        public float hardness;

        /// <summary>
        /// Arbitrary toughness value controlling how many vertices can be displaced
        /// before the chunk fractures (future use).
        /// </summary>
        [Tooltip("Resistance to fracture (future use).")]
        public float toughness;

        public MaterialDefinition(
            string displayName,
            Color  baseColor,
            string resourcePath,
            float  density,
            float  hardness,
            float  toughness)
        {
            this.displayName  = displayName;
            this.baseColor    = baseColor;
            this.resourcePath = resourcePath;
            this.density      = density;
            this.hardness     = hardness;
            this.toughness    = toughness;
        }
    }

    /// <summary>
    /// Central registry that maps every <see cref="MaterialType"/> to its
    /// <see cref="MaterialDefinition"/>.
    /// Call <see cref="Get"/> to look up a definition; call <see cref="LoadMaterial"/>
    /// to obtain a Unity <see cref="Material"/> ready for use on a renderer.
    /// </summary>
    public static class MaterialDefinitionTable
    {
        // ---------------------------------------------------------------------------
        // Built-in definitions
        // ---------------------------------------------------------------------------
        private static readonly System.Collections.Generic.Dictionary<MaterialType, MaterialDefinition> s_Table =
            new System.Collections.Generic.Dictionary<MaterialType, MaterialDefinition>
            {
                {
                    MaterialType.Wood,
                    new MaterialDefinition(
                        "Wood",
                        new Color(0.55f, 0.35f, 0.18f),
                        "Materials/Wood",
                        700f, 2f, 3f)
                },
                {
                    MaterialType.Stone,
                    new MaterialDefinition(
                        "Stone",
                        new Color(0.60f, 0.60f, 0.60f),
                        "Materials/Stone",
                        2500f, 6f, 2f)
                },
                {
                    MaterialType.Iron,
                    new MaterialDefinition(
                        "Iron",
                        new Color(0.45f, 0.45f, 0.48f),
                        "Materials/Iron",
                        7874f, 7f, 5f)
                },
                {
                    MaterialType.Steel,
                    new MaterialDefinition(
                        "Steel",
                        new Color(0.65f, 0.67f, 0.72f),
                        "Materials/Steel",
                        8050f, 8f, 7f)
                },
                {
                    MaterialType.Gold,
                    new MaterialDefinition(
                        "Gold",
                        new Color(1.00f, 0.84f, 0.00f),
                        "Materials/Gold",
                        19300f, 3f, 1f)
                },
                {
                    MaterialType.Crystal,
                    new MaterialDefinition(
                        "Crystal",
                        new Color(0.80f, 0.95f, 1.00f, 0.75f),
                        "Materials/Crystal",
                        2650f, 7f, 2f)
                },
                {
                    MaterialType.Bone,
                    new MaterialDefinition(
                        "Bone",
                        new Color(0.93f, 0.89f, 0.79f),
                        "Materials/Bone",
                        1900f, 4f, 4f)
                },
                {
                    MaterialType.Unknown,
                    new MaterialDefinition(
                        "Unknown",
                        Color.magenta,
                        string.Empty,
                        1000f, 1f, 1f)
                }
            };

        // ---------------------------------------------------------------------------
        // Public API
        // ---------------------------------------------------------------------------

        /// <summary>Returns the <see cref="MaterialDefinition"/> for <paramref name="type"/>.</summary>
        public static MaterialDefinition Get(MaterialType type)
        {
            if (s_Table.TryGetValue(type, out MaterialDefinition def))
                return def;

            Debug.LogWarning($"[MaterialDefinitionTable] No definition found for {type}. Returning Unknown.");
            return s_Table[MaterialType.Unknown];
        }

        /// <summary>
        /// Loads and returns a Unity <see cref="Material"/> for <paramref name="type"/>.
        /// First tries <c>Resources.Load</c> using the definition's <c>resourcePath</c>.
        /// Falls back to a new plain-colour material if the resource is not found.
        /// </summary>
        public static Material LoadMaterial(MaterialType type)
        {
            MaterialDefinition def = Get(type);

            if (!string.IsNullOrEmpty(def.resourcePath))
            {
                Material loaded = Resources.Load<Material>(def.resourcePath);
                if (loaded != null)
                    return loaded;
            }

            // Fallback: create a runtime material with the base colour.
            Shader shader = Shader.Find("Standard")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Hidden/InternalErrorShader");

            if (shader == null)
            {
                Debug.LogError("[MaterialDefinitionTable] No suitable shader found for fallback material. " +
                               "Ensure at least one of: Standard, Universal Render Pipeline/Lit is included in the build.");
                return null;
            }

            Material fallback = new Material(shader);
            fallback.name  = def.displayName + "_Fallback";
            fallback.color = def.baseColor;
            return fallback;
        }
    }
}
