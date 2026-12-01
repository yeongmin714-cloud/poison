using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;

// [214차 W0d] 말 포즈 매트릭스 결정 실험 — 구성별 본 world Y 제구조 판별(머리>몸>굽=정상 서있기) + 프레이밍 PNG.
// 게임 코드와 무관한 독립 프로브. 배치: -executeMethod HorsePoseMatrix214.Run -quit -batchmode
public static class HorsePoseMatrix214
{
    const string OutDir = "TestOutput/horse_bind_delta_214";
    const string IdleFbx = "Assets/Animations/말/황마 대기.fbx";

    sealed class Cfg
    {
        public string Key; public bool FromFbx; public string Breed; public AnimationClip Clip; public Vector3 GoEuler;
    }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        try { Exec(sb); sb.AppendLine("DONE_POSEMATRIX"); }
        catch (Exception e) { sb.AppendLine("EXCEPTION: " + e); }
        File.WriteAllText(Path.Combine(OutDir, "posematrix_report.txt"), sb.ToString());
        Debug.Log("[HorsePoseMatrix214] report written");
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

    static GameObject InstantFbx()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(IdleFbx);
        if (src == null) throw new Exception("FBX load fail: " + IdleFbx);
        var go = UnityEngine.Object.Instantiate(src);
        go.name = "PM214_A_fbx";
        return go;
    }

    static GameObject InstantGlb(string breed, string tag)
    {
        var src = Resources.Load<GameObject>("Models/UserProvided/말/" + breed);
        if (src == null) throw new Exception("GLB load fail: " + breed);
        var go = UnityEngine.Object.Instantiate(src);
        go.name = "PM214_" + tag;
        return go;
    }

    static readonly string[] WatchBones = { "head", "spine.006", "Root", "f_hoof.L", "f_hoof.R", "r_hoof.L", "r_hoof.R" };

    static void Exec(StringBuilder sb)
    {
        var idle = LoadIdleClip();
        if (idle == null) throw new Exception("idle clip not found in " + IdleFbx);
        sb.AppendLine("idle clip: " + idle.name + " len=" + idle.length.ToString("F2"));

        var cfgs = new List<Cfg>
        {
            new Cfg { Key="A_fbx_clip",       FromFbx=true,  Clip=idle, GoEuler=Vector3.zero },
            new Cfg { Key="B_glb_clip_go0",   Breed="백마",  Clip=idle, GoEuler=Vector3.zero },
            new Cfg { Key="C_glb_clip_x90",   Breed="백마",  Clip=idle, GoEuler=new Vector3(90f,0f,0f) },
            new Cfg { Key="C2_glb_clip_x180", Breed="백마",  Clip=idle, GoEuler=new Vector3(180f,0f,0f) },
            new Cfg { Key="C3_glb_clip_x270", Breed="백마",  Clip=idle, GoEuler=new Vector3(270f,0f,0f) },
            new Cfg { Key="D_glb_bind",       Breed="백마",  Clip=null, GoEuler=Vector3.zero },
        };

        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var c in cfgs)
            {
                var go = c.FromFbx ? InstantFbx() : InstantGlb(c.Breed, c.Key);
                try { CaptureOne(sb, go, c); }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }
    }

    static void CaptureOne(StringBuilder sb, GameObject go, Cfg c)
    {
        go.transform.localRotation = Quaternion.Euler(c.GoEuler);
        if (c.Clip != null)
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(go, c.Clip, 0f);
            AnimationMode.EndSampling();
        }

        var tmap = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (!tmap.ContainsKey(t.name)) tmap[t.name] = t;

        var rends = go.GetComponentsInChildren<Renderer>(true);
        bool has = false; var b = new Bounds();
        foreach (var r in rends) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }

        sb.AppendLine("== " + c.Key + " goEuler=" + c.GoEuler + (c.Clip != null ? " clip=" + c.Clip.name : " NO-CLIP") + " ==");
        sb.AppendLine("bounds center=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
        foreach (var bn in WatchBones)
        {
            Transform t;
            if (tmap.TryGetValue(bn, out t)) sb.AppendLine("  " + bn + " worldY=" + t.position.y.ToString("F3"));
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
        if (has) CapturePng(go, b, c.Key);
    }

    static void CapturePng(GameObject go, Bounds b, string key)
    {
        var camGo = new GameObject("PM214_Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        var dir = new Vector3(-1f, 0.7f, -1.2f).normalized;
        float dist = Mathf.Max(1f, b.size.magnitude) * 1.5f;
        camGo.transform.position = b.center + dir * dist;
        camGo.transform.LookAt(b.center);
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = dist * 4f + 10f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);

        var lightGo = new GameObject("PM214_Light");
        lightGo.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
        var li = lightGo.AddComponent<Light>();
        li.type = LightType.Directional; li.intensity = 1.1f;

        var rt = new RenderTexture(512, 512, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, 512f, 512f), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        rt.Release();
        File.WriteAllBytes(Path.Combine(OutDir, "pose_" + key + ".png"), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(lightGo);
    }

    // ─────────────────────────────────────────────────────────────────
    // [216차 v2] 품종 전용 클립 호환성 검증 (RunBreedMatch)
    //  - GLB(품종) 인스턴스 + 지정 FBX 최장 클립 AnimationMode 직접 샘플링
    //  - 판별식: headY > bodyY(bounds.center.y) > f/r_hoofY → STANDING
    //  - 바인드 각도 통계: 구동 본별 |클립 localRot − GLB 바인드 localRot| (Quaternion.Angle) 평균/최대
    //    (자기 리그 클립이면 소폭 기대, 이질 리그면 큰 폭 → 불호환 판정 근거)
    //  - v2 정정①: G보정 제거 — GO=(0,0,0)에서 판별식 [214 W0d 확정 방법]
    //  - v2 정정②: 구동 경로 추출 StartsWith("m_LocalRotation") 필터 [W0b 전례: 38본 확정]
    //    (GetCurveBindings propertyName은 "m_LocalRotation.x/.y/.z/.w" 분량 — 완전일치로는 0본)
    //  배치: -executeMethod HorsePoseMatrix214.RunBreedMatch -quit -batchmode
    // ─────────────────────────────────────────────────────────────────
    sealed class BreedCfg
    {
        public string Key; public string Breed; public string Fbx; public float SampleT; public bool NoClip;
    }

    public static void RunBreedMatch()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var json = new StringBuilder();
        bool ok = false;
        try { ExecBreed(sb, json); ok = true; }
        catch (Exception e) { sb.AppendLine("EXCEPTION: " + e); }
        sb.AppendLine(ok ? "DONE_BREEDMATCH" : "FAILED_BREEDMATCH");
        File.WriteAllText(Path.Combine(OutDir, "breedmatch_report.txt"), sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "breedmatch.json"), json.ToString());
        Debug.Log("[HorsePoseMatrix214] breedmatch report written ok=" + ok);
    }

    static AnimationClip LoadLongestClip(string fbx)
    {
        AnimationClip best = null;
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>())
        {
            if (c.name.StartsWith("__preview", StringComparison.Ordinal)) continue;
            if (best == null || c.length > best.length) best = c;
        }
        return best;
    }

    static string[] DrivenRotPaths(AnimationClip clip)
    {
        var set = new SortedSet<string>();
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
            if (b.propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal)) set.Add(b.path);
        return set.ToArray();
    }

    static void ExecBreed(StringBuilder sb, StringBuilder json)
    {
        sb.AppendLine("=== [216차] 품종 전용 클립 호환성 검증 (breedmatch) ===");
        sb.AppendLine("생성: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("판별식: headY > bodyY(bounds.center.y) > f/r_hoofY → STANDING");
        sb.AppendLine("바인드각도: 구동 본별 |클립 localRot − GLB 바인드 localRot| 평균/최대 — 자기 리그면 소폭 기대");
        sb.AppendLine("G보정: 없음 — GO=(0,0,0)에서 판별식 [214 W0d 확정]");
        sb.AppendLine("구동경로: GetCurveBindings StartsWith(\"m_LocalRotation\") 필터 [W0b] → GLB 인스턴스 상대경로 매칭");
        sb.AppendLine("");

        var cfgs = new List<BreedCfg>
        {
            new BreedCfg { Key="BM1_baekma_idle",      Breed="백마",   Fbx="Assets/Animations/말/백마 대기.fbx",   SampleT=0f },
            new BreedCfg { Key="BM2_baekma_walk",      Breed="백마",   Fbx="Assets/Animations/말/백마 걷기.fbx",   SampleT=0.5f },
            new BreedCfg { Key="BM3_jeoktoma_idle",    Breed="적토마", Fbx="Assets/Animations/말/적토마 대기.fbx", SampleT=0f },
            new BreedCfg { Key="BM4_hwangma_brown",    Breed="황마",   Fbx="Assets/Animations/말/갈색말 대기.fbx", SampleT=0f },
            new BreedCfg { Key="BM5_ctl_baekma_brown", Breed="백마",   Fbx="Assets/Animations/말/갈색말 대기.fbx", SampleT=0f },
            new BreedCfg { Key="BM6_ctl_baekma_bind",  Breed="백마",   Fbx=null, SampleT=0f, NoClip=true },
        };

        json.AppendLine("{");
        json.AppendLine("  \"probe\": \"216-breedmatch\",");
        json.AppendLine("  \"goEuler\": [0,0,0],");
        json.AppendLine("  \"v2\": \"G-correction removed; driven-path filter StartsWith(m_LocalRotation)\",");
        json.AppendLine("  \"cfgs\": [");

        var jsonItems = new List<string>();
        var summary = new List<string>();
        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var c in cfgs)
            {
                var go = InstantGlb(c.Breed, c.Key);
                try { jsonItems.Add(CaptureBreedOne(sb, summary, go, c)); }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        json.AppendLine("    " + string.Join(",\n    ", jsonItems.ToArray()));
        json.AppendLine("  ]");
        json.AppendLine("}");

        sb.AppendLine("── 요약 (216차) ──");
        foreach (var s in summary) sb.AppendLine(s);
        sb.AppendLine("판독 게이트: ⑥대조=STANDING 필수 / ①=STANDING이면 백마·적토마 전용 클립 호환 확정 / ⑤=OTHER(알려진 불량 재현). matched=0이면 경로 매칭 실패(앞 5개 덤프) — VERDICT 불신뢰.");
    }

    static string CaptureBreedOne(StringBuilder sb, List<string> summary, GameObject go, BreedCfg c)
    {
        // 바인드 로컬회전 기록 (샘플링 전 = GLB 바인드) — 루트 GO 아래 상대경로 키
        var allT = go.GetComponentsInChildren<Transform>(true);
        var bindByPath = new Dictionary<string, Quaternion>();
        foreach (var t in allT)
        {
            var p = RelPath(t, go.transform);
            if (p != null) bindByPath[p] = t.localRotation;
        }

        AnimationClip clip = null; float tSample = 0f; string[] paths = new string[0];
        if (!c.NoClip)
        {
            clip = LoadLongestClip(c.Fbx);
            if (clip == null) throw new Exception("clip not found in " + c.Fbx);
            tSample = Mathf.Clamp(c.SampleT, 0f, clip.length);
            paths = DrivenRotPaths(clip);
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(go, clip, tSample);
            AnimationMode.EndSampling();
        }

        // 바인드 각도 통계 (G 적용 전 — 클립 로컬값 vs 바인드 로컬값, 구동 본별)
        double avgDeg = 0.0, maxDeg = 0.0; string maxBone = "n/a"; int matched = 0;
        var devList = new List<KeyValuePair<string, float>>();
        if (!c.NoClip)
        {
            double sum = 0.0;
            foreach (var p in paths)
            {
                var tr = p.Length == 0 ? go.transform : go.transform.Find(p);
                if (tr == null) continue;
                matched++;
                Quaternion bindQ;
                if (bindByPath.TryGetValue(p, out bindQ))
                {
                    float ang = Quaternion.Angle(bindQ, tr.localRotation); // 클립 로컬값 vs GLB 바인드 로컬값
                    sum += ang;
                    devList.Add(new KeyValuePair<string, float>(p.Length == 0 ? "(root)" : p, ang));
                }
            }
            if (devList.Count > 0)
            {
                avgDeg = sum / devList.Count;
                foreach (var kv in devList) if (kv.Value > maxDeg) { maxDeg = kv.Value; maxBone = kv.Key; }
            }
        }

        // v2: G보정 없음 — GO=(0,0,0) 그대로 판별식

        var tmap = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (!tmap.ContainsKey(t.name)) tmap[t.name] = t;

        var rends = go.GetComponentsInChildren<Renderer>(true);
        bool has = false; var b = new Bounds();
        foreach (var r in rends) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }

        sb.AppendLine("== " + c.Key + " breed=" + c.Breed +
                      (c.NoClip ? " NO-CLIP(BIND)" : " fbx=" + c.Fbx + " clip=" + clip.name + " len=" + clip.length.ToString("F2") + " t=" + tSample.ToString("F2")) +
                      " goEuler=(0,0,0) ==");
        sb.AppendLine("bounds center=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
        foreach (var bn in WatchBones)
        {
            Transform wt;
            if (tmap.TryGetValue(bn, out wt)) sb.AppendLine("  " + bn + " worldY=" + wt.position.y.ToString("F3"));
            else sb.AppendLine("  " + bn + " NOT-FOUND");
        }

        string verdict = "N/A";
        Transform head, fh, rh;
        if (tmap.TryGetValue("head", out head) && tmap.TryGetValue("f_hoof.L", out fh) && tmap.TryGetValue("r_hoof.L", out rh) && has)
        {
            float bodyY = b.center.y;
            bool standing = head.position.y > bodyY && bodyY > fh.position.y && bodyY > rh.position.y;
            bool bellyUp = fh.position.y > bodyY && rh.position.y > bodyY && bodyY > head.position.y;
            verdict = standing ? "STANDING" : bellyUp ? "BELLY-UP" : "OTHER";
        }
        sb.AppendLine("  VERDICT: " + verdict);

        sb.AppendLine("  BIND-DELTA: driven=" + paths.Length + " matched=" + matched +
                      " avg=" + avgDeg.ToString("F2") + "° max=" + maxDeg.ToString("F2") + "° (" + maxBone + ")");
        if (matched == 0 && paths.Length > 0)
        {
            sb.AppendLine("  PATH-MISMATCH 진단 — 클립 구동경로 앞 5개:");
            int m5 = Mathf.Min(5, paths.Length);
            for (int i = 0; i < m5; i++) sb.AppendLine("    " + (paths[i].Length == 0 ? "(root)" : paths[i]));
            sb.AppendLine("  PATH-MISMATCH 진단 — GLB 본 상대경로 앞 5개:");
            int n5 = Mathf.Min(5, bindByPath.Count); int k5 = 0;
            foreach (var kv in bindByPath) { if (k5++ >= n5) break; sb.AppendLine("    " + (kv.Key.Length == 0 ? "(root)" : kv.Key)); }
        }
        if (devList.Count > 0)
        {
            devList.Sort((x, y) => y.Value.CompareTo(x.Value));
            int n = Mathf.Min(5, devList.Count);
            for (int i = 0; i < n; i++)
                sb.AppendLine("    top" + (i + 1) + " " + devList[i].Key + " " + devList[i].Value.ToString("F1") + "°");
        }
        if (has) CapturePng(go, b, c.Key);
        sb.AppendLine("");

        summary.Add(c.Key + " | " + verdict + " | driven=" + paths.Length + " matched=" + matched +
                    " | avg=" + avgDeg.ToString("F2") + "° max=" + maxDeg.ToString("F2") + "°");

        var j = new StringBuilder();
        j.Append("{ \"key\": \"" + c.Key + "\", \"breed\": \"" + c.Breed + "\", ");
        if (c.NoClip) j.Append("\"clip\": null, \"t\": 0, ");
        else j.Append("\"clip\": \"" + clip.name + "\", \"clipLen\": " + clip.length.ToString("F3", CultureInfo.InvariantCulture) + ", \"t\": " + tSample.ToString("F3", CultureInfo.InvariantCulture) + ", ");
        j.Append("\"verdict\": \"" + verdict + "\", ");
        j.Append("\"boundsSize\": [" + b.size.x.ToString("F4", CultureInfo.InvariantCulture) + "," + b.size.y.ToString("F4", CultureInfo.InvariantCulture) + "," + b.size.z.ToString("F4", CultureInfo.InvariantCulture) + "], ");
        j.Append("\"headY\": " + Y216(tmap, "head") + ", \"bodyY\": " + (has ? b.center.y.ToString("F4", CultureInfo.InvariantCulture) : "null") + ", ");
        j.Append("\"fHoofLY\": " + Y216(tmap, "f_hoof.L") + ", \"rHoofLY\": " + Y216(tmap, "r_hoof.L") + ", ");
        j.Append("\"driven\": " + paths.Length + ", \"matched\": " + matched + ", ");
        j.Append("\"avgDevDeg\": " + avgDeg.ToString("F4", CultureInfo.InvariantCulture) + ", \"maxDevDeg\": " + maxDeg.ToString("F4", CultureInfo.InvariantCulture) + ", \"maxDevBone\": \"" + maxBone + "\" }");
        return j.ToString();
    }

    static string Y216(Dictionary<string, Transform> tmap, string bone)
    {
        Transform t;
        if (tmap.TryGetValue(bone, out t)) return t.position.y.ToString("F4", CultureInfo.InvariantCulture);
        return "null";
    }

    static string RelPath(Transform t, Transform root)
    {
        var parts = new List<string>();
        var cur = t;
        while (cur != null && cur != root) { parts.Add(cur.name); cur = cur.parent; }
        if (cur != root) return null; // 루트 밖(에디터 아티팩트 등) — 제외
        parts.Reverse();
        return parts.Count == 0 ? "" : string.Join("/", parts.ToArray());
    }

    // ─────────────────────────────────────────────────────────────────
    // [216차 v3] FBX 모델 직접 스폰 검증 (RunFbxSpawn)
    //  - FBX 파일은 모델(mesh+스켈레톤)을 포함 → LoadAssetAtPath<GameObject> Instantiate
    //  - 동일/크로스 품종 FBX 클립을 AnimationMode로 직접 샘플링 → 판별식
    //  - 가설: FBX 클립 저작 리그 == FBX 모델 리그 → 자기 리그 조합 전부 STANDING
    //    (성공 시 GLB 대신 FBX 모델 스폰으로 전환, 리타깃 불요)
    //  - 대조(무클립)도 바인드 자세라 STANDING 기대
    //  - 구성별 try/catch — 1구성 실패가 전체 중단시키지 않음
    //  - v3 주의: -nographics 배치에서는 cam.Render()가 빈 PNG(단색)를 내므로 무그래픽스 금지
    //  배치: -executeMethod HorsePoseMatrix214.RunFbxSpawn -quit -batchmode
    // ─────────────────────────────────────────────────────────────────
    sealed class FbxSpawnCfg
    {
        public string Key; public string ModelFbx; public string ClipFbx; public float SampleT; public bool NoClip;
    }

    public static void RunFbxSpawn()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var json = new StringBuilder();
        bool ok = false;
        try { ExecFbxSpawn(sb, json); ok = true; }
        catch (Exception e) { sb.AppendLine("EXCEPTION: " + e); }
        sb.AppendLine(ok ? "DONE_FBXSPAWN" : "FAILED_FBXSPAWN");
        File.WriteAllText(Path.Combine(OutDir, "fbxspawn_report.txt"), sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "fbxspawn.json"), json.ToString());
        File.WriteAllText(Path.Combine(OutDir, "DONE_FBXSPAWN"), "216 v3 fbxspawn done\n");
        Debug.Log("[HorsePoseMatrix214] fbxspawn report written ok=" + ok);
    }

    static void ExecFbxSpawn(StringBuilder sb, StringBuilder json)
    {
        sb.AppendLine("=== [216차 v3] FBX 모델 직접 스폰 검증 (fbxspawn) ===");
        sb.AppendLine("생성: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("방법: FBX 파일에서 모델 GameObject(mesh+스켈레톤) 로드+Instantiate → 동일/크로스 FBX 클립 AnimationMode 샘플링");
        sb.AppendLine("판별식: headY > bodyY(bounds.center.y) > f/r_hoofY → STANDING — GO=(0,0,0)");
        sb.AppendLine("가설: FBX 클립 저작 리그 == FBX 모델 리그 → 자기 리그 조합 전부 STANDING (리타깃 불요 경로 확정)");
        sb.AppendLine("PNG: 기존 CapturePng 프레이밍 재용 + 중앙부 평균 RGB 색상 확인(백마=흰색 기대)");
        sb.AppendLine("");

        var cfgs = new List<FbxSpawnCfg>
        {
            new FbxSpawnCfg { Key="FS1_baekma_ownidle",  ModelFbx="Assets/Animations/말/백마 대기.fbx",   ClipFbx="Assets/Animations/말/백마 대기.fbx",   SampleT=0f },
            new FbxSpawnCfg { Key="FS2_baekma_walk",     ModelFbx="Assets/Animations/말/백마 대기.fbx",   ClipFbx="Assets/Animations/말/백마 걷기.fbx",   SampleT=0.5f },
            new FbxSpawnCfg { Key="FS3_jeoktoma_idle",   ModelFbx="Assets/Animations/말/적토마 대기.fbx", ClipFbx="Assets/Animations/말/적토마 대기.fbx", SampleT=0f },
            new FbxSpawnCfg { Key="FS4_hwangma_walk",    ModelFbx="Assets/Animations/말/황마 대기.fbx",   ClipFbx="Assets/Animations/말/황마 걷기.fbx",   SampleT=0.5f },
            new FbxSpawnCfg { Key="FS5_baekma_hwangma",  ModelFbx="Assets/Animations/말/백마 대기.fbx",   ClipFbx="Assets/Animations/말/황마 대기.fbx",   SampleT=0f },
            new FbxSpawnCfg { Key="FS6_ctl_baekma_bind", ModelFbx="Assets/Animations/말/백마 대기.fbx",   NoClip=true, SampleT=0f },
        };

        json.AppendLine("{");
        json.AppendLine("  \"probe\": \"216-fbxspawn\",");
        json.AppendLine("  \"goEuler\": [0,0,0],");
        json.AppendLine("  \"note\": \"FBX model(mesh+skeleton) instantiated from FBX asset; same-rig FBX clips sampled via AnimationMode\",");
        json.AppendLine("  \"cfgs\": [");

        var jsonItems = new List<string>();
        var summary = new List<string>();
        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var c in cfgs)
            {
                GameObject go = null;
                try
                {
                    var src = AssetDatabase.LoadAssetAtPath<GameObject>(c.ModelFbx);
                    if (src == null) throw new Exception("FBX model load fail: " + c.ModelFbx);
                    go = UnityEngine.Object.Instantiate(src);
                    go.name = "FS216_" + c.Key;
                    jsonItems.Add(CaptureFbxOne(sb, summary, go, c));
                }
                catch (Exception e)
                {
                    var msg = e.Message.Replace("\"", "'");
                    sb.AppendLine("!! " + c.Key + " EXCEPTION: " + msg);
                    jsonItems.Add("{ \"key\": \"" + c.Key + "\", \"error\": \"" + msg + "\" }");
                }
                finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        json.AppendLine("    " + string.Join(",\n    ", jsonItems.ToArray()));
        json.AppendLine("  ]");
        json.AppendLine("}");

        sb.AppendLine("── 요약 (216차 v3) ──");
        foreach (var s in summary) sb.AppendLine(s);
        sb.AppendLine("판독 게이트: ⑥대조(FS6 무클립)=STANDING 필수 / FS1~FS4 전부 STANDING이면 'FBX 모델 스폰 = 진짜 애니 전부 작동' 경로 확정 / FS5(크로스 품종)도 STANDING이면 품종 간 리그 통일성까지 확정. matched=구동 본수여야 클립 경로가 FBX 모델 리그에 매칭(리그 동일성).");
    }

    static string CaptureFbxOne(StringBuilder sb, List<string> summary, GameObject go, FbxSpawnCfg c)
    {
        // 바인드 로컬회전 기록 (샘플링 전 = FBX 모델 바인드)
        var allT = go.GetComponentsInChildren<Transform>(true);
        var bindByPath = new Dictionary<string, Quaternion>();
        foreach (var t in allT)
        {
            var p = RelPath(t, go.transform);
            if (p != null) bindByPath[p] = t.localRotation;
        }

        AnimationClip clip = null; float tSample = 0f; string[] paths = new string[0];
        if (!c.NoClip)
        {
            clip = LoadLongestClip(c.ClipFbx);
            if (clip == null) throw new Exception("clip not found in " + c.ClipFbx);
            tSample = Mathf.Clamp(c.SampleT, 0f, clip.length);
            paths = DrivenRotPaths(clip);
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(go, clip, tSample);
            AnimationMode.EndSampling();
        }

        // 바인드 각도 통계 — 클립 구동 경로가 FBX 모델 리그에 매칭되는지 + 편차
        double avgDeg = 0.0, maxDeg = 0.0; string maxBone = "n/a"; int matched = 0;
        var devList = new List<KeyValuePair<string, float>>();
        if (!c.NoClip)
        {
            double sum = 0.0;
            foreach (var p in paths)
            {
                var tr = p.Length == 0 ? go.transform : go.transform.Find(p);
                if (tr == null) continue;
                matched++;
                Quaternion bindQ;
                if (bindByPath.TryGetValue(p, out bindQ))
                {
                    float ang = Quaternion.Angle(bindQ, tr.localRotation);
                    sum += ang;
                    devList.Add(new KeyValuePair<string, float>(p.Length == 0 ? "(root)" : p, ang));
                }
            }
            if (devList.Count > 0)
            {
                avgDeg = sum / devList.Count;
                foreach (var kv in devList) if (kv.Value > maxDeg) { maxDeg = kv.Value; maxBone = kv.Key; }
            }
        }

        var tmap = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (!tmap.ContainsKey(t.name)) tmap[t.name] = t;

        var rends = go.GetComponentsInChildren<Renderer>(true);
        bool has = false; var b = new Bounds();
        foreach (var r in rends) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }

        sb.AppendLine("== " + c.Key + " model=" + c.ModelFbx +
                      (c.NoClip ? " NO-CLIP(BIND)" : " clipFbx=" + c.ClipFbx + " clip=" + clip.name + " len=" + clip.length.ToString("F2") + " t=" + tSample.ToString("F2")) +
                      " goEuler=(0,0,0) ==");
        sb.AppendLine("bounds center=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
        foreach (var bn in WatchBones)
        {
            Transform wt;
            if (tmap.TryGetValue(bn, out wt)) sb.AppendLine("  " + bn + " worldY=" + wt.position.y.ToString("F3"));
            else sb.AppendLine("  " + bn + " NOT-FOUND");
        }

        string verdict = "N/A";
        Transform head, fh, rh;
        if (tmap.TryGetValue("head", out head) && tmap.TryGetValue("f_hoof.L", out fh) && tmap.TryGetValue("r_hoof.L", out rh) && has)
        {
            float bodyY = b.center.y;
            bool standing = head.position.y > bodyY && bodyY > fh.position.y && bodyY > rh.position.y;
            bool bellyUp = fh.position.y > bodyY && rh.position.y > bodyY && bodyY > head.position.y;
            verdict = standing ? "STANDING" : bellyUp ? "BELLY-UP" : "OTHER";
        }
        sb.AppendLine("  VERDICT: " + verdict);

        sb.AppendLine("  BIND-DELTA: driven=" + paths.Length + " matched=" + matched +
                      " avg=" + avgDeg.ToString("F2") + "° max=" + maxDeg.ToString("F2") + "° (" + maxBone + ")");
        if (matched == 0 && paths.Length > 0)
        {
            sb.AppendLine("  PATH-MISMATCH 진단 — 클립 구동경로 앞 5개:");
            int m5 = Mathf.Min(5, paths.Length);
            for (int i = 0; i < m5; i++) sb.AppendLine("    " + (paths[i].Length == 0 ? "(root)" : paths[i]));
            sb.AppendLine("  PATH-MISMATCH 진단 — FBX 모델 본 상대경로 앞 5개:");
            int n5 = Mathf.Min(5, bindByPath.Count); int k5 = 0;
            foreach (var kv in bindByPath) { if (k5++ >= n5) break; sb.AppendLine("    " + (kv.Key.Length == 0 ? "(root)" : kv.Key)); }
        }
        if (devList.Count > 0)
        {
            devList.Sort((x, y) => y.Value.CompareTo(x.Value));
            int n = Mathf.Min(5, devList.Count);
            for (int i = 0; i < n; i++)
                sb.AppendLine("    top" + (i + 1) + " " + devList[i].Key + " " + devList[i].Value.ToString("F1") + "°");
        }

        string color = "n/a";
        if (has)
        {
            CapturePng(go, b, c.Key);
            color = MeanColor216(go, b);
            sb.AppendLine("  COLOR(중앙 240x240 평균 RGB 0-255): " + color);
        }
        sb.AppendLine("");

        summary.Add(c.Key + " | " + verdict + " | driven=" + paths.Length + " matched=" + matched +
                    " | avg=" + avgDeg.ToString("F2") + "° max=" + maxDeg.ToString("F2") + "° | color=" + color);

        var j = new StringBuilder();
        j.Append("{ \"key\": \"" + c.Key + "\", \"modelFbx\": \"" + c.ModelFbx + "\", ");
        if (c.NoClip) j.Append("\"clip\": null, \"t\": 0, ");
        else j.Append("\"clipFbx\": \"" + c.ClipFbx + "\", \"clip\": \"" + clip.name + "\", \"clipLen\": " + clip.length.ToString("F3", CultureInfo.InvariantCulture) + ", \"t\": " + tSample.ToString("F3", CultureInfo.InvariantCulture) + ", ");
        j.Append("\"verdict\": \"" + verdict + "\", ");
        j.Append("\"boundsSize\": [" + b.size.x.ToString("F4", CultureInfo.InvariantCulture) + "," + b.size.y.ToString("F4", CultureInfo.InvariantCulture) + "," + b.size.z.ToString("F4", CultureInfo.InvariantCulture) + "], ");
        j.Append("\"headY\": " + Y216(tmap, "head") + ", \"spine006Y\": " + Y216(tmap, "spine.006") + ", \"rootY\": " + Y216(tmap, "Root") + ", ");
        j.Append("\"fHoofLY\": " + Y216(tmap, "f_hoof.L") + ", \"fHoofRY\": " + Y216(tmap, "f_hoof.R") + ", \"rHoofLY\": " + Y216(tmap, "r_hoof.L") + ", \"rHoofRY\": " + Y216(tmap, "r_hoof.R") + ", ");
        if (has) j.Append("\"bodyY\": " + b.center.y.ToString("F4", CultureInfo.InvariantCulture) + ", ");
        else j.Append("\"bodyY\": null, ");
        j.Append("\"driven\": " + paths.Length + ", \"matched\": " + matched + ", ");
        j.Append("\"avgDevDeg\": " + avgDeg.ToString("F4", CultureInfo.InvariantCulture) + ", \"maxDevDeg\": " + maxDeg.ToString("F4", CultureInfo.InvariantCulture) + ", \"maxDevBone\": \"" + maxBone + "\", ");
        j.Append("\"meanColorRGB\": \"" + color + "\", ");
        j.Append("\"png\": \"pose_" + c.Key + ".png\" }");
        return j.ToString();
    }

    // CapturePng와 동일 프레이밍으로 재렌더하여 중앙부 평균 RGB 산출 (색상 육안 보조)
    static string MeanColor216(GameObject go, Bounds b)
    {
        var camGo = new GameObject("FS216_CamC");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        var dir = new Vector3(-1f, 0.7f, -1.2f).normalized;
        float dist = Mathf.Max(1f, b.size.magnitude) * 1.5f;
        camGo.transform.position = b.center + dir * dist;
        camGo.transform.LookAt(b.center);
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = dist * 4f + 10f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);

        var lightGo = new GameObject("FS216_LightC");
        lightGo.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
        var li = lightGo.AddComponent<Light>();
        li.type = LightType.Directional; li.intensity = 1.1f;

        var rt = new RenderTexture(512, 512, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, 512f, 512f), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        var cols = tex.GetPixels(136, 136, 240, 240); // 중앙 240x240 — 프레이밍상 말 몸통 대상
        float r = 0f, g = 0f, bl = 0f;
        for (int i = 0; i < cols.Length; i++) { r += cols[i].r; g += cols[i].g; bl += cols[i].b; }
        string res = "(" + Mathf.RoundToInt(r / cols.Length * 255f) + "," + Mathf.RoundToInt(g / cols.Length * 255f) + "," + Mathf.RoundToInt(bl / cols.Length * 255f) + ")";

        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(lightGo);
        return res;
    }

    // ─────────────────────────────────────────────────────────────────
    // [216차 v4] 텍스처 트랜스플랜트 검증 (RunFbxTextureMatch)
    //  - FBX 모델 메시 vs GLB(백마) 메시 정체성 비교: vertex/triangle/UV0/bindposes/boneWeights 본수
    //  - GLB 텍스처 취득: glb 서브에셋 Texture2D 나열 + GLB 머티리얼 mainTexture + 인접폴더 텍스처 검색
    //  - 이식: FBX 모델 인스턴스 머티리얼만 Instantiate 후 mainTexture 교체(프리팹 오염 금지)
    //  - 애니 조합: FBX 모델(이식색) + 백마 걷기 t=0.5 → 판별식+PNG / 대조: FBX 원본(갈색)
    //  - v3 주의 계승: -nographics 금지(cam.Render 빈 PNG)
    //  배치: -executeMethod HorsePoseMatrix214.RunFbxTextureMatch -quit -batchmode
    // ─────────────────────────────────────────────────────────────────
    // 주의: 갈색말*.fbx는 워킹트리에서 삭제됨(git D) — FS1~FS6에서 검증된 백마 대기.fbx 사용
    //       (백마.fbx 머티리얼 색도 갈색 59,45,41 [216 확정사실] — 대조/TM4 기준 동일)
    const string TexModelFbx = "Assets/Animations/말/백마 대기.fbx";
    const string TexWalkFbx  = "Assets/Animations/말/백마 걷기.fbx";
    const string TexGlb      = "Assets/Resources/Models/UserProvided/말/백마.glb";

    sealed class MeshStat216
    {
        public string Src; public string Name; public int Verts; public int Tris;
        public bool HasUv0; public int UvLen; public int Bindposes;
        public bool Skinned; public int SmrBones; public int WeightBoneCount;
    }

    public static void RunFbxTextureMatch()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder(); var json = new StringBuilder(); bool ok = false;
        try { ExecTexMatch(sb, json); ok = true; }
        catch (Exception e) { sb.AppendLine("EXCEPTION: " + e); }
        sb.AppendLine(ok ? "DONE_TEXMATCH_CODE" : "FAILED_TEXMATCH_CODE");
        File.WriteAllText(Path.Combine(OutDir, "texturematch_report.txt"), sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "texturematch.json"), json.ToString());
        File.WriteAllText(Path.Combine(OutDir, "DONE_TEXMATCH"), "216 v4 texturematch ok=" + ok + "\n");
        Debug.Log("[HorsePoseMatrix214] texturematch written ok=" + ok);
    }

    static MeshStat216 StatMesh216(Mesh m, SkinnedMeshRenderer smr, string src)
    {
        var s = new MeshStat216 { Src = src };
        if (m == null) { s.Name = "(null mesh)"; return s; }
        s.Name = m.name; s.Verts = m.vertexCount;
        var tri = m.triangles; s.Tris = tri.Length / 3;
        s.HasUv0 = m.uv != null && m.uv.Length > 0; s.UvLen = m.uv == null ? 0 : m.uv.Length;
        s.Bindposes = m.bindposes == null ? 0 : m.bindposes.Length;
        if (smr != null)
        {
            s.Skinned = true; s.SmrBones = smr.bones == null ? 0 : smr.bones.Length;
            var bw = m.boneWeights; var set = new HashSet<int>();
            foreach (var w in bw) { set.Add(w.boneIndex0); set.Add(w.boneIndex1); set.Add(w.boneIndex2); set.Add(w.boneIndex3); }
            s.WeightBoneCount = set.Count;
        }
        return s;
    }

    static string StatLine216(MeshStat216 s)
    {
        if (s == null) return "(none)";
        return s.Name + " verts=" + s.Verts + " tris=" + s.Tris +
               " uv0=" + (s.HasUv0 ? "YES(len=" + s.UvLen + ")" : "NO") +
               " bindposes=" + s.Bindposes + " skinned=" + s.Skinned +
               " smrBones=" + s.SmrBones + " weightBones=" + s.WeightBoneCount + " [" + s.Src + "]";
    }

    static MeshStat216 Primary216(List<MeshStat216> list)
    {
        MeshStat216 best = null;
        foreach (var s in list) if (s.Verts > 0 && (best == null || s.Verts > best.Verts)) best = s;
        return best;
    }

    static void ExecTexMatch(StringBuilder sb, StringBuilder json)
    {
        sb.AppendLine("=== [216차 v4] 텍스처 트랜스플랜트 검증 (texturematch) ===");
        sb.AppendLine("생성: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("목표: FBX 모델 메시 ≡ GLB 메시(vertex/UV 동일) 확인 → 'FBX 리그 애니 + GLB 색상' 조합 가능 판정");
        sb.AppendLine("");

        // ── 1) 메시 동일성 통계 (읽기 전용 — 프리팹 에셋 직접 조회, Instantiate 불요)
        sb.AppendLine("── 1) 메시 동일성 통계 ──");
        var fbxGo = AssetDatabase.LoadAssetAtPath<GameObject>(TexModelFbx);
        if (fbxGo == null) throw new Exception("FBX model load fail: " + TexModelFbx);
        var fbxStats = new List<MeshStat216>();
        foreach (var smr in fbxGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            fbxStats.Add(StatMesh216(smr.sharedMesh, smr, "FBX:" + fbxGo.name));
        foreach (var mf in fbxGo.GetComponentsInChildren<MeshFilter>(true))
            if (mf.GetComponent<SkinnedMeshRenderer>() == null)
                fbxStats.Add(StatMesh216(mf.sharedMesh, null, "FBX:" + fbxGo.name));
        foreach (var s in fbxStats) sb.AppendLine("  FBX " + StatLine216(s));

        var glbSubs = AssetDatabase.LoadAllAssetsAtPath(TexGlb);
        var glbStats = new List<MeshStat216>();
        foreach (var o in glbSubs) { var mm = o as Mesh; if (mm != null) glbStats.Add(StatMesh216(mm, null, "GLB:subasset")); }
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TexGlb);
        if (glbPrefab != null)
            foreach (var smr in glbPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var st = StatMesh216(smr.sharedMesh, smr, "GLB:prefab");
                bool dup = false;
                foreach (var g0 in glbStats) if (g0.Name == st.Name) { dup = true; g0.SmrBones = st.SmrBones; g0.Skinned = true; break; }
                if (!dup) glbStats.Add(st);
            }
        foreach (var s in glbStats) sb.AppendLine("  GLB " + StatLine216(s));

        var fp = Primary216(fbxStats); var gp = Primary216(glbStats);
        string identity;
        if (fp == null || gp == null) identity = "UNKNOWN(메시 없음)";
        else if (fp.Verts == gp.Verts && fp.Tris == gp.Tris && fp.HasUv0 && gp.HasUv0) identity = "MESH-IDENTICAL(트랜스플랜트 가능)";
        else if (fp.Verts == gp.Verts && fp.Tris == gp.Tris) identity = "GEOM-EQUAL(UV 차이 — 육안 확인 필요)";
        else if (fp.Verts == gp.Verts) identity = "VERTS-EQUAL(tris 불일치)";
        else identity = "MESH-DIFFERENT(verts " + fp.Verts + " vs " + gp.Verts + ")";
        sb.AppendLine("  IDENTITY(주메시 최대 vert 기준): " + identity);
        sb.AppendLine("");

        // ── 2) GLB 텍스처 취득
        sb.AppendLine("── 2) GLB(백마) 텍스처 취득 ──");
        var glbTexSubs = new List<Texture2D>();
        foreach (var o in glbSubs)
        {
            var tt = o as Texture2D;
            if (tt != null) { glbTexSubs.Add(tt); sb.AppendLine("  subasset tex: " + tt.name + " " + tt.width + "x" + tt.height); }
        }
        if (glbTexSubs.Count == 0) sb.AppendLine("  subasset tex: (없음)");

        Texture2D chosen = null; string chosenSrc = "";
        if (glbPrefab != null)
            foreach (var r in glbPrefab.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    var mt = m.mainTexture as Texture2D;
                    sb.AppendLine("  mat " + r.name + "/" + m.name + " shader=" + m.shader.name +
                                  " mainTexture=" + (mt != null ? mt.name + " " + mt.width + "x" + mt.height : "(null)"));
                    if (mt != null && chosen == null) { chosen = mt; chosenSrc = "material:" + m.name; }
                }
        if (chosen == null && glbTexSubs.Count > 0)
        {
            foreach (var t2 in glbTexSubs) if (chosen == null || t2.width * t2.height > chosen.width * chosen.height) chosen = t2;
            chosenSrc = "subasset-largest";
        }
        var glbFolder = System.IO.Path.GetDirectoryName(TexGlb).Replace("\\", "/");
        var pngGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { glbFolder });
        sb.AppendLine("  인접폴더(glb 부모) 텍스처 에셋 수: " + pngGuids.Length);
        foreach (var g in pngGuids)
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var t3 = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            sb.AppendLine("    " + p + " " + (t3 != null ? t3.width + "x" + t3.height : "?"));
        }
        if (chosen == null) throw new Exception("GLB 텍스처 취득 실패(백마)");
        sb.AppendLine("  CHOSEN: " + chosen.name + " " + chosen.width + "x" + chosen.height + " (" + chosenSrc + ")");
        sb.AppendLine("");

        // ── 3~5) 캡처 4장: TM1 이식+바인드 / TM2 이식+걷기(애니 조합) / TM3 대조 원본+걷기 / TM4 대조 원본+바인드
        sb.AppendLine("── 3~5) 캡처 (TM1 이식 / TM2 이식+애니 / TM3·TM4 대조) ──");
        var walkClip = LoadLongestClip(TexWalkFbx);
        if (walkClip == null) throw new Exception("walk clip not found: " + TexWalkFbx);
        sb.AppendLine("  walk clip: " + walkClip.name + " len=" + walkClip.length.ToString("F2") + " t=0.5");

        var jsonItems = new List<string>(); var summary = new List<string>();
        AnimationMode.StartAnimationMode();
        try
        {
            jsonItems.Add(TexCaptureOne(sb, summary, "TM1_tex_baekma_bind", chosen, null, 0f));
            jsonItems.Add(TexCaptureOne(sb, summary, "TM2_tex_baekma_walk", chosen, walkClip, 0.5f));
            jsonItems.Add(TexCaptureOne(sb, summary, "TM3_ctl_brown_walk",  null,   walkClip, 0.5f));
            jsonItems.Add(TexCaptureOne(sb, summary, "TM4_ctl_brown_bind",  null,   null, 0f));
        }
        finally { AnimationMode.StopAnimationMode(); }

        json.AppendLine("{");
        json.AppendLine("  \"probe\": \"216-texturematch\",");
        json.AppendLine("  \"identity\": \"" + identity + "\",");
        json.AppendLine("  \"chosenTex\": \"" + chosen.name + "\",");
        json.AppendLine("  \"fbxStats\": [\"" + string.Join("\", \"", fbxStats.ConvertAll(StatLine216).ToArray()) + "\"],");
        json.AppendLine("  \"glbStats\": [\"" + string.Join("\", \"", glbStats.ConvertAll(StatLine216).ToArray()) + "\"],");
        json.AppendLine("  \"captures\": [");
        json.AppendLine("    " + string.Join(",\n    ", jsonItems.ToArray()));
        json.AppendLine("  ]");
        json.AppendLine("}");

        sb.AppendLine("── 요약 (216차 v4) ──");
        sb.AppendLine("IDENTITY: " + identity);
        foreach (var s in summary) sb.AppendLine(s);
        sb.AppendLine("판독 게이트: TM4(원본 bind) color≈(59,45,41) 갈색 기대 / TM1(백마 텍스처 bind) color가 밝은 흰색 계열로 이동+TM4와 상이 → 트랜스플랜트 렌더 성공 / TM2 = TM1 색 유지 + STANDING이면 'FBX 리그 애니 + GLB 색상' 조합 확정 / TM3 = STANDING 대조. IDENTITY가 MESH-IDENTICAL이면 UV 왜곡 없음까지 확정.");
    }

    static string TexCaptureOne(StringBuilder sb, List<string> summary, string key, Texture2D tex, AnimationClip clip, float t)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(TexModelFbx);
        if (src == null) throw new Exception("FBX model load fail: " + TexModelFbx);
        var go = UnityEngine.Object.Instantiate(src);
        go.name = "TM216_" + key;
        var createdMats = new List<Material>();
        try
        {
            if (tex != null)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var srcMats = r.sharedMaterials;
                    var newMats = new Material[srcMats.Length];
                    for (int i = 0; i < srcMats.Length; i++)
                    {
                        var m = srcMats[i];
                        if (m == null) { newMats[i] = null; continue; }
                        var mi = new Material(m); // 인스턴스 — 프리팹/에셋 오염 없음
                        mi.mainTexture = tex;
                        mi.color = Color.white;   // 갈색 머티리얼 색 중립화 — GLB 텍스처 색이 그대로 보이도록
                        if (mi.mainTexture == null) { mi.SetTexture("_MainTex", tex); mi.SetTexture("_BaseMap", tex); }
                        newMats[i] = mi;
                        createdMats.Add(mi);
                    }
                    r.materials = newMats;
                }
            }
            else
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m != null)
                            sb.AppendLine("  [" + key + "] 원본 머티리얼: " + m.name + " shader=" + m.shader.name +
                                          " mainTex=" + (m.mainTexture != null ? m.mainTexture.name : "null") +
                                          " color=" + m.color.ToString("F3"));
            }

            if (clip != null)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(go, clip, Mathf.Clamp(t, 0f, clip.length));
                AnimationMode.EndSampling();
            }

            var rends = go.GetComponentsInChildren<Renderer>(true);
            bool has = false; var b = new Bounds();
            foreach (var r in rends) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }

            var tmap = new Dictionary<string, Transform>();
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                if (!tmap.ContainsKey(tr.name)) tmap[tr.name] = tr;

            string verdict = "N/A";
            Transform head, fh, rh;
            if (tmap.TryGetValue("head", out head) && tmap.TryGetValue("f_hoof.L", out fh) && tmap.TryGetValue("r_hoof.L", out rh) && has)
            {
                float bodyY = b.center.y;
                bool standing = head.position.y > bodyY && bodyY > fh.position.y && bodyY > rh.position.y;
                bool bellyUp = fh.position.y > bodyY && rh.position.y > bodyY && bodyY > head.position.y;
                verdict = standing ? "STANDING" : bellyUp ? "BELLY-UP" : "OTHER";
            }

            string color = "n/a";
            if (has) { CapturePng(go, b, key); color = MeanColor216(go, b); }

            sb.AppendLine("== " + key + " tex=" + (tex != null ? tex.name : "(원본 갈색)") +
                          (clip != null ? " clip=" + clip.name + " t=" + t.ToString("F2") : " NO-CLIP(BIND)") + " ==");
            sb.AppendLine("  VERDICT: " + verdict + "  COLOR(중앙 240x240 평균 RGB 0-255): " + color);
            summary.Add(key + " | " + verdict + " | tex=" + (tex != null ? tex.name : "original-brown") + " | color=" + color);

            var j = new StringBuilder();
            j.Append("{ \"key\": \"" + key + "\", \"tex\": \"" + (tex != null ? tex.name : "original") + "\", \"clip\": " +
                     (clip != null ? "\"" + clip.name + "\"" : "null") + ", \"t\": " + t.ToString("F3", CultureInfo.InvariantCulture) + ", ");
            j.Append("\"verdict\": \"" + verdict + "\", \"meanColorRGB\": \"" + color + "\", \"png\": \"pose_" + key + ".png\" }");
            return j.ToString();
        }
        finally
        {
            foreach (var mm in createdMats) UnityEngine.Object.DestroyImmediate(mm);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
