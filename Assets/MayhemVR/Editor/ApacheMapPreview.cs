#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MayhemVR.Editor
{
    /// <summary>"apachemap [index|all] [tag]": builds an Apache Strike mission world in a temporary scene, renders it from
    /// above and from the approach into Library/apache_map_ID_TAG.jpg, and reports triangles, target spread and
    /// how level the ground is under each silo.</summary>
    public static class ApacheMapPreview
    {
        public static string Run(string which, string tag)
        {
            var log = new StringBuilder();
            for (int i = 0; i < ApacheMap.All.Length; i++)
                if (which == "all" || which == i.ToString()) log.AppendLine(One(i, tag));
            return log.ToString();
        }

        static string One(int index, string tag)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var hidden = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); if (s == scene || !s.isLoaded) continue; foreach (var r in s.GetRootGameObjects()) if (r.activeSelf) { r.SetActive(false); hidden.Add(r); } }
            var holder = new GameObject("Apache map preview");
            var log = new StringBuilder();
            try
            {
                var map = ApacheMap.All[index];
                var materials = new ApacheMaterials(); materials.ApplyMap(map);
                var world = new ApacheWorld(); world.Build(materials, map, holder.transform, false);
                long tris = 0; foreach (var f in holder.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) tris += f.sharedMesh.triangles.Length / 3;
                log.Append(map.id + ": triangles " + tris + ", silos");
                foreach (var silo in world.Silos)
                {
                    Vector3 c = silo.Centre; float lo = float.MaxValue, hi = float.MinValue;
                    for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; float gh = map.EnemyHeight(c.x + Mathf.Sin(a) * 12f, c.z + Mathf.Cos(a) * 12f); lo = Mathf.Min(lo, gh); hi = Mathf.Max(hi, gh); }
                    log.Append("  " + Mathf.RoundToInt(Vector3.Distance(new Vector3(c.x, 0, c.z), map.enemyCenter)) + "m(slope " + (hi - lo).ToString("0.0") + ")");
                }
                log.Append("; spawn->island " + Mathf.RoundToInt(Vector3.Distance(world.SpawnPosition, map.enemyCenter)) + "m");

                var camGo = new GameObject("Preview camera"); camGo.transform.SetParent(holder.transform, false);
                var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = map.skyHorizon; cam.farClipPlane = 20000f;
                const int w = 900, h = 900;
                var rt = new RenderTexture(w, h, 24); int views = map.Canyons.Length > 0 ? 3 : 2;
                var sheet = new Texture2D(w * views, h, TextureFormat.RGB24, false); var tile = new Texture2D(w, h, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                for (int v = 0; v < views; v++)
                {
                    if (v == 0) { cam.orthographic = true; cam.orthographicSize = map.enemyRadius * 1.3f; camGo.transform.SetPositionAndRotation(map.enemyCenter + Vector3.up * 3000f, Quaternion.Euler(90f, 0f, 0f)); }
                    else if (v == 2)
                    {
                        // Inside the first canyon, at helicopter height above its floor, looking along it.
                        var path = map.Canyons[0]; int k = path.Length / 3;
                        Vector3 a = new Vector3(path[k].x, 0f, path[k].y), b = new Vector3(path[k + 2].x, 0f, path[k + 2].y);
                        a.y = map.EnemyHeight(a.x, a.z) + 14f; b.y = map.EnemyHeight(b.x, b.z) + 12f;
                        cam.orthographic = false; cam.fieldOfView = 75f; camGo.transform.SetPositionAndRotation(a, Quaternion.LookRotation(b - a, Vector3.up));
                    }
                    else { cam.orthographic = false; cam.fieldOfView = 70f; Vector3 from = world.SpawnPosition + (map.enemyCenter - world.SpawnPosition) * 0.45f; from.y = 320f; camGo.transform.position = from; camGo.transform.rotation = Quaternion.LookRotation(map.enemyCenter - from, Vector3.up); }
                    var req = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                    RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, w, h), 0, 0); tile.Apply();
                    if (v == 0)
                    {
                        // Red dots on silos, yellow on towers and AA, so the spread is easy to see.
                        void Dot(Vector3 p, Color col) { Vector3 s = cam.WorldToViewportPoint(p); int px = (int)(s.x * w), py = (int)(s.y * h); for (int dx = -7; dx <= 7; dx++) for (int dy = -7; dy <= 7; dy++) if (dx * dx + dy * dy <= 49) { int x = px + dx, y = py + dy; if (x >= 0 && y >= 0 && x < w && y < h) tile.SetPixel(x, y, col); } }
                        foreach (var t in world.AllTargets) Dot(t.Centre, new Color(1f, 0.85f, 0.1f));
                        foreach (var t in world.Silos) Dot(t.Centre, Color.red);
                        tile.Apply();
                    }
                    sheet.SetPixels(v * w, 0, w, h, tile.GetPixels());
                }
                RenderTexture.active = null; cam.targetTexture = null; rt.Release(); sheet.Apply();
                File.WriteAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Library", "apache_map_" + map.id + "_" + tag + ".jpg"), sheet.EncodeToJPG(85));
                Object.DestroyImmediate(sheet); Object.DestroyImmediate(tile);
            }
            finally
            {
                foreach (var f in holder.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && !UnityEditor.AssetDatabase.Contains(f.sharedMesh)) Object.DestroyImmediate(f.sharedMesh);
                Object.DestroyImmediate(holder);
                EditorSceneManager.CloseScene(scene, true);
                foreach (var g in hidden) if (g != null) g.SetActive(true);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            }
            return log.ToString();
        }
    }
}
#endif
