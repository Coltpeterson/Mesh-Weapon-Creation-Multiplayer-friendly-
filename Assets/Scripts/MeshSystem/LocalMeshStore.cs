using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MeshWeaponSystem.MeshSystem
{
    /// <summary>
    /// Persists <see cref="MeshChunkData"/> snapshots to disk and provides an
    /// in-memory cache for fast runtime access.
    ///
    /// Each chunk is saved as a separate JSON file under <see cref="SaveDirectory"/>.
    /// The store is keyed by <c>MeshChunkData.chunkId</c>.
    ///
    /// Usage:
    /// <code>
    /// LocalMeshStore.Instance.Save(myChunkData);
    /// MeshChunkData data = LocalMeshStore.Instance.Load(chunkId);
    /// </code>
    /// </summary>
    public sealed class LocalMeshStore : MonoBehaviour
    {
        // ---------------------------------------------------------------------------
        // Singleton
        // ---------------------------------------------------------------------------

        public static LocalMeshStore Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureDirectory();
            LoadAllFromDisk();
        }

        // ---------------------------------------------------------------------------
        // Configuration
        // ---------------------------------------------------------------------------

        [Tooltip("Sub-folder name inside Application.persistentDataPath where chunk files are stored.")]
        [SerializeField] private string saveSubFolder = "MeshChunks";

        // ---------------------------------------------------------------------------
        // State
        // ---------------------------------------------------------------------------

        private readonly Dictionary<string, MeshChunkData> _cache = new Dictionary<string, MeshChunkData>();

        /// <summary>Full path to the directory used for chunk JSON files.</summary>
        public string SaveDirectory => Path.Combine(Application.persistentDataPath, saveSubFolder);

        // ---------------------------------------------------------------------------
        // Public API
        // ---------------------------------------------------------------------------

        /// <summary>All chunk IDs currently held in the in-memory cache.</summary>
        public IEnumerable<string> CachedIds => _cache.Keys;

        /// <summary>Number of chunks currently cached.</summary>
        public int Count => _cache.Count;

        /// <summary>
        /// Saves (or overwrites) a chunk — both in the cache and on disk.
        /// Fires <see cref="OnChunkSaved"/> after a successful write.
        /// </summary>
        public void Save(MeshChunkData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (string.IsNullOrEmpty(data.chunkId))
                throw new ArgumentException("MeshChunkData.chunkId must not be empty.", nameof(data));

            data.Touch();
            _cache[data.chunkId] = data;
            WriteToDisk(data);
            OnChunkSaved?.Invoke(data);
        }

        /// <summary>
        /// Returns the cached <see cref="MeshChunkData"/> for <paramref name="chunkId"/>,
        /// or <c>null</c> if not found.
        /// </summary>
        public MeshChunkData Load(string chunkId)
        {
            if (string.IsNullOrEmpty(chunkId)) return null;
            _cache.TryGetValue(chunkId, out MeshChunkData data);
            return data;
        }

        /// <summary>
        /// Removes a chunk from the cache and deletes its file from disk.
        /// Fires <see cref="OnChunkDeleted"/> if the chunk existed.
        /// </summary>
        public void Delete(string chunkId)
        {
            if (string.IsNullOrEmpty(chunkId)) return;

            if (_cache.Remove(chunkId))
            {
                string path = ChunkFilePath(chunkId);
                if (File.Exists(path))
                    File.Delete(path);

                OnChunkDeleted?.Invoke(chunkId);
            }
        }

        /// <summary>Returns all chunks in the cache that belong to <paramref name="ownerId"/>.</summary>
        public List<MeshChunkData> GetChunksByOwner(string ownerId)
        {
            var result = new List<MeshChunkData>();
            foreach (MeshChunkData d in _cache.Values)
                if (d.ownerId == ownerId) result.Add(d);
            return result;
        }

        /// <summary>Returns a shallow copy of every chunk currently in the cache.</summary>
        public List<MeshChunkData> GetAllChunks()
        {
            return new List<MeshChunkData>(_cache.Values);
        }

        // ---------------------------------------------------------------------------
        // Events
        // ---------------------------------------------------------------------------

        /// <summary>Raised after a chunk is successfully saved to disk.</summary>
        public event Action<MeshChunkData> OnChunkSaved;

        /// <summary>Raised after a chunk is removed from disk and cache.</summary>
        public event Action<string> OnChunkDeleted;

        // ---------------------------------------------------------------------------
        // Internal helpers
        // ---------------------------------------------------------------------------

        private void EnsureDirectory()
        {
            if (!Directory.Exists(SaveDirectory))
                Directory.CreateDirectory(SaveDirectory);
        }

        private void LoadAllFromDisk()
        {
            _cache.Clear();
            foreach (string file in Directory.GetFiles(SaveDirectory, "*.json"))
            {
                try
                {
                    string       json = File.ReadAllText(file);
                    MeshChunkData d   = JsonUtility.FromJson<MeshChunkData>(json);
                    if (d != null && !string.IsNullOrEmpty(d.chunkId))
                        _cache[d.chunkId] = d;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LocalMeshStore] Failed to load {file}: {ex.Message}");
                }
            }

            Debug.Log($"[LocalMeshStore] Loaded {_cache.Count} chunk(s) from {SaveDirectory}");
        }

        private void WriteToDisk(MeshChunkData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(ChunkFilePath(data.chunkId), json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LocalMeshStore] Failed to write chunk {data.chunkId}: {ex.Message}");
            }
        }

        private string ChunkFilePath(string chunkId) =>
            Path.Combine(SaveDirectory, $"chunk_{chunkId}.json");
    }
}
