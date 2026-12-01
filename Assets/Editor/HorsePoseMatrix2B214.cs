using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

// [214차 W0e] 위치/회전 분리 판정 — B2(위치=바인드 복원·회전=클립) vs B3(회전=바인드 복원·위치=클립)
// + FBX-GLB 바인드 오프셋(position/rotation) 차이 상위 리포트. 배치: -executeMethod HorsePoseMatrix2B214.Run
public static class HorsePoseMatrix2B214
{
    const string OutDir = "TestOutput/horse_bind_delta_214";
    const string IdleFbx = "Assets/Animations/말/갈색말 대기.fbx";

    sealed class Snap { public Vector3 pos; public Quaternion rot; }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        try { Exec(sb); sb.AppendLine("DONE_POSEMATRIX2B"); }
        catch (Exception e) { sb.AppendLine("EXCEPTION: " + e); }
        File.WriteAllText(Path.Combine(OutDir, "posematrix2b_report.txt"), sb.ToString());
        Debug.Log("[HorsePoseMatrix2B214] report written");
    }

    static AnimationClip LoadIdleClip()
    {
        AnimationClip best = null;
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath(IdleFbx).OfType<AnimationClip>())
        {
            if (c.name.StartsWith("__preview", StringComparison.Ordinal)) continue;
            if (best == null || c.length > best.length) best = c;
        }
        return best;
    }

    static GameObject InstantFbx() { var s = AssetDatabase.LoadAssetAtPath<GameObject>(IdleFbx); if (s == null) throw new Exception("fbx null"); var g = UnityEngine.Object.Instantiate(s); g.name = "P2B_fbx"; return g; }
    static GameObject InstantGlb() { var s = Resources.Load<GameObject>("Models/UserProvided/말/백마"); if (s == null) throw new Exception("glb null"); var g = UnityEngine.Object.Instantiate(s); g.name = "P2B_glb"; return g; }

    static Dictionary<string, Snap> CaptureBind(GameObject go)
    {
        var m = new Dictionary<string, Snap>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            m[t.name] = new Snap { pos = t.localPosition, rot = t.localRotation };
        return m;
    }

    static List<string> DrivenRotPaths(AnimationClip clip)
    {
        var set = new HashSet<string>();
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
            if (b.propertyName != null && b.propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal)) set.Add(b.path);
        int posCurves = 0, sclCurves = 0;
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName != null && b.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal)) posCurves++;
            if (b.propertyName != null && b.propertyName.StartsWith("m_LocalScale", StringComparison.Ordinal)) sclCurves++;
        }
        Debug.Log("[P2B] positionCurves=" + posCurves + " scaleCurves=" + sclCurves);
        File.AppendAllText(Path.Combine(OutDir, "posematrix2b_report.txt"), "clip positionCurves=" + posCurves + " scaleCurves=" + sclCurves + "\n");
        return set.ToList();
    }

    static Transform Resolve(GameObject go, string path)
    {
        var cur = go.transform;
        if (string.IsNullOrEmpty(path)) return cur;
        foreach (var seg in path.Split('/'))
        {
            Transform next = null;
            foreach (Transform ch in cur) if (ch.name == seg) { next = ch; break; }
            if (next == null) return null;
            cur = next;
        }
        return cur;
    }

    static readonly string[] WatchBones = { "head", "spine.006", "Root", "f_hoof.L", "f_hoof.R", "r_hoof.L", "r_hoof.R" };

    static void Capture(StringBuilder sb, GameObject go, string key)
    {
        var tmap = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (!tmap.ContainsKey(t.name)) tmap[t.name] = t;
        var rends = go.GetComponentsInChildren<Renderer>(true);
        bool has = false; var b = new Bounds();
        foreach (var r in rends) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
        sb.AppendLine("== " + key + " ==");
        if (has) sb.AppendLine("bounds center=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
        foreach (var bn in WatchBones)
        {
            Transform t; if (tmap.TryGetValue(bn, out t)) sb.AppendLine("  " + bn + " worldY=" + t.position.y.ToString("F3"));
            else sb.AppendLine("  " + bn + " NOT-FOUND");
        }
        Transform head, fh, rh;
        if (tmap.TryGetValue("head", out head) && tmap.TryGetValue("f_hoof.L", out fh) && tmap.TryGetValue("r_hoof.L", out rh) && has)
        {
            float bodyY = b.center.y;
            bool standing = head.position.y > bodyY && bodyY > fh.position.y && bodyY > rh.position.y;
            bool bellyUp = fh.position.y > bodyY && rh.position.y > bodyY && bodyY > head.position.y;
            sb.AppendLine("  VERDICT: " + (standing ? "STANDING" : bellyUp ? "BELLY-UP" : "OTHER"));
        }
        if (has) CapturePng(go, b, key);
    }

    static void CapturePng(GameObject go, Bounds b, string key)
    {
        var camGo = new GameObject("P2B_Cam"); var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        var dir = new Vector3(-1f, 0.7f, -1.2f).normalized;
        float dist = Mathf.Max(1f, b.size.magnitude) * 1.5f;
        camGo.transform.position = b.center + dir * dist;
        camGo.transform.LookAt(b.center);
        cam.nearClipPlane = 0.01f; cam.farClipPlane = dist * 4f + 10f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
        var lightGo = new GameObject("P2B_Light"); lightGo.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
        var li = lightGo.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.1f;
        var rt = new RenderTexture(512, 512, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, 512f, 512f), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null; rt.Release();
        File.WriteAllBytes(Path.Combine(OutDir, "pose2b_" + key + ".png"), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo); UnityEngine.Object.DestroyImmediate(lightGo);
    }

    static void Exec(StringBuilder sb)
    {
        var idle = LoadIdleClip(); if (idle == null) throw new Exception("no idle clip");
        var driven = DrivenRotPaths(idle);
        sb.AppendLine("driven rot paths=" + driven.Count);

        var bindGlb = CaptureBind(InstantGlb());
        var bindFbx = CaptureBind(InstantFbx());
        var diffs = new List<Tuple<float, float, string>>();
        foreach (var kv in bindGlb)
        {
            Snap f;
            if (!bindFbx.TryGetValue(kv.Key, out f)) continue;
            float dp = Vector3.Distance(kv.Value.pos, f.pos);
            float dr = Quaternion.Angle(kv.Value.rot, f.rot);
            diffs.Add(Tuple.Create(dp, dr, kv.Key));
        }
        sb.AppendLine("── FBX vs GLB 바인드 차이 상위(Δpos 내림차순) ──");
        foreach (var d in diffs.OrderByDescending(x => x.Item1).Take(12))
            sb.AppendLine("  " + d.Item3 + " dPos=" + d.Item1.ToString("F4") + " dRot=" + d.Item2.ToString("F1") + "°");

        AnimationMode.StartAnimationMode();
        try
        {
            // B2: 위치=GLB바인드 복원, 회전=클립 그대로
            {
                var go = InstantGlb();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(go, idle, 0f);
                AnimationMode.EndSampling();
                int n = 0;
                foreach (var p in driven)
                {
                    var t = Resolve(go, p); Snap s;
                    if (t != null && bindGlb.TryGetValue(t.name, out s)) { t.localPosition = s.pos; n++; }
                }
                sb.AppendLine("B2 posRestored=" + n);
                Capture(sb, go, "B2_posbind_rotclip");
                UnityEngine.Object.DestroyImmediate(go);
            }
            // B3: 회전=GLB바인드 복원, 위치=클립 그대로
            {
                var go = InstantGlb();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(go, idle, 0f);
                AnimationMode.EndSampling();
                int n = 0;
                foreach (var p in driven)
                {
                    var t = Resolve(go, p); Snap s;
                    if (t != null && bindGlb.TryGetValue(t.name, out s)) { t.localRotation = s.rot; n++; }
                }
                sb.AppendLine("B3 rotRestored=" + n);
                Capture(sb, go, "B3_rotbind_posclip");
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
        finally { AnimationMode.StopAnimationMode(); }
    }
}
