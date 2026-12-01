using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

// [217차 P1] 말 애니메이션 리타깃 베이커 — 월드 델타 방식(BRANCH_A, TestOutput/retarget217/geometry_report 확정).
// δ_i = Wx_i(t)·inv(Wx_i^bind) → W'_i = δ_i·WY_i^bind → q'_i = inv(W'_parent)·W'_i (parent-first 역산)
// 소스: Assets/Animations/말/황마{대기,걷기,질주,앞발 들고 서기}.fbx (모델+클립 동일 리그 — FS1~FS6 STANDING 실측)
// 대상: Assets/Resources/Models/UserProvided/말/{백마,적토마,황마}.glb (FBX 클립 불호환 리그 — 본 툴로 보정)
// 산출: Assets/Animations/Retarget217/{품종}_{idle,walk,gallop,rear}.asset (회전 커브만 — position/scale 미기록=제자리)
public static class HorseRetargetBaker217
{
    const string OutDir = "TestOutput/retarget217";
    const string ClipDir = "Assets/Animations/Retarget217";
    const float SampleFps = 15f;

    static readonly string[] SrcFbx = { "황마 대기.fbx", "황마 걷기.fbx", "황마 질주.fbx", "황마 앞발 들고 서기.fbx" };
    static readonly string[] StateNames = { "idle", "walk", "gallop", "rear" };
    static readonly string[] Targets = { "백마", "적토마", "황마" };

    sealed class Bone { public string name, path; public Transform t; public Quaternion bindWorld; }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        Directory.CreateDirectory(ClipDir);
        var sb = new StringBuilder();
        try { Exec(sb); sb.AppendLine("DONE_RETARGET217"); }
        catch (Exception e) { sb.AppendLine("EXCEPTION: " + e); sb.AppendLine("FAILED_RETARGET217"); Debug.LogException(e); }
        File.WriteAllText(Path.Combine(OutDir, "bake_report.txt"), sb.ToString());
        Debug.Log("[RetargetBaker217] report written");
    }

    static GameObject LoadFbx(string file)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(SrcDirOf(file));
        if (src == null) throw new Exception("FBX 로드 실패: " + file);
        var go = UnityEngine.Object.Instantiate(src);
        go.name = "Baker_Src_" + Path.GetFileNameWithoutExtension(file);
        return go;
    }

    static string SrcDirOf(string file) { return "Assets/Animations/말/" + file; }

    static GameObject LoadGlb(string breed)
    {
        var src = Resources.Load<GameObject>("Models/UserProvided/말/" + breed);
        if (src == null) throw new Exception("GLB 로드 실패: " + breed);
        var go = UnityEngine.Object.Instantiate(src);
        go.name = "Baker_Tgt_" + breed;
        return go;
    }

    static Dictionary<string, Bone> Map(GameObject go)
    {
        var map = new Dictionary<string, Bone>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            if (t == go.transform) continue;
            var parts = new List<string>();
            var cur = t;
            while (cur != null && cur != go.transform) { parts.Add(cur.name); cur = cur.parent; }
            parts.Reverse();
            map[t.name] = new Bone { name = t.name, path = string.Join("/", parts), t = t, bindWorld = t.rotation };
        }
        return map;
    }

    static int Depth(Dictionary<string, Bone> map, Bone b)
    {
        int d = 0; var cur = b.t.parent;
        while (cur != null && map.ContainsKey(cur.name)) { d++; cur = cur.parent; }
        return d;
    }

    static void Exec(StringBuilder sb)
    {
        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var tgtName in Targets)
            {
                var tgt = LoadGlb(tgtName);
                var tmap = Map(tgt);
                for (int si = 0; si < StateNames.Length; si++)
                {
                    var state = StateNames[si];
                    var src = LoadFbx(SrcFbx[si]);
                    var smap = Map(src);
                    var clip = LongestClip(SrcFbx[si]);
                    if (clip == null) throw new Exception("클립 없음: " + SrcFbx[si]);
                    int frames = Mathf.Max(2, Mathf.CeilToInt(clip.length * SampleFps) + 1);
                    var curves = new Dictionary<string, List<float[]>>();
                    for (int f = 0; f < frames; f++)
                    {
                        float t = Mathf.Clamp(f / SampleFps, 0f, clip.length);
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(src, clip, t);
                        AnimationMode.EndSampling();
                        var ordered = smap.Values.OrderBy(b => Depth(smap, b)).ToList();
                        var newWorld = new Dictionary<string, Quaternion>();
                        foreach (var b in ordered)
                        {
                            var delta = b.t.rotation * Quaternion.Inverse(b.bindWorld);
                            var wy = tmap.ContainsKey(b.name) ? tmap[b.name].bindWorld : Quaternion.identity;
                            newWorld[b.name] = delta * wy;
                        }
                        foreach (var b in ordered)
                        {
                            if (!tmap.ContainsKey(b.name)) continue;
                            var pn = (b.t.parent != null && smap.ContainsKey(b.t.parent.name)) ? b.t.parent.name : null;
                            Quaternion pw = (pn != null && newWorld.ContainsKey(pn)) ? newWorld[pn] : Quaternion.identity;
                            var local = Quaternion.Inverse(pw) * newWorld[b.name];
                            if (!curves.TryGetValue(b.path, out var rows)) curves[b.path] = rows = new List<float[]>();
                            rows.Add(new[] { t, local.x, local.y, local.z, local.w });
                        }
                    }
                    var outClip = BuildClip(curves);
                    var assetPath = ClipDir + "/" + tgtName + "_" + state + ".asset";
                    AssetDatabase.CreateAsset(outClip, assetPath);
                    sb.AppendLine("[BAKE] " + tgtName + "_" + state + ": frames=" + frames + " len=" + clip.length.ToString("F2") + " paths=" + curves.Count + " -> " + assetPath);
                    UnityEngine.Object.DestroyImmediate(src);
                }
                Validate(sb, tgtName, tgt, tmap);
                UnityEngine.Object.DestroyImmediate(tgt);
            }
            AssetDatabase.SaveAssets();
        }
        finally { AnimationMode.StopAnimationMode(); }
    }

    static AnimationClip LongestClip(string fbxFile)
    {
        AnimationClip best = null;
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath(SrcDirOf(fbxFile)).OfType<AnimationClip>())
        {
            if (c.name.StartsWith("__preview", StringComparison.Ordinal)) continue;
            if (best == null || c.length > best.length) best = c;
        }
        return best;
    }

    static AnimationClip BuildClip(Dictionary<string, List<float[]>> curves)
    {
        var clip = new AnimationClip();
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        var props = new[] { "x", "y", "z", "w" };
        foreach (var kv in curves)
        {
            var rows = kv.Value.OrderBy(r => r[0]).ToList();
            for (int c = 0; c < 4; c++)
            {
                var b = EditorCurveBinding.FloatCurve(kv.Key, typeof(Transform), "m_LocalRotation." + props[c]);
                var curve = new AnimationCurve();
                foreach (var r in rows) curve.AddKey(new Keyframe(r[0], r[c + 1]));
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
        }
        return clip;
    }

    static readonly string[] WatchBones = { "head", "spine.006", "Root", "f_hoof.L", "f_hoof.R", "r_hoof.L", "r_hoof.R" };

    static void Validate(StringBuilder sb, string breed, GameObject tgt, Dictionary<string, Bone> tmap)
    {
        foreach (var state in new[] { "idle", "walk" })
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipDir + "/" + breed + "_" + state + ".asset");
            if (clip == null) { sb.AppendLine("[VALIDATE] 누락: " + breed + "_" + state); continue; }
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(tgt, clip, state == "walk" ? 0.5f : 0f);
            AnimationMode.EndSampling();
            var tmapV = new Dictionary<string, Transform>();
            foreach (var t in tgt.GetComponentsInChildren<Transform>(true)) if (!tmapV.ContainsKey(t.name)) tmapV[t.name] = t;
            var rends = tgt.GetComponentsInChildren<Renderer>(true);
            bool has = false; var bnd = new Bounds();
            foreach (var r in rends) { if (!has) { bnd = r.bounds; has = true; } else bnd.Encapsulate(r.bounds); }
            sb.AppendLine("== VALIDATE " + breed + "_" + state + " ==");
            if (has) sb.AppendLine("bounds center=" + bnd.center.ToString("F3") + " size=" + bnd.size.ToString("F3"));
            foreach (var bn in WatchBones)
            {
                Transform wt; if (tmapV.TryGetValue(bn, out wt)) sb.AppendLine("  " + bn + " worldY=" + wt.position.y.ToString("F3"));
                else sb.AppendLine("  " + bn + " NOT-FOUND");
            }
            Transform head, fh, rh;
            string verdict = "N/A";
            if (tmapV.TryGetValue("head", out head) && tmapV.TryGetValue("f_hoof.L", out fh) && tmapV.TryGetValue("r_hoof.L", out rh) && has)
            {
                float bodyY = bnd.center.y;
                bool standing = head.position.y > bodyY && bodyY > fh.position.y && bodyY > rh.position.y;
                bool belly = fh.position.y > bodyY && rh.position.y > bodyY && bodyY > head.position.y;
                verdict = standing ? "STANDING" : belly ? "BELLY-UP" : "OTHER";
                sb.AppendLine("  VERDICT: " + verdict);
            }
            double sum = 0; int n = 0; float maxA = 0f;
            foreach (var b in tmap.Values)
            {
                if (b.t == null) continue;
                float a = Quaternion.Angle(b.bindWorld, b.t.rotation);
                sum += a; n++; if (a > maxA) maxA = a;
            }
            sb.AppendLine("  bindAngle avg=" + (sum / Math.Max(1, n)).ToString("F2") + "° max=" + maxA.ToString("F2") + "° (idle 기대 소폭)");
            if (has) CapturePng(tgt, bnd, breed + "_" + state);
        }
    }

    static void CapturePng(GameObject go, Bounds b, string key)
    {
        var camGo = new GameObject("B217_Cam"); var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        var dir = new Vector3(-1f, 0.7f, -1.2f).normalized;
        float dist = Mathf.Max(1f, b.size.magnitude) * 1.5f;
        camGo.transform.position = b.center + dir * dist;
        camGo.transform.LookAt(b.center);
        cam.nearClipPlane = 0.01f; cam.farClipPlane = dist * 4f + 10f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
        var lightGo = new GameObject("B217_Light"); lightGo.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
        var li = lightGo.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.1f;
        var rt = new RenderTexture(512, 512, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, 512f, 512f), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null; rt.Release();
        File.WriteAllBytes(Path.Combine(OutDir, "bake_" + key + ".png"), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo); UnityEngine.Object.DestroyImmediate(lightGo);
    }
}
