using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UO = UnityEngine.Object;

// [214차 W0b] 말 골격 바인드 델타 프로브 — 결함 수리판(v2).
//  [수리1] 구동 본 추출: propertyName 정확일치 "m_LocalRotation" → StartsWith("m_LocalRotation")
//          (실제 커브는 m_LocalRotation.x/.y/.z/.w 분량) + 경로 dedupe(Distinct).
//  [수리2] 클립 4종 로드: 컨트롤러 의존 금지 — Assets/Animations/말/의 갈색말 FBX 4종에서
//          LoadAllAssetsAtPath로 AnimationClip 직접 취득(Idle/Walk/Gallop/Rear).
//  [추가]  3품종 By 상이 실측(66.65° @ Root/spine.001/spine.002) → D_breed=By_breed·inv(Bx) 품종별 3벌 생성.
// 리그X=갈색말 대기.fbx 바인드(Bx), 리그Y=말 GLB 3품종 바인드(By_breed), D_breed=By_breed·inv(Bx).
// 배치: Unity.exe -projectPath C:/Unity/code -batchmode -quit -executeMethod HorseBindDeltaProbe214.Run -logFile <log>
// 산출: TestOutput/horse_bind_delta_214/{report.txt, deltas.json, HorseBindDeltaTable214.cs, pose_idle_before.png, pose_idle_after.png, DONE}
public static class HorseBindDeltaProbe214
{
    const string FbxPath = "Assets/Animations/말/갈색말 대기.fbx";
    const string CtrlAssetPath = "Assets/Resources/Animation/Controllers/백마_AC.controller";

    // [수리2] 클립 4종 소스 FBX — 직접 로드
    static readonly string[] ClipFbxPaths =
    {
        "Assets/Animations/말/갈색말 대기.fbx",           // Idle
        "Assets/Animations/말/갈색말 걷기.fbx",           // Walk
        "Assets/Animations/말/갈색말 질주.fbx",           // Gallop
        "Assets/Animations/말/갈색말 앞발 들고 서기.fbx", // Rear
    };
    static readonly string[] ClipLabels = { "Idle", "Walk", "Gallop", "Rear" };

    static readonly string[] BreedResPaths =
    {
        "Models/UserProvided/말/백마",
        "Models/UserProvided/말/적토마",
        "Models/UserProvided/말/황마",
    };
    static readonly string[] BreedNames = { "백마", "적토마", "황마" };
    static readonly string[] BreedAscii = { "Baekma", "Jeoktoma", "Hwangma" };

    static readonly StringBuilder LogBuf = new StringBuilder();
    static string OutDir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestOutput", "horse_bind_delta_214")); } }

    static void P(string line)
    {
        Debug.Log("[Probe214] " + line);
        LogBuf.AppendLine(line);
    }

    class SampleRec { public float t; public Quaternion fbx = Quaternion.identity; public bool hasFbx; public Dictionary<string, Quaternion> glb = new Dictionary<string, Quaternion>(); }
    class Agg { public float sumBefore, maxBefore, sumAfter, maxAfter; public int n; }
    class IdAgg { public int cases; public float maxDev; }
    class ClipRec { public string label; public AnimationClip clip; public string sourcePath; public string clipName; }
    class Ctx
    {
        public Dictionary<string, Quaternion> Bx;
        public Dictionary<string, Dictionary<string, Quaternion>> ByPerBreed;
        public Dictionary<string, Dictionary<string, Quaternion>> DPerBreed;
        public Dictionary<string, List<string>> MatchedPerBreed;
        public List<string> MatchedCommon;
        public List<string> OnlyX, OnlyY;
        public Dictionary<string, List<string>> DrivenPerClip;
        public HashSet<string> DrivenUnion;
        public List<ClipRec> Clips;
        public Dictionary<string, Dictionary<string, List<SampleRec>>> Samples;
        public Dictionary<string, Dictionary<string, Agg>> PerClipAgg; // label → breed → agg
        public Dictionary<string, Dictionary<string, Agg>> PerBoneAgg; // breed → path → agg
        public Dictionary<string, IdAgg> Identity;
        public bool ByIdentical; public double ByMaxDiff; public string ByDiffPath;
        public double[] ByDiffVsBaekma;
        public double[] DDiffVsBaekma; public string[] DDiffPath;
        public ClipRec Idle;
    }

    public static void Run()
    {
        int exitCode = 0;
        try { Probe(); File.WriteAllText(Path.Combine(OutDir, "DONE"), "ok\n"); }
        catch (Exception e)
        {
            Debug.LogException(e);
            LogBuf.AppendLine("FATAL: " + e);
            exitCode = 2;
        }
        finally
        {
            try { File.WriteAllText(Path.Combine(OutDir, "probe_log.txt"), LogBuf.ToString(), new UTF8Encoding(false)); } catch { }
            EditorApplication.Exit(exitCode);
        }
    }

    static void Probe()
    {
        Directory.CreateDirectory(OutDir);
        P("=== [214차 W0b] 말 골격 바인드 델타 프로브(수리판) 시작 ===");

        // ── 1. 리그X 바인드(갈색말 FBX) ──
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbxPrefab == null) throw new Exception("FBX 로드 실패: " + FbxPath);
        var fbxGo = UO.Instantiate(fbxPrefab);
        fbxGo.name = "PROBE_RigX";
        fbxGo.transform.position = Vector3.zero;
        fbxGo.transform.rotation = Quaternion.identity;
        var fbxAnim = fbxGo.GetComponent<Animator>();
        if (fbxAnim == null) fbxAnim = fbxGo.AddComponent<Animator>();
        fbxAnim.enabled = false;
        var Bx = CaptureBinds(fbxGo);
        P("리그X(갈색말 FBX) 바인드 본수=" + Bx.Count + " (루트GO명=" + fbxGo.name + ", 첫본=" + FirstBone(fbxGo) + ")");

        // ── 2. 리그Y 바인드(3품종 GLB) ──
        var byPerBreed = new Dictionary<string, Dictionary<string, Quaternion>>();
        var glbInstances = new Dictionary<string, GameObject>();
        for (int i = 0; i < BreedResPaths.Length; i++)
        {
            var prefab = Resources.Load<GameObject>(BreedResPaths[i]);
            if (prefab == null) throw new Exception("GLB 리소스 로드 실패: " + BreedResPaths[i]);
            var go = UO.Instantiate(prefab);
            go.name = "PROBE_RigY_" + BreedNames[i];
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.enabled = false;
            byPerBreed[BreedNames[i]] = CaptureBinds(go);
            glbInstances[BreedNames[i]] = go;
            P("리그Y(" + BreedNames[i] + ") 바인드 본수=" + byPerBreed[BreedNames[i]].Count + " (루트GO명=" + go.name + ", 첫본=" + FirstBone(go) + ")");
        }

        double byMaxDiff = 0; string byDiffPath = "-";
        var byDiffVsBaekma = new double[BreedNames.Length];
        for (int i = 1; i < BreedNames.Length; i++)
        {
            double mx = 0; string mp = "-";
            foreach (var kv in byPerBreed[BreedNames[i]])
            {
                Quaternion refQ;
                if (byPerBreed[BreedNames[0]].TryGetValue(kv.Key, out refQ))
                {
                    var a = (double)Quaternion.Angle(refQ, kv.Value);
                    if (a > mx) { mx = a; mp = kv.Key; }
                }
            }
            byDiffVsBaekma[i] = mx;
            if (mx > byMaxDiff) { byMaxDiff = mx; byDiffPath = mp; }
            P("  By 상이성(" + BreedNames[i] + " vs 백마): 최대 각도차=" + mx.ToString("F4") + "° @ " + mp);
        }
        bool byIdentical = byMaxDiff <= 0.5;
        P("리그Y 3품종 By 동일성: 최대 각도차=" + byMaxDiff.ToString("F4") + "° @ " + byDiffPath + " → 동일판정=" + byIdentical + " → [판정] D 테이블 " + (byIdentical ? "1벌로 충분" : "품종별 3벌 필요"));

        // ── 3. 경로 매칭(품종별) ──
        var matchedPerBreed = new Dictionary<string, List<string>>();
        foreach (var b in BreedNames)
        {
            matchedPerBreed[b] = Bx.Keys.Intersect(byPerBreed[b].Keys).OrderBy(p => p, StringComparer.Ordinal).ToList();
            P("경로 매칭(" + b + "): matched=" + matchedPerBreed[b].Count + " (Bx=" + Bx.Count + ", By=" + byPerBreed[b].Count + ")");
        }
        var matchedCommon = matchedPerBreed[BreedNames[0]].ToList();
        for (int i = 1; i < BreedNames.Length; i++)
            matchedCommon = matchedCommon.Intersect(matchedPerBreed[BreedNames[i]]).ToList();
        var matched = matchedPerBreed[BreedNames[0]]; // 백마 기준(호환 표기)
        var onlyX = Bx.Keys.Except(byPerBreed[BreedNames[0]].Keys).ToList();
        var onlyY = byPerBreed[BreedNames[0]].Keys.Except(Bx.Keys).ToList();
        if (onlyX.Count > 0) P("  X전용(백마 기준): " + string.Join(", ", onlyX));
        if (onlyY.Count > 0) P("  Y전용(백마 기준): " + string.Join(", ", onlyY));

        // ── 4. 클립 4종 FBX 직접 로드 [수리2] ──
        var clips = new List<ClipRec>();
        for (int i = 0; i < ClipFbxPaths.Length; i++)
        {
            var src = ClipFbxPaths[i];
            var loaded = AssetDatabase.LoadAllAssetsAtPath(src);
            var cs = loaded != null
                ? loaded.Where(a => a is AnimationClip).Cast<AnimationClip>().Where(c => c != null && !c.name.StartsWith("__")).ToList()
                : new List<AnimationClip>();
            if (cs.Count == 0) throw new Exception("클립 로드 실패(" + ClipLabels[i] + "): " + src + " — AnimationClip 없음");
            cs = cs.OrderByDescending(c => c.length).ToList();
            if (cs.Count > 1)
                P("  [주의] " + src + " 에 클립 " + cs.Count + "개 — 최장 클립 사용: " + string.Join(", ", cs.Select(c => c.name + "(" + c.length.ToString("F2") + "s)")));
            clips.Add(new ClipRec { label = ClipLabels[i], clip = cs[0], sourcePath = src, clipName = cs[0].name });
        }
        P("클립 4종 로드 완료(FBX 직접, 컨트롤러 비의존): " + string.Join(", ",
            clips.Select(c => c.label + "=\"" + c.clipName + "\"@[" + Path.GetFileName(c.sourcePath) + "](" + c.clip.length.ToString("F2") + "s)")));

        // (참고용) 컨트롤러 상태 진단 — 클립 소스로는 사용하지 않음 [수리2]
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlAssetPath);
        try
        {
            if (ctrl == null) P("  [참고] 컨트롤러 로드 실패(무시 — FBX 직접 로드로 대체됨): " + CtrlAssetPath);
            else
            {
                var ac = ctrl as UnityEditor.Animations.AnimatorController;
                if (ac != null)
                    foreach (var layer in ac.layers)
                        foreach (var st in layer.stateMachine.states)
                            P("  [참고] 상태 " + layer.name + "/" + st.state.name + " → motion=" + (st.state.motion != null ? st.state.motion.name + " @" + AssetDatabase.GetAssetPath(st.state.motion) : "null"));
            }
        }
        catch (Exception ce) { P("  [참고] 컨트롤러 진단 실패(무시): " + ce.Message); }

        // ── 5. 구동 본 [수리1] ──
        var drivenPerClip = new Dictionary<string, List<string>>();
        var drivenUnion = new HashSet<string>();
        foreach (var cr in clips)
        {
            var allB = AnimationUtility.GetCurveBindings(cr.clip);
            var propSummary = allB.GroupBy(b => b.propertyName ?? "(null)").Select(g => g.Key + "×" + g.Count()).OrderBy(k => k).ToList();
            P("  클립[" + cr.label + "] 바인딩 총 " + allB.Length + "개: " + (propSummary.Count == 0 ? "(없음)" : string.Join(", ", propSummary)));
            // [수리1] propertyName이 정확일치 "m_LocalRotation"이 아니라 .x/.y/.z/.w 분량 — StartsWith로 확장 + 경로 dedupe
            var paths = allB
                .Where(b => b.propertyName != null && b.propertyName.StartsWith("m_LocalRotation"))
                .Select(b => b.path).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
            drivenPerClip[cr.label] = paths;
            foreach (var p in paths) drivenUnion.Add(p);
            P("  클립 " + cr.label + "(\"" + cr.clipName + "\"): 구동 본 " + paths.Count + "개");
        }
        P("구동 본 합집합=" + drivenUnion.Count + " (클립별: " + string.Join(" / ", clips.Select(c => c.label + "=" + drivenPerClip[c.label].Count)) + ")");
        if (drivenUnion.Count == 0) throw new Exception("구동 본 합집합=0 — [수리1] 실패(StartsWith 필터 확인 요망)");
        var drivenMissing = drivenUnion.Where(p => !matchedCommon.Contains(p)).ToList();
        if (drivenMissing.Count > 0) P("  [경고] 구동 본 중 매칭 누락: " + string.Join(", ", drivenMissing));

        // ── 6. D 델타 테이블 3벌(품종별) ──
        var dPerBreed = new Dictionary<string, Dictionary<string, Quaternion>>();
        for (int bi = 0; bi < BreedNames.Length; bi++)
        {
            var b = BreedNames[bi];
            var ByB = byPerBreed[b];
            var dB = new Dictionary<string, Quaternion>();
            foreach (var p in matchedPerBreed[b]) dB[p] = ByB[p] * Quaternion.Inverse(Bx[p]);
            dPerBreed[b] = dB;
            P("D 테이블(" + b + "/" + BreedAscii[bi] + "): " + dB.Count + "본 (D=By·inv(Bx))");
        }
        var dDiffVsBaekma = new double[BreedNames.Length];
        var dDiffPath = new string[BreedNames.Length];
        for (int i = 1; i < BreedNames.Length; i++)
        {
            double mx = 0; string mp = "-";
            foreach (var kv in dPerBreed[BreedNames[i]])
            {
                Quaternion dq;
                if (dPerBreed[BreedNames[0]].TryGetValue(kv.Key, out dq))
                {
                    var a = (double)Quaternion.Angle(dq, kv.Value);
                    if (a > mx) { mx = a; mp = kv.Key; }
                }
            }
            dDiffVsBaekma[i] = mx; dDiffPath[i] = mp;
            P("D 상이성(" + BreedNames[i] + " vs 백마): 최대 " + mx.ToString("F4") + "° @ " + mp);
        }

        // ── 7. 샘플링(AnimationMode) — FBX 1 + GLB 3 인스턴스 ──
        var fbxMap = MapByPath(fbxGo);
        var glbMaps = new Dictionary<string, Dictionary<string, Transform>>();
        foreach (var b in BreedNames)
        {
            var go = glbInstances[b];
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.enabled = true;
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            glbMaps[b] = MapByPath(go);
        }

        // 캡처용 카메라+조명(512px RT, MSAA 금지)
        var camGo = new GameObject("ProbeCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.22f, 0.25f, 0.30f);
        cam.fieldOfView = 50f;
        cam.cullingMask = ~0;
        camGo.transform.position = new Vector3(2.4f, 1.8f, -2.8f);
        camGo.transform.LookAt(new Vector3(0f, 1.0f, 0f));
        var lightGo = new GameObject("ProbeLight");
        var li = lightGo.AddComponent<Light>();
        li.type = LightType.Directional; li.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f, 1f);
        var rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 1; // [함정] MSAA ReadPixels GPU크래시 실측 — 1로 고정
        cam.targetTexture = rt;

        var samples = new Dictionary<string, Dictionary<string, List<SampleRec>>>(); // label → path → recs
        AnimationMode.StartAnimationMode(); // Unity6: StartAnimationMode가 BeginSampling에 선행 필수
        AnimationMode.BeginSampling();
        foreach (var cr in clips)
        {
            var times = SampleTimes(cr.clip);
            var perClip = new Dictionary<string, List<SampleRec>>();
            foreach (var p in drivenPerClip[cr.label])
                perClip[p] = times.Select(t => new SampleRec { t = t }).ToList();
            for (int i = 0; i < times.Length; i++)
            {
                var t = times[i];
                AnimationMode.SampleAnimationClip(fbxGo, cr.clip, t);
                foreach (var p in drivenPerClip[cr.label])
                {
                    Transform tb;
                    if (fbxMap.TryGetValue(p, out tb)) { perClip[p][i].fbx = tb.localRotation; perClip[p][i].hasFbx = true; }
                }
                foreach (var b in BreedNames)
                {
                    AnimationMode.SampleAnimationClip(glbInstances[b], cr.clip, t);
                    foreach (var p in drivenPerClip[cr.label])
                    {
                        Transform tg;
                        if (glbMaps[b].TryGetValue(p, out tg)) perClip[p][i].glb[b] = tg.localRotation;
                    }
                }
            }
            samples[cr.label] = perClip;
        }
        P("샘플링 완료: 클립 " + clips.Count + "종 × 시점 3 × 리그 4(FBX1+GLB3)");

        // 검증(순수 수학 — 샘플 기록 기반 세계회전 비교, 품종별)
        var perClipAgg = new Dictionary<string, Dictionary<string, Agg>>(); // label → breed → agg
        var perBoneAgg = new Dictionary<string, Dictionary<string, Agg>>(); // breed → path → agg
        var identity = new Dictionary<string, IdAgg>();
        foreach (var b in BreedNames) { identity[b] = new IdAgg(); perBoneAgg[b] = new Dictionary<string, Agg>(); }
        foreach (var cr in clips)
        {
            var label = cr.label;
            var perClip = samples[label];
            var driven = drivenPerClip[label];
            var cAgg = new Dictionary<string, Agg>();
            foreach (var b in BreedNames) cAgg[b] = new Agg();
            if (driven.Count > 0)
            {
                var drivenSet = new HashSet<string>(driven);
                int nT = perClip[driven[0]].Count;
                for (int ti = 0; ti < nT; ti++)
                {
                    foreach (var p in driven)
                    {
                        if (!Bx.ContainsKey(p)) continue;
                        List<SampleRec> l;
                        if (!perClip.TryGetValue(p, out l) || ti >= l.Count || !l[ti].hasFbx) continue;
                        var wf = WorldRotFbx(p, drivenSet, perClip, Bx, ti);
                        foreach (var b in BreedNames)
                        {
                            Quaternion gq;
                            if (!l[ti].glb.TryGetValue(b, out gq)) continue;
                            if (!byPerBreed[b].ContainsKey(p) || !dPerBreed[b].ContainsKey(p)) continue;
                            var wa = WorldRotGlb(p, drivenSet, perClip, byPerBreed[b], dPerBreed[b], b, ti, true);
                            var wb = WorldRotGlb(p, drivenSet, perClip, byPerBreed[b], dPerBreed[b], b, ti, false);
                            var aAfter = Quaternion.Angle(wf, wa);
                            var aBefore = Quaternion.Angle(wf, wb);
                            var cab = cAgg[b];
                            cab.sumBefore += aBefore; cab.sumAfter += aAfter; cab.n++;
                            if (aBefore > cab.maxBefore) cab.maxBefore = aBefore;
                            if (aAfter > cab.maxAfter) cab.maxAfter = aAfter;
                            cAgg[b] = cab;
                            Agg bAgg;
                            if (!perBoneAgg[b].TryGetValue(p, out bAgg)) { bAgg = new Agg(); perBoneAgg[b][p] = bAgg; }
                            bAgg.sumBefore += aBefore; bAgg.sumAfter += aAfter; bAgg.n++;
                            if (aBefore > bAgg.maxBefore) bAgg.maxBefore = aBefore;
                            if (aAfter > bAgg.maxAfter) bAgg.maxAfter = aAfter;
                            // (a)항등식 검증: 클립값==리그X바인드일 때 보정결과==리그Y바인드(품종별)
                            if (Quaternion.Angle(gq, Bx[p]) < 0.05f)
                            {
                                var ia = identity[b];
                                ia.cases++;
                                var dev = Quaternion.Angle(dPerBreed[b][p] * gq, byPerBreed[b][p]);
                                if (dev > ia.maxDev) ia.maxDev = dev;
                                identity[b] = ia;
                            }
                        }
                    }
                }
            }
            perClipAgg[label] = cAgg;
            foreach (var b in BreedNames)
                if (cAgg[b].n > 0)
                    P(string.Format("  검증 {0}/{1}: n={2} before 평균={3:F2}° 최대={4:F2}° / after 평균={5:F2}° 최대={6:F2}°",
                        label, b, cAgg[b].n, cAgg[b].sumBefore / cAgg[b].n, cAgg[b].maxBefore, cAgg[b].sumAfter / cAgg[b].n, cAgg[b].maxAfter));
        }
        foreach (var b in BreedNames)
            P(string.Format("항등식 검증(클립값==Bx → D·clip==By, {0}): 케이스={1} 최대편차={2:F6}°", b, identity[b].cases, identity[b].maxDev));

        // Idle 클립 선정(라벨 기준 — [수리2]로 명시적)
        var idleRec = clips.FirstOrDefault(c => c.label == "Idle") ?? clips[0];
        P("Idle 클립 선정=" + idleRec.label + "(\"" + idleRec.clipName + "\") (Idle t=0 PNG 캡처)");

        // PNG 캡처 — before(미보정)/after(D_백마 보정), Idle t=0
        AnimationMode.SampleAnimationClip(glbInstances[BreedNames[0]], idleRec.clip, 0f);
        CapturePose(cam, rt, Path.Combine(OutDir, "pose_idle_before.png"));
        var dMain = dPerBreed[BreedNames[0]];
        foreach (var p in drivenPerClip[idleRec.label])
        {
            Transform tg;
            if (dMain.ContainsKey(p) && glbMaps[BreedNames[0]].TryGetValue(p, out tg)) tg.localRotation = dMain[p] * tg.localRotation;
        }
        CapturePose(cam, rt, Path.Combine(OutDir, "pose_idle_after.png"));
        AnimationMode.EndSampling();
        AnimationMode.StopAnimationMode();
        P("PNG 캡처 완료(before/after, after=실보정 적용) + AnimationMode 해제");

        // 정리
        cam.targetTexture = null;
        rt.Release();
        UO.DestroyImmediate(camGo);
        UO.DestroyImmediate(lightGo);
        foreach (var kv in glbInstances) UO.DestroyImmediate(kv.Value);
        UO.DestroyImmediate(fbxGo);

        // ── 8. 산출물 ──
        var enc = new UTF8Encoding(false);
        var ctx = new Ctx
        {
            Bx = Bx, ByPerBreed = byPerBreed, DPerBreed = dPerBreed,
            MatchedPerBreed = matchedPerBreed, MatchedCommon = matchedCommon, OnlyX = onlyX, OnlyY = onlyY,
            DrivenPerClip = drivenPerClip, DrivenUnion = drivenUnion, Clips = clips, Samples = samples,
            PerClipAgg = perClipAgg, PerBoneAgg = perBoneAgg, Identity = identity,
            ByIdentical = byIdentical, ByMaxDiff = byMaxDiff, ByDiffPath = byDiffPath,
            ByDiffVsBaekma = byDiffVsBaekma, DDiffVsBaekma = dDiffVsBaekma, DDiffPath = dDiffPath,
            Idle = idleRec,
        };
        WriteReport(enc, ctx);
        WriteJson(enc, ctx);
        WriteTableSnippet(enc, ctx);
        P("=== 산출물 기록 완료: " + OutDir + " ===");
    }

    // ── 헬퍼 ──
    static string FirstBone(GameObject go)
    {
        var t = go.transform.GetChild(0);
        return t == null ? "-" : t.name;
    }

    static Dictionary<string, Quaternion> CaptureBinds(GameObject root)
    {
        var dict = new Dictionary<string, Quaternion>();
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == root.transform) continue;
            dict[RelPath(root.transform, all[i])] = all[i].localRotation;
        }
        return dict;
    }

    static string RelPath(Transform root, Transform t)
    {
        var stack = new Stack<string>();
        while (t != null && t != root) { stack.Push(t.name); t = t.parent; }
        return string.Join("/", stack.ToArray());
    }

    static Dictionary<string, Transform> MapByPath(GameObject root)
    {
        var dict = new Dictionary<string, Transform>();
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == root.transform) continue;
            dict[RelPath(root.transform, all[i])] = all[i];
        }
        return dict;
    }

    static float[] SampleTimes(AnimationClip c)
    {
        float len = c.length;
        if (len < 0.02f) return new[] { 0f };
        return new[] { 0f, len * 0.5f, Mathf.Max(0f, len - 0.01f) };
    }

    static Quaternion WorldRotFbx(string path, HashSet<string> drivenSet, Dictionary<string, List<SampleRec>> perClip, Dictionary<string, Quaternion> Bx, int ti)
    {
        var q = Quaternion.identity;
        var seg = path.Split('/');
        var cur = "";
        for (int i = 0; i < seg.Length; i++)
        {
            cur = cur.Length == 0 ? seg[i] : cur + "/" + seg[i];
            Quaternion lo;
            List<SampleRec> l;
            if (drivenSet.Contains(cur) && perClip.TryGetValue(cur, out l) && ti < l.Count && l[ti].hasFbx) lo = l[ti].fbx;
            else if (!Bx.TryGetValue(cur, out lo)) lo = Quaternion.identity;
            q = q * lo;
        }
        return q;
    }

    static Quaternion WorldRotGlb(string path, HashSet<string> drivenSet, Dictionary<string, List<SampleRec>> perClip,
        Dictionary<string, Quaternion> ByB, Dictionary<string, Quaternion> DB, string breed, int ti, bool applyDelta)
    {
        var q = Quaternion.identity;
        var seg = path.Split('/');
        var cur = "";
        for (int i = 0; i < seg.Length; i++)
        {
            cur = cur.Length == 0 ? seg[i] : cur + "/" + seg[i];
            Quaternion lo;
            List<SampleRec> l;
            Quaternion gq;
            if (drivenSet.Contains(cur) && perClip.TryGetValue(cur, out l) && ti < l.Count && l[ti].glb.TryGetValue(breed, out gq))
            {
                lo = gq;
                if (applyDelta && DB.ContainsKey(cur)) lo = DB[cur] * lo;
            }
            else if (!ByB.TryGetValue(cur, out lo)) lo = Quaternion.identity;
            q = q * lo;
        }
        return q;
    }

    static void CapturePose(Camera cam, RenderTexture rt, string path)
    {
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;
        UO.DestroyImmediate(tex);
        P("  PNG 저장: " + Path.GetFileName(path));
    }

    static string Q(Quaternion q) { return string.Format("({0:F4},{1:F4},{2:F4},{3:F4})", q.x, q.y, q.z, q.w); }
    static string QJson(Quaternion q) { return string.Format("[{0:0.######},{1:0.######},{2:0.######},{3:0.######}]", q.x, q.y, q.z, q.w); }
    static string Qs(Quaternion q) { return string.Format("{0:0.#######},{1:0.#######},{2:0.#######},{3:0.#######}", q.x, q.y, q.z, q.w); }
    static string ClipsDriving(string p, Ctx c) { return string.Join(",", c.Clips.Where(cr => c.DrivenPerClip[cr.label].Contains(p)).Select(cr => cr.label)); }

    static void WriteReport(UTF8Encoding enc, Ctx c)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== [214차 W0b] 말 골격 바인드 델타 리포트(수리판) ===");
        sb.AppendLine("생성: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("리그X=" + FbxPath + " (본 " + c.Bx.Count + ")");
        sb.AppendLine("리그Y=" + string.Join(", ", BreedNames) + " (백마 기준 본 " + c.ByPerBreed[BreedNames[0]].Count + ")");
        sb.AppendLine("3품종 By 동일성: " + (c.ByIdentical ? "동일" : "상이") + " (최대각차 " + c.ByMaxDiff.ToString("F4") + "° @ " + c.ByDiffPath + ")");
        for (int i = 1; i < BreedNames.Length; i++)
            sb.AppendLine("  By " + BreedNames[i] + " vs 백마: " + c.ByDiffVsBaekma[i].ToString("F4") + "°");
        sb.AppendLine("경로 매칭: 백마기준 matched=" + c.MatchedPerBreed[BreedNames[0]].Count + " X전용=" + c.OnlyX.Count + " Y전용=" + c.OnlyY.Count + " / 3품종 공통 matched=" + c.MatchedCommon.Count);
        if (c.OnlyX.Count > 0) sb.AppendLine("  X전용: " + string.Join(", ", c.OnlyX));
        if (c.OnlyY.Count > 0) sb.AppendLine("  Y전용: " + string.Join(", ", c.OnlyY));
        sb.AppendLine("클립 4종(FBX 직접 로드): " + string.Join(", ", c.Clips.Select(cr => cr.label + "=\"" + cr.clipName + "\"(" + cr.clip.length.ToString("F2") + "s)")));
        sb.AppendLine("구동 본 합집합=" + c.DrivenUnion.Count + " (클립별: " + string.Join(" / ", c.Clips.Select(cr => cr.label + "=" + c.DrivenPerClip[cr.label].Count)) + ")");
        sb.AppendLine("Idle 클립=" + c.Idle.label + "(\"" + c.Idle.clipName + "\")");
        foreach (var b in BreedNames)
            sb.AppendLine("항등식 검증(클립값==Bx → D·clip==By, " + b + "): 케이스=" + c.Identity[b].cases + " 최대편차=" + c.Identity[b].maxDev.ToString("F6") + "°");
        sb.AppendLine();
        sb.AppendLine("── 클립별 구동 본 목록 ──");
        foreach (var cr in c.Clips)
        {
            var paths = c.DrivenPerClip[cr.label];
            sb.AppendLine("[" + cr.label + "(\"" + cr.clipName + "\")] " + paths.Count + "개: " + (paths.Count == 0 ? "(없음)" : string.Join(", ", paths)));
        }
        sb.AppendLine();
        sb.AppendLine("── 클립×품종별 보정 검증 요약(구동 본 세계회전, FBX 대비 GLB / after=D보정 적용) ──");
        foreach (var b in BreedNames)
        {
            sb.AppendLine("[" + b + "]");
            foreach (var cr in c.Clips)
            {
                Agg a;
                if (!c.PerClipAgg[cr.label].TryGetValue(b, out a) || a.n == 0) { sb.AppendLine("  " + cr.label + ": 샘플 없음"); continue; }
                sb.AppendLine(string.Format("  {0}: n={1} before 평균={2:F2}° 최대={3:F2}° / after 평균={4:F2}° 최대={5:F2}°",
                    cr.label, a.n, a.sumBefore / a.n, a.maxBefore, a.sumAfter / a.n, a.maxAfter));
            }
        }
        sb.AppendLine();
        sb.AppendLine("── 본별 델타 테이블(구동 본만, D_breed=By_breed·inv(Bx)) — 품종별 3벌 ──");
        for (int bi = 0; bi < BreedNames.Length; bi++)
        {
            var b = BreedNames[bi];
            var ByB = c.ByPerBreed[b];
            var DB = c.DPerBreed[b];
            sb.AppendLine("[" + b + "/" + BreedAscii[bi] + "] " + DB.Count + "본 (vs 백마 D 최대차 " + c.DDiffVsBaekma[bi].ToString("F4") + "° @ " + (c.DDiffPath[bi] ?? "-") + ")");
            sb.AppendLine("path | Bx | " + b + " By | " + b + " D | 구동클립 | before°(max) | after°(max)");
            foreach (var p in c.DrivenUnion)
            {
                Quaternion bx, by, d;
                if (!c.Bx.TryGetValue(p, out bx) || !ByB.TryGetValue(p, out by) || !DB.TryGetValue(p, out d)) { sb.AppendLine(p + " | 매칭누락"); continue; }
                Agg ag;
                float bA = 0, aA = 0;
                if (c.PerBoneAgg[b].TryGetValue(p, out ag) && ag.n > 0) { bA = ag.maxBefore; aA = ag.maxAfter; }
                sb.AppendLine(p + " | " + Q(bx) + " | " + Q(by) + " | " + Q(d) + " | " + ClipsDriving(p, c) + " | " + bA.ToString("F2") + " | " + aA.ToString("F2"));
            }
        }
        sb.AppendLine();
        sb.AppendLine("── 샘플 로컬값(클립×시점×구동본: fbx / 품종별 glb / D_breed·glb) ──");
        foreach (var cr in c.Clips)
        {
            var perClip = c.Samples[cr.label];
            if (perClip.Count == 0) continue;
            int nT = perClip.Values.First().Count;
            for (int ti = 0; ti < nT; ti++)
            {
                sb.AppendLine("[" + cr.label + "] t#" + ti);
                foreach (var p in perClip.Keys)
                {
                    var r = perClip[p][ti];
                    if (!r.hasFbx) { sb.AppendLine("  " + p + " | t=" + r.t.ToString("F3") + " | fbx 누락"); continue; }
                    var parts = new List<string>();
                    foreach (var b in BreedNames)
                    {
                        Quaternion gq;
                        if (!r.glb.TryGetValue(b, out gq)) { parts.Add(b + "=누락"); continue; }
                        var corrected = c.DPerBreed[b].ContainsKey(p) ? c.DPerBreed[b][p] * gq : gq;
                        parts.Add(b + "=" + Q(gq) + "→D·glb=" + Q(corrected));
                    }
                    sb.AppendLine("  " + p + " | t=" + r.t.ToString("F3") + " | fbx=" + Q(r.fbx) + " | " + string.Join(" | ", parts));
                }
            }
        }
        File.WriteAllText(Path.Combine(OutDir, "report.txt"), sb.ToString(), enc);
        P("report.txt 작성: " + File.ReadAllLines(Path.Combine(OutDir, "report.txt")).Length + "행");
    }

    static void WriteJson(UTF8Encoding enc, Ctx c)
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"probe\": \"214-W0b\",");
        sb.AppendLine("  \"rigX\": {\"source\": \"" + FbxPath.Replace("\\", "/") + "\", \"boneCount\": " + c.Bx.Count + "},");
        sb.AppendLine("  \"rigY\": {\"breeds\": [" + string.Join(", ", BreedNames.Select(b => "\"" + b + "\"")) + "], \"byIdentical\": " + c.ByIdentical.ToString().ToLower() + ", \"byMaxDiffDeg\": " + c.ByMaxDiff.ToString("0.####") + ", \"byMaxDiffPath\": \"" + c.ByDiffPath + "\"},");
        sb.AppendLine("  \"matchedCommonCount\": " + c.MatchedCommon.Count + ",");
        sb.AppendLine("  \"clips\": {");
        bool firstClip = true;
        foreach (var cr in c.Clips)
        {
            if (!firstClip) sb.AppendLine(",");
            firstClip = false;
            var paths = c.DrivenPerClip[cr.label];
            sb.Append("    \"" + cr.label + "\": {\"source\": \"" + cr.sourcePath.Replace("\\", "/") + "\", \"clipName\": \"" + cr.clipName + "\", \"length\": " + cr.clip.length.ToString("0.###") + ", \"drivenCount\": " + paths.Count + ", \"drivenPaths\": [" + string.Join(", ", paths.Select(p => "\"" + p + "\"")) + "]}");
        }
        sb.AppendLine();
        sb.AppendLine("  },");
        sb.AppendLine("  \"drivenUnion\": [" + string.Join(", ", c.DrivenUnion.Select(p => "\"" + p + "\"")) + "],");
        sb.AppendLine("  \"breeds\": {");
        bool firstBreed = true;
        for (int bi = 0; bi < BreedNames.Length; bi++)
        {
            var b = BreedNames[bi];
            if (!firstBreed) sb.AppendLine(",");
            firstBreed = false;
            sb.AppendLine("    \"" + b + "\": {");
            sb.AppendLine("      \"ascii\": \"" + BreedAscii[bi] + "\",");
            sb.AppendLine("      \"matchedCount\": " + c.MatchedPerBreed[b].Count + ",");
            sb.AppendLine("      \"delta\": {");
            bool firstBone = true;
            foreach (var p in c.DrivenUnion)
            {
                Quaternion bx, by, d;
                if (!c.Bx.TryGetValue(p, out bx) || !c.ByPerBreed[b].TryGetValue(p, out by) || !c.DPerBreed[b].TryGetValue(p, out d)) continue;
                if (!firstBone) sb.AppendLine(",");
                firstBone = false;
                var drv = c.Clips.Where(cr => c.DrivenPerClip[cr.label].Contains(p)).Select(cr => "\"" + cr.label + "\"");
                sb.Append("        \"" + p + "\": {\"bx\": " + QJson(bx) + ", \"by\": " + QJson(by) + ", \"d\": " + QJson(d) + ", \"driven\": [" + string.Join(", ", drv) + "]}");
            }
            sb.AppendLine();
            sb.AppendLine("      }");
            sb.Append("    }");
        }
        sb.AppendLine();
        sb.AppendLine("  },");
        sb.AppendLine("  \"verification\": {");
        sb.AppendLine("    \"identity\": {");
        bool fi = true;
        foreach (var b in BreedNames)
        {
            if (!fi) sb.AppendLine(",");
            fi = false;
            sb.Append("      \"" + b + "\": {\"cases\": " + c.Identity[b].cases + ", \"maxDevDeg\": " + c.Identity[b].maxDev.ToString("0.######") + "}");
        }
        sb.AppendLine();
        sb.AppendLine("    },");
        sb.AppendLine("    \"perClip\": {");
        bool fb1 = true;
        foreach (var b in BreedNames)
        {
            if (!fb1) sb.AppendLine(",");
            fb1 = false;
            sb.AppendLine("      \"" + b + "\": {");
            bool fc = true;
            foreach (var cr in c.Clips)
            {
                if (!fc) sb.AppendLine(",");
                fc = false;
                Agg a;
                if (!c.PerClipAgg[cr.label].TryGetValue(b, out a) || a.n == 0) sb.Append("        \"" + cr.label + "\": {\"n\": 0}");
                else sb.Append("        \"" + cr.label + "\": {\"n\": " + a.n + ", \"avgBeforeDeg\": " + (a.sumBefore / a.n).ToString("0.####") + ", \"maxBeforeDeg\": " + a.maxBefore.ToString("0.####") + ", \"avgAfterDeg\": " + (a.sumAfter / a.n).ToString("0.####") + ", \"maxAfterDeg\": " + a.maxAfter.ToString("0.####") + "}");
            }
            sb.AppendLine();
            sb.Append("      }");
        }
        sb.AppendLine();
        sb.AppendLine("    },");
        sb.AppendLine("    \"perBone\": {");
        bool fb2 = true;
        foreach (var b in BreedNames)
        {
            if (!fb2) sb.AppendLine(",");
            fb2 = false;
            sb.AppendLine("      \"" + b + "\": {");
            bool fp = true;
            foreach (var kv in c.PerBoneAgg[b])
            {
                if (kv.Value.n == 0) continue;
                if (!fp) sb.AppendLine(",");
                fp = false;
                sb.Append("        \"" + kv.Key + "\": {\"maxBeforeDeg\": " + kv.Value.maxBefore.ToString("0.####") + ", \"maxAfterDeg\": " + kv.Value.maxAfter.ToString("0.####") + "}");
            }
            sb.AppendLine();
            sb.Append("      }");
        }
        sb.AppendLine();
        sb.AppendLine("    }");
        sb.AppendLine("  }");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(OutDir, "deltas.json"), sb.ToString(), enc);
        P("deltas.json 작성 완료");
    }

    static void WriteTableSnippet(UTF8Encoding enc, Ctx c)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// [214차 W0b] 생성 스니펫 — 자동 생성(HorseBindDeltaProbe214). 수동 편집 금지.");
        sb.AppendLine("// 3품종 By 상이 실측(최대 " + c.ByMaxDiff.ToString("F4") + "° @ " + c.ByDiffPath + ") → D=By_breed·inv(Bx) 품종별 3벌.");
        sb.AppendLine("// 적용: Animator 평가 후 구동 본 localRotation = D_<품종>[path] * localRotation.");
        sb.AppendLine("//   백마→D_Baekma, 적토마→D_Jeoktoma, 황마→D_Hwangma (또는 DByBreed[\"백마\"]).");
        sb.AppendLine("public static class HorseBindDeltaTable214");
        sb.AppendLine("{");
        sb.AppendLine("    public const bool BreedsIdentical = " + (c.ByIdentical ? "true" : "false") + ";");
        sb.AppendLine("    public static readonly string[] BreedNames = new string[] { \"" + string.Join("\", \"", BreedNames) + "\" };");
        sb.AppendLine();
        sb.AppendLine("    public static readonly string[] DrivenPaths = new string[]");
        sb.AppendLine("    {");
        var drivenMatched = c.DrivenUnion.Where(p => c.MatchedCommon.Contains(p)).ToList();
        foreach (var p in drivenMatched) sb.AppendLine("        \"" + p + "\",");
        sb.AppendLine("    };");
        for (int bi = 0; bi < BreedNames.Length; bi++)
        {
            var b = BreedNames[bi];
            sb.AppendLine();
            sb.AppendLine("    // " + b + " (" + BreedAscii[bi] + ") — " + c.DPerBreed[b].Count + "본");
            sb.AppendLine("    public static readonly System.Collections.Generic.Dictionary<string, UnityEngine.Quaternion> D_" + BreedAscii[bi] + " = new System.Collections.Generic.Dictionary<string, UnityEngine.Quaternion>");
            sb.AppendLine("    {");
            foreach (var p in drivenMatched)
            {
                Quaternion d;
                if (!c.DPerBreed[b].TryGetValue(p, out d)) continue;
                sb.AppendLine("        { \"" + p + "\", new UnityEngine.Quaternion(" + Qs(d) + "f) },");
            }
            sb.AppendLine("    };");
        }
        sb.AppendLine();
        sb.AppendLine("    // 품종명(백마/적토마/황마) → D 테이블");
        sb.AppendLine("    public static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, UnityEngine.Quaternion>> DByBreed = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, UnityEngine.Quaternion>>");
        sb.AppendLine("    {");
        for (int bi = 0; bi < BreedNames.Length; bi++)
            sb.AppendLine("        { \"" + BreedNames[bi] + "\", D_" + BreedAscii[bi] + " },");
        sb.AppendLine("    };");
        sb.AppendLine();
        sb.AppendLine("    public static bool TryGet(string breed, string path, out UnityEngine.Quaternion q)");
        sb.AppendLine("    {");
        sb.AppendLine("        System.Collections.Generic.Dictionary<string, UnityEngine.Quaternion> t;");
        sb.AppendLine("        if (DByBreed.TryGetValue(breed, out t)) return t.TryGetValue(path, out q);");
        sb.AppendLine("        q = UnityEngine.Quaternion.identity;");
        sb.AppendLine("        return false;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(OutDir, "HorseBindDeltaTable214.cs"), sb.ToString(), enc);
        P("HorseBindDeltaTable214.cs 스니펫 작성: 품종별 테이블 3벌 × 본 " + drivenMatched.Count + "개");
    }

    // ───────────────────────── [214차 W0c] GO 프레임 보정 검증 프로브 ─────────────────────────
    //  목적: 백마 GLB(순수 인스턴스, Animator 없음) + Idle 클립 직접 샘플링에서 Root 본 world 회전을
    //  측정해 보정 회전 G = inv(Root_world)를 산출하고, G를 GLB 인스턴스 루트에 부여하면
    //  authored 포즈가 세계 정립으로 렌더됨을 (a)본별 world 편차 (b)bounds (c)PNG로 입증한다.
    //  적토마/황마에 동일 G 적용 — 3품종 공통 성립 여부 판정.
    //  배치: Unity.exe -projectPath C:/Unity/code -batchmode -quit -executeMethod HorseBindDeltaProbe214.RunGoFrame -logFile <log>
    //  산출: TestOutput/horse_bind_delta_214/{goframe_report.txt, goframe.json, pose_goframe_idle.png, pose_goframe_walk.png, DONE_GOFRAME}

    class GoBoneRec { public string path; public Quaternion bind = Quaternion.identity; public Quaternion after = Quaternion.identity; public float dev; }
    class GoBreed
    {
        public string breed; public string ascii;
        public int boneCount;
        public double avgDev, maxDev; public string maxDevPath = "-";
        public Vector3 boundsStanding; public bool standing;
        public Vector3 boundsLying; public bool lyingMeasured;
        public List<GoBoneRec> bones = new List<GoBoneRec>();
    }
    class GoCtx
    {
        public Quaternion rootWorldClip; public Vector3 rootWorldClipEuler;
        public Quaternion G; public Vector3 Geuler;
        public string idleClipName; public float idleLen; public string walkClipName; public float walkLen; public float walkT;
        public GoBreed[] breeds;
        public string conclusion;
    }

    public static void RunGoFrame()
    {
        int exitCode = 0;
        try
        {
            GoFrameProbe();
            File.WriteAllText(Path.Combine(OutDir, "DONE_GOFRAME"), "ok\n");
            File.WriteAllText(Path.Combine(OutDir, "DONE"), "goframe ok\n");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            LogBuf.AppendLine("FATAL: " + e);
            exitCode = 2;
        }
        finally
        {
            try { File.WriteAllText(Path.Combine(OutDir, "goframe_probe_log.txt"), LogBuf.ToString(), new UTF8Encoding(false)); } catch { }
            EditorApplication.Exit(exitCode);
        }
    }

    static void GoFrameProbe()
    {
        Directory.CreateDirectory(OutDir);
        P("=== [214차 W0c] GO 프레임 보정 검증 프로브 시작 ===");
        float walkT = 0.3f;

        // ── 1. 클립 로드(갈색말 FBX — W0b 동일 경로·선택 규칙: "__"제외+최장) ──
        var idle = LoadClipSingle("Assets/Animations/말/갈색말 대기.fbx", "Idle");
        var walk = LoadClipSingle("Assets/Animations/말/갈색말 걷기.fbx", "Walk");
        P("클립 로드: Idle=\"" + idle.name + "\"(" + idle.length.ToString("F2") + "s), Walk=\"" + walk.name + "\"(" + walk.length.ToString("F2") + "s)");
        var idleDriven = DrivenPaths(idle);   // 구동 본(m_LocalRotation, 경로 dedupe) — 본별 비교 대상
        P("Idle 구동 본=" + idleDriven.Count + "개");

        // ── 2. 백마 GLB 순수 인스턴스(SpawnHorse와 동일 Resources.Load, Animator 제거) ──
        var baekma = SpawnPure(BreedResPaths[0], "GOFRAME_Rig_" + BreedNames[0]);
        var bindWorld = CaptureWorldRot(baekma);   // 무애니 바인드 세계회전(GO=identity) — 비교 기준

        // 캡처용 카메라+조명(512px RT, MSAA 금지 — W0b 동일)
        var camGo = new GameObject("GoFrameCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.22f, 0.25f, 0.30f);
        cam.fieldOfView = 50f;
        cam.cullingMask = ~0;
        camGo.transform.position = new Vector3(2.4f, 1.8f, -2.8f);
        camGo.transform.LookAt(new Vector3(0f, 1.0f, 0f));
        var lightGo = new GameObject("GoFrameLight");
        var li = lightGo.AddComponent<Light>();
        li.type = LightType.Directional; li.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f, 1f);
        var rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 1; // [함정] MSAA ReadPixels GPU크래시 실측 — 1로 고정
        cam.targetTexture = rt;

        // ── 3. AnimationMode(Unity6: Start 선행 필수) → Idle t=0 샘플 → Root world 측정 ──
        AnimationMode.StartAnimationMode();
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(baekma, idle, 0f);
        cam.Render();   // 스키닝 갱신 — bounds 정확도
        var lying = ReadBounds(baekma);
        P("백마 미보정(GO=identity, Idle t=0) bounds size=" + V(lying) + " (눕힘 기준 y>z 예상)");

        var rootT = FindBone(baekma, "Root");
        if (rootT == null) throw new Exception("루트 본('Root') 미발견 — GLB 계층 확인 요망");
        var rootWorldClip = rootT.rotation;   // GO=identity → 클립 구동에 의한 세계회전
        P("Root world(클립 구동, GO=identity): quat=" + Q(rootWorldClip) + " euler=" + rootWorldClip.eulerAngles.ToString("F2"));
        if (Quaternion.Angle(rootWorldClip, Quaternion.identity) < 1f)
            throw new Exception("Root world=identity — 샘플링 실패 의심(Animator 제거 후 클립이 구동하지 않음). 중단.");

        // 보정 회전 G = inv(Root_world)
        var G = Quaternion.Inverse(rootWorldClip);
        P("보정 G = inv(Root_world): quat=" + Q(G) + " euler=" + G.eulerAngles.ToString("F2"));

        // ── 4. G 적용 → 재샘플+검증 ──
        baekma.transform.localRotation = G;   // GLB 인스턴스 루트에 단일 상수 회전 부여
        AnimationMode.SampleAnimationClip(baekma, idle, 0f);
        CapturePose(cam, rt, Path.Combine(OutDir, "pose_goframe_idle.png"));
        var standing = ReadBounds(baekma);
        bool standingOk = standing.y < standing.z;
        P("백마 G적용(Idle t=0) bounds size=" + V(standing) + " → 정립판정(y<z)=" + standingOk);

        var afterWorld = CaptureWorldRot(baekma);
        var baekmaRec = BuildBreed(BreedNames[0], BreedAscii[0], idleDriven, bindWorld, afterWorld, standing, standingOk, lying, true);
        LogBreed(baekmaRec);

        // Walk t=0.3 샘플 + PNG(G 유지 상태)
        AnimationMode.SampleAnimationClip(baekma, walk, walkT);
        CapturePose(cam, rt, Path.Combine(OutDir, "pose_goframe_walk.png"));
        P("Walk t=" + walkT.ToString("F2") + "s 샘플+캡처 완료(G 유지)");

        UO.DestroyImmediate(baekma);

        // ── 5. 적토마·황마 — 동일 G 검증(Idle t=0만) ──
        var breedRecs = new List<GoBreed> { baekmaRec };
        for (int i = 1; i < BreedResPaths.Length; i++)
        {
            var go = SpawnPure(BreedResPaths[i], "GOFRAME_Rig_" + BreedNames[i]);
            var bw = CaptureWorldRot(go);
            go.transform.localRotation = G;   // 백마에서 산출한 동일 G — 공통 성립 검증
            AnimationMode.SampleAnimationClip(go, idle, 0f);
            cam.Render();
            var bnd = ReadBounds(go);
            bool stOk = bnd.y < bnd.z;
            var aw = CaptureWorldRot(go);
            var rec = BuildBreed(BreedNames[i], BreedAscii[i], idleDriven, bw, aw, bnd, stOk, Vector3.zero, false);
            breedRecs.Add(rec);
            LogBreed(rec);
            UO.DestroyImmediate(go);
        }

        AnimationMode.EndSampling();
        AnimationMode.StopAnimationMode();
        P("AnimationMode 해제");

        cam.targetTexture = null;
        rt.Release();
        UO.DestroyImmediate(camGo);
        UO.DestroyImmediate(lightGo);

        // ── 6. 공통 성립 판정 + 산출 ──
        bool allStanding = true; bool allTight = true;
        foreach (var r in breedRecs)
        {
            if (!r.standing) allStanding = false;
            if (r.maxDev > 15.0) allTight = false;   // 비구동 spine.005 계열 ~11° 잔존 허용선
        }
        var ctx = new GoCtx
        {
            rootWorldClip = rootWorldClip, rootWorldClipEuler = rootWorldClip.eulerAngles,
            G = G, Geuler = G.eulerAngles,
            idleClipName = idle.name, idleLen = idle.length, walkClipName = walk.name, walkLen = walk.length, walkT = walkT,
            breeds = breedRecs.ToArray(),
            conclusion = "G=" + G.eulerAngles.ToString("F1") + "° 적용 시 3품종 정립=" + (allStanding ? "성립" : "불성립")
                       + ", 구동본 편차 최대 " + breedRecs.Max(r => r.maxDev).ToString("F2") + "° → 공통 성립 " + (allStanding && allTight ? "판정" : "재검토"),
        };
        P("판정: 3품종 정립=" + allStanding + " / 편차 밀착(≤15°)=" + allTight);

        var enc = new UTF8Encoding(false);
        WriteGoReport(enc, ctx, idleDriven);
        WriteGoJson(enc, ctx);
        P("=== 산출물 기록 완료: " + OutDir + " ===");
    }

    // ── GoFrame 헬퍼 ──
    static AnimationClip LoadClipSingle(string path, string label)
    {
        var loaded = AssetDatabase.LoadAllAssetsAtPath(path);
        var cs = loaded != null
            ? loaded.Where(a => a is AnimationClip).Cast<AnimationClip>().Where(c => c != null && !c.name.StartsWith("__")).ToList()
            : new List<AnimationClip>();
        if (cs.Count == 0) throw new Exception("클립 로드 실패(" + label + "): " + path + " — AnimationClip 없음");
        var best = cs.OrderByDescending(c => c.length).First();
        if (cs.Count > 1) P("  [주의] " + path + " 클립 " + cs.Count + "개 — 최장 사용: " + best.name);
        return best;
    }

    static List<string> DrivenPaths(AnimationClip clip)
    {
        return AnimationUtility.GetCurveBindings(clip)
            .Where(b => b.propertyName != null && b.propertyName.StartsWith("m_LocalRotation"))
            .Select(b => b.path).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
    }

    /// <summary>SpawnHorse와 동일 Resources.Load + Instantiate — 단, Animator 전부 제거(순수 인스턴스), 위치 0·회전 identity.</summary>
    static GameObject SpawnPure(string resPath, string name)
    {
        var prefab = Resources.Load<GameObject>(resPath);
        if (prefab == null) throw new Exception("GLB 리소스 로드 실패: " + resPath);
        var go = UO.Instantiate(prefab);
        go.name = name;
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;
        var anims = go.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < anims.Length; i++) UO.DestroyImmediate(anims[i]);   // 순수 인스턴스 — 클립은 AnimationMode가 직접 구동
        P("순수 인스턴스 생성: " + resPath + " (Animator 제거 " + anims.Length + "건, 본수=" + go.GetComponentsInChildren<Transform>(true).Length + ")");
        return go;
    }

    static Transform FindBone(GameObject root, string boneName)
    {
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i].name == boneName) return all[i];
        return null;
    }

    /// <summary>인스턴스 전체 Transform의 세계회전을 경로 키로 캡처(인스턴스 루트 GO 제외 — 클립 경로 체계와 일치).</summary>
    static Dictionary<string, Quaternion> CaptureWorldRot(GameObject root)
    {
        var dict = new Dictionary<string, Quaternion>();
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == root.transform) continue;
            dict[RelPath(root.transform, all[i])] = all[i].rotation;
        }
        return dict;
    }

    /// <summary>렌더러 bounds 합집합 size — 스키닝 갱신을 위해 카메라 렌더 선행 전제.</summary>
    static Vector3 ReadBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return Vector3.zero;
        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b.size;
    }

    static GoBreed BuildBreed(string breed, string ascii, List<string> driven,
        Dictionary<string, Quaternion> bindWorld, Dictionary<string, Quaternion> afterWorld,
        Vector3 standing, bool standingOk, Vector3 lying, bool lyingMeasured)
    {
        var rec = new GoBreed { breed = breed, ascii = ascii, standing = standingOk, boundsStanding = standing, boundsLying = lying, lyingMeasured = lyingMeasured };
        double sum = 0; int n = 0;
        foreach (var p in driven)
        {
            Quaternion b, a;
            if (!bindWorld.TryGetValue(p, out b) || !afterWorld.TryGetValue(p, out a)) continue;
            var dev = Quaternion.Angle(b, a);
            rec.bones.Add(new GoBoneRec { path = p, bind = b, after = a, dev = dev });
            sum += dev; n++;
            if (dev > rec.maxDev) { rec.maxDev = dev; rec.maxDevPath = p; }
        }
        rec.boneCount = n;
        rec.avgDev = n > 0 ? sum / n : 0;
        return rec;
    }

    static void LogBreed(GoBreed r)
    {
        P(string.Format("[{0}] 구동본 n={1} 편차 평균={2:F2}° 최대={3:F2}° @ {4} | bounds(size)={5} 정립(y<z)={6}",
            r.breed, r.boneCount, r.avgDev, r.maxDev, r.maxDevPath, V(r.boundsStanding), r.standing));
        var top = r.bones.OrderByDescending(b => b.dev).Take(5).ToList();
        for (int i = 0; i < top.Count; i++)
            P("  상위편차" + (i + 1) + ": " + top[i].path + " = " + top[i].dev.ToString("F2") + "°");
    }

    static string V(Vector3 v) { return string.Format("({0:F3},{1:F3},{2:F3})", v.x, v.y, v.z); }

    static void WriteGoReport(UTF8Encoding enc, GoCtx c, List<string> idleDriven)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== [214차 W0c] GO 프레임 보정 검증 리포트 ===");
        sb.AppendLine("생성: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine();
        sb.AppendLine("── 결론 ──");
        sb.AppendLine(c.conclusion);
        sb.AppendLine();
        sb.AppendLine("── G 상수(보정 회전) ──");
        sb.AppendLine("산출 근거: G = inv(Root_world @ Idle t=0, GO=identity)");
        sb.AppendLine("Root world(미보정): quat=" + Q(c.rootWorldClip) + " euler=" + c.rootWorldClipEuler.ToString("F2"));
        sb.AppendLine("G: quat=" + Q(c.G) + " euler=" + c.Geuler.ToString("F2"));
        sb.AppendLine("적용 위치: GLB 인스턴스 루트 GO localRotation = G (구동 본 불변 — 클립값 그대로)");
        sb.AppendLine("클립: Idle=\"" + c.idleClipName + "\"(" + c.idleLen.ToString("F2") + "s) / Walk=\"" + c.walkClipName + "\"(" + c.walkLen.ToString("F2") + "s) walk샘플 t=" + c.walkT.ToString("F2") + "s");
        sb.AppendLine();
        sb.AppendLine("── bounds(정립 판정: y=높이 < z=체장, 기대 비례 (0.34,0.87,1.09)) ──");
        foreach (var r in c.breeds)
        {
            var s = r.boundsStanding;
            float ratioY = s.z > 0.001f ? s.y / s.z : 0f;
            float refRatio = 0.87f / 1.09f;
            sb.AppendLine(string.Format("  {0}: size={1} 정립(y<z)={2} y/z={3:F3} (기준 {4:F3}, 스케일무관 비교)",
                r.breed, V(s), r.standing, ratioY, refRatio));
            if (r.lyingMeasured)
                sb.AppendLine("    미보정(눕힘) size=" + V(r.boundsLying) + " — G 적용 전 참고치");
        }
        sb.AppendLine();
        sb.AppendLine("── 본별 세계회전 편차(G적용+Idle t=0 vs 무애니 바인드, 구동 본 " + idleDriven.Count + "개) ──");
        sb.AppendLine("path | 백마° | 적토마° | 황마°");
        foreach (var p in idleDriven)
        {
            var parts = new List<string>();
            foreach (var r in c.breeds)
            {
                var found = r.bones.FirstOrDefault(b => b.path == p);
                parts.Add(found != null ? found.dev.ToString("F2") : "-");
            }
            sb.AppendLine(p + " | " + string.Join(" | ", parts.ToArray()));
        }
        sb.AppendLine();
        sb.AppendLine("── 품종별 요약 ──");
        foreach (var r in c.breeds)
            sb.AppendLine(string.Format("  [{0}/{1}] n={2} 평균={3:F2}° 최대={4:F2}°@{5} 정립={6}",
                r.breed, r.ascii, r.boneCount, r.avgDev, r.maxDev, r.maxDevPath, r.standing));
        sb.AppendLine();
        sb.AppendLine("PNG: pose_goframe_idle.png(Idle t=0, G적용), pose_goframe_walk.png(Walk t=" + c.walkT.ToString("F2") + "s, G적용) — RT 512px MSAA미사용");
        File.WriteAllText(Path.Combine(OutDir, "goframe_report.txt"), sb.ToString(), enc);
        P("goframe_report.txt 작성 완료");
    }

    static void WriteGoJson(UTF8Encoding enc, GoCtx c)
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"probe\": \"214-W0c\",");
        sb.AppendLine("  \"G\": {");
        sb.AppendLine("    \"euler\": [" + c.Geuler.x.ToString("0.####") + "," + c.Geuler.y.ToString("0.####") + "," + c.Geuler.z.ToString("0.####") + "],");
        sb.AppendLine("    \"quat\": " + QJson(c.G) + ",");
        sb.AppendLine("    \"source\": \"inv(Root_world @ Idle t=0, GO=identity)\",");
        sb.AppendLine("    \"applyTo\": \"GLB 인스턴스 루트 GO localRotation\"");
        sb.AppendLine("  },");
        sb.AppendLine("  \"rootWorldUncorrected\": { \"euler\": [" + c.rootWorldClipEuler.x.ToString("0.####") + "," + c.rootWorldClipEuler.y.ToString("0.####") + "," + c.rootWorldClipEuler.z.ToString("0.####") + "], \"quat\": " + QJson(c.rootWorldClip) + " },");
        sb.AppendLine("  \"clips\": { \"idle\": \"" + c.idleClipName + "\", \"idleLen\": " + c.idleLen.ToString("0.###") + ", \"walk\": \"" + c.walkClipName + "\", \"walkLen\": " + c.walkLen.ToString("0.###") + ", \"walkSampleTime\": " + c.walkT.ToString("0.###") + " },");
        sb.AppendLine("  \"breeds\": {");
        for (int i = 0; i < c.breeds.Length; i++)
        {
            var r = c.breeds[i];
            sb.AppendLine("    \"" + r.breed + "\": {");
            sb.AppendLine("      \"ascii\": \"" + r.ascii + "\",");
            sb.AppendLine("      \"boneCount\": " + r.boneCount + ",");
            sb.AppendLine("      \"avgDevDeg\": " + r.avgDev.ToString("0.####") + ",");
            sb.AppendLine("      \"maxDevDeg\": " + r.maxDev.ToString("0.####") + ",");
            sb.AppendLine("      \"maxDevBone\": \"" + r.maxDevPath + "\",");
            sb.AppendLine("      \"boundsStanding\": [" + r.boundsStanding.x.ToString("0.####") + "," + r.boundsStanding.y.ToString("0.####") + "," + r.boundsStanding.z.ToString("0.####") + "],");
            sb.AppendLine("      \"standing\": " + r.standing.ToString().ToLower());
            sb.Append("    }" + (i < c.breeds.Length - 1 ? "," : ""));
            sb.AppendLine();
        }
        sb.AppendLine("  },");
        sb.AppendLine("  \"png\": [\"pose_goframe_idle.png\", \"pose_goframe_walk.png\"],");
        sb.AppendLine("  \"conclusion\": \"" + c.conclusion.Replace("\"", "'") + "\"");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(OutDir, "goframe.json"), sb.ToString(), enc);
        P("goframe.json 작성 완료");
    }
}
