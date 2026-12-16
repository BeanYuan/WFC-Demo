using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Validate: run all checks, write nothing. Build: rebuild Assets/Demo.unity, run checks, build for Windows.
public static class BuildWfcDemo
{
    const string ScenePath = "Assets/Demo.unity";
    static string Output => Path.GetFullPath("../WFC Demo Builds");

    public static void Validate()
    {
        Run(() =>
        {
            CheckGenerators();
            EditorSceneManager.OpenScene(ScenePath);
            var demo = UnityEngine.Object.FindFirstObjectByType<WfcDemo>();
            CheckDemo(demo);
            Debug.Log("WFC_VALIDATE_OK 515 islands and 100 interiors");
        });
    }

    public static void Build()
    {
        Run(() =>
        {
            Directory.CreateDirectory(Output);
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
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "WFC Demo"; PlayerSettings.companyName = "WFC Demo";
            PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            AssetDatabase.SaveAssets();

            CheckGenerators();
            CheckDemo(demo);
            demo.Indoors = false; demo.Generate();
            demo.ShowStage(demo.LastStage); Picture(demo.View, "island.png");
            demo.Indoors = true; demo.Generate();
            demo.ShowStage(demo.LastStage - 1); Picture(demo.View, "interior.png");

            EditorSceneManager.OpenScene(ScenePath);
            string exe = Path.Combine(Output, "Windows", "WFC Demo.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Player build failed");
            Debug.Log("WFC_BUILD_OK 515 islands and 100 interiors");
        });
    }

    static void Run(Action body)
    {
        try { body(); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    // Islands: seeds 0..511 plus int.MinValue, -1, int.MaxValue. Interiors: seeds 0..99.
    static void CheckGenerators()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var starts = new HashSet<Vector2Int>();
        var ends = new HashSet<Vector2Int>();
        foreach (int seed in Enumerable.Range(0, 512).Concat(new[] { int.MinValue, -1, int.MaxValue }))
        {
            var island = Island.Generate(seed, true);
            // Two trails meeting only at the summit, which is the highest cell.
            bool valid = island.Routes.Count == 2 && island.Cells.Length > 600 &&
                island.Height[island.Peak] == island.Height.Max() &&
                island.Routes[0].Intersect(island.Routes[1]).SequenceEqual(new[] { island.Peak });
            // Seeds used in the report.
            if (seed == 17) valid &= island.Height[island.Peak] == 25;
            if (seed == 19) valid &= island.Height[island.Peak] == 27;
            for (int i = 0; i < island.Height.Length; i++)
            {
                valid &= island.Ridge[i] == 0 || island.Ridge[i] == island.InitialWave[i];
                valid &= island.InitialWave[i] == 0 || island.InitialWave[i] == island.MiddleWave[i];
                valid &= island.MiddleWave[i] == 0 || island.MiddleWave[i] == island.Height[i];
            }
            foreach (var route in island.Routes)
            {
                int entry = route.First();
                int sign = route == island.Routes[0] ? 1 : -1;
                valid &= island.Cells[entry].x * sign >= 9 && island.Neighbors[entry].Length < 4 &&
                    island.Height[entry] == island.Height.Min() && route.Last() == island.Peak;
                for (int k = 0; k < route.Count - 1; k++)
                {
                    int i = route[k], next = route[k + 1];
                    valid &= (island.Cells[i].x - island.Cells[island.Peak].x) * sign > 0 &&
                        island.Neighbors[i].Contains(next) && island.Height[next] - island.Height[i] <= 1 &&
                        island.Height[next] >= island.Height[i] &&
                        island.Neighbors[i].Count(j => Math.Abs(island.Height[j] - island.Height[i]) <= 1) == (k == 0 ? 1 : 2);
                }
                starts.Add(island.Cells[entry]);
            }
            if (!valid) throw new Exception("Endpoint or route test failed: " + seed);
            ends.Add(island.Cells[island.Peak]);
        }
        // Diversity across seeds.
        if (starts.Count < 20 || ends.Count < 12) throw new Exception("Endpoints do not vary enough");
        Debug.Log("Island check: 515 seeds in " + clock.ElapsedMilliseconds + " ms, " + starts.Count + " entry coordinates, " +
            ends.Count + " summit coordinates");
        clock.Restart();

        for (int i = 0; i < 100; i++)
        {
            var apt = Apartment.Generate(i, true);
            int fixedRooms = 0;
            foreach (var frame in apt.LayoutSteps)
            {
                int count = frame.Count(room => room != null);
                if (count <= fixedRooms || count >= 9) throw new Exception("Invalid WFC step: " + i);
                fixedRooms = count;
                for (int cell = 0; cell < 9; cell++)
                {
                    if (frame[cell] == null) continue;
                    var p = new Vector2Int(cell % 3, cell / 3) * 4;
                    var use = apt.Floor.TryGetValue(p, out var roomUse) ? roomUse : Apartment.Use.Outside;
                    if (use != frame[cell].Use) throw new Exception("Layout step changed: " + i);
                }
            }
            if (apt.Reachable.Count + apt.Items.Sum(item => item.Bounds.width * item.Bounds.height) != apt.Floor.Count ||
                !apt.Items.All(item => apt.Reachable.Contains(item.Front))) throw new Exception("Reachability overlay failed: " + i);
            CheckFurniture(apt, i);
            if (apt.Items.Count != 9 || !apt.IsWalkable()) throw new Exception("Room test failed: " + i);
        }
        Debug.Log("Interior check: 100 seeds in " + clock.ElapsedMilliseconds + " ms");
    }

    // Grouping rules from Apartment.PairsWith, no piece on a door.
    static void CheckFurniture(Apartment apt, int seed)
    {
        Apartment.Item Get(Apartment.Piece kind) => apt.Items.Single(i => i.Kind == kind);
        Vector2Int Face(Apartment.Item item) => item.Front - item.Facing;
        var sofa = Get(Apartment.Piece.Sofa);
        var tv = Get(Apartment.Piece.Television);
        var table = Get(Apartment.Piece.CoffeeTable);
        var tvOffset = Face(tv) - Face(sofa);
        int distance = Math.Abs(tvOffset.x) + Math.Abs(tvOffset.y);
        var living = apt.Rooms.Single(r => r.Use == Apartment.Use.Living).Bounds;
        if (Face(table) != Face(sofa) + 2 * sofa.Facing || tv.Facing != -sofa.Facing ||
            distance < 4 || tvOffset != sofa.Facing * distance || living.Contains(Face(tv) - tv.Facing))
            throw new Exception("Living room grouping failed: " + seed);
        var counter = Get(Apartment.Piece.Counter);
        var dining = Get(Apartment.Piece.DiningTable);
        var delta = Face(dining) - Face(counter) - counter.Facing * 2;
        var basin = Get(Apartment.Piece.Basin);
        var toilet = Get(Apartment.Piece.Toilet);
        var bathroomOffset = Face(toilet) - Face(basin);
        var bed = Get(Apartment.Piece.Bed);
        var wardrobe = Get(Apartment.Piece.Wardrobe);
        var gap = Math.Max(Math.Max(bed.Bounds.xMin - wardrobe.Bounds.xMax, wardrobe.Bounds.xMin - bed.Bounds.xMax),
            Math.Max(bed.Bounds.yMin - wardrobe.Bounds.yMax, wardrobe.Bounds.yMin - bed.Bounds.yMax));
        if (dining.Facing != counter.Facing || delta.sqrMagnitude > 1 || delta.x * counter.Facing.x + delta.y * counter.Facing.y != 0 ||
            basin.Facing != toilet.Facing || bathroomOffset.sqrMagnitude != 4 ||
            bathroomOffset.x * basin.Facing.x + bathroomOffset.y * basin.Facing.y != 0 || gap < 1 ||
            bed.Facing == wardrobe.Facing || apt.Items.Any(item => apt.Doors.Any(door => item.Bounds.Contains(door.Item1))))
            throw new Exception("Room furnishing rule failed: " + seed);
    }

    static void CheckDemo(WfcDemo demo)
    {
        demo.Indoors = false; demo.Generate(); CheckStages(demo);
        demo.Indoors = true; demo.Generate(); CheckStages(demo);
    }

    // Every Next changes the scene; Back restores it exactly.
    static void CheckStages(WfcDemo demo)
    {
        var stages = new string[demo.LastStage + 1];
        for (int i = 0; i < stages.Length; i++)
        {
            demo.ShowStage(i);
            stages[i] = SceneState(demo);
            if (i > 0 && stages[i] == stages[i - 1]) throw new Exception("Identical stages: " + i);
        }
        for (int i = demo.LastStage; i >= 0; i--)
        {
            demo.ShowStage(i);
            if (demo.Stage != i || SceneState(demo) != stages[i]) throw new Exception("Back failed: " + i);
        }
    }

    static string SceneState(WfcDemo demo)
    {
        return string.Join("|", demo.GetComponentsInChildren<Renderer>().Select(r =>
            r.transform.position + "/" + r.transform.localScale + "/" + r.transform.rotation + "/" + r.sharedMaterial.name + "/" +
            (r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null ? filter.sharedMesh.name : "")));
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
