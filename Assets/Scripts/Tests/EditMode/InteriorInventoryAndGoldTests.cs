using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [실내 플레이테스트 2건] 소스 계약 테스트 — 문자열 어서션 원칙(InteriorInteractionTests 선례).
    /// ① I키 인벤 창 개방 체인 — EnsureInventoryUi(레거시 InventoryWindow + UIInventoryHotkey 부착 +
    ///    UTKWireUp.Wire 리플렉션 호출, Test_10 종단 동일).
    /// ② 건설 자재 ×10 상향 + 골드 시드 — TryPlace 소비처(재료 5종 + 시공 골드 def.goldCost +
    ///    음식점 허가세 permitFee) 전량 보장.
    /// </summary>
    public sealed class InteriorInventoryAndGoldTests
    {
        private const string PlaytestPath = "Assets/Scripts/Systems/PlayerCastleInteriorPlaytest.cs";

        [Test]
        public void InteriorPlaytest_InventoryUiChain_ReflectionWired()
        {
            // [인벤부트] 씬 부트 Mono 1건뿐인 실내 씬의 I키 발화자 부재 수리 — EnsureInventoryUi 체인.
            // Systems asmdef은 UI 참조 불가(순환)라 리플렉션 경유가 계약(Test_10 InvokeUtkStatic 선례).
            string src = System.IO.File.ReadAllText(PlaytestPath);
            Assert.That(src, Does.Contain("private static void EnsureInventoryUi(GameObject player)"),
                "실내 씬 인벤 UI 부트 진입점(EnsureInventoryUi) 존재.");
            Assert.That(src, Does.Contain("\"ProjectName.UI.InventoryWindow\""),
                "레거시 InventoryWindow 리플렉션 취득 — Systems는 UI 직접 참조 불가.");
            Assert.That(src, Does.Contain("\"ProjectName.UI.UIInventoryHotkey\""),
                "I키 핫키 리플렉션 취득 — 발화자(UIInventoryHotkey.Update) 부재가 I키 무음의 확정 원인.");
            Assert.That(src, Does.Contain("AddComponent(windowType)"),
                "레거시 InventoryWindow 부착(Instance 부재 시) — Awake 자가 핫키 등록 체인 진입.");
            Assert.That(src, Does.Contain("AddComponent(hotkeyType)"),
                "핫키 직접 부착 폴백(Awake 자가 등록 누락 대비) — Bind 생략 시 Instance 폴백 토글.");
            Assert.That(src, Does.Contain("InvokeUtkStatic(uiAsm, \"ProjectName.UI.Toolkit.UTKWireUp\", \"Wire\")"),
                "UTKWireUp.Wire 리플렉션 호출 — Test_10 종단(TestTerritoryCombatSetup:2620)과 동일 타입·메서드.");
        }

        [Test]
        public void InteriorPlaytest_ConstructionGrant_TimesTenAndGoldSeed()
        {
            // [재료지급 ×10 + 골드] 건설 배치 확정(TryPlace) 소비처 전량 보장 — 재료 5종 ×10 배율 상수화 +
            // PlayerStats.AddGold 골드 시드(1회성 가드 편입).
            string src = System.IO.File.ReadAllText(PlaytestPath);
            Assert.That(src, Does.Contain("GrantWoodAmount = 120").And.Contain("GrantStoneAmount = 80")
                .And.Contain("GrantIronAmount = 60").And.Contain("GrantLeatherAmount = 40")
                .And.Contain("GrantCrystalAmount = 20"),
                "건설 자재 5종 ×10 상향 — 설계도 최대 요구(나무 12/돌 8/철 6/가죽 4/수정 2) 배율.");
            Assert.That(src, Does.Contain("PlaytestSeedGold = 10000"),
                "골드 시드 상수 — 시공 골드(def.goldCost)·허가세 반복 소비 가능 금액.");
            Assert.That(src, Does.Contain("stats.AddGold(PlaytestSeedGold, PlaytestSeedGoldSource)"),
                "골드 지급 — PlayerStats.AddGold(int, source) 실측 경로(Test_10 시드 선례 동일).");
            Assert.That(src, Does.Contain("inv.AddItem(PlayerInventory.Mat_Wood, GrantWoodAmount)"),
                "재료 지급은 상수 경유 — 리터럴 산개 금지.");
            Assert.That(src, Does.Contain("_constructionMaterialsGranted"),
                "1회성 가드 유지 — 셋업 재호출 시 재료·골드 중복 지급 차단.");
            Assert.That(src, Does.Not.Contain("나무 60/돌 40"),
                "구 지급 로그 리터럴 잔존 금지 — 상수 기반 로그로 대체.");
        }
    }
}
