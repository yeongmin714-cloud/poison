// [272차 Phase B] 장비(투구/갑옷/검) 부착 오프셋 mm 실측 에디터 프로브 — 측정만·수리 금지.
// 골격: Assets/Editor/Probe270SwordGrip.cs 준용([InitializeOnLoad]+Entry+Tick 스테이지 머신).
// 지시서: docs/272_ROUND_SPEC.md Phase B —
//  ① 플레이어 스폰(Test_10, 600프레임 — 260/270 선례) → wood_helmet/wood_armor/wood_sword 장착(268차 계약 슬롯:
//     Helmet/Armor=EquipmentManager.EquipItem 경로(Probe260 선례), Sword=WeaponEquipManager.Equip 경로(Probe270 선례))
//     → 300프레임 유예(애니/AVAS 정착) → 측정:
//     1. 각 장비 중심(world bounds) vs 플레이어 캐릭터 전방/우측/상방 축 성분별 오프셋(mm 정밀 로그)
//     2. 부착 부모 본/트랜스폼 이름 + local pos/rot 덤프(ArmorVisualAttachSystem 정렬 로그 형식 준용 — slot=/bone=/offset=/|offset|=m 토큰)
//     3. 플레이어 전방축 화살표 마커 포함 캡처 1건(Probe272_gear.png, 512×512)
//     4. 결과 텍스트 C:/Unity/code/Probe272_result.txt
//  ② 게임 코드 수정/수리 0건 — 부착 visual은 읽기 전용 관측(AVAS [272차 D] public getter GetAttachedVisualRoots 사용).
// 캡처: C:/Unity/code/TestOutput/Probe272_gear.png (임시 카메라 + 임시 화살표 마커 — 캡처 직후 즉시 파괴)
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Systems;
using ProjectName.UI.Toolkit;

[InitializeOnLoad]
public static class Probe272GearFit
{
    const string StageKey = "Probe272.Stage";
    const string ScenePath = "Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity";
    const string ResultPath = "C:/Unity/code/Probe272_result.txt";
    const string OutDir = "C:/Unity/code/TestOutput";
    const string CapturePath = OutDir + "/Probe272_gear.png";
    const string Marker = "[272차][GearFit]";
    const int SpawnFrame = 600;   // [272차] 스폰 완료 대기(260/270 선례 600프레임)
    const int GraceFrames = 300;  // [272차] 장착 후 유예(지시서 Phase B 명시 300프레임)
    // [272차] 268차 계약 슬롯 대상 id — wood 우선, 모델 부재 시 티어 폴백(Probe260/270 후보 리스트 선례)
    static readonly string[] HelmetIds = { "wood_helmet", "steel_helmet", "stone_helmet", "crystal_helmet" };
    static readonly string[] ArmorIds = { "wood_armor", "steel_armor", "stone_armor", "crystal_armor" };
    static readonly string[] SwordCandidates = { "wood_sword", "steel_sword", "stone_sword", "crystal_sword" };

    static int _equipFrame = -1;
    static readonly List<string> _attachLogs = new List<string>();
    static bool _logHooked;

    static Probe272GearFit()
    {
        EditorApplication.update += Tick;
    }

    public static void Entry()
    {
        SessionState.SetString(StageKey, "boot");
        Debug.Log("[Probe272] Entry — 스테이지=boot");
    }

    static void Tick()
    {
        string stage = SessionState.GetString(StageKey, "");
        if (stage == "boot")
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
            SessionState.SetString(StageKey, "equipwait");
            Debug.Log("[Probe272] 씬 오픈 + 플레이 진입 요청");
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!EditorApplication.isPlaying) return;
        HookLog();
        if (stage == "equipwait")
        {
            if (Time.frameCount < SpawnFrame) return;
            SessionState.SetString(StageKey, "grace");
            _equipFrame = Time.frameCount;
            string log;
            try { log = EquipGear(); }
            catch (System.Exception e) { log = Marker + " 장착시도 예외 " + e; }
            Debug.Log(Marker + " 장착시도 완료\n" + log);
            return;
        }
        if (stage != "grace" || _equipFrame < 0 || Time.frameCount < _equipFrame + GraceFrames) return;

        EditorApplication.update -= Tick;
        string report;
        try { report = BuildReport(); }
        catch (System.Exception e) { report = "=== 관측 예외 ===\n" + e; }
        try { CaptureEvidence(); } catch (System.Exception e) { Debug.Log(Marker + " 캡처 예외(무해) " + e); }
        try { File.WriteAllText(ResultPath, report); } catch (System.Exception e) { Debug.Log(Marker + " 결과기록 예외 " + e); }
        Debug.Log("[Probe272] 관측 완료\n" + report);
        EditorApplication.Exit(0);
    }

    /// <summary>[272차] 부착 관련 런타임 로그 실시간 수집 — AVAS 정렬/피팅 로그를 결과 파일에 첨부용(Probe270 HookLog 선례).</summary>
    static void HookLog()
    {
        if (_logHooked) return;
        _logHooked = true;
        Application.logMessageReceived += (condition, stack, type) =>
        {
            if (string.IsNullOrEmpty(condition)) return;
            if (condition.Contains("[ArmorVisual]") || condition.Contains("[ArmorAlign]")
                || condition.Contains("[AVAS]") || condition.Contains("[Weapon]"))
                _attachLogs.Add($"f{Time.frameCount} {condition}");
        };
    }

    /// <summary>[272차] wood_helmet/wood_armor/wood_sword 장착(268차 계약 슬롯) — Helmet/Armor=EquipmentManager(Probe260
    ///  TryEquipMissing 경로: AddItem→EquipItem, 기장착 시도 생략), Sword=WeaponEquipManager(Probe270 EquipSword 경로:
    ///  WeaponItemResolver.TryResolve→Equip(equipId, player, type), 기장착 무관 재장착 — Test_10 기본 무기(spear) 교체).</summary>
    static string EquipGear()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{Marker} 장착시도 시점 frameCount={Time.frameCount}");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) { sb.AppendLine(Marker + " 장착시도 MISSING 플레이어 부재(Tag Player)"); return sb.ToString(); }

        var em = EquipmentManager.Instance;
        var inv = PlayerInventory.Instance;
        sb.AppendLine($"{Marker} 사전상태 EM helmet={SlotStr(em?.GetEquippedItemId(EquipmentManager.EquipmentSlot.Helmet))}"
            + $" armor={SlotStr(em?.GetEquippedItemId(EquipmentManager.EquipmentSlot.Armor))}"
            + $" weapon={SlotStr(em?.GetEquippedItemId(EquipmentManager.EquipmentSlot.Weapon))}"
            + $" WEM id={WeaponEquipManager.CurrentId} type={WeaponEquipManager.CurrentType} isEquipped={WeaponEquipManager.IsEquipped}");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Helmet, HelmetIds, "투구");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Armor, ArmorIds, "갑옷");
        EquipSword(sb, player.transform);
        sb.AppendLine($"{Marker} 사후상태 EM helmet={SlotStr(em?.GetEquippedItemId(EquipmentManager.EquipmentSlot.Helmet))}"
            + $" armor={SlotStr(em?.GetEquippedItemId(EquipmentManager.EquipmentSlot.Armor))}"
            + $" WEM id={WeaponEquipManager.CurrentId} type={WeaponEquipManager.CurrentType} isEquipped={WeaponEquipManager.IsEquipped}");
        return sb.ToString();
    }

    static string SlotStr(string id) => string.IsNullOrEmpty(id) ? "<빈슬롯>" : id;

    /// <summary>[272차] Helmet/Armor 장착 1건 — Probe260 TryEquipOne 구조 복제(관측 목적 프로그램 장착, GLB 존재 id 우선).</summary>
    static void TryEquipOne(StringBuilder sb, EquipmentManager em, PlayerInventory inv,
                            EquipmentManager.EquipmentSlot slot, string[] ids, string label)
    {
        try
        {
            string cur = em != null ? em.GetEquippedItemId(slot) : null;
            if (!string.IsNullOrEmpty(cur)) { sb.AppendLine($"{Marker} 장착시도 slot={slot} 기장착={cur} → 시도 생략"); return; }
            if (em == null) { sb.AppendLine($"{Marker} slot={slot} MISSING EquipmentManager.Instance 부재"); return; }
            if (inv == null) { sb.AppendLine($"{Marker} slot={slot} MISSING PlayerInventory.Instance 부재"); return; }
            // [272차] GLB가 존재하는 id 우선(AVAS 비주얼 부착 가능성 확보) — 경로 규칙: Models/UserProvided/{itemId}
            string pick = null; bool glb = false;
            foreach (var id in ids)
            {
                if (Resources.Load<GameObject>($"Models/UserProvided/{id}") != null) { pick = id; glb = true; break; }
            }
            if (pick == null) { pick = ids[0]; glb = false; }
            sb.AppendLine($"{Marker} 장착시도 slot={slot} id={pick} glb={(glb ? "OK" : "부재(폴백)")}");
            var data = new PlayerInventory.ItemData { id = pick, displayName = label, category = PlayerInventory.ItemCategory.Armor, maxStack = 99 };
            bool added = inv.AddItem(data, 1);
            sb.AppendLine($"{Marker} AddItem({pick}) = {added}");
            PlayerInventory.ItemSlot islot = null;
            foreach (var s in inv.GetAllSlots())
            {
                if (s != null && s.item != null && s.item.id == pick) { islot = s; break; }
            }
            if (islot == null) { sb.AppendLine($"{Marker} slot={slot} MISSING 인벤 슬롯 미발견(AddItem={added})"); return; }
            bool ok = em.EquipItem(islot, slot);
            sb.AppendLine($"{Marker} EquipItem({slot},{pick}) = {ok} 재조회={SlotStr(em.GetEquippedItemId(slot))}");
        }
        catch (System.Exception e)
        {
            sb.AppendLine($"{Marker} slot={slot} MISSING 장착시도 예외 {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>[272차] wood_sword 장착 — Probe270 EquipSword 경로 준용(WeaponItemResolver.TryResolve → WEM.Equip,
    ///  wood 우선 티어 폴백. WEM.Equip은 기존 무기 선 제거 후 재부착 — spear 기본장착 교체 무해).</summary>
    static void EquipSword(StringBuilder sb, Transform player)
    {
        foreach (var itemId in SwordCandidates)
        {
            if (!WeaponItemResolver.TryResolve(itemId, out var equipId, out var type))
            {
                sb.AppendLine($"{Marker} TryResolve 실패: {itemId}");
                continue;
            }
            sb.AppendLine($"{Marker} 장착시도 slot=Weapon id={itemId} → equipId={equipId} type={type}");
            try
            {
                WeaponEquipManager.Equip(equipId, player, type);
                sb.AppendLine($"{Marker} WEM Equip 완료 — CurrentId={WeaponEquipManager.CurrentId} type={WeaponEquipManager.CurrentType} isEquipped={WeaponEquipManager.IsEquipped}");
                if (WeaponEquipManager.IsEquipped) return;
            }
            catch (System.Exception e)
            {
                sb.AppendLine($"{Marker} slot=Weapon MISSING WEM 장착 예외 {e.GetType().Name}: {e.Message}");
            }
            sb.AppendLine($"{Marker} 장착 실패(모델 부재 등): {itemId} — 다음 후보 폴백");
        }
    }

    // ===== [272차] 측정 본체 — 슬롯 상태 + 장비 world bounds 중심의 플레이어 축 성분 오프셋(mm) + 부착 덤프 =====
    static string BuildReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== [272차 Phase B] 장비 부착 오프셋 실측 — {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} frameCount={Time.frameCount} ===");

        var player = GameObject.FindGameObjectWithTag("Player");
        sb.AppendLine($"① 플레이어 오브젝트 = {(player == null ? "<부재>" : player.name)}");
        if (player == null) { sb.AppendLine(Marker + " 측정 MISSING 플레이어 부재(Tag Player)"); DumpAttachLogs(sb); return sb.ToString(); }
        var root = player.transform;

        // [272차] 측정 기준 프레임 — 플레이어 루트(Tag Player Transform)의 위치/축. 오프셋=장비 world bounds 중심−루트 pos를
        //   루트의 forward/right/up에 내적해 mm 성분으로 기록(지시서 Phase B ①항).
        Vector3 fwd = root.forward, rgt = root.right, upv = root.up;
        sb.AppendLine($"{Marker} 플레이어루트 name={root.name} pos=({root.position.x:F3},{root.position.y:F3},{root.position.z:F3})"
            + $" rotEuler=({root.rotation.eulerAngles.x:F1},{root.rotation.eulerAngles.y:F1},{root.rotation.eulerAngles.z:F1})"
            + $" fwd=({fwd.x:F3},{fwd.y:F3},{fwd.z:F3}) right=({rgt.x:F3},{rgt.y:F3},{rgt.z:F3}) up=({upv.x:F3},{upv.y:F3},{upv.z:F3})"
            + $" lossyScale=({root.lossyScale.x:F3},{root.lossyScale.y:F3},{root.lossyScale.z:F3})");

        var em = EquipmentManager.Instance;
        if (em != null)
        {
            foreach (EquipmentManager.EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentManager.EquipmentSlot)))
                sb.AppendLine($"{Marker} EM[{slot}] = {SlotStr(em.GetEquippedItemId(slot))}");
        }
        else sb.AppendLine($"{Marker} EM 상태 MISSING EquipmentManager 부재");
        sb.AppendLine($"{Marker} WEM CurrentId={WeaponEquipManager.CurrentId} CurrentType={WeaponEquipManager.CurrentType} IsEquipped={WeaponEquipManager.IsEquipped} CurrentVisual={(WeaponEquipManager.CurrentVisual != null ? WeaponEquipManager.CurrentVisual.name : "<null>")}");

        // [272차] 대상 비주얼 수집 — 1순위: AVAS [272차 D] public getter(부착 비주얼 루트의 원천 소스), 폴백: 플레이어 하위 이름 재귀 검색
        //   (Probe260 FindAllVisualsByName 선례). Weapon은 WEM CurrentVisual(WEM 소유 — AVAS 스킵 규약).
        var targets = CollectGearVisuals(root);
        sb.AppendLine($"{Marker} 대상비주얼 수집 n={targets.Count} (AVAS getter + 이름검색 + WEM CurrentVisual)");
        var avas = ArmorVisualAttachSystem.Instance;
        if (avas != null)
        {
            // [272차] AVAS 부착 전수 참조 1행 — 계약 3종 외 부착물(boot/glove 등) 식별용(측정은 계약 3종 대상).
            try
            {
                var allRoots = avas.GetAttachedVisualRoots();
                var nameList = new List<string>();
                foreach (var v in allRoots) if (v != null) nameList.Add(v.name);
                sb.AppendLine($"{Marker} AVAS 부착전수 n={nameList.Count}: {(nameList.Count > 0 ? string.Join(", ", nameList) : "<없음>")}");
            }
            catch (System.Exception e) { sb.AppendLine($"{Marker} AVAS 부착전수 조회 예외(무해) {e.GetType().Name}: {e.Message}"); }
        }
        else sb.AppendLine($"{Marker} AVAS 부착전수 MISSING ArmorVisualAttachSystem.Instance 부재");

        var anim = player.GetComponentInChildren<Animator>();
        sb.AppendLine($"② Animator = {(anim == null ? "<부재>" : anim.gameObject.name)} — 대상 비주얼 전수 측정");
        foreach (var go in targets)
            MeasureGear(sb, root, go);

        // [272차] 참조 분모 — fullBody 높이(장비/이펙트 제외)+head/hips 본 Y(Probe260 MeasureFullBody 축약 — up 오프셋 해석용)
        MeasureReference(sb, root, anim);

        sb.AppendLine("=== 끝 — 수리 없음(측정만). 편차 판정은 리포트 단계에서 적용 ===");
        DumpAttachLogs(sb);
        return sb.ToString();
    }

    /// <summary>[272차] 계약 3종(helmet/armor/sword) 대상 비주얼 수집 — AVAS getter 우선, 폴백 이름 재귀 검색, Weapon=WEM CurrentVisual.</summary>
    static List<GameObject> CollectGearVisuals(Transform root)
    {
        var acc = new List<GameObject>();
        var seen = new HashSet<int>();
        void Add(GameObject go)
        {
            if (go == null || !seen.Add(go.GetInstanceID())) return;
            acc.Add(go);
        }

        string[][] idGroups = { HelmetIds, ArmorIds, SwordCandidates };
        // ① AVAS getter 원천(읽기 전용 관측 — [272차 D] public getter)
        var avas = ArmorVisualAttachSystem.Instance;
        if (avas != null)
        {
            try
            {
                foreach (var v in avas.GetAttachedVisualRoots())
                {
                    if (v == null) continue;
                    foreach (var grp in idGroups)
                        if (Contains(grp, v.name)) { Add(v); break; }
                }
            }
            catch (System.Exception) { /* [272차] getter 예외 시 폴백 검색로 진행(무해) */ }
        }
        // ② 폴백 — 플레이어 하위 이름 재귀 검색(Probe260 FindAllVisualsByName 선례)
        foreach (var grp in idGroups)
            foreach (var id in grp)
                FindAllVisualsByName(root, id, acc, seen);
        // ③ Weapon — WEM 소유 비주얼(AVAS 스킵 규약상 getter에 미포함)
        if (WeaponEquipManager.CurrentVisual != null) Add(WeaponEquipManager.CurrentVisual);
        return acc;
    }

    static bool Contains(string[] arr, string s)
    {
        foreach (var a in arr) if (a == s) return true;
        return false;
    }

    /// <summary>[272차] 동명 visual 전수 수집 — 매칭 시 subtree 재귀 중단(visual 루트만 채택, Probe260 규약 준용).</summary>
    static void FindAllVisualsByName(Transform t, string name, List<GameObject> acc, HashSet<int> seen)
    {
        if (t.name == name) { if (seen.Add(t.gameObject.GetInstanceID())) acc.Add(t.gameObject); return; }
        foreach (Transform c in t)
            FindAllVisualsByName(c, name, acc, seen);
    }

    /// <summary>[272차] 장비 1건 측정 — world bounds 중심의 플레이어 축 성분 오프셋(mm, 지시서 ①항) + 부착 부모/로컬 덤프
    ///  (지시서 ②항 — AVAS 정렬 로그 형식 준용: slot=/bone=/offset=/|offset|=m 토큰 + localPos/localEuler).</summary>
    static void MeasureGear(StringBuilder sb, Transform root, GameObject visual)
    {
        try
        {
            string label = SlotLabelOf(visual.name);
            var t = visual.transform;
            Transform parent = t.parent;

            // [272차] 부착 덤프 — 부모 본/트랜스폼 이름 + local pos/rot(AVAS AttachPose 튜닝 항목과 동일 필드 세트)
            sb.AppendLine($"{Marker} slot={label} visual={visual.name} bone={(parent != null ? parent.name : "<무부모>")} boneSrc=parent(부착본)"
                + $" localPos=({t.localPosition.x:F3},{t.localPosition.y:F3},{t.localPosition.z:F3})"
                + $" localEuler=({t.localRotation.eulerAngles.x:F1},{t.localRotation.eulerAngles.y:F1},{t.localRotation.eulerAngles.z:F1})"
                + $" worldPos=({t.position.x:F3},{t.position.y:F3},{t.position.z:F3})"
                + $" lossyScale=({t.lossyScale.x:F3},{t.lossyScale.y:F3},{t.lossyScale.z:F3})");

            // [272차] world bounds 집계(이펙트 계열 제외 — Probe260 AggregateBounds 선례)
            bool any = false; Bounds b = default; int n = 0;
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is TrailRenderer || r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                n++;
            }
            if (!any)
            {
                sb.AppendLine($"{Marker} slot={label} visual={visual.name} MISSING 렌더러 부재 — bounds 측정 불가");
                return;
            }
            sb.AppendLine($"{Marker} slot={label} visual={visual.name} boundsCenter=({b.center.x:F3},{b.center.y:F3},{b.center.z:F3})"
                + $" boundsSize=({b.size.x:F3},{b.size.y:F3},{b.size.z:F3}) min=({b.min.x:F3},{b.min.y:F3},{b.min.z:F3})"
                + $" max=({b.max.x:F3},{b.max.y:F3},{b.max.z:F3}) renderers={n}");

            // [272차] 지시서 ①항 — 장비 중심 vs 플레이어 전방/우측/상방 축 성분(mm 정밀). 기준 원점=플레이어 루트 pos.
            Vector3 off = b.center - root.position;
            sb.AppendLine($"{Marker} slot={label} visual={visual.name} 축오프셋(플레이어루트기준 pos=({root.position.x:F3},{root.position.y:F3},{root.position.z:F3}))"
                + $" {AxisMm(off, root)} raw=({off.x:F3},{off.y:F3},{off.z:F3})m");

            // [272차] 지시서 ②항 보조 — 부착 본 대비 오프셋(AVAS AlignArmorVisualToBone 정렬 로그 형식 준용)
            if (parent != null)
            {
                Vector3 boff = t.position - parent.position;
                sb.AppendLine($"{Marker} slot={label} visual={visual.name} 본대비 bone={parent.name} bonePos=({parent.position.x:F3},{parent.position.y:F3},{parent.position.z:F3})"
                    + $" offset=({boff.x:F3},{boff.y:F3},{boff.z:F3}) |offset|={boff.magnitude:F3}m (AVAS 정렬 로그 형식 준용)");
            }
        }
        catch (System.Exception e)
        {
            sb.AppendLine($"{Marker} slot=측정예외 visual={(visual != null ? visual.name : "<null>")} MISSING 측정 예외 {e.GetType().Name}: {e.Message}");
        }
    }

    static string SlotLabelOf(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("helmet")) return "Helmet";
        if (n.Contains("armor")) return "Armor";
        if (n.Contains("sword") || n.Contains("spear") || n.Contains("bow") || n.Contains("dagger")) return "Weapon";
        return "기타";
    }

    /// <summary>[272차] 축 성분 mm 포맷 — 플레이어 루트 forward/right/up 내적 ×1000, 부호 명시 F1(0.1mm 정밀).</summary>
    static string AxisMm(Vector3 off, Transform root)
    {
        return $"fwd={FmtSigned(Vector3.Dot(off, root.forward) * 1000f)}mm right={FmtSigned(Vector3.Dot(off, root.right) * 1000f)}mm"
            + $" up={FmtSigned(Vector3.Dot(off, root.up) * 1000f)}mm |offset|={FmtSigned(off.magnitude * 1000f)}mm";
    }

    static string FmtSigned(float v) => (v >= 0f ? "+" : "") + v.ToString("F1");

    /// <summary>[272차] 참조 분모 — fullBody 높이(장비/이펙트 제외)+head/hips 본 Y+루트 스케일(Probe260 선례 축약 — up 오프셋 해석용).</summary>
    static void MeasureReference(StringBuilder sb, Transform root, Animator anim)
    {
        try
        {
            bool any = false; Bounds b = default; int n = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is TrailRenderer || r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (IsGearOrEffect(r.transform, root)) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                n++;
            }
            var head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            var hips = anim != null ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            sb.AppendLine($"{Marker} 참조 fullBody={(any ? $"{b.size.y:F3}m(height) x{b.size.x:F3} renderers={n}" : "<렌더러부재>")}"
                + $" headY={(head != null ? head.position.y.ToString("F3") : "n/a")} hipsY={(hips != null ? hips.position.y.ToString("F3") : "n/a")}"
                + $" rootScale=({root.localScale.x:F3},{root.localScale.y:F3},{root.localScale.z:F3}) (장비비주얼/이펙트 제외)");
        }
        catch (System.Exception e)
        {
            sb.AppendLine($"{Marker} 참조 MISSING 측정 예외 {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>[272차] 장비/이펙트 판별 — Probe260 IsGearOrEffect 토큰 세트 준용(fullBody 순수 본체 산출용).</summary>
    static bool IsGearOrEffect(Transform t, Transform root)
    {
        Transform c = t;
        while (c != null && c != root)
        {
            string n = c.name.ToLowerInvariant();
            if (n.Contains("helmet") || n.Contains("armor") || n.Contains("boot") || n.Contains("glove")
                || n.Contains("shield") || n.Contains("sword") || n.Contains("spear") || n.Contains("bow")
                || n.Contains("dagger") || n.Contains("trail") || n.Contains("fx") || n.Contains("effect"))
                return true;
            c = c.parent;
        }
        return false;
    }

    /// <summary>[272차] 수집 부착 로그 첨부 — [ArmorVisual]/[ArmorAlign]/[AVAS]/[Weapon] 태그(에디터 로그 파싱 회피, Probe270 선례).</summary>
    static void DumpAttachLogs(StringBuilder sb)
    {
        sb.AppendLine("--- 수집 부착 로그(프레임 순) ---");
        if (_attachLogs.Count == 0) sb.AppendLine("<수집된 부착 로그 없음>");
        foreach (var l in _attachLogs) sb.AppendLine(l);
    }

    /// <summary>[272차] 캡처 1건 — 플레이어 전방축 화살표 마커 포함(Probe272_gear.png, 512×512).
    ///  임시 오브젝트(화살표 LineRenderer+기준 구)+임시 카메라는 캡처 직후 즉시 파괴(측정만 계약 — 게임 상태 무잔존).</summary>
    static void CaptureEvidence()
    {
        Directory.CreateDirectory(OutDir);
        var player = GameObject.FindGameObjectWithTag("Player");
        var cam = Camera.main;
        if (player == null || cam == null) { Debug.Log(Marker + " 캡처 스킵(player/main cam null)"); return; }
        var root = player.transform;

        // [272차] 전방축 화살표 마커 — 루트 pos+up1.0m 기점에서 root.forward 0.6m(Unity 관례: 전방=+Z=청색 계열).
        //  LineRenderer 위치는 월드 기준이므로 root.TransformPoint로 축 정합 산출. Sprites/Default(URP 호환 내장 셰이더).
        Vector3 start = root.TransformPoint(new Vector3(0f, 1.0f, 0f));
        Vector3 tip = root.TransformPoint(new Vector3(0f, 1.0f, 0.6f));
        Vector3 wingA = root.TransformPoint(new Vector3(0.07f, 1.0f, 0.48f));
        Vector3 wingB = root.TransformPoint(new Vector3(-0.07f, 1.0f, 0.48f));
        Color arrowCol = new Color(0.25f, 0.60f, 1f);
        GameObject shaft = null, head = null, dot = null;
        Material mShaft = null, mHead = null, mDot = null;
        try
        {
            shaft = new GameObject("Probe272FwdShaft");
            var lr = shaft.AddComponent<LineRenderer>();
            mShaft = new Material(Shader.Find("Sprites/Default"));
            lr.material = mShaft;
            lr.startColor = arrowCol; lr.endColor = arrowCol;
            lr.startWidth = 0.035f; lr.endWidth = 0.035f;
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, start); lr.SetPosition(1, tip);

            head = new GameObject("Probe272FwdHead");
            var lr2 = head.AddComponent<LineRenderer>();
            mHead = new Material(Shader.Find("Sprites/Default"));
            lr2.material = mHead;
            lr2.startColor = arrowCol; lr2.endColor = arrowCol;
            lr2.startWidth = 0.035f; lr2.endWidth = 0.035f;
            lr2.useWorldSpace = true;
            lr2.positionCount = 3;
            lr2.SetPosition(0, wingA); lr2.SetPosition(1, tip); lr2.SetPosition(2, wingB);

            dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var col = dot.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            dot.transform.localScale = Vector3.one * 0.06f;
            dot.transform.position = start;
            var dr = dot.GetComponent<Renderer>();
            if (dr != null) { mDot = new Material(Shader.Find("Sprites/Default")); mDot.color = arrowCol; dr.material = mDot; }

            // [272차] 임시 카메라 — 우측 3/4 측면 뷰(전방 화살표가 화면 좌우로 판독되는 시선, Probe270 근접캡처 선례 준용)
            var camGo = new GameObject("Probe272TempCam");
            var tc = camGo.AddComponent<Camera>();
            tc.CopyFrom(cam);
            tc.targetTexture = null;
            Vector3 fp = root.position + Vector3.up * 1.0f;
            tc.transform.position = fp + root.right * 2.6f + root.forward * 0.9f + Vector3.up * 1.1f;
            tc.transform.LookAt(fp);
            tc.fieldOfView = 45f;
            tc.cullingMask = cam.cullingMask;
            File.WriteAllBytes(CapturePath, CaptureCamPNG(tc, 512, 512));
            Object.DestroyImmediate(camGo);
            Debug.Log(Marker + $" 캡처 완료 {CapturePath} (512×512, 전방축 화살표 마커 포함) player={root.position.ToString("F3")}");
        }
        finally
        {
            // [272차] 임시 오브젝트/머티리얼 즉시 파괴 — 측정만 계약(게임 상태 무잔존), 예외 경로도 정리 보장
            if (shaft != null) Object.DestroyImmediate(shaft);
            if (head != null) Object.DestroyImmediate(head);
            if (dot != null) Object.DestroyImmediate(dot);
            if (mShaft != null) Object.DestroyImmediate(mShaft);
            if (mHead != null) Object.DestroyImmediate(mHead);
            if (mDot != null) Object.DestroyImmediate(mDot);
        }
    }

    /// <summary>[272차] RT 캡처 — Probe270 CaptureCamPNG 구조 준용(임시 RT+ReadPixels, 직후 반환·해제).</summary>
    static byte[] CaptureCamPNG(Camera cam, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        var bytes = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        return bytes;
    }
}
