using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 Figma 315:50] StatusEffectBarUTK 정합 계약 핀 — 소스 문자열 핀(EscMenuFigma314Tests 선례).
    /// 단일 소스: Figma 프레임 315:50 "상태이상 바 (HUD)"(280×150) — docs/figma_gap_251/creation-log.md §315:50 진실치.
    ///  ① HUD 앵커 예외 — 등배수 디자인공간(ApplyDesignSpace) 미적용: 화면 좌표 고정 앵커(14,96) 유지
    ///     (315:50은 모달 창이 아니라 HUD 오버레이 — HUD/핫바 예외 규정 계열, 본체 280×150을 창으로 만들지 않음)
    ///  ② 이펙트 원형 토큰 — 44×44 · fill #1C232C · 상태별 의미색 스트로크 1.8 · 원 외곽 StatusCircle(진실원 지름/2 ≈20.625) [260차 Phase C 개정 — host r22 제거]
    ///  ③ 상태색 [315:53~56] — 출혈 #F85149 / 중독 #3FB950 / 둔화 #58A6FF / 탈진 #D29922
    ///     (나머지 10종은 기존 시맨틱 규약 유지 — 계획서 §3 매핑 근거)
    ///  ④ 툴팁 크롬 [315:61/62] — fill #1C232C · r8 · 스트로크 #30363D@0.502 w1.2(A0 보더 토큰) · 텍스트 11px #F0F6FC
    ///  ⑤ 동작 무손상 — 250ms 폴링 · OnChanged 구독 · UTKGaugeStripArc 잔여 링(Δ: 프레임 스트로크의 동적 근사) ·
    ///     호버 툴팁 · 절차 글리프(84차 벡터메시 금지 — 🩸☠🐌⚡ 이모지 미채택, 실용 글리프 유지 근거)
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class StatusEffectBarFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/StatusEffectBarUTK.cs";

        // [257차 P-A] 어휘 단일 소스화 — EffectColor 14종 hex가 StatusEffectVocabulary.cs로 이관됨에 따라
        // 상태색 소스핀 대상을 어휘 원장으로 갱신(StatusEffectBarUTK는 위임 1점 유지, 파일명·테스트 유지).
        private const string VocabPath = "Assets/Scripts/Systems/StatusEffectVocabulary.cs";

        static string Src() => System.IO.File.ReadAllText(SrcPath);

        // ── ① HUD 앵커 예외 — ApplyDesignSpace 미적용 ──
        [Test]
        public void C1_HudAnchor_Exception_NotDesignSpace()
        {
            string src = Src();
            Assert.That(src, Does.Contain("BarLeft = 14f"), "[315:50] 앵커 left=14(시계 동일 열) — HUD 고정.");
            Assert.That(src, Does.Contain("BarTop = 96f"), "[315:50] 앵커 top=96(시계 하단 8px 간격) — Figma 주석 @(14,96) 핀.");
            Assert.That(src, Does.Contain("HUD 앵커 예외"),
                "[315:50] HUD 예외 근거 주석 핀 — 등배수 디자인공간 미적용 사유 명시.");
            Assert.That(src, Does.Not.Contain(".ApplyDesignSpace"),
                "[315:50] ApplyDesignSpace 호출 부재 — HUD/핫바 예외 규정(창이 아닌 화면 좌표 고정 앵커).");
            Assert.That(src, Does.Contain("Position.Absolute"),
                "[315:50] 절대 좌표 앵커 유지 — 창 박스/스케일 환산 경로 부재.");
        }

        // ── ② 이펙트 원형 토큰(44 / gap6 / fill / 스트로크 1.8 / StatusCircle r≈20.625 [260차 Phase C]) ──
        [Test]
        public void C2_IconCircle_Tokens()
        {
            string src = Src();
            Assert.That(src, Does.Contain("IconSize = 44f"), "[315:50] 이펙트 원형 44×44.");
            Assert.That(src, Does.Contain("IconGap = 6f"), "[315:50] 원형 간격 6 — 사용자 계약 고정.");
            Assert.That(src, Does.Contain("Hex(0x1C232C)"), "[315:50] 원형 fill #1C232C(아이콘+툴팁 공용 칩 토큰).");
            Assert.That(src, Does.Contain("circle.style.borderTopWidth = circle.style.borderBottomWidth = 1.8f;"),
                "[315:53~56 → 260차 Phase C] 상태별 의미색 스트로크 두께 1.8 — host에서 StatusCircle로 이관(갱신 핀).");
            Assert.That(src, Does.Contain("circle.style.borderTopLeftRadius = circle.style.borderTopRightRadius = circleRadius;"),
                "[315:50 → 260차 Phase C] 원형 r = 진실원 지름/2(≈20.625) — host r22(원형 근사 44×0.5) 제거, 링 텍스처/아크(41.25)와 동심.");
            Assert.That(src, Does.Contain("circle.name = \"StatusCircle\";"),
                "[260차 Phase C] 원 외곽 신규 자식 StatusCircle — 링 텍스처 진실원 지름(≈41.25) 원1/원2 동심 정렬.");
            Assert.That(src, Does.Not.Contain("host.style.borderTopLeftRadius"),
                "[260차 Phase C] host radius 제거 확인 — host는 투명 히트 영역 전용(bg/border/radius 없음).");
            Assert.That(src, Does.Contain("UTKGaugeStripArc"),
                "[315:50 Δ] 잔여 링 = UTKGaugeStripArc 유지 — 프레임 스트로크의 동적 근사(MCP 한계 기록 승계).");
        }

        // ── ③ 상태색 [315:53~56] — 4종 교정 + 임의색 금지 ──
        // [257차 P-A] 어휘 단일 소스화 — 상태색 핀은 StatusEffectVocabulary.cs 대상(EffectColor 14종 이관처).
        [Test]
        public void C3_EffectColors_FigmaPins()
        {
            string src = System.IO.File.ReadAllText(VocabPath);
            Assert.That(src, Does.Contain("Hex(0xF85149)"), "[315:53] 출혈 스트로크 #F85149.");
            Assert.That(src, Does.Contain("Hex(0x3FB950)"), "[315:54] 중독 스트로크 #3FB950.");
            Assert.That(src, Does.Contain("Hex(0x58A6FF)"), "[315:55] 둔화 스트로크 #58A6FF.");
            Assert.That(src, Does.Contain("Hex(0xD29922)"), "[315:56] 탈진 스트로크 #D29922.");
            // 구색 교정 전 구값 잔존 금지(이원화 방지) — 어휘 원장 기준.
            Assert.That(src, Does.Not.Contain("#C0392B"), "구 출혈색 잔존 금지 — #F85149로 교정.");
            Assert.That(src, Does.Not.Contain("#27AE60"), "구 중독색 잔존 금지 — #3FB950으로 교정.");
            // 위임 1점 유지 핀 — StatusEffectBarUTK는 Vocabulary 위임으로 색 이원화 없음.
            string utk = Src();
            Assert.That(utk, Does.Contain("StatusEffectVocabulary.EffectColor"),
                "[257차 P-A] StatusEffectBarUTK.EffectColor → Vocabulary 위임 유지.");
        }

        // ── ④ 툴팁 크롬 [315:61/62] ──
        [Test]
        public void C4_Tooltip_Chrome_Tokens()
        {
            string src = Src();
            Assert.That(src, Does.Contain("_tooltip.style.backgroundColor = new StyleColor(Hex(0x1C232C));"),
                "[315:61] 툴팁 fill #1C232C(구 #13181F/92% 교정).");
            Assert.That(src, Does.Contain("_tooltip.style.borderTopLeftRadius = _tooltip.style.borderTopRightRadius = 8f;"),
                "[315:61] 툴팁 r8(구 r5 교정).");
            Assert.That(src, Does.Contain("WithAlpha(Hex(0x30363D), 0.502f)"),
                "[315:61] 툴팁 스트로크 #30363D@0.502.");
            Assert.That(src, Does.Contain("= 1.2f;"),
                "[315:61] 스트로크 두께 w1.2 — A0 보더 토큰(315:61 두께 미기재 → 전역 토큰 따름).");
            Assert.That(src, Does.Contain("_tooltip.style.fontSize = 11f;"), "[315:62] 툴팁 텍스트 11px.");
            Assert.That(src, Does.Contain("0.941f, 0.965f, 0.988f"), "[315:62] 툴팁 텍스트 #F0F6FC 유지.");
        }

        // ── ⑤ 동작 무손상(폴링/구독/아크/호버/글리프) ──
        [Test]
        public void C5_Behavior_Preserved()
        {
            string src = Src();
            Assert.That(src, Does.Contain("PollMs = 250"), "[63-B] 250ms 폴링 유지(HUD 폴링 선례).");
            Assert.That(src, Does.Contain("PlayerStatusEffectSystem.OnChanged"), "OnChanged 즉시 갱신 구독 유지.");
            Assert.That(src, Does.Contain("Fraction"), "아크 = 남은 시간 비율 유지.");
            Assert.That(src, Does.Contain("MouseEnterEvent"), "호버 툴팁 진입 유지.");
            Assert.That(src, Does.Contain("MouseLeaveEvent"), "호버 이탈 유지.");
            Assert.That(src, Does.Contain("BuildBleedingGlyph"),
                "절차 글리프 유지 — 84차 벡터메시 금지 계약(🩸 이모지 미채택: 실용 절차 글리프 근거 우선).");
            Assert.That(src, Does.Not.Contain("generateVisualContent"), "벡터메시 경로 부재 유지(84차).");
        }
    }
}
