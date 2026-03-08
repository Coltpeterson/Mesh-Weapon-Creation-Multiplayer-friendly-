using System;
using System.Collections.Generic;
using UnityEngine;
using MeshWeaponSystem;

namespace MeshWeaponSystem.MeshSystem
{
    /// <summary>
    /// Fully serialisable snapshot of a mesh chunk.
    /// This is the unit of data stored locally on disk and exchanged between
    /// players when they are within trading range.
    /// </summary>
    [Serializable]
    public sealed class MeshChunkData
    {
        // ---------------------------------------------------------------------------
        // Identity
        // ---------------------------------------------------------------------------

        /// <summary>Globally unique identifier for this chunk (GUID string).</summary>
        public string chunkId;

        /// <summary>Network ID of the player who originally created/owns this chunk.</summary>
        public string ownerId;

        /// <summary>Timestamp (UTC, ticks) when this snapshot was last modified.</summary>
        public long lastModifiedTicks;

        // ---------------------------------------------------------------------------
        // Material
        // ---------------------------------------------------------------------------

        /// <summary>Material category that drives colour, texture, and physical properties.</summary>
        public MaterialType materialType;

        // ---------------------------------------------------------------------------
        // Geometry arrays  (serialised as flat float arrays for JSON compatibility)
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Vertex positions, interleaved as [x0,y0,z0, x1,y1,z1, …].
        /// Length must be a multiple of 3.
        /// </summary>
        public float[] vertices;

        /// <summary>Triangle indices (triplets, CCW winding).</summary>
        public int[] triangles;

        /// <summary>
        /// UV coordinates, interleaved as [u0,v0, u1,v1, …].
        /// Length must be a multiple of 2.  When length / 2 equals the vertex count
        /// the UVs are applied; mismatches are silently ignored in <see cref="ToMesh"/>.
        /// </summary>
        public float[] uvs;

        /// <summary>
        /// Normal vectors, interleaved as [x0,y0,z0, …].
        /// Length must be a multiple of 3.  When length / 3 equals the vertex count
        /// the normals are applied; otherwise normals are recalculated in <see cref="ToMesh"/>.
        /// </summary>
        public float[] normals;

        // ---------------------------------------------------------------------------
        // World state
        // ---------------------------------------------------------------------------

        /// <summary>World position at the time of the snapshot.</summary>
        public SerializableVector3 worldPosition;

        /// <summary>World rotation (Euler angles) at the time of the snapshot.</summary>
        public SerializableVector3 worldRotation;

        /// <summary>Local scale at the time of the snapshot.</summary>
        public SerializableVector3 localScale;

        // ---------------------------------------------------------------------------
        // Rune slots (future extension)
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Ordered list of rune IDs applied to this chunk.
        /// Reserved for the future rune system — leave empty for now.
        /// </summary>
        public List<string> runeIds = new List<string>();

        // ---------------------------------------------------------------------------
        // Constructors
        // ---------------------------------------------------------------------------

        public MeshChunkData()
        {
            chunkId           = Guid.NewGuid().ToString();
            ownerId           = string.Empty;
            lastModifiedTicks = DateTime.UtcNow.Ticks;
            materialType      = MaterialType.Unknown;
            vertices          = Array.Empty<float>();
            triangles         = Array.Empty<int>();
            uvs               = Array.Empty<float>();
            normals           = Array.Empty<float>();
            worldPosition     = new SerializableVector3(Vector3.zero);
            worldRotation     = new SerializableVector3(Vector3.zero);
            localScale        = new SerializableVector3(Vector3.one);
        }

        // ---------------------------------------------------------------------------
        // Conversion helpers
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Populates this instance from a Unity <see cref="Mesh"/> and its owning
        /// <see cref="Transform"/>.
        /// </summary>
        public void FromMesh(Mesh mesh, Transform transform, string ownerNetId, MaterialType matType)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));

            ownerId           = ownerNetId ?? string.Empty;
            lastModifiedTicks = DateTime.UtcNow.Ticks;
            materialType      = matType;

            // Vertices
            Vector3[] verts = mesh.vertices;
            vertices = new float[verts.Length * 3];
            for (int i = 0; i < verts.Length; i++)
            {
                vertices[i * 3]     = verts[i].x;
                vertices[i * 3 + 1] = verts[i].y;
                vertices[i * 3 + 2] = verts[i].z;
            }

            // Triangles
            triangles = mesh.triangles;

            // UVs
            Vector2[] uv = mesh.uv;
            uvs = new float[uv.Length * 2];
            for (int i = 0; i < uv.Length; i++)
            {
                uvs[i * 2]     = uv[i].x;
                uvs[i * 2 + 1] = uv[i].y;
            }

            // Normals
            Vector3[] nrm = mesh.normals;
            normals = new float[nrm.Length * 3];
            for (int i = 0; i < nrm.Length; i++)
            {
                normals[i * 3]     = nrm[i].x;
                normals[i * 3 + 1] = nrm[i].y;
                normals[i * 3 + 2] = nrm[i].z;
            }

            if (transform != null)
            {
                worldPosition = new SerializableVector3(transform.position);
                worldRotation = new SerializableVector3(transform.eulerAngles);
                localScale    = new SerializableVector3(transform.localScale);
            }
        }

        /// <summary>
        /// Builds and returns a Unity <see cref="Mesh"/> from the stored arrays.
        /// The caller is responsible for assigning it to a <see cref="MeshFilter"/>.
        /// </summary>
        public Mesh ToMesh()
        {
            Mesh mesh = new Mesh
            {
                name = $"Chunk_{StringUtils.ShortId(chunkId)}"
            };

            // Use 32-bit index format for large meshes.
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            int vertCount = vertices.Length / 3;
            Vector3[] verts = new Vector3[vertCount];
            for (int i = 0; i < vertCount; i++)
                verts[i] = new Vector3(vertices[i * 3], vertices[i * 3 + 1], vertices[i * 3 + 2]);
            mesh.vertices = verts;

            mesh.triangles = triangles;

            if (uvs.Length == vertCount * 2)
            {
                Vector2[] uv = new Vector2[vertCount];
                for (int i = 0; i < vertCount; i++)
                    uv[i] = new Vector2(uvs[i * 2], uvs[i * 2 + 1]);
                mesh.uv = uv;
            }

            if (normals.Length == vertCount * 3)
            {
                Vector3[] nrm = new Vector3[vertCount];
                for (int i = 0; i < vertCount; i++)
                    nrm[i] = new Vector3(normals[i * 3], normals[i * 3 + 1], normals[i * 3 + 2]);
                mesh.normals = nrm;
            }
            else
            {
                mesh.RecalculateNormals();
            }

            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Marks this snapshot as modified right now.</summary>
        public void Touch() => lastModifiedTicks = DateTime.UtcNow.Ticks;
    }

    // ---------------------------------------------------------------------------
    // Helper: serialisable Vector3 (Unity's Vector3 is not JSON-serialisable by default)
    // ---------------------------------------------------------------------------

    [Serializable]
    public struct SerializableVector3
    {
        public float x, y, z;

        public SerializableVector3(Vector3 v) { x = v.x; y = v.y; z = v.z; }
        public SerializableVector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }

        public Vector3 ToVector3() => new Vector3(x, y, z);

        public override string ToString() => $"({x:F3}, {y:F3}, {z:F3})";
    }
}
