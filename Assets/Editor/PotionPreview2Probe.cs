using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>[PotionPreview2] UserProvided 물약 9종 전수 렌더 — 개별 PNG + 3×3 그리드 합성.</summary>
public static class PotionPreview2Probe
{
    static readonly string[] Ids =
    {
        "potion_hp", "potion_hp_small", "potion_hp_big",
        "potion_mp", "potion_stealth", "potion_sedative",
        "potion_agility", "potion_attack", "potion_defense",
    };
    const int IconSize = 256;
    const int Super = 4;

    public static void Run()
    {
        var report = new System.Text.StringBuilder();
        var tiles = new Texture2D[Ids.Length];
        try
        {
            for (int i = 0; i < Ids.Length; i++)
            {
                var prefab = Resources.Load<GameObject>("Models/UserProvided/" + Ids[i]);
                if (prefab == null) throw new System.Exception("Resources.Load 실패: " + Ids[i]);
                var go = Object.Instantiate(prefab);
                var rends = go.GetComponentsInChildren<Renderer>(true);
                var bounds = rends[0].bounds;
                for (int r = 1; r < rends.Length; r++) bounds.Encapsulate(rends[r].bounds);

                var camGo = new GameObject("PreviewCam_" + i);
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.06f, 0.06f, 0.09f, 1f);
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.12f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 1000f;
                var viewDir = (Vector3.up * 0.25f + Vector3.back).normalized;
                camGo.transform.position = bounds.center + viewDir * 5f;
                camGo.transform.LookAt(bounds.center);
                MakeLight(camGo.transform, "Key", new Vector3(35f, 25f, 0f), 0.60f);
                MakeLight(camGo.transform, "Fill", new Vector3(180f, 0f, 0f), 0.10f);
                MakeLight(camGo.transform, "Rim", new Vector3(0f, 60f, 180f), 0.45f);

                int rtSize = IconSize * Super;
                var rt = new RenderTexture(rtSize, rtSize, 24);
                cam.targetTexture = rt;
                cam.Render();
                var src = new Texture2D(rtSize, rtSize, TextureFormat.RGBA32, false);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                src.ReadPixels(new Rect(0, 0, rtSize, rtSize), 0, 0);
                src.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;

                tiles[i] = Downsample(src, IconSize, Super);
                string full = Path.Combine(Directory.GetCurrentDirectory(), "TestOutput/potion2_" + Ids[i] + ".png");
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllBytes(full, tiles[i].EncodeToPNG());
                report.AppendLine("개별 저장: " + Ids[i]);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(camGo);
            }

            int grid = 3, tile = IconSize, gap = 8;
            var sheet = new Texture2D(grid * tile + (grid + 1) * gap, grid * tile + (grid + 1) * gap, TextureFormat.RGBA32, false);
            var bg = new Color32(10, 10, 16, 255);
            var px = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            for (int g = 0; g < grid * grid; g++)
            {
                var t = tiles[g];
                if (t == null) continue;
                int cellX = g % grid, cellY = grid - 1 - g / grid;
                int ox = gap + cellX * (tile + gap), oy = gap + cellY * (tile + gap);
                var tp = t.GetPixels32();
                for (int y = 0; y < tile; y++)
                    for (int x = 0; x < tile; x++)
                        px[(oy + y) * sheet.width + (ox + x)] = tp[y * tile + x];
            }
            sheet.SetPixels32(px);
            sheet.Apply();
            string sheetFull = Path.Combine(Directory.GetCurrentDirectory(), "TestOutput/potion2_grid.png");
            File.WriteAllBytes(sheetFull, sheet.EncodeToPNG());
            report.AppendLine("그리드 저장: " + sheetFull);
        }
        catch (System.Exception e)
        {
            report.AppendLine("FAIL: " + e.Message);
            Debug.LogError("[PotionPreview2] " + e);
        }
        File.WriteAllText("TestOutput/potion_preview2_report.txt", report.ToString());
        EditorApplication.Exit(File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "TestOutput/potion2_grid.png")) ? 0 : 1);
    }

    static void MakeLight(Transform anchor, string name, Vector3 euler, float intensity)
    {
        var lgo = new GameObject("PreviewLight_" + name);
        lgo.transform.SetParent(anchor, false);
        lgo.transform.localPosition = Vector3.zero;
        lgo.transform.localRotation = Quaternion.Euler(euler);
        var l = lgo.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = intensity;
    }

    static Texture2D Downsample(Texture2D src, int size, int super)
    {
        var px = src.GetPixels32();
        var dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var outPx = new Color32[size * size];
        float lumSum = 0f;
        var lum = new float[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int r = 0, g = 0, b = 0, a = 0, n = 0;
                for (int sy = 0; sy < super; sy++)
                    for (int sx = 0; sx < super; sx++)
                    {
                        var p = px[(y * super + sy) * (size * super) + (x * super + sx)];
                        r += p.r; g += p.g; b += p.b; a += p.a; n++;
                    }
                var c = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
                outPx[y * size + x] = c;
                float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                lum[y * size + x] = l; lumSum += l;
            }
        float mean = lumSum / (size * size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var c = outPx[y * size + x];
                float fx = (x / (float)size - 0.5f), fy = (y / (float)size - 0.5f);
                float v = 1f - 0.15f * (fx * fx + fy * fy) * 2.5f;
                float rr = Mathf.Clamp01((c.r / 255f - mean) * 1.05f * v);
                float gg = Mathf.Clamp01((c.g / 255f - mean) * 1.05f * v);
                float bb = Mathf.Clamp01((c.b / 255f - mean) * 1.05f * v);
                outPx[y * size + x] = new Color32((byte)(rr * 255f), (byte)(gg * 255f), (byte)(bb * 255f), c.a);
            }
        dst.SetPixels32(outPx);
        dst.Apply();
        return dst;
    }
}
