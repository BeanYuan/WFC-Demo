using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildWfcDemo
{
    static string Output => Path.GetFullPath("../WFC Demo Builds");

    public static void Build()
    {
        try
        {
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory("Assets/Materials");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var demo = new GameObject("WFC Demo").AddComponent<WfcDemo>();
            demo.View = new GameObject("Main Camera").AddComponent<Camera>();
            demo.View.tag = "MainCamera";
            demo.View.clearFlags = CameraClearFlags.SolidColor;
            demo.View.backgroundColor = new Color(.31f, .35f, .38f);
            demo.View.allowHDR = false;
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional; light.shadows = LightShadows.None; light.intensity = .78f;
            light.transform.rotation = Quaternion.Euler(52, -32, 0);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.52f, .52f, .52f);
            string[] colors = { "#89B478", "#D8C28F", "#A6A6A6", "#455149", "#7CAAC4", "#E8E5DB", "#A48062", "#F7CE55", "#C75645" };
            demo.Colors = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                string path = "Assets/Materials/" + (Paint)i + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(mat, path); }
                ColorUtility.TryParseHtmlString(colors[i], out Color color);
                mat.color = color; mat.SetFloat("_Glossiness", 0); mat.SetFloat("_Metallic", 0);
                EditorUtility.SetDirty(mat); demo.Colors[i] = mat;
            }
            string scenePath = "Assets/Demo.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            PlayerSettings.productName = "WFC Demo"; PlayerSettings.companyName = "WFC Demo";
            PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            AssetDatabase.SaveAssets();
            var starts = new System.Collections.Generic.HashSet<Vector2Int>();
            var ends = new System.Collections.Generic.HashSet<Vector2Int>();
            foreach (int seed in Enumerable.Range(0, 512).Concat(new[]{int.MinValue, -1, int.MaxValue}))
            {
                var island = Island.Generate(seed);
                bool valid = island.Routes.Count == 1 + (int)((uint)seed % 3)
                    && island.Height[island.Entry] == island.Height.Min() && island.Neighbors[island.Entry].Length < 4
                    && island.Height[island.Peak] == island.Height.Max() && island.Height.Count(h => h == island.Height.Max()) >= 2;
                foreach (var route in island.Routes)
                {
                    valid &= route.First() == island.Entry && route.Last() == island.Peak;
                    for (int k = 1; k < route.Count; k++)
                        valid &= island.Neighbors[route[k-1]].Contains(route[k]) && Math.Abs(island.Height[route[k-1]] - island.Height[route[k]]) <= 1;
                }
                if (!valid) throw new Exception("Endpoint or route test failed: " + seed);
                starts.Add(island.Cells[island.Entry]);
                ends.Add(island.Cells[island.Peak]);
            }
            if (starts.Count < 20 || ends.Count < 12) throw new Exception("Endpoints do not vary enough");
            Debug.Log("Endpoint check: 515 seeds, " + starts.Count + " entry coordinates, " + ends.Count + " summit coordinates");
            for (int i = 0; i < 100; i++)
            {
                var apt = Apartment.Generate(i);
                if (apt.Items.Count != 8 || !apt.IsWalkable()) throw new Exception("Room test failed: " + i);
            }
            demo.Generate(); Picture(demo.View, "island.png");
            demo.Indoors = true; demo.Generate(); Picture(demo.View, "interior.png");
            EditorSceneManager.OpenScene(scenePath);
            string exe = Path.Combine(Output, "Windows", "WFC Demo.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Player build failed");
            Debug.Log("WFC_BUILD_OK 515 islands and 100 interiors");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Picture(Camera camera, string name)
    {
        var rt = new RenderTexture(1152, 768, 24) { antiAliasing = 2 };
        camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); image.Apply();
        File.WriteAllBytes(Path.Combine(Output, name), image.EncodeToPNG());
        camera.targetTexture = null; RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(image); UnityEngine.Object.DestroyImmediate(rt);
    }
}
