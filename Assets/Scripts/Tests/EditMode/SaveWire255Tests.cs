using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [255차 P2-SAVE — 세이브 UI 개방 경로 계약] ESC 세이브 버튼 배선 + 개방 경로 진단 선심 4종 + bed-null 가드 소스핀.
    /// 진실원: docs/figma_gap_255/truth-values.md §4 · docs/255_ROUND_PLAN.md Phase 2.
    /// 소스 계약(문자열 어서션) — InteriorInteractionTests/EscMenuFigma314Tests 선례.
    /// </summary>
    public class SaveWire255Tests
    {
        private const string EscMenuPath = "Assets/Scripts/UI/Toolkit/EscMenuUTK.cs";
        private const string SleepPanelPath = "Assets/Scripts/UI/Toolkit/SleepPanelUTK.cs";
        private const string InteractionPanelPath = "Assets/Scripts/UI/Toolkit/InteractionPanelUTK.cs";
        private const string BedPath = "Assets/Scripts/Systems/Bed.cs";
        private const string UtkWirePath = "Assets/Scripts/UI/Toolkit/UTKWireUp.cs";

        [Test]
        public void EscMenu_SaveButton_WiresToSleepPanel()
        {
            // [255차 P2-SAVE] ESC "💾 세이브" — 314:7~11 5버튼(y=104~392) 인덱스 보존 아래 index 5 추가.
            string src = System.IO.File.ReadAllText(EscMenuPath);
            Assert.That(src, Does.Contain("AddSpecButton(\"Btn-Save\", \"💾 세이브\", OnSaveClicked, ChipBg, TextMain, 5)"),
                "[255차 P2-SAVE] ESC 세이브 버튼(Btn-Save) 배치 — 기존 5버튼 인덱스 재배열 금지.");
            Assert.That(src, Does.Contain("SleepPanelUTK.Open(null)"),
                "[255차 P2-SAVE] 세이브 클릭 = SleepPanelUTK 개방(bed=null 허용 직접 개방).");
            Assert.That(src, Does.Contain("[255차 P2-SAVE] 세이브(Btn-Save)"),
                "[255차 P2-SAVE] OnSaveClicked 마커 주석.");
        }

        [Test]
        public void OpenPath_DiagnosticLogs_FourHops()
        {
            // [255차 P2-SAVE] 개방 경로 진단 선심 4종 — 잠자기 → Bed.OnInteract → UTKWire → SleepPanelUTK.Open.
            string interaction = System.IO.File.ReadAllText(InteractionPanelPath);
            Assert.That(interaction, Does.Contain("[255차][세이브E] 잠자기 버튼 발화"),
                "고리 1 — InteractionPanelUTK 잠자기 핸들러.");
            string bed = System.IO.File.ReadAllText(BedPath);
            Assert.That(bed, Does.Contain("[255차][세이브E] Bed.OnInteract"),
                "고리 2 — Bed.OnInteract 진입.");
            string wire = System.IO.File.ReadAllText(UtkWirePath);
            Assert.That(wire, Does.Contain("[255차][세이브E] UTKWire 침대 → SleepPanelUTK 개방"),
                "고리 3 — UTKWireUp 구독 → SleepPanelUTK 위임.");
            string sleep = System.IO.File.ReadAllText(SleepPanelPath);
            Assert.That(sleep, Does.Contain("[255차][세이브E] SleepPanelUTK.Open bed="),
                "고리 4 — SleepPanelUTK.Open 진입(bed=<null|name>).");
        }

        [Test]
        public void SleepPanel_BedNull_Guards()
        {
            // [255차 P2-SAVE] bed=null 개방 가드 — 수면 실행 버튼 비활성(null bed 수면 경로 유입 금지), SaveAtBed 기존 가드 유지.
            string src = System.IO.File.ReadAllText(SleepPanelPath);
            Assert.That(src, Does.Contain("sleepStartBtn.SetEnabled(!string.IsNullOrEmpty(bedName) && !_busy)"),
                "[255차 P2-SAVE] bed=null → \"저장 후 수면 시작\" 비활성(수면 실행 경로 null bed 전달 금지).");
            Assert.That(src, Does.Contain("Debug.LogWarning(\"[SleepPanelUTK] 세이브 실패: 현재 침대 참조 없음\")"),
                "[255차 P2-SAVE] SaveAtBed bed null 가드(기존) 생존.");
            Assert.That(src, Does.Contain("[255차 P2-SAVE] bed 없는 개방"),
                "[255차 P2-SAVE] RefreshData 가드 마커 주석.");
        }

        [Test]
        public void SleepPanel_SaveSlots_BindSaveManager()
        {
            // [255차 P2-SAVE] 수동 슬롯 5개 → SaveManager.Save(slotIndex) 바인딩 1점 확인(ESC 개방 경로에서도 유효).
            string src = System.IO.File.ReadAllText(SleepPanelPath);
            Assert.That(src, Does.Contain("SaveManager.Instance.Save(i);"),
                "[255차 P2-SAVE] 수동 슬롯 저장 — SaveManager.Save(slotIndex 0~4) 바인딩.");
            Assert.That(src, Does.Contain("SaveManager.Instance.AutoSave()"),
                "[255차 P2-SAVE] 자동 저장 경로(SleepAutoSaveToggle/SaveAtBed) 바인딩.");
        }
    }
}
