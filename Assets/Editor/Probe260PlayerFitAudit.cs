// [260차 D3] 플레이어 장비 부착(AVAS) 관측 프로브 — Probe249SoldierGearAudit 템플릿 구조 복제(수리 금지·증거 수집만).
// 배경: 투구/갑옷 부착 visual의 본 대비 오프셋/크기 편차 실측. 미장착 시 프로그램 장착 시도(관측 목적) 후
//  900프레임 유예(AVAS 포즈 유예 2s + 부착 폴링 여유) 뒤 부착 visual을 전수 측정한다.
// 결과: C:/Unity/code/Probe260_result.txt
// [263차] 확장(지시서 docs/263_PROBE_EXT_DIRECTIVE.md — 측정만·수리 없음): Helmet/Armor 측정 무변경 유지 +
//  Weapon(RightHand — WeaponEquipManager)/Shoes/Gloves/Back 슬롯 측정 추가(산식 동일: visual bounds center vs bone offset + size,
//  좌우 쌍은 AVAS Instantiate(bonePrefab, bone) 규약에 따라 visual.parent=부착본 기준 전수 측정) +
//  스케일 이상 판정 로그([263차][Scale] rootScale/headY/height — fullBody 3.4~5.5m 이상치의 스케일 근원 판별 재료).
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Systems;

[InitializeOnLoad]
public static class Probe260PlayerFitAudit
{
    const string StageKey = "Probe260.Stage";
    const string ScenePath = "Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity";
    const string ResultPath = "C:/Unity/code/Probe260_result.txt";
    const string Marker = "[260차][FitDump]";
    const string ScaleMarker = "[263차][Scale]";
    const int EquipFrame = 600;      // 스폰 완료 대기(249 선례 600프레임)
    const int ObserveFrames = 900;   // 장착 후 유예(포즈 유예 2s + 부착 폴링 여유)
    static readonly string[] HelmetIds = { "wood_helmet", "steel_helmet", "crystal_helmet" };
    static readonly string[] ArmorIds = { "wood_armor", "steel_armor", "crystal_armor", "armor_cloth" };
    // [263차] 확장 슬롯 후보 id — visual 루트 GO 이름 기준. Weapon은 glbKey(WEM sword.name=glbKey — WeaponEquipManager.cs 298행),
    //   Shoes/Gloves는 통합 id 우선(AVAS가 좌우 분기 부착해도 visual.name=itemId로 동일 명명 — InstantiateAttached 646행)+좌우 개별 id 폴백,
    //   Back은 방패 계열(wood_shield/shield_steel/shield_stone/shield_crystal/iron_shield).
    static readonly string[] WeaponIds = { "wood_spear", "steel_spear", "stone_spear", "crystal_spear", "wood_sword", "steel_sword", "stone_sword", "crystal_sword", "wood_bow", "steel_bow", "stone_bow", "crystal_bow", "wood_dagger", "steel_dagger", "stone_dagger", "crystal_dagger" };
    static readonly string[] ShoesIds = { "wood_boot", "steel_boot", "stone_boot", "crystal_boot", "iron_boots", "wood_boot_left", "wood_boot_right", "steel_boot_left", "steel_boot_right", "stone_boot_left", "stone_boot_right", "crystal_boot_left", "crystal_boot_right" };
    static readonly string[] GlovesIds = { "wood_glove", "steel_glove", "stone_glove", "crystal_glove", "wood_glove_left", "wood_glove_right", "steel_glove_left", "steel_glove_right", "stone_glove_left", "stone_glove_right", "crystal_glove_left", "crystal_glove_right" };
    static readonly string[] BackIds = { "wood_shield", "shield_steel", "shield_stone", "shield_crystal", "iron_shield" };
    // [263차] 장착 시도용(EM.EquipItem에 넣을 통합 id — AVAS가 좌우 GLB로 분기 해석: ResolveBones/InstantiateAttached 규칙 준용)
    static readonly string[] ShoesEquipIds = { "wood_boot", "steel_boot", "stone_boot", "crystal_boot" };
    static readonly string[] GlovesEquipIds = { "wood_glove", "steel_glove", "stone_glove", "crystal_glove" };

    static Probe260PlayerFitAudit()
    {
        EditorApplication.update += Tick;
    }

    public static void Entry()
    {
        SessionState.SetString(StageKey, "boot");
        Debug.Log("[Probe260] Entry — 스테이지=boot");
    }

    static void Tick()
    {
        string stage = SessionState.GetString(StageKey, "");
        if (stage == "boot")
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
            SessionState.SetString(StageKey, "equipwait");
            Debug.Log("[Probe260] 씬 오픈 + 플레이 진입 요청");
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!EditorApplication.isPlaying) return;
        if (stage == "equipwait")
        {
            if (Time.frameCount < EquipFrame) return;
            SessionState.SetString(StageKey, "measure");
            string log;
            try { log = TryEquipMissing(); }
            catch (System.Exception e) { log = Marker + " 장착시도 예외 " + e; }
            Debug.Log(Marker + " 장착시도 완료\n" + log);
            return;
        }
        if (stage != "measure" || Time.frameCount < ObserveFrames) return;

        EditorApplication.update -= Tick;
        string report;
        try { report = BuildReport(); }
        catch (System.Exception e) { report = "=== 관측 예외 ===\n" + e; }
        // [268차] 부착 상태 시각 증거 — vision 판독용
        try { CaptureEvidence("Probe260_fit"); } catch { }
        File.WriteAllText(ResultPath, report);
        Debug.Log("[Probe260] 관측 완료\n" + report);
        EditorApplication.Exit(0);
    }

    static string SlotStr(PlayerInventory.ItemData it)
    {
        return it == null ? "<빈슬롯>" : $"{it.id} / {it.displayName} / rarity={it.rarity}";
    }

    // ===== 작업 1-2: 투구/갑옷 미장착 → 프로그램 장착 시도(실패해도 관측은 계속) =====
    // [263차] 확장 슬롯(Shoes/Gloves/Back)도 동일 경로로 관측 목적 장착 시도. Weapon은 WeaponEquipManager 소유(AVAS 스킵 규약)라
    //   EM.EquipItem 우회 없이 WEM 비부착 시 폴백 장착 1회만(wood_spear — Test_10 EquipDemoStarterGear 기본과 동일).
    static string TryEquipMissing()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{Marker} 장착시도 시점 frameCount={Time.frameCount}");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) { sb.AppendLine(Marker + " 장착시도 MISSING 플레이어 부재(Tag Player)"); return sb.ToString(); }
        var em = EquipmentManager.Instance;
        if (em == null) { sb.AppendLine(Marker + " 장착시도 MISSING EquipmentManager.Instance 부재"); return sb.ToString(); }
        var inv = PlayerInventory.Instance;
        sb.AppendLine($"{Marker} 사전상태 EM helmet={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Helmet) ?? "<빈슬롯>"} armor={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Armor) ?? "<빈슬롯>"} weapon={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Weapon) ?? "<빈슬롯>"} shoes={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Shoes) ?? "<빈슬롯>"} gloves={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Gloves) ?? "<빈슬롯>"} back={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Back) ?? "<빈슬롯>"} inv={(inv == null ? "<부재>" : "OK")}");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Helmet, HelmetIds, "투구");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Armor, ArmorIds, "갑옷");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Shoes, ShoesEquipIds, "신발");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Gloves, GlovesEquipIds, "장갑");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Back, BackIds, "방패");
        if (WeaponEquipManager.IsEquipped)
            sb.AppendLine($"{Marker} 장착시도 slot=Weapon 기부착(WEM IsEquipped id={WeaponEquipManager.CurrentId}) → 시도 생략");
        else
        {
            try
            {
                WeaponEquipManager.Equip("wood", player.transform, WeaponType.Spear);
                sb.AppendLine($"{Marker} 장착시도 slot=Weapon WEM폴백 Equip(wood,Spear) 호출 완료");
            }
            catch (System.Exception e) { sb.AppendLine($"{Marker} slot=Weapon MISSING WEM폴백 예외 {e.GetType().Name}: {e.Message}"); }
        }
        sb.AppendLine($"{Marker} 사후상태 EM helmet={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Helmet) ?? "<빈슬롯>"} armor={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Armor) ?? "<빈슬롯>"} weapon={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Weapon) ?? "<빈슬롯>"} shoes={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Shoes) ?? "<빈슬롯>"} gloves={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Gloves) ?? "<빈슬롯>"} back={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Back) ?? "<빈슬롯>"}");
        return sb.ToString();
    }

    static void TryEquipOne(StringBuilder sb, EquipmentManager em, PlayerInventory inv, EquipmentManager.EquipmentSlot slot, string[] ids, string label)
    {
        try
        {
            string cur = em.GetEquippedItemId(slot);
            if (!string.IsNullOrEmpty(cur)) { sb.AppendLine($"{Marker} 장착시도 slot={slot} 기장착={cur} → 시도 생략"); return; }
            if (inv == null) { sb.AppendLine($"{Marker} slot={slot} MISSING PlayerInventory.Instance 부재"); return; }
            // GLB가 존재하는 id 우선(AVAS 비주얼 부착 가능성 확보) — 경로 규칙: Models/UserProvided/{itemId}
            string pick = null; bool glb = false;
            foreach (var id in ids) { if (Resources.Load<GameObject>($"Models/UserProvided/{id}") != null) { pick = id; glb = true; break; } }
            if (pick == null) { pick = ids[0]; glb = false; }
            sb.AppendLine($"{Marker} 장착시도 slot={slot} id={pick} glb={(glb ? "OK" : "부재(폴백)")}");
            var data = new PlayerInventory.ItemData { id = pick, displayName = label, category = PlayerInventory.ItemCategory.Armor, maxStack = 99 };
            bool added = inv.AddItem(data, 1);
            sb.AppendLine($"{Marker} AddItem({pick}) = {added}");
            PlayerInventory.ItemSlot islot = null;
            foreach (var s in inv.GetAllSlots()) { if (s != null && s.item != null && s.item.id == pick) { islot = s; break; } }
            if (islot == null) { sb.AppendLine($"{Marker} slot={slot} MISSING 인벤 슬롯 미발견(AddItem={added})"); return; }
            bool ok = em.EquipItem(islot, slot);
            sb.AppendLine($"{Marker} EquipItem({slot},{pick}) = {ok} 재조회={em.GetEquippedItemId(slot) ?? "<빈슬롯>"}");
        }
        catch (System.Exception e) { sb.AppendLine($"{Marker} slot={slot} MISSING 장착시도 예외 {e.GetType().Name}: {e.Message}"); }
    }

    // ===== 관측 본체: 슬롯 상태 + AVAS 부착 visual 전수 측정 + 전신 높이 =====
    static string BuildReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== Probe260 플레이어 장비 부착 FitDump frameCount={Time.frameCount} ===");
        var player = GameObject.FindGameObjectWithTag("Player");
        sb.AppendLine($"① 플레이어 오브젝트 = {(player == null ? "<부재>" : player.name)}");
        if (player == null) { sb.AppendLine(Marker + " slot=전체 MISSING 플레이어 부재(Tag Player)"); return sb.ToString(); }

        var pg = player.GetComponent<GuardPlaceholder>();
        if (pg != null)
            sb.AppendLine($"   GuardPlaceholder 슬롯 — 무기:{SlotStr(pg.WeaponItem)} 투구:{SlotStr(pg.HelmetItem)} 갑옷:{SlotStr(pg.ArmorItem)} 신발:{SlotStr(pg.BootsItem)} 방패:{SlotStr(pg.ShieldItem)}");
        else
            sb.AppendLine("   GuardPlaceholder 없음 — EquipmentManager/PlayerInventory 경로로 판정");

        var em = EquipmentManager.Instance;
        if (em != null)
            foreach (EquipmentManager.EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentManager.EquipmentSlot)))
                sb.AppendLine($"   EM[{slot}] = {em.GetEquippedItemId(slot) ?? "<빈슬롯>"}");
        else
            sb.AppendLine("   EquipmentManager 부재");

        // AVAS 슬롯→본 매핑(ArmorVisualAttachSystem 선언 준용): Helmet→Head / Armor→Spine(없으면 Chest)
        // [263차] 확장(AVAS 선언 준용): Weapon→RightHand(WeaponEquipManager — 활만 LeftHand) / Shoes→LeftFoot|RightFoot /
        //   Gloves→LeftHand|RightHand / Back→LeftHand(없으면 LeftForeArm). 측정은 부착 visual 전수(좌우 쌍 포함)로 확장.
        var anim = player.GetComponentInChildren<Animator>();
        sb.AppendLine($"② Animator = {(anim == null ? "<부재>" : anim.gameObject.name)} — 부착 visual 전수 측정");
        MeasureSlot(sb, anim, player.transform, "Helmet", HelmetIds, new[] { HumanBodyBones.Head });
        MeasureSlot(sb, anim, player.transform, "Armor", ArmorIds, new[] { HumanBodyBones.Spine, HumanBodyBones.Chest });
        MeasureSlotAll(sb, player.transform, "Weapon", WeaponIds);
        MeasureSlotAll(sb, player.transform, "Shoes", ShoesIds);
        MeasureSlotAll(sb, player.transform, "Gloves", GlovesIds);
        MeasureSlotAll(sb, player.transform, "Back", BackIds);

        MeasureFullBody(sb, player.transform, anim);
        sb.AppendLine("=== 끝 — 편차 판정은 리포트 단계에서 |offset|>5cm 등 기준 적용 ===");
        return sb.ToString();
    }

    static void MeasureSlot(StringBuilder sb, Animator anim, Transform root, string slot, string[] ids, HumanBodyBones[] bones)
    {
        try
        {
            // AVAS 부착 visual 판별: visual 루트 GO 이름 == itemId(SyncTick의 v.name==desired 규칙 준용)
            Transform visual = FindVisualByName(root, ids);
            // 대상 본: 휴머노이드 매핑 우선, 실패 시 이름 폴백
            Transform bone = null;
            string boneSrc = "없음";
            if (anim != null)
            {
                foreach (var hb in bones)
                {
                    var t = anim.GetBoneTransform(hb);
                    if (t != null) { bone = t; boneSrc = $"Humanoid:{hb}"; break; }
                }
                if (bone == null)
                {
                    string token = slot == "Helmet" ? "head" : "spine";
                    bone = FindBoneByName(anim.transform, token);
                    if (bone != null) boneSrc = $"이름폴백:{token}";
                }
            }
            if (visual == null)
            {
                sb.AppendLine($"{Marker} slot={slot} MISSING 부착비주얼 부재(시도id={string.Join("/", ids)} bone={(bone != null ? bone.name : "<미발견>")})");
                return;
            }
            Transform parent = visual.transform.parent;
            Vector3 bonePos = bone != null ? bone.position : (parent != null ? parent.position : visual.transform.position);
            Vector3 off = visual.transform.position - bonePos;
            Bounds b = AggregateBounds(visual.gameObject);
            Vector3 sz = b.size;
            sb.AppendLine($"{Marker} slot={slot} bone={(bone != null ? bone.name : (parent != null ? parent.name : "<무부모>"))} offset=({off.x:F3},{off.y:F3},{off.z:F3}) |offset|={off.magnitude:F3}m size=({sz.x:F3},{sz.y:F3},{sz.z:F3}) parent={(parent != null ? parent.name : "<무부모>")} bonePos=({bonePos.x:F3},{bonePos.y:F3},{bonePos.z:F3}) visualPos=({visual.transform.position.x:F3},{visual.transform.position.y:F3},{visual.transform.position.z:F3}) boneSrc={boneSrc} visualName={visual.name}");
        }
        catch (System.Exception e)
        {
            sb.AppendLine($"{Marker} slot={slot} MISSING 측정 예외 {e.GetType().Name}: {e.Message}");
        }
    }

    // [263차] 확장 슬롯 측정 — 기존 MeasureSlot과 동일 산식(offset=visual−bone / size=렌더러 통합 world bounds / parent·bonePos·visualPos 동일 필드).
    //   차이 2가지: ①이름 일치 visual을 전수 수집(Shoes/Gloves 좌우 2개 측정 — 260차 단일 1행 한계 보완)
    //   ②부착 본 = visual.parent(AVAS InstantiateAttached는 Instantiate(bonePrefab, bone), WEM은 Instantiate(prefab, handBone) —
    //   부모가 곧 부착 본이므로 휴머노이드 매핑 없이도 정확한 본 실측). boneSrc=parent(부착본)로 구분 표기.
    static void MeasureSlotAll(StringBuilder sb, Transform root, string slot, string[] ids)
    {
        try
        {
            var visuals = new List<Transform>();
            foreach (var id in ids) FindAllVisualsByName(root, id, visuals);
            if (visuals.Count == 0)
            {
                sb.AppendLine($"{Marker} slot={slot} MISSING 부착비주얼 부재(시도id={string.Join("/", ids)} bone=<미측정 — 부착본 후속부 Weapon=RightHand Shoes=Foot Gloves=Hand Back=LeftHand>)");
                return;
            }
            foreach (var visual in visuals)
            {
                Transform parent = visual.parent;
                Vector3 bonePos = parent != null ? parent.position : visual.position;
                Vector3 off = visual.position - bonePos;
                Bounds b = AggregateBounds(visual.gameObject);
                Vector3 sz = b.size;
                sb.AppendLine($"{Marker} slot={slot} bone={(parent != null ? parent.name : "<무부모>")} offset=({off.x:F3},{off.y:F3},{off.z:F3}) |offset|={off.magnitude:F3}m size=({sz.x:F3},{sz.y:F3},{sz.z:F3}) parent={(parent != null ? parent.name : "<무부모>")} bonePos=({bonePos.x:F3},{bonePos.y:F3},{bonePos.z:F3}) visualPos=({visual.position.x:F3},{visual.position.y:F3},{visual.position.z:F3}) boneSrc=parent(부착본) visualName={visual.name}");
            }
        }
        catch (System.Exception e)
        {
            sb.AppendLine($"{Marker} slot={slot} MISSING 측정 예외 {e.GetType().Name}: {e.Message}");
        }
    }

    static Transform FindVisualByName(Transform root, string[] ids)
    {
        foreach (var id in ids)
        {
            var t = root.FindRecursiveByName(id);
            if (t != null) return t;
        }
        return null;
    }

    // [263차] 동명 visual 전수 수집 — 매칭 시 그 subtree 재귀는 중단(visual 루트만 채택, FindRecursiveByName 규약 준용).
    static void FindAllVisualsByName(Transform t, string name, List<Transform> acc)
    {
        if (t.name == name) { acc.Add(t); return; }
        foreach (Transform c in t)
            FindAllVisualsByName(c, name, acc);
    }

    static Transform FindRecursiveByName(this Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var r = FindRecursiveByName(c, name);
            if (r != null) return r;
        }
        return null;
    }

    static Transform FindBoneByName(Transform t, string token)
    {
        if (t.name.ToLowerInvariant().Contains(token)) return t;
        foreach (Transform c in t)
        {
            var r = FindBoneByName(c, token);
            if (r != null) return r;
        }
        return null;
    }

    static Bounds AggregateBounds(GameObject go)
    {
        bool any = false; Bounds b = default;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is TrailRenderer || r is ParticleSystemRenderer || r is LineRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // ④ 참조: 플레이어 전신 렌더러 통합 bounds 높이(스케일 과소/과대 판정의 분모) — 장비비주얼/이펙트 계열 제외
    static void MeasureFullBody(StringBuilder sb, Transform root, Animator anim)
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
            if (!any) { sb.AppendLine(Marker + " fullBody MISSING 렌더러 부재"); return; }
            sb.AppendLine($"{Marker} fullBody height={b.size.y:F3}m width={b.size.x:F3}m center=({b.center.x:F3},{b.center.y:F3},{b.center.z:F3}) renderers={n} humanoidHeadY={(anim != null && anim.GetBoneTransform(HumanBodyBones.Head) != null ? anim.GetBoneTransform(HumanBodyBones.Head).position.y.ToString("F3") : "n/a")} (장비비주얼/이펙트 제외)");
            // [263차] 스케일 이상 판정 재료 — 플레이어 루트 localScale·humanoidHeadY·fullBody height 명시(지시서 §작업1-2).
            //   fullBody 3.4~5.5m 이상치가 루트 스케일(×S)에서 오는지 / 리그(본·스킨 스트레치)에서 오는지 / 런별 변동인지 판별하는 1차 증거.
            var head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            var hips = anim != null ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            sb.AppendLine($"{ScaleMarker} rootScale=({root.localScale.x:F3},{root.localScale.y:F3},{root.localScale.z:F3}) headY={(head != null ? head.position.y.ToString("F3") : "n/a")} height={b.size.y:F3}");
            sb.AppendLine($"{ScaleMarker} 보조 lossyScale=({root.lossyScale.x:F3},{root.lossyScale.y:F3},{root.lossyScale.z:F3}) animGO={(anim != null ? anim.gameObject.name : "<부재>")}" +
                $" animLossy={(anim != null ? anim.transform.lossyScale.x.ToString("F3") : "n/a")} headLossyX={(head != null ? head.lossyScale.x.ToString("F3") : "n/a")} hipsY={(hips != null ? hips.position.y.ToString("F3") : "n/a")} (루트=Tag Player Transform)");
        }
        catch (System.Exception e)
        {
            sb.AppendLine($"{Marker} fullBody MISSING 측정 예외 {e.GetType().Name}: {e.Message}");
        }
    }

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
        /// <summary>[268차] 시각 증거 캡처 — vision 판독용(증거 수집 보조, 실패 무해).</summary>
        static void CaptureEvidence(string baseName, Transform focus = null)
        {
            System.IO.Directory.CreateDirectory("C:/Unity/code/TestOutput");
            var cam = Camera.main;
            if (cam == null) return;
            File.WriteAllBytes($"C:/Unity/code/TestOutput/{baseName}_game.png", CaptureCamPNG(cam));
            if (focus != null)
            {
                var t = cam.transform;
                var p0 = t.position; var r0 = t.rotation;
                Vector3 fp = focus.position + Vector3.up * 1.2f;
                t.position = fp + new Vector3(2.5f, 1.5f, -2.5f);
                t.LookAt(fp);
                File.WriteAllBytes($"C:/Unity/code/TestOutput/{baseName}_focus.png", CaptureCamPNG(cam));
                t.position = p0; t.rotation = r0;
            }
        }

        static byte[] CaptureCamPNG(Camera cam)
        {
            var rt = new RenderTexture(960, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 720), 0, 0);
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
