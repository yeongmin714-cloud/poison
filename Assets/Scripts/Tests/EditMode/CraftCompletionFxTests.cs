using System;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [제작완료 연출] 계약테스트 — CraftCompletionFxPlayer 3페이즈 완료/실패 연출(빛 차오름 → 번쩍 → 조합품 등장).
    /// [241차] 연출 본체가 공용 플레이어(CraftCompletionFxPlayer)로 이관됨에 따라 시간/색 상수·오버레이 계약 핀도
    /// CraftBenchBaseUTK → 플레이어 파일 기준으로 이관한다. 실패 분기 계약은 진화(사용자 지시 2026-12-02 승인):
    /// 구 "실패 분기 연출 없음" 핀을 반전하여 실패 분기의 StartCraftFailFx 호출 존재를 핀한다.
    /// 실제 페이즈 애니는 Play 영역 — EditMode에서는 로직/소스계약만 검증(기존 관례 동일).
    ///  ① 골드/화이트 시간 상수 소스계약 — 플레이어 파일 기준(0.12/0.3/0.72/0.35/0.85/0.84/0.25 + #D4AF37 · 16ms 드라이버)
    ///  ② [241차 반전] ExecuteCraft 실패 분기에 StartCraftFailFx 호출 존재(사용자 지시 2026-12-02 승인 기록 포함)
    ///  ③ 로직선행 계약 — 성공 연출 호출이 OnCraftSuccess/RebuildBook/RefreshStorage 뒤
    ///  ④ 플래시/글로우 오버레이 pickingMode.Ignore + 결과 팝 scale 원복(1,1) — 플레이어 파일 기준
    ///  ⑤ 벡터메시 금지(84차 계약) — CreateMesh/Mesh( 소스 부재 — 플레이어 파일 기준
    ///  ⑥ [241차 신설] 실패 3변형 색/시간 상수 존재(앰버/레드/짙은 레드)
    /// </summary>
    public class CraftCompletionFxTests
    {
        private const string PlayerSourcePath = "Assets/Scripts/UI/Toolkit/CraftCompletionFxPlayer.cs";
        private const string BaseSourcePath = "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs";

        [Test]
        public void CraftCompletionFx_TimeConstants_GoldAndWhitePhaseTimingsPresent()
        {
            // [241차] 상수 단일 진실원이 플레이어 파일로 이관 — 베이스 소스가 아닌 플레이어 기준으로 핀
            string src = System.IO.File.ReadAllText(PlayerSourcePath);
            Assert.That(src, Does.Contain("0.12f"), "페이즈 A 슬롯당 스태거 0.12s");
            Assert.That(src, Does.Contain("0.3f"), "페이즈 A 슬롯당 글로우 인/아웃 0.3s");
            Assert.That(src, Does.Contain("0.72f"), "페이즈 B 번쩍 시작 시점 0.72s");
            Assert.That(src, Does.Contain("0.35f"), "페이즈 B 플래시 페이드아웃 0.35s");
            Assert.That(src, Does.Contain("0.85f"), "페이즈 B 플래시 알파 스파이크 0.85");
            Assert.That(src, Does.Contain("0.84f"), "페이즈 C 결과 등장 시점 0.84s");
            Assert.That(src, Does.Contain("0.25f"), "페이즈 C 결과 스케일업 0.25s");
            Assert.That(src, Does.Contain("#D4AF37"), "프로젝트 골드 #D4AF37");
            Assert.That(src, Does.Contain("TickMs = 16L"), "16ms 애니메이션 드라이버 상수(schedule.Execute().Every(TickMs))");
        }

        [Test]
        public void CraftCompletionFx_FailBranch_CallsStartCraftFailFx()
        {
            // [241차 반전] 구 계약("실패 분기 연출 없음")은 사용자 지시(2026-12-02 승인)로 진화 —
            // 실패 분기가 StartCraftFailFx를 호출하는 것을 핀한다(승인 기록 주석 동반).
            string body = ReadExecuteCraftBody();
            int elseIdx = body.IndexOf("else", StringComparison.Ordinal);
            Assert.That(elseIdx, Is.GreaterThanOrEqualTo(0), "ExecuteCraft 실패 분기(else) 존재");

            string failureBranch = body.Substring(elseIdx);
            Assert.That(failureBranch, Does.Contain("StartCraftFailFx"),
                "실패 분기 연출 — StartCraftFailFx 호출 존재(사용자 지시 2026-12-02 승인)");
            Assert.That(failureBranch, Does.Contain("2026-12-02"),
                "실패 분기 연출 추가 승인 기록 주석(사용자 지시 2026-12-02) 존재");

            // 성공 연출 호출은 성공 판정 지역 변수 조건부로만 존재(기존 흐름 유지)
            Assert.That(body, Does.Contain("bool craftSucceeded = TryCraft("),
                "TryCraft 성공 판정이 지역 변수로 분기됨(기존 흐름 동일)");
            Assert.That(body, Does.Contain("if (craftSucceeded) StartCraftCompletionFx();"),
                "성공 연출 호출은 성공 조건부 전용");
        }

        [Test]
        public void CraftCompletionFx_LogicBeforeFx_OnCraftSuccessAndRefreshStoragePrecedeFxCall()
        {
            string body = ReadExecuteCraftBody();
            int logicIdx = body.IndexOf("OnCraftSuccess();", StringComparison.Ordinal);
            int bookIdx = body.IndexOf("RebuildBook();", StringComparison.Ordinal);
            int storageIdx = body.IndexOf("RefreshStorage();", StringComparison.Ordinal);
            int fxIdx = body.IndexOf("StartCraftCompletionFx();", StringComparison.Ordinal);
            int failFxIdx = body.IndexOf("StartCraftFailFx();", StringComparison.Ordinal);
            Assert.That(logicIdx, Is.GreaterThanOrEqualTo(0), "성공 분기 OnCraftSuccess 존재");
            Assert.That(bookIdx, Is.GreaterThanOrEqualTo(0), "로직 RebuildBook 존재");
            Assert.That(storageIdx, Is.GreaterThanOrEqualTo(0), "로직 RefreshStorage 존재");
            Assert.That(fxIdx, Is.GreaterThanOrEqualTo(0), "성공 경로 연출 호출 존재");
            Assert.That(failFxIdx, Is.GreaterThanOrEqualTo(0), "실패 경로 연출 호출 존재");
            Assert.That(fxIdx, Is.GreaterThan(logicIdx), "OnCraftSuccess가 성공 연출 호출보다 앞선 순서");
            Assert.That(fxIdx, Is.GreaterThan(bookIdx), "RebuildBook이 성공 연출 호출보다 앞선 순서");
            Assert.That(fxIdx, Is.GreaterThan(storageIdx),
                "RebuildBook/RefreshStorage 로직 완전 실행 후 연출 시작(순수 장식 — 로직 결합 금지)");
            Assert.That(failFxIdx, Is.GreaterThan(storageIdx),
                "실패 연출 호출도 로직(RebuildBook/RefreshStorage) 완전 실행 후");
        }

        [Test]
        public void CraftCompletionFx_OverlayElements_DeclarePickingModeIgnoreAndScaleRestore()
        {
            // [241차] 오버레이 생성/정리 본체가 플레이어로 이관 — 핀도 플레이어 파일 기준
            string src = System.IO.File.ReadAllText(PlayerSourcePath);
            Assert.That(src, Does.Contain("name = \"CraftGlowOverlay\", pickingMode = PickingMode.Ignore"),
                "슬롯 글로우 오버레이 — pickingMode Ignore");
            Assert.That(src, Does.Contain("name = \"CraftFlashOverlay\", pickingMode = PickingMode.Ignore"),
                "조합 영역 화이트 플래시 오버레이 — pickingMode Ignore");
            Assert.That(src, Does.Contain("new Scale(new Vector2(1f, 1f))"),
                "결과 팝 종료 시 scale 원복(1,1)");
        }

        [Test]
        public void CraftCompletionFx_NoVectorMeshUsage()
        {
            // [241차] 벡터메시 금지(84차 계약) 핀 — 플레이어 파일 기준
            string src = System.IO.File.ReadAllText(PlayerSourcePath);
            Assert.That(src, Does.Not.Contain("CreateMesh"), "벡터메시 금지(84차 계약) — CreateMesh 부재");
            Assert.That(src, Does.Not.Contain("Mesh("), "벡터메시 금지(84차 계약) — Mesh( 부재");
        }

        [Test]
        public void CraftCompletionFx_FailVariants_ColorAndTimeConstantsPresent()
        {
            // [241차 신설] 실패 3변형 상수 존재 핀 — 앰버(재료 보존)/레드(일부 소멸)/짙은 레드(전소)
            string src = System.IO.File.ReadAllText(PlayerSourcePath);
            Assert.That(src, Does.Contain("FailPreservedColor"), "앰버 변형 색 상수 — 재료 보존");
            Assert.That(src, Does.Contain("FailDestroyedColor"), "레드 변형 색 상수 — 일부 소멸");
            Assert.That(src, Does.Contain("FailBurnedColor"), "짙은 레드 변형 색 상수 — 전소");
            Assert.That(src, Does.Contain("#D4A017"), "앰버 #D4A017");
            Assert.That(src, Does.Contain("#CC3333"), "레드 #CC3333");
            Assert.That(src, Does.Contain("#991111"), "짙은 레드 #991111");
            Assert.That(src, Does.Contain("FailPreservedFlashSec"), "앰버 플래시 시간 상수");
            Assert.That(src, Does.Contain("FailDestroyedFlashSec"), "레드 플래시 시간 상수");
            Assert.That(src, Does.Contain("FailBurnedFlashSec"), "짙은 레드 플래시 시간 상수");
        }

        /// <summary>ExecuteCraft 메서드 본문 추출 — 소스계약 판정 범위를 메서드로 한정.</summary>
        private static string ReadExecuteCraftBody()
        {
            string src = System.IO.File.ReadAllText(BaseSourcePath);
            int methodStart = src.IndexOf("private void ExecuteCraft()", StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0), "ExecuteCraft 존재");
            int methodEnd = src.IndexOf("\n    }", methodStart, StringComparison.Ordinal);
            Assert.That(methodEnd, Is.GreaterThan(methodStart), "ExecuteCraft 본문 종료 감지");
            return src.Substring(methodStart, methodEnd - methodStart);
        }
    }
}
