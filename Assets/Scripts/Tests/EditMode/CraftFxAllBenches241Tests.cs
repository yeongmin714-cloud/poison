using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [241차] 크래프트 연출 전 창 배선 계약테스트 — CraftCompletionFxPlayer 공용 플레이어의 4창(연금/대장/제작/요리) 공용화.
    /// 실제 연출은 Play 영역 — EditMode에서는 소스계약만 검증(기존 관례 동일).
    ///  ① CraftingWindowUTK StartCraftFx 디스패처 존재 + 성공/실패 3변형(앰버/레드/짙은 레드) 매핑
    ///  ② CraftingWindowUTK 로직선행 — 연출 호출이 제작 스위치 로직 뒤, RefreshDisplay 이전 배치
    ///  ③ CookingWindowUTK PlaySuccess 배선 존재(성공 전용 — 판정 후 실패 분기 없음) + 로직(RefreshAll) 선행
    ///  ④ 플레이어 4창 공용 — CraftBenchBaseUTK/CraftingWindowUTK/CookingWindowUTK 3파일 모두 플레이어 토큰 포함
    /// </summary>
    public class CraftFxAllBenches241Tests
    {
        private const string PlayerSourcePath = "Assets/Scripts/UI/Toolkit/CraftCompletionFxPlayer.cs";
        private const string BaseSourcePath = "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs";
        private const string CraftingSourcePath = "Assets/Scripts/UI/Toolkit/CraftingWindowUTK.cs";
        private const string CookingSourcePath = "Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs";

        [Test]
        public void CraftFx241_CraftingWindow_StartCraftFxDispatcherWithSuccessAndFailMapping()
        {
            // ① StartCraftFx 디스패처 존재 + Success/실패 3종 매핑(PlaySuccess 1회 + PlayFailure 3변형)
            string src = System.IO.File.ReadAllText(CraftingSourcePath);
            int idx = src.IndexOf("private void StartCraftFx(CraftResult result)", System.StringComparison.Ordinal);
            Assert.That(idx, Is.GreaterThanOrEqualTo(0), "StartCraftFx(CraftResult) 디스패처 존재");
            int end = src.IndexOf("\n        ///", idx + 1, System.StringComparison.Ordinal);
            if (end < 0) end = src.Length;
            string dispatcher = src.Substring(idx, end - idx);
            Assert.That(dispatcher, Does.Contain("case CraftResult.Success:"), "성공 케이스 매핑");
            Assert.That(dispatcher, Does.Contain("PlaySuccess"), "성공 → PlaySuccess 위임");
            Assert.That(dispatcher, Does.Contain("case CraftResult.Fail_MaterialPreserved:"), "앰버 실패 케이스 매핑");
            Assert.That(dispatcher, Does.Contain("CraftFailVariant.MaterialPreserved"), "앰버 변형 매핑 — 재료 보존");
            Assert.That(dispatcher, Does.Contain("case CraftResult.Fail_MaterialDestroyed:"), "레드 실패 케이스 매핑");
            Assert.That(dispatcher, Does.Contain("CraftFailVariant.MaterialDestroyed"), "레드 변형 매핑 — 일부 소멸");
            Assert.That(dispatcher, Does.Contain("case CraftResult.Fail_Burned:"), "짙은 레드 실패 케이스 매핑");
            Assert.That(dispatcher, Does.Contain("CraftFailVariant.Burned"), "짙은 레드 변형 매핑 — 전소");
        }

        [Test]
        public void CraftFx241_CraftingWindow_FxCallAfterLogicBeforeRefreshDisplay()
        {
            // ② 로직선행 — StartCraftFx(result)가 제작 판정/스위치 로직 전부 뒤, RefreshDisplay 이전 배치
            string src = System.IO.File.ReadAllText(CraftingSourcePath);
            int methodStart = src.IndexOf("private void ExecuteCraftForSelected()", System.StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0), "ExecuteCraftForSelected 존재");
            int methodEnd = src.IndexOf("\n        ///", methodStart + 1, System.StringComparison.Ordinal);
            if (methodEnd < 0) methodEnd = src.Length;
            string body = src.Substring(methodStart, methodEnd - methodStart);

            int judgeIdx = body.IndexOf("CraftSuccessSystem.ExecuteCraft(", System.StringComparison.Ordinal);
            int lastLogicIdx = body.IndexOf("모든 재료가 전소했다!", System.StringComparison.Ordinal);
            int fxIdx = body.IndexOf("StartCraftFx(result);", System.StringComparison.Ordinal);
            int refreshIdx = body.IndexOf("RefreshDisplay();", System.StringComparison.Ordinal);
            Assert.That(judgeIdx, Is.GreaterThanOrEqualTo(0), "제작 판정 호출 존재");
            Assert.That(lastLogicIdx, Is.GreaterThanOrEqualTo(0), "스위치 최종 로직(전소 토스트) 존재");
            Assert.That(fxIdx, Is.GreaterThanOrEqualTo(0), "연출 디스패치 호출 존재");
            Assert.That(refreshIdx, Is.GreaterThanOrEqualTo(0), "RefreshDisplay 호출 존재");
            Assert.That(fxIdx, Is.GreaterThan(judgeIdx), "연출 호출이 제작 판정 뒤(로직선행)");
            Assert.That(fxIdx, Is.GreaterThan(lastLogicIdx), "연출 호출이 스위치 로직(성공/실패 3변형 전부) 뒤(순수 장식 — 로직 결합 금지)");
            Assert.That(refreshIdx, Is.GreaterThan(fxIdx), "연출 디스패치가 RefreshDisplay 이전 배치(241차 착지 순서 유지)");
        }

        [Test]
        public void CraftFx241_CookingWindow_PlaySuccessWiredAfterLogic()
        {
            // ③ 요리 창 성공 전용 배선 — 로직(RefreshAll 포함) 전부 실행 후 PlaySuccess. 판정 후 실패 분기 없음(미매칭은 로직 전 사전 리턴).
            string src = System.IO.File.ReadAllText(CookingSourcePath);
            int methodStart = src.IndexOf("private void OnCookClicked()", System.StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0), "OnCookClicked 존재");
            int methodEnd = src.IndexOf("private void SetMessage(", methodStart + 1, System.StringComparison.Ordinal);
            Assert.That(methodEnd, Is.GreaterThan(methodStart), "OnCookClicked 본문 종료 감지");
            string body = src.Substring(methodStart, methodEnd - methodStart);

            int logicIdx = body.IndexOf("RefreshAll();", System.StringComparison.Ordinal);
            int fxIdx = body.IndexOf("_craftFx.PlaySuccess(this, _slotCells, _craftPanel, _resultCell);", System.StringComparison.Ordinal);
            Assert.That(logicIdx, Is.GreaterThanOrEqualTo(0), "요리 로직 RefreshAll 존재");
            Assert.That(fxIdx, Is.GreaterThanOrEqualTo(0), "요리 성공 3페이즈 PlaySuccess 배선 존재");
            Assert.That(fxIdx, Is.GreaterThan(logicIdx), "PlaySuccess가 로직(차감/지급/슬롯 해제/RefreshAll) 전부 뒤(순수 장식 — 로직 결합 금지)");
            Assert.That(body, Does.Contain("AddExp(10)"), "요리 EXP 지급 로직 존재(성공 확정 지점)");

            // 위생 — 창 닫힘 정리 위임
            Assert.That(src, Does.Contain("protected override void OnWindowClosed()"), "요리 창 OnWindowClosed 오버라이드 존재");
            Assert.That(src, Does.Contain("_craftFx.Cleanup(_slotCells, _craftPanel, _resultCell);"), "창 닫힘 Cleanup 플레이어 위임 존재");
        }

        [Test]
        public void CraftFx241_PlayerSharedByAllBenchWindows()
        {
            // ④ 플레이어 4창 공용 — 3파일 모두 CraftCompletionFxPlayer 토큰 포함(연금/대장 베이스 + 제작 + 요리)
            string playerSrc = System.IO.File.ReadAllText(PlayerSourcePath);
            Assert.That(playerSrc, Does.Contain("public void PlaySuccess("), "플레이어 성공 연출 진입점 존재");
            Assert.That(playerSrc, Does.Contain("public void PlayFailure("), "플레이어 실패 연출 진입점 존재");
            Assert.That(playerSrc, Does.Contain("public void Cleanup("), "플레이어 정리 진입점 존재");

            string baseSrc = System.IO.File.ReadAllText(BaseSourcePath);
            Assert.That(baseSrc, Does.Contain("CraftCompletionFxPlayer"), "베이스(연금/대장) 플레이어 토큰");
            Assert.That(baseSrc, Does.Contain("StartCraftFailFx"), "베이스 실패 분기 연출 위임(사용자 지시 2026-12-02 승인)");

            string craftingSrc = System.IO.File.ReadAllText(CraftingSourcePath);
            Assert.That(craftingSrc, Does.Contain("CraftCompletionFxPlayer"), "제작 창 플레이어 토큰");

            string cookingSrc = System.IO.File.ReadAllText(CookingSourcePath);
            Assert.That(cookingSrc, Does.Contain("CraftCompletionFxPlayer"), "요리 창 플레이어 토큰");
        }
    }
}
