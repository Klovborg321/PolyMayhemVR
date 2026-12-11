#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MayhemVR.Editor
{
    /// <summary>"apachecockpit [tag]": builds the Apache cockpit in a temporary scene and renders what the pilot
    /// sees (ahead, ahead-down, left, right, over the shoulder up) into Library/apache_cockpit_TAG.jpg.</summary>
    public static class ApacheCockpitPreview
    {
        public static string Run(string tag)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var hidden = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); if (s == scene || !s.isLoaded) continue; foreach (var r in s.GetRootGameObjects()) if (r.activeSelf) { r.SetActive(false); hidden.Add(r); } }
            var root = new GameObject("Preview");
            ApacheCockpit cockpit = null; ApacheMaterials materials = null;
            try
            {
                var map = ApacheMap.All[0];
                materials = new ApacheMaterials(); materials.ApplyMap(map);
                const float eye = 1.62f;
                cockpit = new ApacheCockpit(); cockpit.Build(materials, map, eye, root.transform);
                // Sea and a far island so the frame has something to sit against.
                var sea = GameObject.CreatePrimitive(PrimitiveType.Plane); sea.transform.SetParent(root.transform, false); sea.transform.position = new Vector3(0, -170, 0); sea.transform.localScale = new Vector3(400, 1, 400);
                var seaMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); seaMat.color = new Color(0.1f, 0.55f, 0.58f); sea.GetComponent<Renderer>().sharedMaterial = seaMat;
                var island = GameObject.CreatePrimitive(PrimitiveType.Sphere); island.transform.SetParent(root.transform, false); island.transform.position = new Vector3(0, -200, 1600); island.transform.localScale = new Vector3(900, 160, 500);
                var islandMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); islandMat.color = new Color(0.45f, 0.55f, 0.4f); island.GetComponent<Renderer>().sharedMaterial = islandMat;
                var camGo = new GameObject("Eye"); camGo.transform.SetParent(cockpit.CameraShake, false); camGo.transform.localPosition = new Vector3(0f, eye, 0.02f);
                var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.025f; cam.farClipPlane = 6000f; cam.fieldOfView = 90f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = map.skyHorizon;
                var views = new[] { new Vector2(0, 0), new Vector2(28, 0), new Vector2(10, -70), new Vector2(10, 70), new Vector2(-35, 0), new Vector2(15, -150) };
                const int w = 640, h = 480;
                var rt = new RenderTexture(w, h, 24); var sheet = new Texture2D(w * 3, h * 2, TextureFormat.RGB24, false); var tile = new Texture2D(w, h, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                for (int i = 0; i < views.Length; i++)
                {
                    camGo.transform.localRotation = Quaternion.Euler(views[i].x, views[i].y, 0);
                    cockpit.Tick(0.013f, 0.5f);
                    var req = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                    RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, w, h), 0, 0); tile.Apply();
                    sheet.SetPixels((i % 3) * w, (1 - i / 3) * h, w, h, tile.GetPixels());
                }
                RenderTexture.active = null; cam.targetTexture = null; rt.Release();
                sheet.Apply();
                var file = "apache_cockpit_" + tag + ".jpg";
                File.WriteAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Library", file), sheet.EncodeToJPG(88));
                Object.DestroyImmediate(sheet); Object.DestroyImmediate(tile);
                return "saved " + file;
            }
            finally
            {
                Object.DestroyImmediate(root);
                EditorSceneManager.CloseScene(scene, true);
                foreach (var g in hidden) if (g != null) g.SetActive(true);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            }
        }
    }
}
#endif
