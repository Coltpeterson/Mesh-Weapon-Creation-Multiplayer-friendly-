using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeshWeaponSystem.MeshSystem
{
    /// <summary>
    /// Provides vertex-level editing operations on a <see cref="MeshChunk"/>.
    ///
    /// All edits are non-destructive: changes accumulate in a working copy of the
    /// vertex array and are only applied to the live mesh when <see cref="Apply"/> is
    /// called.  Call <see cref="Revert"/> to discard uncommitted changes.
    ///
    /// Typical flow:
    /// <code>
    /// manipulator.BeginEdit(chunk);
    /// manipulator.TranslateVertices(selectedIndices, delta);
    /// manipulator.Apply();
    /// </code>
    /// </summary>
    [RequireComponent(typeof(MeshChunk))]
    public sealed class MeshManipulator : MonoBehaviour
    {
        // ---------------------------------------------------------------------------
        // Inspector
        // ---------------------------------------------------------------------------

        [Tooltip("Radius used by soft-selection falloff (world units).")]
        [SerializeField, Min(0.001f)] private float softSelectRadius = 0.5f;

        [Tooltip("Falloff curve for soft selection.  X = normalised distance (0–1), Y = influence (0–1).")]
        [SerializeField] private AnimationCurve softSelectFalloff = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        // ---------------------------------------------------------------------------
        // State
        // ---------------------------------------------------------------------------

        private MeshChunk _chunk;
        private Mesh      _workingMesh;

        /// <summary>Working copy of vertex positions (local space).</summary>
        private Vector3[] _vertices;

        /// <summary>Whether <see cref="BeginEdit"/> has been called without a matching <see cref="Apply"/> or <see cref="Revert"/>.</summary>
        public bool IsEditing { get; private set; }

        /// <summary>True if there are uncommitted changes since the last <see cref="Apply"/>.</summary>
        public bool IsDirty { get; private set; }

        // ---------------------------------------------------------------------------
        // Unity lifecycle
        // ---------------------------------------------------------------------------

        private void Awake()
        {
            _chunk = GetComponent<MeshChunk>();
        }

        // ---------------------------------------------------------------------------
        // Edit session management
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Opens an edit session on <paramref name="chunk"/>.
        /// Must be called before any editing operations.
        /// </summary>
        public void BeginEdit(MeshChunk chunk = null)
        {
            if (chunk != null) _chunk = chunk;
            if (_chunk == null) throw new InvalidOperationException("No MeshChunk assigned.");

            // Clone the current mesh so we work on a safe copy.
            _workingMesh = UnityEngine.Object.Instantiate(_chunk.Mesh);
            _vertices    = _workingMesh.vertices;
            IsEditing    = true;
            IsDirty      = false;
        }

        /// <summary>
        /// Applies the accumulated changes to the live mesh and closes the edit session.
        /// Persists the updated snapshot via <see cref="LocalMeshStore"/> if one is available.
        /// </summary>
        public void Apply()
        {
            if (!IsEditing) return;

            _workingMesh.vertices = _vertices;
            _workingMesh.RecalculateNormals();
            _workingMesh.RecalculateBounds();

            _chunk.SetMesh(_workingMesh);

            // Persist the updated snapshot locally.
            if (LocalMeshStore.Instance != null)
                LocalMeshStore.Instance.Save(_chunk.SnapshotToData());

            IsEditing = false;
            IsDirty   = false;
        }

        /// <summary>
        /// Discards all uncommitted changes and closes the edit session.
        /// </summary>
        public void Revert()
        {
            _workingMesh = null;
            _vertices    = null;
            IsEditing    = false;
            IsDirty      = false;
        }

        // ---------------------------------------------------------------------------
        // Vertex operations
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Moves the specified vertices by <paramref name="delta"/> in local space.
        /// </summary>
        /// <param name="vertexIndices">Indices into the vertex array to move.</param>
        /// <param name="delta">Translation in local-space units.</param>
        public void TranslateVertices(IEnumerable<int> vertexIndices, Vector3 delta)
        {
            RequireEditing();
            foreach (int idx in vertexIndices)
            {
                if (idx < 0 || idx >= _vertices.Length) continue;
                _vertices[idx] += delta;
            }
            IsDirty = true;
        }

        /// <summary>
        /// Scales the specified vertices relative to their geometric centre.
        /// </summary>
        /// <param name="vertexIndices">Indices of the vertices to scale.</param>
        /// <param name="scale">Uniform scale factor.</param>
        public void ScaleVertices(IEnumerable<int> vertexIndices, float scale)
        {
            RequireEditing();
            var indices = new List<int>(vertexIndices);
            if (indices.Count == 0) return;

            Vector3 centre = ComputeCentre(indices);
            foreach (int idx in indices)
            {
                if (idx < 0 || idx >= _vertices.Length) continue;
                _vertices[idx] = centre + (_vertices[idx] - centre) * scale;
            }
            IsDirty = true;
        }

        /// <summary>
        /// Moves all vertices within <see cref="softSelectRadius"/> of
        /// <paramref name="originLocalPos"/> by <paramref name="delta"/> weighted by
        /// the soft-selection falloff curve.
        /// </summary>
        /// <param name="originLocalPos">Centre of influence in local space.</param>
        /// <param name="delta">Desired translation for a fully-selected vertex.</param>
        public void SoftTranslate(Vector3 originLocalPos, Vector3 delta)
        {
            RequireEditing();
            float radiusSq = softSelectRadius * softSelectRadius;

            for (int i = 0; i < _vertices.Length; i++)
            {
                float distSq = (_vertices[i] - originLocalPos).sqrMagnitude;
                if (distSq > radiusSq) continue;

                float t = Mathf.Sqrt(distSq) / softSelectRadius;            // 0 = at centre
                float weight = softSelectFalloff.Evaluate(t);
                _vertices[i] += delta * weight;
            }
            IsDirty = true;
        }

        /// <summary>
        /// Returns the indices of all vertices within <paramref name="radius"/> of
        /// <paramref name="originLocalPos"/> (local space).
        /// </summary>
        public List<int> SelectVerticesInRadius(Vector3 originLocalPos, float radius)
        {
            RequireEditing();
            var result = new List<int>();
            float rSq = radius * radius;
            for (int i = 0; i < _vertices.Length; i++)
                if ((_vertices[i] - originLocalPos).sqrMagnitude <= rSq)
                    result.Add(i);
            return result;
        }

        /// <summary>
        /// Returns the single vertex index closest to <paramref name="localPos"/>.
        /// Returns -1 if no vertices are present.
        /// </summary>
        public int NearestVertex(Vector3 localPos)
        {
            RequireEditing();
            if (_vertices == null || _vertices.Length == 0) return -1;

            int   best   = 0;
            float bestSq = (_vertices[0] - localPos).sqrMagnitude;
            for (int i = 1; i < _vertices.Length; i++)
            {
                float sq = (_vertices[i] - localPos).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            return best;
        }

        // ---------------------------------------------------------------------------
        // Internal helpers
        // ---------------------------------------------------------------------------

        private void RequireEditing()
        {
            if (!IsEditing)
                throw new InvalidOperationException("Call BeginEdit() before performing vertex operations.");
        }

        private Vector3 ComputeCentre(List<int> indices)
        {
            Vector3 sum = Vector3.zero;
            int     count = 0;
            foreach (int idx in indices)
            {
                if (idx < 0 || idx >= _vertices.Length) continue;
                sum += _vertices[idx];
                count++;
            }
            return count > 0 ? sum / count : Vector3.zero;
        }
    }
}
