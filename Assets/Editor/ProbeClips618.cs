using UnityEditor;
using UnityEngine;
using System.IO;
using System.Text;
using ProjectName.Systems;

// 진단전용·에디터전용 배치 프로브 — [618차 Phase 1] docs/618_PROBE_INSTRUCTION.md 작업 1·2 준용.
// 수리 0건 — 읽기 전용(Asset 수정·재임포트 없음). 산출: TestOutput/probe618.log(-logFile 지정).
//
// 프로브 A: VARCOCombatClips 9클립(+보조 1건) 실측 — 절단 창(first/last 프레임), 절단 후 길이,
//   0.05s 빈별 |Δ값| 에너지 프로파일(ProbeSwingTiming617 선례)로 활성 구간·스윙 버스트·정점 산출.
// 프로브 B: MeleeComboStateMachine(HumanoidClipDriver.cs L10~149) 실제 클래스를 사용한 5클릭 리듬 시뮬.
//   드라이버 게이트(AcceptPlayerMeleeComboClick L1999~ / CanAcceptBufferedFollowupFor L2098~ /
//   ShouldRejectMeleeAttack PlayerCombat L1920~)는 private라 포트(원본 File:Line 주석) — 로직 1:1.
//
// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod ProbeClips618.Run -logFile C:\Unity\code\TestOutput\probe618.log
public static class ProbeClips618
{
    // ─────────────────────────── 프로브 A 공통 ───────────────────────────
    struct ClipSpec { public string path; public string label; public string kind; }   // kind: roll/spear/sword/ref

    static readonly ClipSpec[] Clips =
    {
        new ClipSpec { path="Assets/VARCOCombatClips/forward_roll09_57e0b6c0.fbx",  label="forward_roll09(앴구름)", kind="roll" },
        new ClipSpec { path="Assets/VARCOCombatClips/backward_roll04_7ab6ff04.fbx", label="backward_roll04(뒤구름)", kind="roll" },
        new ClipSpec { path="Assets/VARCOCombatClips/left_roll02_ac8e7f6c.fbx",     label="left_roll02(좌구름)",     kind="roll" },
        new ClipSpec { path="Assets/VARCOCombatClips/right_roll_e968ae4c.fbx",      label="right_roll(우구름)",      kind="roll" },
        new ClipSpec { path="Assets/VARCOCombatClips/stab12_17ded7dc.fbx",          label="stab12(창4타 예정)",      kind="spear" },
        new ClipSpec { path="Assets/VARCOCombatClips/spear_attack10_b701ba25.fbx",  label="spear_attack10(창5타 예정)", kind="spear" },
        new ClipSpec { path="Assets/VARCOCombatClips/sword_slash_91acd9c3.fbx",          label="sword_slash(검3타)",       kind="sword" },
        new ClipSpec { path="Assets/VARCOCombatClips/spin_sword_attack08_74dbaba3.fbx",  label="spin_sword_attack08(검4타)", kind="sword" },
        new ClipSpec { path="Assets/VARCOCombatClips/rising_sword_slash_60b9adfe.fbx",   label="rising_sword_slash(검5타)",  kind="sword" },
        new ClipSpec { path="Assets/Animations/MeshyUser/Weapon_Combo_2.fbx",       label="Weapon_Combo_2(공유 1~2타 보조)", kind="ref" },
    };

    const float BinSeconds = 0.05f;
    const float ThresholdRatio = 0.03f;   // 활성 임계 — 최대 빈 에너지의 3%(617 선례)
    const float BurstMergeGap = 0.10f;    // 버스트 병합 간격(초)
    const float BurstMinDuration = 0.15f; // 스윙 버스트 최소 길이(초)

    // 절단 상수 대조(HumanoidClipDriver L293~295)
    const float Stage3ImpactNT = 0.710f, Stage4ImpactNT = 0.284f, Stage5ImpactNT = 0.380f;

    public static void Run()
    {
        Debug.Log("[Probe618] ═══════ 프로브 A — 클립 실측 시작 (읽기 전용) ═══════");

        // 시뮬에 필요한 실측 길이 저장
        float len3 = -1f, len4 = -1f, len5 = -1f, lenCombo = -1f;

        foreach (var spec in Clips)
        {
            if (!File.Exists(spec.path))
            {
                Debug.LogError($"[Probe618] FBX 미존재: {spec.path}");
                continue;
            }

            var importer = AssetImporter.GetAtPath(spec.path) as ModelImporter;
            int firstFrame = -1, lastFrame = -1;
            if (importer != null && importer.clipAnimations != null && importer.clipAnimations.Length > 0)
            {
                firstFrame = (int)importer.clipAnimations[0].firstFrame;
                lastFrame = (int)importer.clipAnimations[0].lastFrame;
            }

            AnimationClip clip = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(spec.path))
                if (asset is AnimationClip c && !c.name.StartsWith("__preview__")) { clip = c; break; }
            if (clip == null) { Debug.LogError($"[Probe618] 클립 없음: {spec.path}"); continue; }

            var m = Measure(clip);
            float fps = (lastFrame > firstFrame && m.length > 0.01f) ? (lastFrame - firstFrame) / m.length : -1f;

            var sb = new StringBuilder();
            sb.AppendLine($"[Probe618] ── {spec.label} file={Path.GetFileName(spec.path)} clip='{clip.name}'");
            sb.AppendLine($"  절단창: firstFrame={firstFrame} lastFrame={lastFrame}"
                + (fps > 0 ? $" (유추 fps={fps:F2} → 창 {firstFrame / fps:F2}~{lastFrame / fps:F2}s)" : " (미절단 — Take 전체)"));
            sb.AppendLine($"  절단 후 길이: {m.length:F2}s  bindings={m.bindings}(rot={m.rotBindings},pos={m.posBindings})");
            sb.AppendLine($"  all(0.05s)=[{m.ProfileAll}]");
            sb.AppendLine($"  rot(0.05s)=[{m.ProfileRot}]");

            // 활성 창(전체 에너지 3% 임계 연속 구간 — 617 산식 동형)
            var bursts = FindBursts(m.allEnergy, m.length);
            if (bursts.Count > 0)
            {
                float w0 = bursts[0].t0, w1 = bursts[bursts.Count - 1].t1;
                sb.AppendLine($"  실제 동작 창(스윙 버스트 {bursts.Count}건): 전체 [t0={w0:F2}s, t1={w1:F2}s] ({w1 - w0:F2}s)");
                for (int i = 0; i < bursts.Count; i++)
                {
                    var b = bursts[i];
                    sb.AppendLine($"    스윙{i + 1}: [{b.t0:F2}~{b.t1:F2}s] 정점={b.apex:F2}s (로컬 NT={b.apex / Mathf.Max(0.01f, m.length):F3})");
                }
                // 절단 창 대비 동작 위치 — 롤 전용 판정
                if (spec.kind == "roll" && fps > 0)
                {
                    float deadHead = w0, deadTail = m.length - w1;
                    sb.AppendLine($"  절단창 내 무동작 전주={deadHead:F2}s / 후주={deadTail:F2}s"
                        + $" — 원본 클립 시각으로 환산 시 동작 창=[{firstFrame / fps + w0:F2}~{firstFrame / fps + w1:F2}s]"
                        + $" (절단 원본 프레임 {firstFrame}~{lastFrame})");
                }
            }
            else
            {
                sb.AppendLine("  실제 동작 창: 검출 불가(에너지 프로파일 전멸 — 절단창이 무동작 구간일 가능성)");
            }

            // 종료 근거행
            if (spec.kind == "sword")
            {
                float apex = bursts.Count > 0 ? bursts[bursts.Count - 1].apex : -1f;   // 주 스윙 정점=마지막 버스트 정점
                float apexNT = apex > 0 ? apex / Mathf.Max(0.01f, m.length) : -1f;
                float expect = spec.path.Contains("sword_slash") ? Stage3ImpactNT : spec.path.Contains("spin_sword") ? Stage4ImpactNT : Stage5ImpactNT;
                sb.AppendLine($"  [SWORD] 절단 후 길이={m.length:F2}s 주정점={apex:F2}s 창로컬 NT={apexNT:F3} vs 코드 상수={expect:F3} (Δ={(apexNT - expect):F3})");
                if (spec.path.Contains("sword_slash")) len3 = m.length;
                else if (spec.path.Contains("spin_sword")) len4 = m.length;
                else len5 = m.length;
            }
            else if (spec.kind == "spear")
            {
                sb.AppendLine($"  [SPEAR] 원본 길이={m.length:F2}s 스윙(스탭) 개수={bursts.Count} 정점 목록=[{(bursts.Count > 0 ? string.Join(", ", System.Linq.Enumerable.Select(bursts, b => b.apex.ToString("F2") + "s")) : "없음")}]");
            }
            else if (spec.kind == "ref")
            {
                lenCombo = m.length;
                sb.AppendLine($"  [REF] WeaponCombo 공유 스테이트 모션 원본 길이={m.length:F2}s (Player_AC m_Speed=4 → 상태 normT 1.0 도달 {m.length / 4f:F3}s)");
            }

            Debug.Log(sb.ToString());
            Debug.Log($"[Probe618-SUMMARY] kind={spec.kind} file={Path.GetFileName(spec.path)} len={m.length:F3} firstFrame={firstFrame} lastFrame={lastFrame} bursts={bursts.Count}"
                + (bursts.Count > 0 ? $" t0={bursts[0].t0:F2} t1={bursts[bursts.Count - 1].t1:F2} apex={bursts[bursts.Count - 1].apex:F2}" : ""));
        }

        Debug.Log("[Probe618] ═══════ 프로브 B — MeleeComboStateMachine 체인 수학 시뮬 시작 ═══════");
        SimComboB(len3, len4, len5, lenCombo);

        Debug.Log("[Probe618] PROBE618-DONE");
        EditorApplication.Exit(0);
    }

    // ─────────────────────────── 프로브 A 측정 ───────────────────────────
    struct Measurement { public float length; public int bindings, rotBindings, posBindings; public float[] allEnergy, rotEnergy; public string ProfileAll, ProfileRot; }

    static Measurement Measure(AnimationClip clip)
    {
        float len = clip.length;
        int bins = Mathf.Max(1, Mathf.CeilToInt(len / BinSeconds));
        var m = new Measurement { length = len, allEnergy = new float[bins], rotEnergy = new float[bins] };
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            if (curve == null || curve.keys.Length < 2) continue;
            bool isRot = binding.propertyName.StartsWith("m_LocalRotation") || binding.propertyName.StartsWith("RootQ");
            bool isPos = binding.propertyName.StartsWith("m_LocalPosition") || binding.propertyName.StartsWith("RootT");
            m.bindings++; if (isRot) m.rotBindings++; if (isPos) m.posBindings++;
            var keys = curve.keys;
            float prev = keys[0].value;
            for (int i = 1; i < keys.Length; i++)
            {
                float d = Mathf.Abs(keys[i].value - prev);
                prev = keys[i].value;
                int b = Mathf.Clamp((int)(keys[i].time / BinSeconds), 0, bins - 1);
                m.allEnergy[b] += d;
                if (isRot) m.rotEnergy[b] += d;
            }
        }
        m.ProfileAll = RenderProfile(m.allEnergy);
        m.ProfileRot = RenderProfile(m.rotEnergy);
        return m;
    }

    static string RenderProfile(float[] e)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < e.Length; i++) sb.Append(e[i].ToString("F2")).Append(',');
        return sb.ToString();
    }

    struct Burst { public float t0, t1, apex; }

    static System.Collections.Generic.List<Burst> FindBursts(float[] energy, float len)
    {
        var bursts = new System.Collections.Generic.List<Burst>();
        float max = 0f; int arg = 0;
        for (int i = 0; i < energy.Length; i++) { if (energy[i] > max) { max = energy[i]; arg = i; } }
        if (max <= 0f) return bursts;
        float threshold = max * ThresholdRatio;
        int i0 = -1, last = -1, apex = 0;
        for (int i = 0; i < energy.Length; i++)
        {
            if (energy[i] >= threshold)
            {
                if (i0 >= 0 && (i - last) * BinSeconds > BurstMergeGap)
                { AddBurst(bursts, i0, last, apex, len); i0 = -1; }
                if (i0 < 0) { i0 = i; apex = i; }
                last = i;
                if (energy[i] > energy[apex]) apex = i;
            }
        }
        if (i0 >= 0) AddBurst(bursts, i0, last, apex, len);
        return bursts;
    }

    static void AddBurst(System.Collections.Generic.List<Burst> bursts, int b0, int b1, int apex, float len)
    {
        float t0 = b0 * BinSeconds, t1 = Mathf.Min((b1 + 1) * BinSeconds, len);
        if (t1 - t0 < BurstMinDuration) return;   // 노이즈성 미세 버스트 제외
        bursts.Add(new Burst { t0 = t0, t1 = t1, apex = (apex + 0.5f) * BinSeconds });
    }

    // ─────────────────────────── 프로브 B — 체인 수학 시뮬 ───────────────────────────
    // 게이트 포트 출처(읽기 전용 포트 — 원본 무수정):
    //  · MeleeComboStateMachine 자체는 실제 클래스(ProjectName.Systems)를 직접 사용 — 수학 무포트.
    //  · ShouldRejectMeleeAttack(PlayerCombat.cs L1920~1925) 포트.
    //  · CanAcceptBufferedFollowupFor(HumanoidClipDriver.cs L2098~2107) 포트.
    //  · CanAcceptBufferedMeleeFollowup(L424~446)·CanRestartExpiredMeleeCombo(L448~450) 포트.
    //  · AcceptPlayerMeleeComboClick 수용/만료/신규 분기(L1999~2087) 절차 포트.
    //  · MonitorMeleeComboSegmentFor 지연 스위칭·홀드·종료(L2189~2257) 절차 포트.
    // 재생 모델: WeaponCombo 스테이트 m_Speed=4(Player_AC YAML 실측), Stage3/4/5 m_Speed=1.
    static void SimComboB(float len3, float len4, float len5, float lenCombo)
    {
        const float ClickWindow = 0.85f;   // MeleeComboClickWindow(HumanoidClipDriver L193)
        const int Chain = 5;               // WeaponMeleeChainTable Sword=5(L235)
        const float AttackSpeedSword = 1.0f; // WeaponData.Sword(WeaponData.cs L28)
        const float Dt = 1f / 240f;
        const float Horizon = 20f;
        const float DispatchDelay = 1f / 60f;   // 드라이버 Update 디스패치 지연(1프레임 가정)

        if (lenCombo <= 0.01f) lenCombo = 4.53f;   // 미실측 폴백 — L211 주석 근거
        if (len3 <= 0.01f) len3 = 1.60f;
        if (len4 <= 0.01f) len4 = 4.70f;
        if (len5 <= 0.01f) len5 = 2.65f;

        var stateName = new[] { "WeaponCombo", "WeaponCombo", "WeaponComboStage3", "WeaponComboStage4", "WeaponComboStage5" };
        var stateLen = new[] { lenCombo, lenCombo, len3, len4, len5 };
        var stateSpeed = new[] { 4f, 4f, 1f, 1f, 1f };
        var segWinEnd = new[] { 0.5f, 1f, 1f, 1f, 1f };   // 세그먼트 창 끝(스테이트 로컬, L281~285)

        Debug.Log($"[Probe618-B] 가정: chain={Chain} clickWindow={ClickWindow}s swordAttackSpeed={AttackSpeedSword}s " +
                  $"stateLen=[{stateLen[0]:F2},{stateLen[1]:F2},{stateLen[2]:F2},{stateLen[3]:F2},{stateLen[4]:F2}] " +
                  $"stateSpeed=[{stateSpeed[0]:F0},{stateSpeed[1]:F0},{stateSpeed[2]:F0},{stateSpeed[3]:F0},{stateSpeed[4]:F0}] dt={Dt}s");

        var rhythms = new (string name, float[] clicks)[]
        {
            ("빠른연타 0.3s",   new[] { 0f, 0.3f, 0.6f, 0.9f, 1.2f }),
            ("느린연타 0.8s",   new[] { 0f, 0.8f, 1.6f, 2.4f, 3.2f }),
            ("불규칙 0.2/1.5/0.3/0.3", new[] { 0f, 0.2f, 1.7f, 2.0f, 2.3f }),
        };

        foreach (var rhythm in rhythms)
            RunOneSim(rhythm.name, rhythm.clicks, stateName, stateLen, stateSpeed, segWinEnd, ClickWindow, Chain, AttackSpeedSword, Dt, Horizon, DispatchDelay);

        // 지정 문답 — 세그먼트 4 재생 중 5번째 클릭 수용 스윕: 클릭1~4=0.3s 연타 후 5클릭 지연 D 변조
        Debug.Log("[Probe618-B] ── 세그먼트4 재생 중 5번째 클릭 스윕 (클릭1~4=0.3s 연타, 5클릭 지연 D)");
        foreach (float d in new[] { 0.3f, 0.6f, 0.84f, 0.9f, 1.5f, 3.0f, 6.5f })
        {
            var clicks = new[] { 0f, 0.3f, 0.6f, 0.9f, 0.9f + d };
            RunOneSim($"스윕 D={d:F2}s", clicks, stateName, stateLen, stateSpeed, segWinEnd, ClickWindow, Chain, AttackSpeedSword, Dt, Horizon, DispatchDelay);
        }
    }

    static void RunOneSim(string name, float[] clicks, string[] stateName, float[] stateLen, float[] stateSpeed,
        float[] segWinEnd, float clickWindow, int chain, float attackSpeed, float dt, float horizon, float dispatchDelay)
    {
        // 상태
        var machine = new MeleeComboStateMachine(chain);   // 실제 프로덕션 클래스
        float pcLastAttack = -10f;         // PlayerCombat._lastAttackTime(L50/1828)
        long pcSeq = 0;                    // PlayerCombat._acceptedAttackSequence(L292)
        int stage = 0;                     // driver._comboStage
        int playingSeg = 0;                // driver._comboPlayingSegment
        int machineAccepted = 0;
        bool expiredRestartAvailable = false;   // driver._expiredComboRestartAvailable(L346/2285)
        var queue = new System.Collections.Generic.List<float>();   // PC 수용 후 미디스패치 클릭(=unconsumed/_pendingAcceptedAttackInputs)
        float stateT0 = 0f;                // 현재 스테이트 진입 시각
        float normT = 0f;                  // 현재 스테이트 로컬 normT
        bool pinned = false;               // Hold 창 끝 프리즈 중
        bool finished = false;
        string exitReason = null; float exitTime = -1f; bool exitExpired = false;
        int maxPlayingSeg = 0; bool seg5Played = false;
        var trace = new StringBuilder();

        void EnterState(int seg, float now)
        {
            playingSeg = seg;
            maxPlayingSeg = Mathf.Max(maxPlayingSeg, seg);
            stateT0 = now; normT = 0f; pinned = false;
            if (seg == 5) seg5Played = true;
        }

        void ResetCombo(string reason, bool allowExpiredRestart, float now)
        {
            stage = 0; playingSeg = 0; machineAccepted = 0;
            expiredRestartAvailable = allowExpiredRestart;   // ResetInterruptedCombo L2285
            machine.Reset();                                  // L2288
            trace.Append($"[t={now:F2}] RESET({reason}) ");
        }

        void AcceptClick(float clickT, float nowSim)
        {
            if (stage == 0)   // L2007~2026 — 신규 시퀀스(오프너)
            {
                machine.Start(clickT);   // 머신 수학은 클릭 시각 기준(L2006 now=LastAttackTime)
                machineAccepted = 1; stage = 1;
                EnterState(1, nowSim);   // 재생 진입은 디스패치 시각 기준
                trace.Append($"[t={nowSim:F2}] START(click@{clickT:F2}) ");
                return;
            }
            bool capacity = machineAccepted < chain;   // HasComboFollowupCapacityFor(accepted,0,chain) L2029/L2116 port
            bool window = machine.CanAcceptFollowup(clickT, clickWindow);   // L2030 — now=클릭 시각(LastAttackTime L2006)
            if (capacity && window)
            {
                machine.TryAcceptFollowup(clickT, clickWindow);
                machineAccepted = machine.AcceptedClicks;
                stage = machineAccepted;
                if (string.Equals(stateName[machineAccepted - 1], stateName[playingSeg - 1]))
                {
                    playingSeg = machineAccepted;   // 동일 스테이트 즉시 진전(L2044~2048) — Play 없음
                    maxPlayingSeg = Mathf.Max(maxPlayingSeg, playingSeg);
                    trace.Append($"[t={nowSim:F2}] ACCEPT#{machineAccepted}(동일스테이트 진전) ");
                }
                else trace.Append($"[t={nowSim:F2}] ACCEPT#{machineAccepted}(큐 적재) ");
            }
            else if (machine.IsFollowupWindowExpired(clickT, clickWindow))   // L2060 — 만료 해소 분기
            {
                ResetCombo("만료-재시작", true, nowSim);
                AcceptClick(clickT, nowSim);   // L2081 재귀 — 동일 클릭이 새 시퀀스 오프너로
            }
            else trace.Append($"[t={nowSim:F2}] DROP(용량/창 불발) ");
        }

        for (float t = 0f; t <= horizon && !finished; t += dt)
        {
            // 1) 플레이어 클릭 — PlayerCombat.TryAttack 분류(L1786~1829 포트)
            foreach (float ct in clicks)
            {
                if (Mathf.Abs(ct - t) > dt * 0.5f || queue.Contains(ct)) continue;
                bool canAttack = t - pcLastAttack >= attackSpeed;   // CanAttack L285 port(증폭 계수 1 가정)
                bool comboActive = stage >= 1 && stage <= 5;        // IsPlayerMeleeComboActive L407 port
                long pendingClicks = queue.Count;                   // L430~431 port(unconsumed=미디스패치 큐)
                bool comboFollowup;
                if (stage >= 1)
                {
                    bool windowOpen = machine.CanAcceptFollowup((float)t, clickWindow);   // L434 — Time.time 기준
                    comboFollowup = CanAcceptBufferedFollowupPort(true, machine.AcceptedClicks, pendingClicks, windowOpen, chain);   // L435~436
                }
                else
                {
                    bool openerInWindow = pendingClicks > 0 && t - pcLastAttack < clickWindow;   // L441~442
                    comboFollowup = CanAcceptBufferedFollowupPort(true, 0, pendingClicks, openerInWindow, chain);
                }
                bool expiredRestart = (stage >= 1 && machine.IsFollowupWindowExpired((float)t, clickWindow)) || expiredRestartAvailable;   // L448~450 port
                bool rejected = (comboActive && !comboFollowup && !expiredRestart)
                             || (!canAttack && !comboFollowup && !expiredRestart);   // ShouldRejectMeleeAttack L1920~1925 port
                if (rejected)
                {
                    trace.Append($"[t={t:F2}] 클릭{ct:F2}s PC거절(cooldown={canAttack} followup={comboFollowup} expiredRestart={expiredRestart}) ");
                }
                else
                {
                    pcSeq++; pcLastAttack = (float)t; queue.Add(ct);   // L1828~1829
                    trace.Append($"[t={t:F2}] 클릭{ct:F2}s PC수용 ");
                }
            }

            // 2) 드라이버 디스패치 — 1프레임 지연 후 소비
            for (int qi = queue.Count - 1; qi >= 0; qi--)
            {
                if (queue[qi] + dispatchDelay <= t)
                {
                    float clickT = queue[qi];
                    queue.RemoveAt(qi);
                    AcceptClick(clickT, t);   // 머신 수학=클릭 시각, 재생 진입=디스패치 시각
                }
            }

            // 3) 세그먼트 모니터 — MonitorMeleeComboSegmentFor(L2189~2257) 포트
            if (stage >= 1 && playingSeg >= 1)
            {
                float normNow = pinned ? normT : (t - stateT0) * stateSpeed[playingSeg - 1] / stateLen[playingSeg - 1];
                normT = normNow;
                int pending = machineAccepted - playingSeg;   // pendingFollowupStages L2205
                if (pending > 0 && normT >= segWinEnd[playingSeg - 1])   // ③ 지연 스위칭 L2225
                {
                    int next = playingSeg + 1;
                    bool sameState = stateName[next - 1] == stateName[playingSeg - 1];
                    trace.Append($"[t={t:F2}] SWITCH {playingSeg}->{next}({(sameState ? "동일스테이트" : stateName[next - 1] + " 진입")}) ");
                    if (sameState) { playingSeg = next; maxPlayingSeg = Mathf.Max(maxPlayingSeg, next); }
                    else EnterState(next, t);
                }
                else
                {
                    var decision = machine.EvaluateFor(t, normT, clickWindow, segWinEnd[playingSeg - 1], pending);   // ④⑤ L2242
                    if (decision == MeleeComboStateMachine.Decision.Hold) { pinned = true; normT = segWinEnd[playingSeg - 1]; }
                    else pinned = false;
                    if (decision == MeleeComboStateMachine.Decision.Exit)
                    {
                        exitExpired = machine.DidExitBecauseFollowupWindowExpired;
                        exitReason = exitExpired ? "만료-Exit" : "완료-Exit";
                        exitTime = t; finished = true;
                        trace.Append($"[t={t:F2}] {exitReason} ");
                    }
                }
            }
        }
        if (!finished && stage >= 1) { exitReason = "시간 초과(미종료)"; exitTime = horizon; }
        else if (!finished) { exitReason = "시퀀스 비활성"; exitTime = horizon; }

        Debug.Log($"[Probe618-B] 리듬「{name}」 결과: PC수용={pcSeq}/5  기계수용={machineAccepted}/{chain}  최고도달세그먼트={maxPlayingSeg}  세그5스테이트재생={(seg5Played ? "YES" : "NO")}" +
                  $"\n  종료: {exitReason} @t={exitTime:F2}s (expired={exitExpired})  큐잔여={queue.Count}" +
                  $"\n  trace: {trace}");
        Debug.Log($"[Probe618-B-SUMMARY] rhythm=\"{name}\" pcAccepted={pcSeq} machineAccepted={machineAccepted} maxSegment={maxPlayingSeg} seg5Played={(seg5Played ? 1 : 0)} exit=\"{exitReason}\" exitT={exitTime:F2}");
    }

    /// <summary>CanAcceptBufferedFollowupFor(HumanoidClipDriver L2098~2107) 1:1 포트 — 시뮬 전용(원본 무수정).</summary>
    static bool CanAcceptBufferedFollowupPort(bool animatorReady, int activeClicks, long pendingClicks, bool followupWindowOpen, int maxClicks)
    {
        if (!animatorReady || !followupWindowOpen || (activeClicks <= 0 && pendingClicks <= 0)) return false;
        int cap = Mathf.Max(1, maxClicks);
        int pending = pendingClicks <= 0 ? 0 : pendingClicks >= cap ? cap : (int)pendingClicks;
        int reservedTotal = Mathf.Clamp(activeClicks, 0, cap) + pending;
        return reservedTotal < cap;
    }
}
