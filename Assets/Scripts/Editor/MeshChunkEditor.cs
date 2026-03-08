#if UNITY_EDITOR
using MeshWeaponSystem.MeshSystem;
using UnityEditor;
using UnityEngine;

namespace MeshWeaponSystem.Editor
{
    /// <summary>
    /// Custom Inspector for <see cref="MeshChunk"/> that adds a live material
    /// preview and a one-click "Snapshot to LocalMeshStore" button.
    /// </summary>
    [CustomEditor(typeof(MeshChunk))]
    public sealed class MeshChunkEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            MeshChunk chunk = (MeshChunk)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("— Editor Utilities —", EditorStyles.boldLabel);

            // Show material definition info.
            MaterialDefinition def = MaterialDefinitionTable.Get(chunk.MaterialType);
            EditorGUILayout.LabelField("Display Name", def.displayName);
            EditorGUILayout.LabelField("Density",      $"{def.density:F0} kg/m³");
            EditorGUILayout.LabelField("Hardness",     $"{def.hardness:F1} / 10");
            EditorGUILayout.LabelField("Toughness",    $"{def.toughness:F1}");

            Color prev = GUI.color;
            GUI.color = def.baseColor;
            EditorGUILayout.LabelField("Base Colour", $"RGBA({def.baseColor.r:F2}, {def.baseColor.g:F2}, {def.baseColor.b:F2}, {def.baseColor.a:F2})");
            GUI.color = prev;

            EditorGUILayout.Space();

            // Snapshot button (only works in Play mode when LocalMeshStore exists).
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Snapshot → LocalMeshStore"))
                {
                    if (LocalMeshStore.Instance != null)
                    {
                        MeshChunkData data = chunk.SnapshotToData();
                        LocalMeshStore.Instance.Save(data);
                        Debug.Log($"[MeshChunkEditor] Saved chunk {data.chunkId} to LocalMeshStore.");
                    }
                    else
                    {
                        Debug.LogWarning("[MeshChunkEditor] LocalMeshStore.Instance is null. Add a LocalMeshStore to the scene.");
                    }
                }
            }
        }
    }
}
#endif
