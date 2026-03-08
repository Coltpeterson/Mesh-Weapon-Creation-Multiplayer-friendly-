using System;
using System.Collections;
using System.Collections.Generic;
using MeshWeaponSystem;
using MeshWeaponSystem.MeshSystem;
using UnityEngine;

namespace MeshWeaponSystem.Network
{
    /// <summary>
    /// Scans for nearby players on a fixed interval and exchanges
    /// <see cref="MeshChunkData"/> with any player that comes within
    /// <see cref="tradingRadius"/>.
    ///
    /// Data flow
    /// ---------
    /// <list type="number">
    ///   <item>Every <see cref="scanInterval"/> seconds the component builds a list
    ///         of player transforms within <see cref="tradingRadius"/>.</item>
    ///   <item>For each newly-in-range player, the local player's chunks are sent via
    ///         <see cref="INetworkMeshSync.SendChunkData"/>.</item>
    ///   <item>Incoming chunks (via <see cref="INetworkMeshSync.OnChunkDataReceived"/>)
    ///         are stored in <see cref="LocalMeshStore"/> and optionally spawned as
    ///         <see cref="MeshChunk"/> GameObjects.</item>
    /// </list>
    ///
    /// Setup
    /// -----
    /// 1. Place this component on the local player GameObject.
    /// 2. Assign <see cref="networkSync"/> (or attach a <see cref="StubNetworkMeshSync"/>
    ///    to the same GameObject for offline use).
    /// 3. Populate <see cref="allPlayerTransforms"/> with the transforms of all player
    ///    avatars in the scene, or let your session manager call
    ///    <see cref="RegisterPlayer"/> / <see cref="UnregisterPlayer"/> dynamically.
    /// </summary>
    public sealed class ProximityMeshTrader : MonoBehaviour
    {
        // ---------------------------------------------------------------------------
        // Inspector
        // ---------------------------------------------------------------------------

        [Tooltip("World-unit radius within which mesh data is exchanged.")]
        [SerializeField, Min(0.1f)] private float tradingRadius = 10f;

        [Tooltip("How often (seconds) the proximity scan runs.")]
        [SerializeField, Min(0.1f)] private float scanInterval = 2f;

        [Tooltip("When true, received chunks are automatically spawned as MeshChunk GameObjects.")]
        [SerializeField] private bool spawnReceivedChunks = true;

        [Tooltip("Transforms of all remote player avatars.  Populated at runtime via RegisterPlayer.")]
        [SerializeField] private List<Transform> allPlayerTransforms = new List<Transform>();

        [Tooltip("INetworkMeshSync implementation on this or another GameObject.")]
        [SerializeField] private MonoBehaviour networkSyncBehaviour;

        // ---------------------------------------------------------------------------
        // Runtime state
        // ---------------------------------------------------------------------------

        private INetworkMeshSync _sync;

        /// <summary>Set of player IDs that were in range during the previous scan.</summary>
        private readonly HashSet<string> _previouslyInRange = new HashSet<string>();

        /// <summary>Maps player-transform → their player ID (populated via RegisterPlayer).</summary>
        private readonly Dictionary<Transform, string> _playerIds = new Dictionary<Transform, string>();

        // ---------------------------------------------------------------------------
        // Events
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Raised when a remote player enters trading range.
        /// Arguments: remote player ID, distance.
        /// </summary>
        public event Action<string, float> OnPlayerEnteredRange;

        /// <summary>
        /// Raised when a remote player leaves trading range.
        /// Argument: remote player ID.
        /// </summary>
        public event Action<string> OnPlayerLeftRange;

        /// <summary>
        /// Raised after a <see cref="MeshChunkData"/> is received and stored.
        /// Arguments: sender player ID, stored chunk data.
        /// </summary>
        public event Action<string, MeshChunkData> OnChunkReceived;

        // ---------------------------------------------------------------------------
        // Unity lifecycle
        // ---------------------------------------------------------------------------

        private void Start()
        {
            // Resolve INetworkMeshSync.
            _sync = networkSyncBehaviour as INetworkMeshSync;
            if (_sync == null)
            {
                // Fallback: look on own GameObject.
                _sync = GetComponent<INetworkMeshSync>();
            }
            if (_sync == null)
            {
                Debug.LogWarning("[ProximityMeshTrader] No INetworkMeshSync found.  " +
                                 "Attach a StubNetworkMeshSync or a real adapter to this GameObject.");
                return;
            }

            _sync.OnChunkDataReceived += HandleChunkReceived;
            StartCoroutine(ScanRoutine());
        }

        private void OnDestroy()
        {
            if (_sync != null)
                _sync.OnChunkDataReceived -= HandleChunkReceived;
        }

        // ---------------------------------------------------------------------------
        // Player registration (called by session manager)
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Registers a remote player so that they participate in proximity scans.
        /// </summary>
        /// <param name="playerId">Unique network ID of the remote player.</param>
        /// <param name="playerTransform">Transform of their avatar.</param>
        public void RegisterPlayer(string playerId, Transform playerTransform)
        {
            if (playerTransform == null || string.IsNullOrEmpty(playerId)) return;
            _playerIds[playerTransform] = playerId;
            if (!allPlayerTransforms.Contains(playerTransform))
                allPlayerTransforms.Add(playerTransform);
        }

        /// <summary>Removes a remote player from proximity tracking.</summary>
        public void UnregisterPlayer(Transform playerTransform)
        {
            if (playerTransform == null) return;
            if (_playerIds.TryGetValue(playerTransform, out string pid))
            {
                _previouslyInRange.Remove(pid);
                _playerIds.Remove(playerTransform);
            }
            allPlayerTransforms.Remove(playerTransform);
        }

        // ---------------------------------------------------------------------------
        // Proximity scan
        // ---------------------------------------------------------------------------

        private IEnumerator ScanRoutine()
        {
            var wait = new WaitForSeconds(scanInterval);
            while (true)
            {
                yield return wait;
                if (_sync != null && _sync.IsConnected)
                    PerformScan();
            }
        }

        private void PerformScan()
        {
            var nowInRange = new HashSet<string>();

            foreach (Transform remote in allPlayerTransforms)
            {
                if (remote == null) continue;

                float dist = Vector3.Distance(transform.position, remote.position);
                if (dist > tradingRadius) continue;

                string pid = GetPlayerId(remote);
                if (string.IsNullOrEmpty(pid)) continue;

                nowInRange.Add(pid);

                // Newly in range — send our chunks.
                if (!_previouslyInRange.Contains(pid))
                {
                    OnPlayerEnteredRange?.Invoke(pid, dist);
                    SendLocalChunksTo(pid);
                }
            }

            // Detect players who left range.
            foreach (string pid in _previouslyInRange)
            {
                if (!nowInRange.Contains(pid))
                    OnPlayerLeftRange?.Invoke(pid);
            }

            _previouslyInRange.Clear();
            foreach (string pid in nowInRange)
                _previouslyInRange.Add(pid);
        }

        // ---------------------------------------------------------------------------
        // Sending chunks
        // ---------------------------------------------------------------------------

        private void SendLocalChunksTo(string targetPlayerId)
        {
            if (LocalMeshStore.Instance == null) return;

            string localId = _sync.LocalPlayerId;
            List<MeshChunkData> myChunks = LocalMeshStore.Instance.GetChunksByOwner(localId);

            foreach (MeshChunkData chunk in myChunks)
            {
                _sync.SendChunkData(targetPlayerId, chunk);
                Debug.Log($"[ProximityMeshTrader] Sent chunk {chunk.chunkId} to {targetPlayerId}");
            }
        }

        // ---------------------------------------------------------------------------
        // Receiving chunks
        // ---------------------------------------------------------------------------

        private void HandleChunkReceived(string senderId, MeshChunkData data)
        {
            if (data == null) return;

            // Persist in local store.
            if (LocalMeshStore.Instance != null)
                LocalMeshStore.Instance.Save(data);

            // Optionally spawn a MeshChunk in the world.
            if (spawnReceivedChunks)
                SpawnChunk(data);

            OnChunkReceived?.Invoke(senderId, data);
            Debug.Log($"[ProximityMeshTrader] Received chunk {data.chunkId} from {senderId}");
        }

        private static void SpawnChunk(MeshChunkData data)
        {
            GameObject go = new GameObject($"RemoteChunk_{StringUtils.ShortId(data.chunkId)}");

            MeshChunk chunk = go.AddComponent<MeshChunk>();
            chunk.InitialiseFromData(data);
        }

        // ---------------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------------

        private string GetPlayerId(Transform t)
        {
            if (_playerIds.TryGetValue(t, out string pid)) return pid;

            // Fallback: use the GameObject's name as a surrogate ID.
            return t.gameObject.name;
        }

        /// <summary>Visualise the trading radius in the Editor.</summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 1f, 0.5f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, tradingRadius);
        }
    }
}
