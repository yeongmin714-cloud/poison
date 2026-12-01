using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>[PotionPreview] 던전팩 물약 GLB 예시 렌더 — 아이콘 베이크 파이프라인(정면 직교·3점 조명·4배 슈퍼샘플·후처리) 재용.</summary>
public static class PotionPreviewProbe
{
    const string ResourcePath = "Models/Dungeon/Potion_1_1";
    const string OutPng = "TestOutput/potion_preview_Potion_1_1.png";
    const int IconSize = 256;
    const int Super = 4;

    public static void Run()
    {
        var report = new System.Text.StringBuilder();
        try
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null) throw new System.Exception("Resources.Load 실패: " + ResourcePath);
            var go = Object.Instantiate(prefab);
            go.name = "PotionPreviewRoot";

            var rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) throw new System.Exception("렌더러 0건");
            var bounds = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) bounds.Encapsulate(rends[i].bounds);
            report.AppendLine($"bounds size={bounds.size:F3} center={bounds.center:F3}");

            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.06f, 0.09f, 1f);
            float ortho = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.12f;
            cam.orthographic = true;
            cam.orthographicSize = ortho;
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

            var dst = DownsampleWithPostFX(src, IconSize, Super);

            string full = Path.Combine(Directory.GetCurrentDirectory(), OutPng);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, dst.EncodeToPNG());
            report.AppendLine("저장 완료: " + full);
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(camGo);
        }
        catch (System.Exception e)
        {
            report.AppendLine("FAIL: " + e.Message);
            Debug.LogError("[PotionPreview] " + e);
        }
        File.WriteAllText("TestOutput/potion_preview_report.txt", report.ToString());
        EditorApplication.Exit(File.Exists(Path.Combine(Directory.GetCurrentDirectory(), OutPng)) ? 0 : 1);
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

    static Texture2D DownsampleWithPostFX(Texture2D src, int size, int super)
    {
        var px = src.GetPixels32();
        var dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var outPx = new Color32[size * size];
        float lumSum = 0f;
        var lum = new float[size * size];
        int block = super;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int r = 0, g = 0, b = 0, a = 0, n = 0;
                for (int sy = 0; sy < block; sy++)
                    for (int sx = 0; sx < block; sx++)
                    {
                        var p = px[(y * block + sy) * (size * block) + (x * block + sx)];
                        r += p.r; g += p.g; b += p.b; a += p.a; n++;
                    }
                var c = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
                outPx[y * size + x] = c;
                float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                lum[y * size + x] = l; lumSum += l;
            }
        float mean = lumSum / (size * size);
        float vign = 0.15f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var c = outPx[y * size + x];
                float fx = (x / (float)size - 0.5f), fy = (y / (float)size - 0.5f);
                float v = 1f - vign * (fx * fx + fy * fy) * 2.5f;
                float r = Mathf.Clamp01(c.r / 255f), g = Mathf.Clamp01(c.g / 255f), b = Mathf.Clamp01(c.b / 255f);
                float a = c.a / 255f;
                r = Mathf.Clamp01((r - mean + (r - mean) * 0.05f) * v);
                g = Mathf.Clamp01((g - mean + (g - mean) * 0.05f) * v);
                b = Mathf.Clamp01((b - mean + (b - mean) * 0.05f) * v);
                outPx[y * size + x] = new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(b * 255f), (byte)(a * 255f));
            }
        dst.SetPixels32(outPx);
        dst.Apply();
        return dst;
    }
}
