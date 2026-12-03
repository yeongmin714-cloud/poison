using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [245차] 병사 상태보기 상호작용 계약(소스 핀 — GuardEquipFlow202Tests/GuardStatusPanelTests 선례):
    ///  ①초상화 배경 격리(병사만 촬영) — 월드 전면(~0) 마스크 부정 + 격리 레이어 스왑/finally 복원 존재
    ///  ②전술 배낭 슬롯 클릭 → EquipAllyItem 호출 핀(Weapon|Armor 게이트 + 갱신 3종)
    ///  ③UnequipSlot 단정(6슬롯 라벨 매핑 + 슬롯 null화 + RequestRefreshFor/UpdateVisual)
    ///  ④장비 슬롯 클릭 → 해제 → 인벤 복귀 핀(빈 슬롯/비지원 무반응)
    /// 실제 착용/촬영/렌더는 Play 영역 — EditMode는 소스계약만.
    /// </summary>
    public class GuardStatusInteraction245Tests
    {
        private const string WinSrc = "Assets/Scripts/UI/Toolkit/GuardStatusWindowUTK.cs";
        private const string GpSrc = "Assets/Scripts/Systems/GuardPlaceholder.cs";

        // ───────────────────────── ① 초상화 배경 격리 ─────────────────────────

        [Test]
        public void Portrait_Isolation_FullWorldMaskRemoved()
        {
            var src = System.IO.File.ReadAllText(WinSrc);
            Assert.That(src, Does.Not.Contain("_capCam.cullingMask = ~0"),
                "초상화 카메라 월드 전면(~0) 마스크 금지 — 지형/건물이 같이 찍히던 원인 제거.");
            Assert.That(src, Does.Contain("private const int PortraitIsolatedLayer = 10"),
                "격리 레이어 인덱스 상수(TagManager.asset 판독 — 6·7·10~31 빈 슬롯 중 10 사용).");
            Assert.That(src, Does.Contain("TagManager"),
                "격리 레이어 근거 주석(TagManager.asset 정적 판독) 존재.");
            Assert.That(src, Does.Contain("_capCam.cullingMask = 1 << PortraitIsolatedLayer"),
                "촬영 마스크 = 격리 레이어 1비트(병사만 렌더).");
        }

        [Test]
        public void Portrait_Isolation_LayerSwapAndFinallyRestore()
        {
            var src = System.IO.File.ReadAllText(WinSrc);
            Assert.That(src, Does.Contain("_guard.GetComponentsInChildren<Transform>(true)"),
                "병사 전 계층(비활성 포함) 스왑 대상.");
            Assert.That(src, Does.Contain("origLayers[i] = xforms[i] != null ? xforms[i].gameObject.layer : -1"),
                "원본 레이어 전수 캐시(복원 근거 — 미캐시 슬롯 -1 스킵).");
            Assert.That(src, Does.Contain("xforms[i].gameObject.layer = PortraitIsolatedLayer"),
                "격리 레이어 스왑.");
            Assert.That(src, Does.Contain("xforms[i].gameObject.layer = origLayers[i]"),
                "finally 레이어 복원(선택 링/기타 렌더러 포함 전 계층).");
            Assert.That(src, Does.Contain("_capCam.cullingMask = prevMask"),
                "cullingMask 복원(스왑 블록 밖 렌더도 원본 마스크).");
            // 프레이밍/배경 무변경 핀
            Assert.That(src, Does.Contain("Quaternion.Euler(0f, 35f, 0f)"),
                "프레이밍 무변경 — 35도 사선 전신 유지.");
            Assert.That(src, Does.Contain("PortraitBg"),
                "배경 = 기존 PortraitBg(#0B0E14) 단색 유지.");
        }

        [Test]
        public void Portrait_SelectionRing_HiddenDuringCaptureOnly()
        {
            var src = System.IO.File.ReadAllText(WinSrc);
            Assert.That(src, Does.Contain("r.name.StartsWith(\"SelectionOutline_\")"),
                "선택 링 판별(GuardIconRenderer 선례 동일 접두).");
            Assert.That(src, Does.Contain("r.enabled = false;\n                        hiddenRings.Add(r);"),
                "촬영 동안만 링 숨김.");
            Assert.That(src, Does.Contain("foreach (var ring in hiddenRings) if (ring != null) ring.enabled = true;"),
                "촬영 후 링 복원(복원 누락 금지).");
        }

        // ───────────────────────── ② 배낭 클릭 → 착용 ─────────────────────────

        [Test]
        public void PackSlot_Click_EquipsAllyItem()
        {
            var src = System.IO.File.ReadAllText(WinSrc);
            Assert.That(src, Does.Contain("if (evt.button == 0) TryEquipFromPack(packItem);"),
                "배낭 슬롯(PackSlot_) PointerDownEvent 좌클릭 → 착용 핸들러.");
            Assert.That(src, Does.Contain("item.category != PlayerInventory.ItemCategory.Weapon"),
                "Weapon 게이트.");
            Assert.That(src, Does.Contain("&& item.category != PlayerInventory.ItemCategory.Armor"),
                "Armor 게이트 — Weapon|Armor만 착용(소모품/재료 무반응).");
            Assert.That(src, Does.Contain("_guard.EquipAllyItem(item)"),
                "착용 위임 — P30-C EquipAllyItem(202차 시그니처 무변경).");
            Assert.That(src, Does.Contain("if (!_guard.EquipAllyItem(item)) return;"),
                "실패 시 갱신 스킵(메시지는 EquipAllyItem 내부 말풍선 경로 — 창 내 표시 생략 규약).");
            Assert.That(src, Does.Contain("RefreshData();   // 기어 슬롯 갱신 + 배낭 리빌드"),
                "성공 시 기어/배낭 갱신.");
            Assert.That(src, Does.Contain("CaptureOnce();   // 초상화 즉시 재스냅샷"),
                "성공 시 초상화 즉시 재스냅샷.");
            Assert.That(src, Does.Contain("if (_guard == null || item == null || !_guard.IsAlly) return;"),
                "아군 게이트(적병사 무반응).");
        }

        [Test]
        public void TacticalPack_UxHint_LabelPresent()
        {
            var src = System.IO.File.ReadAllText(WinSrc);
            Assert.That(src, Does.Contain("장비 클릭 시 착용"),
                "전술 배낭 서브라벨 UX 힌트 1줄(위조 데이터 아님 — UI 안내문).");
            Assert.That(src, Does.Contain("name = \"TacticalPackHint\""),
                "힌트 라벨 네임 핀.");
        }

        // ───────────────────────── ③ UnequipSlot 계약 ─────────────────────────

        [Test]
        public void UnequipSlot_SixSlotLabelMapping_AndNullify()
        {
            var src = System.IO.File.ReadAllText(GpSrc);
            Assert.That(src, Does.Contain("public PlayerInventory.ItemData UnequipSlot(string slotLabel)"),
                "해제 메서드 신설 — 시그니처 핀.");
            Assert.That(src, Does.Contain("case \"무기\": removed = WeaponItem; WeaponItem = null; break;"),
                "무기 슬롯 반환+null화.");
            Assert.That(src, Does.Contain("case \"투구\": removed = HelmetItem; HelmetItem = null; break;"),
                "투구 슬롯 반환+null화.");
            Assert.That(src, Does.Contain("case \"갑옷\": removed = ArmorItem; ArmorItem = null; break;"),
                "갑옷 슬롯 반환+null화.");
            Assert.That(src, Does.Contain("case \"신발\": removed = BootsItem; BootsItem = null; break;"),
                "신발 슬롯 반환+null화.");
            Assert.That(src, Does.Contain("case \"장갑\": removed = GlovesItem; GlovesItem = null; break;"),
                "장갑 슬롯 반환+null화.");
            Assert.That(src, Does.Contain("case \"방패\": removed = ShieldItem; ShieldItem = null; break;"),
                "방패 슬롯 반환+null화.");
            Assert.That(src, Does.Contain("if (!IsAlly) { SetStatusMessage(\"적병사의 장비는 해제할 수 없습니다.\"); return null; }"),
                "아군 전용 가드(EquipAllyItem 동일 구조).");
            Assert.That(src, Does.Contain("if (removed == null) return null;   // 빈 슬롯 — 무반응"),
                "빈 슬롯 무반응(null 반환).");
        }

        [Test]
        public void UnequipSlot_VisualRefresh_NotDeathDropReuse()
        {
            var src = System.IO.File.ReadAllText(GpSrc);
            Assert.That(src, Does.Contain("UpdateVisual();   // 장비 외형 갱신 훅(EquipAllyItem 동일 규약 — 현행 no-op)"),
                "UpdateVisual 호출(EquipAllyItem 동일 규약).");
            Assert.That(src, Does.Contain("GuardVisualAttachSystem.RequestRefreshFor(this);"),
                "씬 시각 즉시 재부착 트리거(EquipAllyItem 동일).");
            Assert.That(src, Does.Contain("DropEquippedItems/DropEquippedSlot은 사망 드롭 전용"),
                "DropEquipped* 재사용 금지 규약 주석(사망 드롭 전용 — LootBasket 경유).");
            Assert.That(src, Does.Contain("인벤 반환(AddItem)은 호출측 책임"),
                "인벤 AddItem은 호출측 규약(해제 메서드 비소비).");
        }

        // ───────────────────────── ④ 기어 슬롯 클릭 → 해제 → 인벤 복귀 ─────────────────────────

        [Test]
        public void GearSlot_Click_UnequipsToInventory()
        {
            var src = System.IO.File.ReadAllText(WinSrc);
            Assert.That(src, Does.Contain("if (evt.button == 0) TryUnequipGear(gearIndex);"),
                "장비 슬롯(_gearSlots) PointerDownEvent 좌클릭 → 해제 핸들러.");
            Assert.That(src, Does.Contain("if (slotIndex < 0 || slotIndex >= 5) return;"),
                "비지원 4종(방독면/분사기/물약/반지·목걸이 = 5-9) 무반응.");
            Assert.That(src, Does.Contain("_guard.UnequipSlot(EquipSlotLabels[slotIndex])"),
                "라벨 매핑 해제 호출(투구/갑옷/신발/방패/무기).");
            Assert.That(src, Does.Contain("if (removed == null) return;   // 빈 슬롯 — 무반응"),
                "빈 슬롯 무반응.");
            Assert.That(src, Does.Contain("if (!inv.AddItem(removed))"),
                "해제 장비 인벤 복귀(AddItem 실패 = 가득 참 분기 존재).");
            Assert.That(src, Does.Contain("RestoreUnequipped(removed, EquipSlotLabels[slotIndex])"),
                "인벤 가득 실패 시 슬롯 원복 롤백(데이터 손실 방지).");
            Assert.That(src, Does.Contain("private void RestoreUnequipped(PlayerInventory.ItemData item, string slotLabel)"),
                "롤백 메서드 — UnequipSlot 6슬롯 매핑 미러.");
            Assert.That(src, Does.Contain("RefreshData();                 // 기어 + 배낭 갱신"),
                "갱신 1-2: 기어 + 배낭.");
            Assert.That(src, Does.Contain("CaptureOnce();                 // 초상화 재스냅샷"),
                "갱신 3: 초상화 재스냅샷.");
        }

        [Test]
        public void EquipSlotLabels_FigmaOrder_RealSlotsFirst()
        {
            var src = System.IO.File.ReadAllText(WinSrc);
            Assert.That(src, Does.Contain("private static readonly string[] EquipSlotLabels = { \"투구\", \"갑옷\", \"신발\", \"방패\", \"무기\", \"방독면\", \"분사기\", \"물약\", \"반지\", \"목걸이\" };"),
                "10슬롯 라벨 피그마 84:4 순서 유지(0-4 실데이터 / 5-9 비지원) — 슬롯 생성과 해제 매핑 공용.");
        }

        // ───────────────────────── 202차 무충돌 가드 ─────────────────────────

        [Test]
        public void EquipAllyItem_SignatureUnchanged_202PinsIntact()
        {
            var src = System.IO.File.ReadAllText(GpSrc);
            Assert.That(src, Does.Contain("public bool EquipAllyItem(PlayerInventory.ItemData item)"),
                "EquipAllyItem 시그니처 무변경(202차 테스트 무충돌).");
            Assert.That(src, Does.Contain("prev = WeaponItem; WeaponItem = item; slotLabel = \"무기\";"),
                "202차 핀 유지 — 무기 슬롯 교체.");
            Assert.That(src, Does.Contain("if (prev != null) inv.AddItem(prev);"),
                "202차 핀 유지 — 이전 장비 인벤 반환.");
        }
    }
}
