// [260차 D3] 플레이어 장비 부착(AVAS) 관측 프로브 — Probe249SoldierGearAudit 템플릿 구조 복제(수리 금지·증거 수집만).
// 배경: 투구/갑옷 부착 visual의 본 대비 오프셋/크기 편차 실측. 미장착 시 프로그램 장착 시도(관측 목적) 후
//  900프레임 유예(AVAS 포즈 유예 2s + 부착 폴링 여유) 뒤 부착 visual을 전수 측정한다.
// 결과: C:/Unity/code/Probe260_result.txt
using System.IO;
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
    const int EquipFrame = 600;      // 스폰 완료 대기(249 선례 600프레임)
    const int ObserveFrames = 900;   // 장착 후 유예(포즈 유예 2s + 부착 폴링 여유)
    static readonly string[] HelmetIds = { "wood_helmet", "steel_helmet", "crystal_helmet" };
    static readonly string[] ArmorIds = { "wood_armor", "steel_armor", "crystal_armor", "armor_cloth" };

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
        File.WriteAllText(ResultPath, report);
        Debug.Log("[Probe260] 관측 완료\n" + report);
        EditorApplication.Exit(0);
    }

    static string SlotStr(PlayerInventory.ItemData it)
    {
        return it == null ? "<빈슬롯>" : $"{it.id} / {it.displayName} / rarity={it.rarity}";
    }

    // ===== 작업 1-2: 투구/갑옷 미장착 → 프로그램 장착 시도(실패해도 관측은 계속) =====
    static string TryEquipMissing()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{Marker} 장착시도 시점 frameCount={Time.frameCount}");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) { sb.AppendLine(Marker + " 장착시도 MISSING 플레이어 부재(Tag Player)"); return sb.ToString(); }
        var em = EquipmentManager.Instance;
        if (em == null) { sb.AppendLine(Marker + " 장착시도 MISSING EquipmentManager.Instance 부재"); return sb.ToString(); }
        var inv = PlayerInventory.Instance;
        sb.AppendLine($"{Marker} 사전상태 EM helmet={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Helmet) ?? "<빈슬롯>"} armor={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Armor) ?? "<빈슬롯>"} inv={(inv == null ? "<부재>" : "OK")}");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Helmet, HelmetIds, "투구");
        TryEquipOne(sb, em, inv, EquipmentManager.EquipmentSlot.Armor, ArmorIds, "갑옷");
        sb.AppendLine($"{Marker} 사후상태 EM helmet={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Helmet) ?? "<빈슬롯>"} armor={em.GetEquippedItemId(EquipmentManager.EquipmentSlot.Armor) ?? "<빈슬롯>"}");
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
        var anim = player.GetComponentInChildren<Animator>();
        sb.AppendLine($"② Animator = {(anim == null ? "<부재>" : anim.gameObject.name)} — 부착 visual 전수 측정");
        MeasureSlot(sb, anim, player.transform, "Helmet", HelmetIds, new[] { HumanBodyBones.Head });
        MeasureSlot(sb, anim, player.transform, "Armor", ArmorIds, new[] { HumanBodyBones.Spine, HumanBodyBones.Chest });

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

    static Transform FindVisualByName(Transform root, string[] ids)
    {
        foreach (var id in ids)
        {
            var t = root.FindRecursiveByName(id);
            if (t != null) return t;
        }
        return null;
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
}
