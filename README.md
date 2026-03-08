# Mesh Weapon Creation – Multiplayer Friendly

A Unity C# framework for **real-time, multiplayer mesh manipulation**.  
Players can extract chunks from world objects (trees, boulders, …), sculpt their geometry, assign materials, and exchange mesh data with nearby players over the network.

---

## Architecture

```
Assets/Scripts/
├── MeshSystem/
│   ├── MaterialType.cs        – MaterialType enum + MaterialDefinition data class
│   │                            + MaterialDefinitionTable (colour, density, hardness, …)
│   ├── MeshChunkData.cs       – Serialisable snapshot of a mesh chunk
│   │                            (vertices / triangles / UVs / normals stored as flat arrays,
│   │                             JSON-compatible, ready for disk or network transport)
│   ├── LocalMeshStore.cs      – Singleton MonoBehaviour: persists chunks to
│   │                            Application.persistentDataPath as JSON files
│   ├── MeshChunk.cs           – MonoBehaviour that owns a live Unity Mesh, applies
│   │                            the correct material, and supports static ExtractChunk()
│   └── MeshManipulator.cs     – Vertex-level editor (translate, scale, soft-select)
│                                with BeginEdit / Apply / Revert lifecycle
│
├── Network/
│   ├── NetworkMeshSync.cs     – INetworkMeshSync interface (backend-agnostic) +
│   │                            StubNetworkMeshSync (offline / test stub)
│   └── ProximityMeshTrader.cs – Scans for nearby players on a configurable interval;
│                                sends local chunks when a player enters range,
│                                receives and stores incoming chunks
│
├── Runes/
│   └── RuneDefinition.cs      – RuneType enum, RuneDefinition data class, RuneRegistry
│                                (placeholder – ready for full rune system implementation)
│
└── Editor/
    └── MeshChunkEditor.cs     – Custom Inspector: shows material properties and
                                 adds a "Snapshot → LocalMeshStore" button
```

---

## Key Concepts

### Material System
Each `MeshChunk` is assigned a `MaterialType` (Wood, Stone, Iron, Steel, Gold, Crystal, Bone).  
`MaterialDefinitionTable.Get(type)` returns the matching `MaterialDefinition` with:
- **Base colour** (used as fallback when no texture asset is present)
- **Resource path** to load a Unity `Material` from a `Resources/` folder
- **Density** (kg/m³), **hardness** (0–10), **toughness** – ready for gameplay calculations

### Mesh Chunk Data
`MeshChunkData` is the core serialisable unit.  It holds:
- Geometry (vertices, triangles, UVs, normals) as flat `float[]` / `int[]` arrays
- Owner / chunk IDs, material type, world transform snapshot
- A `runeIds` list reserved for the future rune system

Conversion helpers: `FromMesh(Mesh, Transform, …)` ↔ `ToMesh()`.

### Local Storage
`LocalMeshStore` (singleton) saves each chunk to  
`Application.persistentDataPath/MeshChunks/chunk_<id>.json`.  
All chunks are loaded back into memory on startup.

### Proximity-Based Data Exchange
`ProximityMeshTrader` runs a coroutine every `scanInterval` seconds.  
When a remote player enters `tradingRadius`, all local chunks are sent via `INetworkMeshSync`.  
Received chunks are persisted and optionally spawned as `MeshChunk` GameObjects.

### Network Abstraction
The `INetworkMeshSync` interface decouples the trading logic from any specific framework.  
`StubNetworkMeshSync` ships as an offline placeholder.  
To add Mirror, Unity NGO, or Photon support, implement `INetworkMeshSync` in a new MonoBehaviour and assign it to `ProximityMeshTrader.networkSyncBehaviour`.

### Rune System (Future)
`RuneDefinition` and `RuneRegistry` define the data model for runes (elemental, physical, magical).  
`MeshChunkData` already stores `runeIds` so rune data round-trips cleanly before any gameplay logic is implemented.

---

## Quick-Start Scene Setup

1. Create an empty GameObject, name it **`GameServices`**.
2. Add `LocalMeshStore` to it.
3. Add `StubNetworkMeshSync` to the local player GameObject (or your own `INetworkMeshSync` adapter).
4. Add `ProximityMeshTrader` to the local player GameObject and drag the `StubNetworkMeshSync` into its **Network Sync Behaviour** slot.
5. Add `MeshChunk` + `MeshManipulator` to any GameObject you want players to sculpt.

---

## Extending for a Real Network Backend

```csharp
// Example: Mirror adapter
public class MirrorMeshSync : NetworkBehaviour, INetworkMeshSync
{
    public string LocalPlayerId => netId.ToString();
    public bool IsConnected => NetworkClient.isConnected;

    public event Action<string, MeshChunkData> OnChunkDataReceived;

    public void SendChunkData(string targetPlayerId, MeshChunkData data)
    {
        // Serialize data and use Mirror's TargetRpc / ClientRpc
        string json = JsonUtility.ToJson(data);
        CmdSendChunk(targetPlayerId, json);
    }

    [Command]
    private void CmdSendChunk(string targetId, string json) { /* route to target */ }

    [ClientRpc]
    private void RpcReceiveChunk(string senderId, string json)
    {
        MeshChunkData data = JsonUtility.FromJson<MeshChunkData>(json);
        OnChunkDataReceived?.Invoke(senderId, data);
    }
}
```
