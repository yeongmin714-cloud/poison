using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 Figma 314:4] EscMenuUTK 정합 계약 핀 — 소스 문자열 핀(HorseTamingFigma302Tests 관행).
    /// 단일 소스: Figma 프레임 314:4 "ESC 메뉴 (일시정지)"(480×620) — docs/figma_gap_251/creation-log.md §314:4 진실치 전량 핀.
    ///  ① 계약 무손상 — 클래스/자가 API(Ensure/Toggle/Open · IsOpen 분기)/기존 콜백(계속·메인으로) 승계
    ///  ② 등배수 디자인공간 — FigmaCanvasLayout.ApplyDesignSpace 단일 경로 + 균일 k 중앙 배치 +
    ///     GeometryChanged 재적용. _card/_designSpace 직접 scale·transformOrigin 기입(이원화) 금지.
    ///  ③ 기하 핀 — 480×620 / 버튼 432×64 r10 x24 gap8 y104.. / 헤더(24,24)(24,58)(24,92) / 푸터(24,560)
    ///  ④ 색 핀 — #161B22@0.702(글래스,[R1-글래스])/#30363D@0.502/#F0F6FC/#8B949E/#58A6FF/#1C232C/#0B0E14/#F85149 임의색 금지
    ///  ⑤ 5버튼 라벨/필색/배선 — 계속하기(액센트)/불러오기→LoadGameUTK/옵션→OptionsUTK/
    ///     설정→SettingsMenuUTK(uGUI SettingsMenuUI 호출 경로 폐기)/메인으로(위험)
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class EscMenuFigma314Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/EscMenuUTK.cs";

        static string Src(string p) => System.IO.File.ReadAllText(p);

        // ── ① 계약 무손상 ──
        [Test]
        public void C1_Contract_Preserved()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("public class EscMenuUTK : VisualElement"),
                "[314:4 계약] 클래스명/베이스 유지 — 전체화면 오버레이 VisualElement.");
            Assert.That(src, Does.Contain("public static void Ensure()"),
                "[314:4 계약] 자가 팩토리 진입점 유지.");
            Assert.That(src, Does.Contain("if (_instance.IsOpen) { _instance.Resume(); return; }"),
                "[314:4 계약] static Toggle() — IsOpen 분기 필수(CS0176 방지) 승계.");
            Assert.That(src, Does.Contain("public static void Open()"),
                "[314:4 계약] Open 진입점 유지(UTKWindowManager.cs ESC 경로).");
            Assert.That(src, Does.Contain("Time.timeScale = open ? 0f : 1f;"),
                "[314:4 계약] 일시정지 timeScale 토글 유지(원본 실측).");
            Assert.That(src, Does.Contain("private void OnResumeClicked()"),
                "[314:4 계약] 계속하기 콜백 승계(원본 콜백 직접 호출).");
            Assert.That(src, Does.Contain("private void OnMainMenuClicked()"),
                "[314:4 계약] 메인으로 콜백 승계 — LoadScene(\"MainMenu\").");
        }

        // ── ② 등배수 디자인공간 — ApplyDesignSpace 단일 경로 ──
        [Test]
        public void C2_DesignSpace_SinglePath_UniformK()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("FigmaCanvasLayout.ApplyDesignSpace(_card, _designSpace, centered, this)"),
                "[314:4 계약] 디자인공간 적용 = FigmaCanvasLayout.ApplyDesignSpace 단일 경로(창 박스=rect×k, 내부 raw + scale=k).");
            Assert.That(src, Does.Contain("float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));"),
                "[314:4 계약] 균일 k = min(rootW/1920, rootH/1080) — X/Y 독립 스케일 없음.");
            Assert.That(src, Does.Contain("(rootW - WinW * k) * 0.5f / k"),
                "[314:4 계약] 중앙 배치 모달 — 오프셋 캔버스 좌표 환산(ConstructionWindowUTK.ApplyCanvasFit 선례).");
            Assert.That(src, Does.Contain("RegisterCallback<GeometryChangedEvent>(OnOverlayGeometryChanged)"),
                "[314:4 계약] GeometryChanged 재적용 — 루트 리사이즈 대응.");
            Assert.That(src, Does.Contain("schedule.Execute(ApplyEscapeFit).StartingIn(16);"),
                "[314:4 계약] 개방 즉시+지연 재적용(16/120/400ms 선례) — 부착 초 레이아웃 미확정 대비.");
            // 이원화 금지 — scale/transformOrigin은 ApplyDesignSpace 전용(EscMenuUTK 로컬 직접 기입 금지)
            Assert.That(src, Does.Not.Contain("_designSpace.style.scale"),
                "[314:4 계약] designSpace scale 직접 기입 금지 — ApplyDesignSpace 단일 소스.");
            Assert.That(src, Does.Not.Contain(".style.transformOrigin"),
                "[314:4 계약] transformOrigin 직접 기입 금지 — ApplyDesignSpace가 origin(0,0) 일괄.");
        }

        // ── ③ Figma 실측 기하 핀 ──
        [Test]
        public void C3_Figma_Geometry_Measured_Pins()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("const float WinW = 480f;"), "[314:4 기하] 프레임 폭 480.");
            Assert.That(src, Does.Contain("const float WinH = 620f;"), "[314:4 기하] 프레임 높이 620.");
            Assert.That(src, Does.Contain("const float BtnX = 24f;"), "[314:4 기하] 버튼 x=24.");
            Assert.That(src, Does.Contain("const float BtnY = 104f;"), "[314:4 기하] 버튼 y 시작 104.");
            Assert.That(src, Does.Contain("const float BtnW = 432f;"), "[314:4 기하] 버튼 폭 432.");
            Assert.That(src, Does.Contain("const float BtnH = 64f;"), "[314:4 기하] 버튼 높이 64.");
            Assert.That(src, Does.Contain("const float BtnGap = 8f;"), "[314:4 기하] 버튼 gap 8 — y=104/176/248/320/392.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(_designSpace, UTKTheme.GlassRadius)"), "[314:4 기하] 본체 r14.4 — [R1-글래스] V8.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(button, 10f)"), "[314:4 기하] 버튼 r10.");
            Assert.That(src, Does.Contain("title.style.top = 24f;"), "[314:4 기하] 일시정지 @(24,24).");
            Assert.That(src, Does.Contain("title.style.fontSize = 22f;"), "[314:4 기하] 일시정지 22/700.");
            Assert.That(src, Does.Contain("subtitle.style.top = 58f;"), "[314:4 기하] PAUSED @(24,58).");
            Assert.That(src, Does.Contain("subtitle.style.fontSize = 14f;"), "[314:4 기하] PAUSED 14/400.");
            Assert.That(src, Does.Contain("divider.style.width = 432f;"), "[314:4 기하] 구분선 432×1 @(24,92).");
            Assert.That(src, Does.Contain("divider.style.height = 1f;"), "[314:4 기하] 구분선 두께 1.");
            Assert.That(src, Does.Contain("button.style.fontSize = 15.6f;"), "[314:4 기하] 버튼 라벨 15.6/700.");
            Assert.That(src, Does.Contain("button.style.paddingLeft = BtnX;"), "[314:4 기하] 라벨 좌측 x=24.");
            Assert.That(src, Does.Contain("footer.style.top = 560f;"), "[314:4 기하] 푸터 @(24,560).");
            Assert.That(src, Does.Contain("footer.style.fontSize = 12f;"), "[314:4 기하] 푸터 12/400.");
            Assert.That(src, Does.Contain("UTKTheme.AddCornerDecals(_designSpace, 14.4f, 1.8f, \"#58A6FF\""),
                "[314:4 기하] 코너 데칼 근사(Δ 기록 — Figma 미표기/MCP 한계, 공용 어휘).");
        }

        // ── ④ Figma 실측 색 핀(임의색 금지) ──
        [Test]
        public void C4_Figma_Color_Measured_Pins()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "[314:4 색] 본체 fill #161B22@0.702 — [R1-글래스] V8.");
            Assert.That(src, Does.Contain("[R1-글래스] 본체 크롬 글래스 소급"), "[R1-글래스] 마커 주석 착지.");
            Assert.That(src, Does.Contain("Hex(0x30363D)"), "[314:4 색] 스트로크/구분선 #30363D.");
            Assert.That(src, Does.Contain("0.502f"), "[314:4 색] 스트로크 알파 @0.502.");
            Assert.That(src, Does.Contain("Hex(0xF0F6FC)"), "[314:4 색] 주 텍스트/버튼 텍스트 #F0F6FC.");
            Assert.That(src, Does.Contain("Hex(0x8B949E)"), "[314:4 색] 보조 텍스트 #8B949E.");
            Assert.That(src, Does.Contain("Hex(0x58A6FF)"), "[314:4 색] 계속하기 fill #58A6FF.");
            Assert.That(src, Does.Contain("Hex(0x1C232C)"), "[314:4 색] 불러오기/옵션/설정 fill #1C232C.");
            Assert.That(src, Does.Contain("Hex(0x0B0E14)"), "[314:4 색] 액센트/위험 버튼 텍스트 #0B0E14.");
            Assert.That(src, Does.Contain("Hex(0xF85149)"), "[314:4 색] 메인으로 fill #F85149.");
        }

        // ── ⑤ 5버튼 라벨/필색/하위 3종 배선 ──
        [Test]
        public void C5_FiveButtons_Labels_Fills_Wiring()
        {
            string src = Src(SrcPath);
            // 라벨 원문(314:7~11)
            Assert.That(src, Does.Contain("\"▶ 계속하기\""), "[314:4 라벨] Btn-Resume 원문.");
            Assert.That(src, Does.Contain("\"📂 불러오기\""), "[314:4 라벨] Btn-Load 원문(신규).");
            Assert.That(src, Does.Contain("\"🎛 옵션\""), "[314:4 라벨] Btn-Options 원문(신규).");
            Assert.That(src, Does.Contain("\"⚙ 설정\""), "[314:4 라벨] Btn-Settings 원문.");
            Assert.That(src, Does.Contain("\"🏠 메인으로\""), "[314:4 라벨] Btn-MainMenu 원문.");
            // 필색 배선(색 인자 순서 = 명세)
            Assert.That(src, Does.Contain("AddSpecButton(\"Btn-Resume\", \"▶ 계속하기\", OnResumeClicked, Accent, DarkText, 0)"),
                "[314:4 필색] 계속하기 #58A6FF/텍스트 #0B0E14.");
            Assert.That(src, Does.Contain("AddSpecButton(\"Btn-Load\", \"📂 불러오기\", OnLoadClicked, ChipBg, TextMain, 1)"),
                "[314:4 필색] 불러오기 #1C232C/텍스트 #F0F6FC.");
            Assert.That(src, Does.Contain("AddSpecButton(\"Btn-Options\", \"🎛 옵션\", OnOptionsClicked, ChipBg, TextMain, 2)"),
                "[314:4 필색] 옵션 #1C232C/텍스트 #F0F6FC.");
            Assert.That(src, Does.Contain("AddSpecButton(\"Btn-Settings\", \"⚙ 설정\", OnSettingsClicked, ChipBg, TextMain, 3)"),
                "[314:4 필색] 설정 #1C232C/텍스트 #F0F6FC.");
            Assert.That(src, Does.Contain("AddSpecButton(\"Btn-MainMenu\", \"🏠 메인으로\", OnMainMenuClicked, Danger, DarkText, 4)"),
                "[314:4 필색] 메인으로 #F85149/텍스트 #0B0E14.");
            // 하위 3종 개방 배선(251차 — 창 자체 정합은 후속 사이클)
            Assert.That(src, Does.Contain("LoadGameUTK.Open();"),
                "[251차 배선] 불러오기 → LoadGameUTK.Open() 개방.");
            Assert.That(src, Does.Contain("OptionsUTK.Open();"),
                "[251차 배선] 옵션 → OptionsUTK.Open() 개방.");
            Assert.That(src, Does.Contain("SettingsMenuUTK.Open();"),
                "[251차 배선] 설정 → SettingsMenuUTK.Open() 전환(실측 판정 근거 주석 동반).");
            Assert.That(src, Does.Not.Contain("SettingsMenuUI.Instance"),
                "[251차 배선] uGUI SettingsMenuUI 직접 호출 경로 폐기 — SettingsMenuUTK 단일 경로.");
        }
    }
}
