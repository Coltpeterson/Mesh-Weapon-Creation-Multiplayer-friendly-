using System;
using MeshWeaponSystem;
using UnityEngine;

namespace MeshWeaponSystem.MeshSystem
{
    /// <summary>
    /// Represents a single detached, manipulable piece of mesh in the world.
    ///
    /// A <see cref="MeshChunk"/> GameObject requires:
    /// <list type="bullet">
    ///   <item><see cref="MeshFilter"/> – holds the live Unity Mesh.</item>
    ///   <item><see cref="MeshRenderer"/> – renders the mesh using the material
    ///         resolved from <see cref="materialType"/>.</item>
    ///   <item><see cref="MeshCollider"/> – optional; auto-created when
    ///         <see cref="useCollider"/> is true.</item>
    /// </list>
    ///
    /// Call <see cref="InitialiseFromData"/> to hydrate the chunk from a
    /// <see cref="MeshChunkData"/> snapshot (e.g., one received over the network or
    /// loaded from disk).  Call <see cref="SnapshotToData"/> to export the current
    /// state back to a <see cref="MeshChunkData"/> for storage or transmission.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class MeshChunk : MonoBehaviour
    {
        // ---------------------------------------------------------------------------
        // Inspector fields
        // ---------------------------------------------------------------------------

        [Tooltip("Material category for this chunk.  Changing this at runtime triggers a material reload.")]
        [SerializeField] private MaterialType _materialType = MaterialType.Wood;

        [Tooltip("When true a MeshCollider is added / kept in sync with the mesh.")]
        [SerializeField] private bool useCollider = true;

        // ---------------------------------------------------------------------------
        // Runtime state
        // ---------------------------------------------------------------------------

        private MeshFilter   _filter;
        private MeshRenderer _renderer;
        private MeshCollider _collider;

        /// <summary>Unique ID of this chunk — mirrors <see cref="MeshChunkData.chunkId"/>.</summary>
        public string ChunkId { get; private set; } = Guid.NewGuid().ToString();

        /// <summary>Network/player ID of the owner.</summary>
        public string OwnerId { get; set; } = string.Empty;

        /// <summary>The material type currently applied to this chunk.</summary>
        public MaterialType MaterialType
        {
            get => _materialType;
            set
            {
                if (_materialType == value) return;
                _materialType = value;
                ApplyMaterial();
            }
        }

        /// <summary>Direct access to the live mesh managed by the <see cref="MeshFilter"/>.</summary>
        public Mesh Mesh => _filter != null ? _filter.mesh : null;

        // ---------------------------------------------------------------------------
        // Events
        // ---------------------------------------------------------------------------

        /// <summary>Raised whenever the chunk's mesh is rebuilt or replaced.</summary>
        public event Action<MeshChunk> OnMeshChanged;

        // ---------------------------------------------------------------------------
        // Unity lifecycle
        // ---------------------------------------------------------------------------

        private void Awake()
        {
            _filter   = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();

            if (useCollider)
            {
                _collider = GetComponent<MeshCollider>();
                if (_collider == null)
                    _collider = gameObject.AddComponent<MeshCollider>();
            }

            ApplyMaterial();
        }

        private void OnValidate()
        {
            // Keep the material in sync when the inspector value changes in the Editor.
            if (_renderer != null)
                ApplyMaterial();
        }

        // ---------------------------------------------------------------------------
        // Public API — initialisation
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Hydrates this component from a <see cref="MeshChunkData"/> snapshot.
        /// This replaces any existing mesh and repositions the Transform.
        /// </summary>
        public void InitialiseFromData(MeshChunkData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            ChunkId  = data.chunkId;
            OwnerId  = data.ownerId;
            _materialType = data.materialType;

            // Build the Unity Mesh from the stored arrays.
            Mesh mesh = data.ToMesh();
            SetMesh(mesh);

            // Restore world transform.
            transform.position   = data.worldPosition.ToVector3();
            transform.eulerAngles = data.worldRotation.ToVector3();
            transform.localScale  = data.localScale.ToVector3();

            ApplyMaterial();
        }

        /// <summary>
        /// Exports the current state as a <see cref="MeshChunkData"/> snapshot.
        /// </summary>
        public MeshChunkData SnapshotToData()
        {
            MeshChunkData data = new MeshChunkData
            {
                chunkId      = ChunkId,
                ownerId      = OwnerId,
                materialType = _materialType
            };
            data.FromMesh(_filter.sharedMesh, transform, OwnerId, _materialType);
            data.chunkId = ChunkId; // preserve our ID — FromMesh doesn't touch it
            return data;
        }

        // ---------------------------------------------------------------------------
        // Public API — mesh manipulation
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Replaces the chunk's mesh with <paramref name="newMesh"/> and updates the
        /// collider if one is present.  Raises <see cref="OnMeshChanged"/>.
        /// </summary>
        public void SetMesh(Mesh newMesh)
        {
            if (newMesh == null) throw new ArgumentNullException(nameof(newMesh));

            _filter.mesh = newMesh;

            if (_collider != null)
            {
                _collider.sharedMesh = null;        // force refresh
                _collider.sharedMesh = newMesh;
            }

            OnMeshChanged?.Invoke(this);
        }

        /// <summary>
        /// Extracts a sub-mesh from <paramref name="sourceMesh"/> using only the
        /// vertices referenced by <paramref name="triangleIndices"/>, creates a new
        /// <see cref="MeshChunk"/> GameObject, and returns it.
        ///
        /// This models "a player takes a chunk of a tree".
        /// </summary>
        /// <param name="sourceMesh">The original mesh to carve from.</param>
        /// <param name="triangleIndices">
        ///   Indices into <c>sourceMesh.triangles</c> (must be a multiple of 3).
        /// </param>
        /// <param name="sourceTransform">Used to set the new chunk's world position.</param>
        /// <param name="matType">Material type to assign to the new chunk.</param>
        /// <param name="ownerNetId">Network ID of the extracting player.</param>
        public static MeshChunk ExtractChunk(
            Mesh        sourceMesh,
            int[]       triangleIndices,
            Transform   sourceTransform,
            MaterialType matType,
            string       ownerNetId)
        {
            if (sourceMesh       == null) throw new ArgumentNullException(nameof(sourceMesh));
            if (triangleIndices  == null) throw new ArgumentNullException(nameof(triangleIndices));
            if (triangleIndices.Length % 3 != 0)
                throw new ArgumentException("triangleIndices length must be a multiple of 3.", nameof(triangleIndices));

            Mesh subMesh = BuildSubMesh(sourceMesh, triangleIndices);

            // Create a new GameObject for the extracted chunk.
            string shortId = StringUtils.ShortId(Guid.NewGuid().ToString(), 6);
            GameObject go = new GameObject($"Chunk_{matType}_{shortId}");
            if (sourceTransform != null)
                go.transform.SetPositionAndRotation(sourceTransform.position, sourceTransform.rotation);

            MeshChunk chunk = go.AddComponent<MeshChunk>();
            chunk._materialType = matType;
            chunk.OwnerId       = ownerNetId ?? string.Empty;

            // Awake() will already have run; just set the mesh.
            chunk.SetMesh(subMesh);
            chunk.ApplyMaterial();

            return chunk;
        }

        // ---------------------------------------------------------------------------
        // Internal helpers
        // ---------------------------------------------------------------------------

        private void ApplyMaterial()
        {
            if (_renderer == null) return;
            Material mat = MaterialDefinitionTable.LoadMaterial(_materialType);
            _renderer.sharedMaterial = mat;
        }

        /// <summary>
        /// Builds a new sub-mesh from a subset of triangles in <paramref name="source"/>.
        /// Re-indexes vertices so only referenced ones are included.
        /// </summary>
        private static Mesh BuildSubMesh(Mesh source, int[] selectedTris)
        {
            int[]     srcTris  = source.triangles;
            Vector3[] srcVerts = source.vertices;
            Vector2[] srcUVs   = source.uv;
            Vector3[] srcNorms = source.normals;

            // Map old vertex index → new vertex index.
            var indexMap = new System.Collections.Generic.Dictionary<int, int>();

            var newVerts = new System.Collections.Generic.List<Vector3>();
            var newUVs   = new System.Collections.Generic.List<Vector2>();
            var newNorms = new System.Collections.Generic.List<Vector3>();
            var newTris  = new System.Collections.Generic.List<int>();

            foreach (int triIdx in selectedTris)
            {
                if (triIdx < 0 || triIdx >= srcTris.Length) continue;

                int oldIdx = srcTris[triIdx];
                if (!indexMap.TryGetValue(oldIdx, out int newIdx))
                {
                    newIdx = newVerts.Count;
                    indexMap[oldIdx] = newIdx;

                    newVerts.Add(srcVerts[oldIdx]);
                    if (srcUVs  != null && oldIdx < srcUVs.Length)  newUVs.Add(srcUVs[oldIdx]);
                    if (srcNorms != null && oldIdx < srcNorms.Length) newNorms.Add(srcNorms[oldIdx]);
                }
                newTris.Add(newIdx);
            }

            Mesh mesh = new Mesh
            {
                name        = "SubMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            mesh.vertices  = newVerts.ToArray();
            mesh.triangles = newTris.ToArray();
            if (newUVs.Count  == newVerts.Count) mesh.uv      = newUVs.ToArray();
            if (newNorms.Count == newVerts.Count) mesh.normals = newNorms.ToArray();
            else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
