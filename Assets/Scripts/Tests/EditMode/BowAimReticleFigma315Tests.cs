using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 Figma 315:64] BowAimReticleUTK 정합 계약 핀 — 소스 문자열 핀(StatusEffectBarFigma315Tests 선례).
    /// 단일 소스: Figma 프레임 315:64 "활 조준 리티클"(200×200) — docs/figma_gap_251/creation-log.md §315:64 진실치.
    ///  ① HUD 앵커 예외 — 등배수 디자인공간(ApplyDesignSpace) 미적용: 모달 창이 아닌 화면 좌표
    ///     마우스 추적 오버레이(StatusEffectBarUTK [315:50] HUD 예외 선례) — 추적 배치 로직 무손상
    ///  ② 치수/좌표 토큰 — CenterDot 20×20 @(90,90) · PowerRing 56×56 @(72,72) · Bracket 반경 66(BaseOffset) ·
    ///     ArrowCount @(146,18) 16/700(구 14.4 → 16 수리)
    ///  ③ 색 토큰 — 링 스트로크 #58A6FF(UTKTheme.Accent 단일 소스) · 카운트 텍스트 #F0F6FC(UTKTheme.TextMain).
    ///     도트/브래킷은 베이크 PNG(UI/ReticleDot·ReticleBracket*) 소유색 — 실측 Δ: ReticleDot 32² 순백(255,255,255),
    ///     ReticleBracket 64² 연청(194,222,255)@α≈0.43 vs Figma #F0F6FC@0.9 — PNG 교체는 별도 승인 사항(기록만)
    ///  ④ 동작 무손상 — 55% 브래킷 수렴(66→29.7, Figma 노트 "66→36"은 주석 근사 Δ) · 0.4s 릴리즈 페이드 ·
    ///     16ms BowAimState 폴링 · 마우스 추적 · 파워 링/화살 개수 갱신 전부 유지
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class BowAimReticleFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/BowAimReticleUTK.cs";

        static string Src() => System.IO.File.ReadAllText(SrcPath);

        // ── ① HUD 앵커 예외 — ApplyDesignSpace 미적용(마우스 추적 오버레이) ──
        [Test]
        public void C1_HudOverlay_Exception_NotDesignSpace()
        {
            string src = Src();
            Assert.That(src, Does.Contain("RootSize = 200f"), "[315:64] 본체 200×200 — HUD 오버레이 원좌표.");
            Assert.That(src, Does.Contain("HUD 앵커 예외"),
                "[315:64] HUD 예외 근거 주석 핀 — StatusEffectBarUTK [315:50] 선례 승계.");
            Assert.That(src, Does.Not.Contain(".ApplyDesignSpace"),
                "[315:64] ApplyDesignSpace 호출 부재 — 마우스 추적 오버레이는 scale 환산 없이 화면 픽셀 1:1 정합.");
            Assert.That(src, Does.Contain("style.position = Position.Absolute"),
                "[315:64] 절대 좌표 추적 앵커 유지 — 창 박스/디자인공간 경로 부재.");
            Assert.That(src, Does.Contain("PositionAtScreenPoint(root, screen)"),
                "[315:64] 마우스 추적 배치 로직 무손상 — 스크린점→패널 배치 단일 경로 유지.");
        }

        // ── ② 치수/좌표 토큰(도트/링/브래킷 반경/카운트) ──
        [Test]
        public void C2_Geometry_FigmaPins()
        {
            string src = Src();
            Assert.That(src, Does.Contain("makeIcon(dotTex, 20f)"), "[315:66] CenterDot 20×20.");
            Assert.That(src, Does.Contain("CenterX - 10f"), "[315:66] 도트 x=90(100-10).");
            Assert.That(src, Does.Contain("CenterY - 10f"), "[315:66] 도트 y=90(100-10).");
            Assert.That(src, Does.Contain("_ring.style.width = 56f"), "[315:65] PowerRing 56×56.");
            Assert.That(src, Does.Contain("_ring.style.left = CenterX - 28f"), "[315:65] 링 x=72(100-28).");
            Assert.That(src, Does.Contain("_ring.style.top = CenterY - 28f"), "[315:65] 링 y=72(100-28).");
            Assert.That(src, Does.Contain("BaseOffset = 66f"),
                "[315:67~70] 브래킷 반경 66(파워 0 최외곽 — Figma 브래킷 프레임 x/y=34=100-66 직결).");
            Assert.That(src, Does.Contain("CenterX + 46f"), "[315:71] 카운트 x=146(100+46).");
            Assert.That(src, Does.Contain("CenterY - 82f"), "[315:71] 카운트 y=18(100-82).");
            Assert.That(src, Does.Contain("style.fontSize = 16f"), "[315:71] ArrowCount 16px(구 14.4 수리).");
            Assert.That(src, Does.Not.Contain("style.fontSize = 14.4f"),
                "[315:71] 구 폰트 14.4 잔존 금지 — Figma 토큰 16으로 일원화.");
        }

        // ── ③ 색 토큰(링 #58A6FF / 텍스트 #F0F6FC / PNG 소유색 기록) ──
        [Test]
        public void C3_Color_TokenPins()
        {
            string src = Src();
            Assert.That(src, Does.Contain("UTKTheme.Accent"),
                "[315:65] 파워 링 = #58A6FF(UTKTheme.Accent 단일 소스 — 알파 0.92 기존 유지).");
            Assert.That(src, Does.Contain("UTKTheme.TextMain"),
                "[315:71] 카운트 텍스트 = #F0F6FC(UTKTheme.TextMain 단일 소스).");
            Assert.That(src, Does.Contain("unityFontStyleAndWeight = FontStyle.Bold"),
                "[315:71] ArrowCount 700 = Bold.");
            Assert.That(src, Does.Contain("Resources.Load<Texture2D>(\"UI/ReticleDot\")"),
                "[315:66] 도트 시각은 베이크 PNG 소유 — 색 Δ(순백 vs #F0F6FC)는 기록, 교체는 별도 승인.");
            Assert.That(src, Does.Contain("Resources.Load<Texture2D>(\"UI/ReticleBracketTL\")"),
                "[315:67~70] 브래킷 시각은 베이크 PNG 소유 — L자 근사/색 Δ 기록, 교체는 별도 승인.");
        }

        // ── ④ 동작 무손상(수렴/페이드/폴링/추적/갱신) ──
        [Test]
        public void C4_Behavior_Preserved()
        {
            string src = Src();
            Assert.That(src, Does.Contain("BaseOffset * (1f - power * 0.55f)"),
                "55% 브래킷 수렴 유지 — Figma 노트 '66→36'은 주석 근사(코드 계약 우선, Δ 기록).");
            Assert.That(src, Does.Contain("FadeMs = 400f"), "[315:72 노트] 릴리즈 0.4s 페이드 유지.");
            Assert.That(src, Does.Contain("schedule.Execute(UpdateTick).Every(16)"),
                "16ms BowAimState 폴링 유지.");
            Assert.That(src, Does.Contain("_ring.Fraction = BowAimState.Power"),
                "파워 링 값 갱신 유지(드로 파워 0→1 시계방향 fill).");
            Assert.That(src, Does.Contain("GetNextArrowType()"),
                "화살 개수/티어 갱신 유지(×N · ◆/● 티어 표기).");
            Assert.That(src, Does.Contain("UpdatePosition();"),
                "마우스 추적 갱신 유지 — 16ms 틱마다 스크린점 재배치.");
        }
    }
}
