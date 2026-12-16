using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class Look
{
    static readonly Color Sea = Hex("#8E9FA8");
    static readonly string[,] Palette =
    {
        { "#AEB383", "#9C93AB" }, { "#D2B98C", "#BDA27C" }, { "#BDB9C2", "#9F9AA8" }, { "#5A5866", "#46444F" },
        { "#7FA3B8", "#6A8CA0" }, { "#EEEAE2", "#D3CDC6" }, { "#8C6F5E", "#735A4D" }, { "#E8C35E", "#C9A247" },
        { "#C45E4C", "#A24B3D" }, { "#748C64", "#667D58" }, { "#A3685B", "#8A564B" },
    };
    static Material[] outdoor, indoor;
    static Material sea;
    static Texture2D shore;

    static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

    public static Material[] Paints(bool indoors)
    {
        ref var cache = ref indoors ? ref indoor : ref outdoor;
        if (cache != null && cache[0] != null) return cache;
        cache = new Material[Palette.GetLength(0)];
        for (int i = 0; i < cache.Length; i++)
        {
            var top = Hex(Palette[i, 0]);
            bool terrain = !indoors && i <= (int)Paint.Gray;
            var mat = new Material(Shader.Find("WFC/Terrain")) { name = ((Paint)i).ToString(), hideFlags = HideFlags.DontSave };
            mat.SetColor("_Color", top);
            mat.SetColor("_SideColor", indoors ? top * .88f : Hex(Palette[i, 1]));
            mat.SetFloat("_Lip", terrain ? .24f : 0);
            mat.SetFloat("_Crease", terrain ? .28f : 0);
            mat.SetFloat("_Base", terrain && i == (int)Paint.Green ? .22f : 0);
            mat.SetFloat("_Rise", indoors ? 1 : 22);
            cache[i] = mat;
        }
        return cache;
    }

    public static void Environment(Camera view, bool indoors)
    {
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = indoors ? Hex("#B9B5B4") : Sea;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#ABABC4");
        RenderSettings.ambientEquatorColor = Hex("#9A9CAC");
        RenderSettings.ambientGroundColor = Hex("#76727F");
        RenderSettings.fog = !indoors;
        RenderSettings.fogColor = Sea;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 85;
        RenderSettings.fogEndDistance = 190;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.shadowProjection = ShadowProjection.CloseFit;
        QualitySettings.shadowCascades = 1;
        QualitySettings.shadowDistance = indoors ? 120 : 230;
        var sun = Object.FindFirstObjectByType<Light>();
        sun.color = Hex("#FFF1DD");
        sun.intensity = .72f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .55f;
        sun.shadowBias = .03f;
        sun.shadowNormalBias = .25f;
        sun.transform.rotation = Quaternion.Euler(48, 62, 0);
    }

    // The sea shader draws the beach and foam from this map of distance to the nearest land tile.
    public static Material SeaMaterial(Island island)
    {
        const float texel = .2f, reach = 14;
        var coast = new List<Vector2>();
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < island.Cells.Length; i++)
        {
            var p = new Vector2(island.Cells[i].x * Island.TileWidth, island.Cells[i].y * Island.TileDepth);
            min = Vector2.Min(min, p - Vector2.one * reach); max = Vector2.Max(max, p + Vector2.one * reach);
            if (island.Neighbors[i].Length < 4) coast.Add(p);
        }
        int w = Mathf.CeilToInt((max.x - min.x) / texel), h = Mathf.CeilToInt((max.y - min.y) / texel);
        var field = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = min + new Vector2(x + .5f, y + .5f) * texel;
                float best = reach * reach;
                foreach (var c in coast)
                {
                    // Distance to the tile edge.
                    float dx = Mathf.Max(Mathf.Abs(p.x - c.x) - Island.TileWidth / 2, 0);
                    float dy = Mathf.Max(Mathf.Abs(p.y - c.y) - Island.TileDepth / 2, 0);
                    best = Mathf.Min(best, dx * dx + dy * dy);
                }
                field[y * w + x] = Mathf.Sqrt(best) / reach;
            }
        Contours.Blur(field, w, h, 3);
        var pixels = new Color32[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32((byte)(field[i] * 255), 0, 0, 255);
        if (shore != null) Object.DestroyImmediate(shore);
        shore = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        shore.SetPixels32(pixels);
        shore.Apply();
        if (sea == null) sea = new Material(Shader.Find("WFC/Sea")) { hideFlags = HideFlags.DontSave };
        sea.SetColor("_Color", Sea);
        sea.SetTexture("_Field", shore);
        sea.SetVector("_FieldRect", new Vector4(min.x, min.y, w * texel, h * texel));
        sea.SetFloat("_FieldScale", reach);
        return sea;
    }
}
