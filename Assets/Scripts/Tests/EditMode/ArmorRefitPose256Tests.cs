using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [256차 P-A] 플레이어 장비(AVAS+무기) — 피격/공격 재부착 경로 진단 선심 + 재피팅 포즈 독립 수리 계약.
    /// 스펙: docs/256_ROUND_SPEC.md Task A. (Task B/GVS는 형제 서브 소유 — 본 테스트 미포함.)
    /// ①선심 마커 소스핀 — AttachRoutine 진입/완료·TransientRefitRoutine 예약/발화/실행·SyncTick 판정·
    ///   DestroySlotVisuals 사유·내구도연결 수신·동일아이템 스킵·[256차][WEM] Equip 부착.
    /// ②수리 핀(수리분만) — (a)TransientRefitRoutine 포즈 안정 유예(PoseStableGraceRoutine — Head 본 정지
    ///   판정, 상태명 의존 배제) (b)동일 아이템 멱등 가드(내구도/상태 변화 (slot, 동일id) 재발화 → 슬롯
    ///   교체와 동일 처리 금지 — v.name==itemId 아이템id 비교, SyncTick:128 선례).
    /// ③내구도 연결 판정 핀 — EquipmentDurabilitySystem(정적) 이벤트 0개·피격 미호출, 유일 경로는
    ///   EquipmentManager.OnEquipmentChanged(ReduceDurability 파괴 시 동일id 재발화) 판독 결론 고정.
    /// 소스핀 방식 — ArmorVisualFitGuardTests 선례(File.ReadAllText + Does.Contain).
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 실행하지 않음).
    /// </summary>
    public class ArmorRefitPose256Tests
    {
        private static string ReadSystem() => System.IO.File.ReadAllText("Assets/Scripts/Systems/ArmorVisualAttachSystem.cs");
        private static string ReadWeapon() => System.IO.File.ReadAllText("Assets/Scripts/Systems/WeaponEquipManager.cs");

        // ===== ① 선심 마커 소스핀 =====

        [Test]
        public void Probe_AttachRoutine_Entry_And_Complete_Marker_Pinned()
        {
            var src = ReadSystem();
            Assert.That(src, Does.Contain("[256차][AVAS] AttachRoutine 진입 slot="),
                "[256차 P-A] AttachRoutine 진입 선심이 배선되어야 한다.");
            Assert.That(src, Does.Contain("[256차][AVAS] AttachRoutine 완료 slot="),
                "[256차 P-A] AttachRoutine 완료 선심이 배선되어야 한다.");
        }

        [Test]
        public void Probe_TransientRefitRoutine_Markers_Pinned()
        {
            var src = ReadSystem();
            Assert.That(src, Does.Contain("[256차][AVAS] TransientRefitRoutine 예약 slot=전체"),
                "[256차 P-A] 재피팅 예약 선심이 배선되어야 한다.");
            Assert.That(src, Does.Contain("[256차][AVAS] TransientRefitRoutine 발화 slot=전체"),
                "[256차 P-A] 재피팅 발화 선심이 배선되어야 한다.");
            Assert.That(src, Does.Contain("[256차][AVAS] TransientRefitRoutine 실행 slot=전체"),
                "[256차 P-A] 재피팅 실행 선심이 배선되어야 한다.");
        }

        [Test]
        public void Probe_SyncTick_Judgment_And_DestroySlotVisuals_Reason_Pinned()
        {
            var src = ReadSystem();
            Assert.That(src, Does.Contain("[256차][AVAS] SyncTick 판정 slot="),
                "[256차 P-A] SyncTick 슬롯 판정 선심(해제/재부착 분기)이 배선되어야 한다.");
            Assert.That(src, Does.Contain("[256차][AVAS] DestroySlotVisuals slot="),
                "[256차 P-A] DestroySlotVisuals 호출 선심이 배선되어야 한다.");
            // reason 파라미터 계약 — 사유 전달분만 출력(스팸 가드 불요 — 파괴는 희소).
            Assert.That(src, Does.Contain("void DestroySlotVisuals(EquipmentManager.EquipmentSlot slot, bool log, string reason = null)"),
                "[256차 P-A] DestroySlotVisuals는 선택 reason 파라미터를 받아야 한다(기존 호출부 시그니처 호환).");
        }

        [Test]
        public void Probe_Durability_Connection_And_Weapon_Path_Pinned()
        {
            var src = ReadSystem();
            Assert.That(src, Does.Contain("[256차][AVAS] 내구도연결 수신 slot="),
                "[256차 P-A] 내구도→재부착 연결 로그 1점이 배선되어야 한다.");
            var wem = ReadWeapon();
            Assert.That(wem, Does.Contain("[256차][WEM] Equip 부착 slot=Weapon itemId="),
                "[256차 P-A] 무기 경로(WeaponEquipManager.Equip) 선심 1점이 배선되어야 한다.");
        }

        // ===== ② 수리 핀(수리분만) =====

        [Test]
        public void Repair_PoseIndependent_Grace_In_TransientRefitRoutine()
        {
            var src = ReadSystem();
            // (a) 재피팅 실행 전 포즈 안정 유예 — 스펙 Task A-4a 형태.
            Assert.That(src, Does.Contain("yield return PoseStableGraceRoutine(2.0f);"),
                "[256차 P-A] TransientRefitRoutine은 재피팅 전 PoseStableGraceRoutine 유예를 거쳐야 한다.");
            Assert.That(src, Does.Contain("internal IEnumerator PoseStableGraceRoutine(float maxWaitSec)"),
                "[256차 P-A] 포즈 안정 유예 코루틴이 정의되어야 한다.");
            // Head 본 정지 판정 — 상태명(IsName) 의존 배제(Generic/FBX 리그 대응).
            Assert.That(src, Does.Contain("HumanBodyBones.Head"),
                "[256차 P-A] 포즈 판정은 Head 본 위치 기반이어야 한다(상태명 의존 금지).");
            Assert.That(src, Does.Contain("PoseGraceMoveThreshSq"),
                "[256차 P-A] 포즈 안정 문턱 상수(이동 제곱)가 명시되어야 한다.");
            Assert.That(src, Does.Contain("PoseGraceStableCount = 2"),
                "[256차 P-A] 안정 판정은 2연속 샘플 계약이어야 한다.");
        }

        [Test]
        public void Repair_IdempotentGuard_SameItemId_Skips_Refit()
        {
            var src = ReadSystem();
            // (b) 내구도/피격 상태 변화의 (slot, 동일id) 재발화를 슬롯 교체와 동일 처리하지 않는다.
            Assert.That(src, Does.Contain("[256차][AVAS] 동일아이템 스킵 slot="),
                "[256차 P-A] 동일 아이템 멱등 스킵 선심이 배선되어야 한다.");
            Assert.That(src, Does.Contain("이유=이미부착(멱등 — 재피팅 금지)"),
                "[256차 P-A] 멱등 스킵은 재피팅 금지 사유를 로그에 남겨야 한다.");
            // 아이템 id 기준 비교 — SyncTick:128 v.name==desired 선례 준용.
            Assert.That(src, Does.Contain("v.name == itemId"),
                "[256차 P-A] 멱등 판정은 아이템 id(v.name==itemId) 기준 비교여야 한다.");
        }

        // ===== ③ 내구도 연결 판정(코드 판독 결론 고정) =====

        [Test]
        public void Durability_Connection_Verdict_Pinned()
        {
            var src = ReadSystem();
            // 판정: EquipmentDurabilitySystem(정적)은 이벤트 0개 — 피격 데미지 경로에서 ReduceDurability
            //   미호출(호출부 0건). 유일 이벤트는 EquipmentManager.OnEquipmentChanged이며 내구도 0 파괴 시
            //   (slot, 동일itemId)로 재발화(EM ReduceDurability) — 이 경로의 포즈 중 재피팅을 멱등 가드가 차단.
            Assert.That(src, Does.Contain("EquipmentDurabilitySystem(정적)은 이벤트 0개"),
                "[256차 P-A] 내구도 연결 판독 결론(정적 시스템 이벤트 0개)이 소스에 고정되어야 한다.");
            Assert.That(src, Does.Contain("(slot, 동일itemId)로 재발화"),
                "[256차 P-A] 파괴 시 동일 id 재발화 판정이 소스에 고정되어야 한다.");
            var durability = System.IO.File.ReadAllText("Assets/Scripts/Systems/EquipmentDurabilitySystem.cs");
            Assert.That(durability, Does.Not.Contain("event "),
                "[256차 P-A] EquipmentDurabilitySystem은 이벤트를 선언하지 않는다(판독 결론 재검증).");
        }

        // ===== 범위 준수 =====

        [Test]
        public void Scope_GuardVisualAttachSystem_NotTouched()
        {
            // Task B(GVS)는 형제 서브 소유 — 본 Task A 수정 파일 목록에 없음(256차 마커 미존재로 간접 검증).
            var gvs = System.IO.File.ReadAllText("Assets/Scripts/Systems/GuardVisualAttachSystem.cs");
            Assert.That(gvs, Does.Not.Contain("[256차][AVAS]"),
                "[256차 P-A] 범위 준수 — GuardVisualAttachSystem은 Task A 마커를 포함하지 않는다.");
        }
    }
}
