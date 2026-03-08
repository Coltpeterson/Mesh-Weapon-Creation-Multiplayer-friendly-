using System;
using MeshWeaponSystem.MeshSystem;
using UnityEngine;

namespace MeshWeaponSystem.Network
{
    /// <summary>
    /// Network-agnostic contract for sending and receiving <see cref="MeshChunkData"/>
    /// between players.
    ///
    /// Implement this interface for your chosen networking backend
    /// (Mirror, Unity Netcode for GameObjects, Photon, custom UDP, etc.).
    /// <see cref="ProximityMeshTrader"/> depends on this interface, not on any
    /// concrete implementation, making the networking stack swappable at any time.
    /// </summary>
    public interface INetworkMeshSync
    {
        /// <summary>
        /// Network/session identifier for the local player.
        /// Used to stamp outgoing <see cref="MeshChunkData.ownerId"/> values.
        /// </summary>
        string LocalPlayerId { get; }

        /// <summary>
        /// True when a network session is active and data can be sent/received.
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Send <paramref name="data"/> to the player identified by
        /// <paramref name="targetPlayerId"/>.
        /// Implementations must serialize <paramref name="data"/> and dispatch it
        /// over the network without blocking.
        /// </summary>
        void SendChunkData(string targetPlayerId, MeshChunkData data);

        /// <summary>
        /// Raised when a <see cref="MeshChunkData"/> packet arrives from another player.
        /// The first argument is the sender's player ID; the second is the payload.
        /// </summary>
        event Action<string, MeshChunkData> OnChunkDataReceived;
    }

    // ---------------------------------------------------------------------------
    // Default stub — used in offline / single-player mode
    // ---------------------------------------------------------------------------

    /// <summary>
    /// No-operation implementation of <see cref="INetworkMeshSync"/>.
    ///
    /// Attach this MonoBehaviour to any GameObject when you want the mesh system to
    /// compile and run offline without a real networking backend.
    ///
    /// Swap this out for a Mirror, NGO, or Photon adapter once the network layer is
    /// ready.
    /// </summary>
    public sealed class StubNetworkMeshSync : MonoBehaviour, INetworkMeshSync
    {
        [Tooltip("Simulated local player ID used in offline/test mode.")]
        [SerializeField] private string localPlayerId = "LocalPlayer";

        public string LocalPlayerId => localPlayerId;

        /// <summary>
        /// Always true in stub mode — the stub accepts all calls silently.
        /// </summary>
        public bool IsConnected => true;

        /// <inheritdoc/>
        public event Action<string, MeshChunkData> OnChunkDataReceived;

        /// <inheritdoc/>
        /// <remarks>
        /// In stub mode, outgoing data is simply logged; no actual network call is made.
        /// To simulate a loopback (useful for testing), call
        /// <see cref="SimulateReceive"/> directly.
        /// </remarks>
        public void SendChunkData(string targetPlayerId, MeshChunkData data)
        {
            Debug.Log($"[StubNetworkMeshSync] SendChunkData → target={targetPlayerId}  chunk={data?.chunkId ?? "null"}");
        }

        /// <summary>
        /// Test helper: fires <see cref="OnChunkDataReceived"/> as if
        /// <paramref name="data"/> had arrived from <paramref name="senderId"/>.
        /// </summary>
        public void SimulateReceive(string senderId, MeshChunkData data)
        {
            OnChunkDataReceived?.Invoke(senderId, data);
        }
    }
}
