using System.IO;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [274차 B] 프레임리스 2독립창 재구조화 — ConstructionWindowUTK 신계약 소스 핀.
    ///
    /// 원장 239:683 재판독 승계 계약을 소스 어서션으로 고정한다:
    ///  · 창 루트 — 컨테이너 투명 프레임(fill 0,0,0,0) + Frameless 크롬, FigmaRootBg 불투명 상수 소멸.
    ///  · 글래스 크롬 철수 — ApplyGlassChrome 정의/호출/공용 헬퍼 적용 소멸.
    ///  · 헤더바/도움말바 소멸 — BuildHeaderBar/BuildHelpBar 정의 소멸, Left/Right 2독립창 빌드만 잔존.
    ///  · BlueprintBox RT 프리뷰 — _bpRt 생성/카메라 타깃 배선 + LoadCompletedBlueprintGlb GLB 로드 +
    ///    Background.FromRenderTexture 직배선(EventVideoPanelUTK 선례).
    ///  · 수명 계약 — Show 1벌 생성(EnsureBlueprintRtPipeline 멱등)/Hide 해제(TeardownBlueprintRtPipeline —
    ///    RT Release/Destroy 포함 멱등 파괴).
    /// ※ 소스 어서션 전용(순수 로직) — 실측/렌더 판정은 QA EditMode 런 몫.
    /// </summary>
    public sealed class ConstructionWindow274Tests
    {
        private const string SourcePath = "Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs";
        private const string HologramSourcePath = "Assets/Scripts/Systems/ConstructionHologram.cs";

        private static string Src() => File.ReadAllText(SourcePath);
        private static string HoloSrc() => File.ReadAllText(HologramSourcePath);

        [Test]
        public void Window_루트_투명프레임_계약()
        {
            var src = Src();
            // [274차 B] 원장 239:683 재판독 — 컨테이너 루트 fill 투명+보더 0(프레임리스 2독립창).
            Assert.That(src, Does.Contain("[274차 B] 원장 239:683 재판독: 헤더바/도움말바 소멸(컨테이너 투명 프레임 — 2독립창)"),
                "[274차 B] 재판독 근거 주석 존재.");
            Assert.That(src, Does.Contain("UTKWindowChrome.Frameless"),
                "[274차 B] 프레임리스 크롬 — UTKWindowChrome.Frameless ctor 진입.");
            Assert.That(src, Does.Contain("style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f));"),
                "[274차 B] 창 루트 fill 투명(0,0,0,0) — 컨테이너 프레임.");
            Assert.That(src, Does.Contain("style.backgroundImage = new StyleBackground(StyleKeyword.None);"),
                "[274차 B] 창 루트 배경 이미지 해제.");
            Assert.That(src, Does.Not.Contain("private static readonly Color FigmaRootBg"),
                "[274차 B] FigmaRootBg 불투명 루트 상수 소멸(투명 루트 계약).");
            Assert.That(src, Does.Not.Contain("style.backgroundColor = new StyleColor(FigmaRootBg);"),
                "[274차 B] 루트 불투명 #0B0E14 배경 배선 소멸.");
        }

        [Test]
        public void Window_글래스크롬_소멸_계약()
        {
            var src = Src();
            // [274차 B] ApplyGlassChrome() 호출 철수 — 투명 컨테이너 프레임(2독립창)으로 루트 크롬 소멸.
            Assert.That(src, Does.Not.Contain("private void ApplyGlassChrome()"),
                "[274차 B] ApplyGlassChrome 정의 소멸.");
            Assert.That(src, Does.Not.Contain("ApplyGlassChrome();"),
                "[274차 B] ApplyGlassChrome 호출 소멸.");
            Assert.That(src, Does.Not.Contain("UTKTheme.ApplyFigmaGlass(this)"),
                "[274차 B] 루트 글래스 헬퍼 적용 소멸.");
            Assert.That(src, Does.Contain("[274차 B] ApplyGlassChrome() 호출 철수"),
                "[274차 B] 철수 근거 주석 승계.");
        }

        [Test]
        public void Window_헤더도움말바_소멸_2패널_계약()
        {
            var src = Src();
            // [274차 B] 헤더바/도움말바 소멸 — BuildHeaderBar/BuildHelpBar 정의 소멸, 2독립창 빌드만 잔존.
            Assert.That(src, Does.Not.Contain("private void BuildHeaderBar()"),
                "[274차 B] BuildHeaderBar 정의 소멸.");
            Assert.That(src, Does.Not.Contain("private void BuildHelpBar()"),
                "[274차 B] BuildHelpBar 정의 소멸.");
            Assert.That(src, Does.Contain("BuildHeaderBar/BuildHelpBar 정의 소멸"),
                "[274차 B] 소멸 승계 근거 주석 유지.");
            Assert.That(src, Does.Contain("BuildLeftPanel();"),
                "[274차 B] 좌 독립창 빌드 잔존.");
            Assert.That(src, Does.Contain("BuildRightPanel();"),
                "[274차 B] 우 독립창 빌드 잔존.");
        }

        [Test]
        public void BlueprintRt_배선_계약()
        {
            var src = Src();
            // [274차 B] BlueprintBox RT 프리뷰 — _bpRt 생성/카메라 타깃 배선(Show 계약 멱등).
            Assert.That(src, Does.Contain("private RenderTexture _bpRt;"),
                "[274차 B] RT 소유 필드 — 본 창 소유 계약(TerritoryEventCameraSystem 준용).");
            Assert.That(src, Does.Contain("EnsureBlueprintRtPipeline();   // [274차 B] BlueprintBox RT 프리뷰 1벌 생성 — Show 계약(멱등)"),
                "[274차 B] Show 1벌 생성 배선(멱등).");
            Assert.That(src, Does.Contain("_bpRt = new RenderTexture(BpRtWidth, BpRtHeight, 24, RenderTextureFormat.ARGB32);"),
                "[274차 B] RT 생성 — BpRtWidth×BpRtHeight ARGB32.");
            Assert.That(src, Does.Contain("_bpRtCam.targetTexture = _bpRt;"),
                "[274차 B] 전용 카메라 타깃 배선.");
            // [274차 B] GLB 로드 — ConstructionHologram.LoadCompletedBlueprintGlb 재사용(실패 → 벡터 폴백).
            Assert.That(src, Does.Contain("ConstructionHologram.LoadCompletedBlueprintGlb(blueprintId, staging, footprintRadius);"),
                "[274차 B] 완성물 GLB 로드 재사용.");
            Assert.That(HoloSrc(), Does.Contain("public static GameObject LoadCompletedBlueprintGlb(string blueprintId, Vector3 groundPos, float footprintRadius)"),
                "[274차 B] 홀로그램 측 진입점 존재.");
            // [274차 B] RT 직배선 — EventVideoPanelUTK 선례 패턴(Background.FromRenderTexture).
            Assert.That(src, Does.Contain("new StyleBackground(Background.FromRenderTexture(_bpRt));"),
                "[274차 B] RT 프리뷰 직배선.");
        }

        [Test]
        public void BlueprintRt_Hide_해제_계약()
        {
            var src = Src();
            // [274차 B] Hide 계약 — 카메라/헤드라이트/RT/모델 멱등 파괴.
            Assert.That(src, Does.Contain("TeardownBlueprintRtPipeline();        // [274차 B] RT 프리뷰 해제 — Hide 계약"),
                "[274차 B] Hide 경로 해제 호출 배선.");
            Assert.That(src, Does.Contain("private void TeardownBlueprintRtPipeline()"),
                "[274차 B] 해제 메서드 존재.");
            int hideIdx = src.IndexOf("public override void Hide()", System.StringComparison.Ordinal);
            int teardownIdx = src.IndexOf("TeardownBlueprintRtPipeline();", System.StringComparison.Ordinal);
            Assert.That(hideIdx, Is.GreaterThanOrEqualTo(0), "Hide 오버라이드 존재.");
            Assert.That(teardownIdx, Is.GreaterThan(hideIdx),
                "[274차 B] Teardown 호출은 Hide 본문 이후 — Hide 경로 배선.");
            Assert.That(src, Does.Contain("_bpRt.Release();"),
                "[274차 B] RT Release 해제.");
            Assert.That(src, Does.Contain("Object.Destroy(_bpRt);"),
                "[274차 B] RT 파괴.");
            Assert.That(src, Does.Contain("_bpRt = null;"),
                "[274차 B] RT 참조 해제(멱등).");
            Assert.That(src, Does.Contain("_bpRtCam.targetTexture = null;"),
                "[274차 B] 카메라 타깃 해제.");
        }
    }
}
