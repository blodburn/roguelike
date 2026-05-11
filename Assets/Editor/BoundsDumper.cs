using UnityEngine;
using UnityEditor;
using System.IO;

public static class BoundsDumper
{
    [MenuItem("Tools/Dump Model Bounds")]
    public static void DumpBounds()
    {
        string path = "/tmp/unity_bounds.txt";
        using (StreamWriter writer = new StreamWriter(path))
        {
            writer.WriteLine("--- Scene Bounds ---");
            
            // Check Player
            var player = GameObject.Find("Player");
            if (player != null)
            {
                writer.WriteLine($"Player Scale: {player.transform.localScale}");
                var renderers = player.GetComponentsInChildren<Renderer>();
                Bounds bounds = new Bounds(player.transform.position, Vector3.zero);
                bool hasBounds = false;
                foreach (var r in renderers)
                {
                    if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                    else { bounds.Encapsulate(r.bounds); }
                }
                writer.WriteLine($"Player World Bounds: {bounds.size}");
            }
            else
            {
                writer.WriteLine("Player not found in scene.");
            }

            // Check adaptive map
            var map = GameObject.Find("AdaptiveMapGenerator");
            if (map != null)
            {
                var renderers = map.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    writer.WriteLine($"Terrain Tile World Bounds (sample): {renderers[0].bounds.size}");
                }
            }

            // Check some monsters if they exist in scene
            var monsters = GameObject.FindGameObjectsWithTag("Enemy");
            if (monsters.Length == 0)
            {
                // Try finding by name containing Monster
                var allObjects = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
                foreach (var go in allObjects)
                {
                    if (go.name.Contains("Monster") || go.name.Contains("Monkey") || go.name.Contains("Boar"))
                    {
                        DumpGo(go, writer);
                    }
                }
            }
            else
            {
                foreach(var m in monsters) DumpGo(m, writer);
            }
        }
        Debug.Log("Dumped bounds to " + path);
    }

    private static void DumpGo(GameObject go, StreamWriter writer)
    {
        if (go.transform.parent != null) return; // only root or major
        writer.WriteLine($"{go.name} Local Scale: {go.transform.localScale}");
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = new Bounds(renderers[0].bounds.center, Vector3.zero);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            writer.WriteLine($"{go.name} World Bounds: {bounds.size}");
        }
    }
}
