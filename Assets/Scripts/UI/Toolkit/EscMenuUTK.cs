using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit Phase U5 Round 1-C — ESC 메뉴 (일시정지) (UTK).
    /// 참조 계획서: docs/UI_TOOLKIT_MIGRATION.md
    /// 원본: Assets/Scripts/UI/EscMenuUI.cs (143줄 IMGUI) — 원본은 절대 수정하지 않는다.
    ///
    /// [251차 Figma 정합 — 314:4 "ESC 메뉴 (일시정지)" 480×620 단일 소스]
    ///  docs/figma_gap_251/creation-log.md §314:4 진실치 전수 반영:
    ///  [R1-글래스] 본체 크롬 글래스 소급 — V8 단일값 #161B22@0.702 r14.4 (251차)
    ///   본체 #13181F r14 스트로크 #30363D@0.502 1.2 · 헤더(일시정지 22/700 · PAUSED 14/400 · 구분선 432×1) ·
    ///   버튼 5개 432×64 r10 x24 gap8(계속하기/불러오기/옵션/설정/메인으로) · 푸터 힌트 12/400 @(24,560).
    ///   코너 데칼은 Figma 미표기(MCP 한계) → UTKTheme.AddCornerDecals(14.4,1.8,#58A6FF) 근사(Δ 주석).
    ///  등배수 디자인공간: 창 박스=480×620×k(k=min(rootW/1920,rootH/1080)) 중앙 배치, 내부 raw px +
    ///   FigmaCanvasLayout.ApplyDesignSpace 단일 경로(scale=k + origin(0,0)) — X/Y 독립 스케일 절대 금지.
    ///   GeometryChanged 재적용(ConstructionWindowUTK.ApplyCanvasFit 선례).
    /// [구현]
    ///  ① ESC 입력 → Time.timeScale=0 토글 (원본 Toggle/Open/Resume 실측).
    ///  ② 버튼 5개: 계속/불러오기/옵션/설정/메인으로 → 원본 콜백 + 하위 3종 개방 배선(251차).
    ///     불러오기→LoadGameUTK.Open() · 옵션→OptionsUTK.Open() · 설정→SettingsMenuUTK.Open()
    ///     (uGUI SettingsMenuUI 경로 폐기 — SettingsMenuUTK 전환 판정: 컴파일/데이터 경로 실측 OK).
    ///     하위 3종 창 자체의 Figma 정합은 후속 사이클 — 이번엔 개방 배선만.
    ///  ③ static Toggle() — IsOpen 분기 필수 (CS0176 방지).
    ///  각 경로에 [EscUTK] UnityEngine.Debug 로그.
    /// [진입점] static Ensure() / Toggle() / Open(). 전체화면 오버레이.
    /// </summary>
    public class EscMenuUTK : VisualElement
    {
        // ===== 싱글턴 / 팩토리 =====
        private static EscMenuUTK _instance;
        public static EscMenuUTK Instance => _instance;

        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new EscMenuUTK();
        }

        /// <summary>ESC 토글 — IsOpen 분기 필수.</summary>
        public static void Toggle()
        {
            Ensure();
            if (_instance.IsOpen) { _instance.Resume(); return; }
            Open();
        }

        /// <summary>열기 — timeScale=0, 오버레이 표시.</summary>
        public static void Open()
        {
            Ensure();
            _instance.SetOpen(true);
        }

        /// <summary>닫기 — timeScale 복원.</summary>
        public static void Close()
        {
            if (_instance != null) _instance.Resume();
        }

        public bool IsOpen { get; private set; }

        // ===== 레이아웃 — Figma 314:4 진실치(raw px) =====
        private const float WinW = 480f;      // 프레임 480×620
        private const float WinH = 620f;
        private const float BtnX = 24f;       // 버튼 5개 432×64 r10 x24 gap8 y104/176/248/320/392
        private const float BtnY = 104f;
        private const float BtnW = 432f;
        private const float BtnH = 64f;
        private const float BtnGap = 8f;

        // ===== 색 — 314:4 진실치(임의색 금지) =====
        private static readonly Color BodyBg = UTKTheme.GlassPanelFill;          // 본체 fill — [R1-글래스] V8 단일값 #161B22@0.702 (구 #13181F 불투명 폐기)
        private static readonly Color Stroke = WithAlpha(Hex(0x30363D), 0.502f); // 본체/구분선 스트로크
        private static readonly Color TextMain = Hex(0xF0F6FC);                  // 주 텍스트
        private static readonly Color TextSub = Hex(0x8B949E);                   // 보조 텍스트
        private static readonly Color Accent = Hex(0x58A6FF);                    // 계속하기 fill
        private static readonly Color ChipBg = Hex(0x1C232C);                    // 불러오기/옵션/설정 fill
        private static readonly Color DarkText = Hex(0x0B0E14);                  // 액센트/위험 버튼 텍스트
        private static readonly Color Danger = Hex(0xF85149);                    // 메인으로 fill

        static Color Hex(int rgb) => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);
        static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        // ===== 레퍼런스 =====
        private VisualElement _card;          // 창 박스(=Figma rect×k — ApplyDesignSpace 적용 대상)
        private VisualElement _designSpace;   // raw 480×620 + scale=k(ApplyDesignSpace 단일 경로)

        private EscMenuUTK()
        {
            name = "EscMenuUTK";
            AddToClassList("utk-window");
            pickingMode = PickingMode.Position;
            style.display = DisplayStyle.None;

            // 창 박스 — 기하만 담당(채움/스트로크는 designSpace가 raw 보유 → k 등배수 반영).
            //   크기는 ApplyDesignSpace가 Figma rect×k로 재기입한다(수동 스케일 경로 없음).
            _card = new VisualElement();
            _card.name = "EscMenuCard";
            _card.style.width = WinW;
            _card.style.height = WinH;
            Add(_card);

            // designSpace — Figma 314:4 본체 raw 480×620 + scale=k + transformOrigin(0,0)
            //   (FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 없음).
            _designSpace = new VisualElement();
            _designSpace.name = "EscMenuView";
            _designSpace.style.width = WinW;
            _designSpace.style.height = WinH;
            _designSpace.style.backgroundColor = new StyleColor(BodyBg);   // 본체 fill 글래스 #161B22@0.702 — [R1-글래스] V8
            _designSpace.style.borderTopWidth = 1.2f;                      // 스트로크 #30363D@0.502 1.2
            _designSpace.style.borderBottomWidth = 1.2f;
            _designSpace.style.borderLeftWidth = 1.2f;
            _designSpace.style.borderRightWidth = 1.2f;
            _designSpace.style.borderTopColor = new StyleColor(Stroke);
            _designSpace.style.borderBottomColor = new StyleColor(Stroke);
            _designSpace.style.borderLeftColor = new StyleColor(Stroke);
            _designSpace.style.borderRightColor = new StyleColor(Stroke);
            UTKTheme.ApplyRadius(_designSpace, UTKTheme.GlassRadius);      // 본체 r14.4 — [R1-글래스] V8
            _card.Add(_designSpace);

            // 코너 데칼 — Figma에 미표기(MCP 한계) → 공용 어휘 근사.
            //   Δ 기록(251차 관행): 14.4 L자 1.8 #58A6FF, 안쪽 모드(Figma 진실치 부재 — 근사).
            UTKTheme.AddCornerDecals(_designSpace, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);

            BuildHeader();
            BuildButtons();
            BuildFooter();

            RegisterCallback<GeometryChangedEvent>(OnOverlayGeometryChanged);   // 루트 리사이즈 재적용
            UTKWindowBase.ApplyUIToolkitFont(this);
        }

        // ===== Figma 314:4 요소 빌드 (designSpace 내부 raw px 절대 배치) =====

        private void BuildHeader()
        {
            var title = new Label("일시정지");                              // 314:5 @(24,24) 22/700 #F0F6FC
            title.name = "PauseTitle";
            title.style.position = Position.Absolute;
            title.style.left = 24f;
            title.style.top = 24f;
            title.style.fontSize = 22f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new StyleColor(TextMain);
            _designSpace.Add(title);

            var subtitle = new Label("PAUSED");                             // 314:6 @(24,58) 14/400 #8B949E
            subtitle.name = "PauseSubtitle";
            subtitle.style.position = Position.Absolute;
            subtitle.style.left = 24f;
            subtitle.style.top = 58f;
            subtitle.style.fontSize = 14f;
            subtitle.style.color = new StyleColor(TextSub);
            _designSpace.Add(subtitle);

            var divider = new VisualElement();                              // 314:18 432×1 @(24,92) #30363D@0.502
            divider.name = "HeaderDivider";
            divider.style.position = Position.Absolute;
            divider.style.left = 24f;
            divider.style.top = 92f;
            divider.style.width = 432f;
            divider.style.height = 1f;
            divider.style.backgroundColor = new StyleColor(Stroke);
            _designSpace.Add(divider);
        }

        private void BuildButtons()
        {
            // 버튼 5개 432×64 r10 x=24 gap8 y=104/176/248/320/392 — 라벨 15.6/700 좌측 x=24 수직중앙.
            AddSpecButton("Btn-Resume", "▶ 계속하기", OnResumeClicked, Accent, DarkText, 0);        // 314:7
            AddSpecButton("Btn-Load", "📂 불러오기", OnLoadClicked, ChipBg, TextMain, 1);           // 314:8 — LoadGameUTK 개방
            AddSpecButton("Btn-Options", "🎛 옵션", OnOptionsClicked, ChipBg, TextMain, 2);         // 314:9 — OptionsUTK 개방
            AddSpecButton("Btn-Settings", "⚙ 설정", OnSettingsClicked, ChipBg, TextMain, 3);       // 314:10 — SettingsMenuUTK 전환
            AddSpecButton("Btn-MainMenu", "🏠 메인으로", OnMainMenuClicked, Danger, DarkText, 4);   // 314:11
            // [255차 P2-SAVE] 세이브(Btn-Save) — 314 5버튼(y=104~392) 인덱스 보존 아래 index 5(y=464, 하단 528<푸터 560) 추가.
            AddSpecButton("Btn-Save", "💾 세이브", OnSaveClicked, ChipBg, TextMain, 5);             // ESC 직접 세이브 — SleepPanelUTK 개방
        }

        /// <summary>314:4 버튼 1개 — UTKButton 팩토리 + 명세 진실치 우선 오버라이드(근거 우선 규약).</summary>
        private void AddSpecButton(string nodeName, string label, System.Action onClick,
            Color fill, Color textColor, int index)
        {
            var button = UTKButton.Create(label, onClick);
            button.name = nodeName;
            button.style.position = Position.Absolute;
            button.style.left = BtnX;
            button.style.top = BtnY + index * (BtnH + BtnGap);
            button.style.width = BtnW;
            button.style.height = BtnH;
            button.style.backgroundColor = new StyleColor(fill);
            button.style.color = new StyleColor(textColor);
            button.style.fontSize = 15.6f;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.paddingLeft = BtnX;
            button.style.paddingRight = 12f;
            button.style.borderTopWidth = 0f;
            button.style.borderBottomWidth = 0f;
            button.style.borderLeftWidth = 0f;
            button.style.borderRightWidth = 0f;
            UTKTheme.ApplyRadius(button, 10f);
            _designSpace.Add(button);
        }

        private void BuildFooter()
        {
            var footer = new Label("ESC — 닫기 · 게임은 일시정지 상태입니다");  // 314:17 @(24,560) 12/400 #8B949E
            footer.name = "FooterHint";
            footer.style.position = Position.Absolute;
            footer.style.left = 24f;
            footer.style.top = 560f;
            footer.style.fontSize = 12f;
            footer.style.color = new StyleColor(TextSub);
            _designSpace.Add(footer);
        }

        // ===== 등배수 디자인공간 — 균일 k 중앙 모달 (ConstructionWindowUTK.ApplyCanvasFit 선례) =====

        private void OnOverlayGeometryChanged(GeometryChangedEvent evt) => ApplyEscapeFit();

        /// <summary>
        /// 창 박스 = 480×620 × k 중앙 배치(k=min(rootW/1920, rootH/1080)), designSpace는 raw 유지 +
        /// scale=k. 적용은 FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 절대 금지.
        /// </summary>
        private void ApplyEscapeFit()
        {
            float rootW = resolvedStyle.width;
            float rootH = resolvedStyle.height;
            if (rootW <= 1f || rootH <= 1f) return;   // 레이아웃 미확정 — GeometryChanged/스케줄 재적용
            float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));
            if (k <= 0f) return;
            // 중앙 배치 오프셋을 캔버스 좌표로 환산(x×k = 화면 px) — 창 박스=rect×k 균일 계약 유지.
            var centered = new Rect(
                (rootW - WinW * k) * 0.5f / k,
                (rootH - WinH * k) * 0.5f / k,
                WinW, WinH);
            FigmaCanvasLayout.ApplyDesignSpace(_card, _designSpace, centered, this);
        }

        // ===== 버튼 콜백 (원본 실측 직접 호출) =====

        private void OnResumeClicked()
        {
            Debug.Log("[EscUTK] 계속 (재개)");
            Resume();
        }

        private void OnLoadClicked()
        {
            // [251차 배선] 불러오기(신규 314:8) → LoadGameUTK 개방 — 세이브 로드 공백 해소.
            //  개방 전 재개(timeScale=1): 로드/씬 전환 프리즈 방지(설정 경로 원본 선례 동일).
            Debug.Log("[EscUTK] 불러오기 개방 → LoadGameUTK.Open()");
            Resume();
            LoadGameUTK.Open();
        }

        private void OnSaveClicked()
        {
            // [255차 P2-SAVE] 세이브(Btn-Save) → SleepPanelUTK 개방 — 키보드(E 잠자기/세이브)단절 잔존 시 ESC 직접 개방 경로.
            //  bed=null 개방: 수동 슬롯 저장(SaveManager.Save)은 bed 무관, 수면 실행은 침대 의존 → RefreshData 가드로 비활성.
            //  개방 전 재개(timeScale=1): OnLoadClicked 선례 동일(수면 TimeManager 진행 프리즈 방지).
            Debug.Log("[EscUTK] 세이브 개방 → SleepPanelUTK.Open(null)");
            Resume();
            SleepPanelUTK.Open(null);
        }

        private void OnOptionsClicked()
        {
            // [251차 배선] 옵션(신규 314:9) → OptionsUTK 개방(그래픽/오디오/키 설정 — 역할 분담 실측 유지).
            Debug.Log("[EscUTK] 옵션 개방 → OptionsUTK.Open()");
            Resume();
            OptionsUTK.Open();
        }

        private void OnSettingsClicked()
        {
            // [251차 배선] 설정(314:10) — uGUI SettingsMenuUI 표시 경로 → SettingsMenuUTK.Open() 전환.
            //  전환 판정(실측): 동일 어셈블리 컴파일 대상 · Show/Hide/CenterOnParent 라이프사이클 존재(433/448/455행) ·
            //  Ensure() 내 AccessibilityManager.Initialize() 멱등 · 데이터 경로=PlayerPrefs Settings_*
            //  (OptionsUTK 공용 저장 경로 — 기존 검증). uGUI 폴백 불필요.
            Debug.Log("[EscUTK] 설정 열기 → SettingsMenuUTK.Open()");
            Resume();
            SettingsMenuUTK.Open();
        }

        private void OnMainMenuClicked()
        {
            Debug.Log("[EscUTK] 메인 메뉴로 이동");
            // 원본: Time.timeScale=1f; SceneManager.LoadScene("MainMenu");
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }

        // ===== 열림/닫힘 (timeScale 제어) =====

        private void SetOpen(bool open)
        {
            IsOpen = open;
            Time.timeScale = open ? 0f : 1f;
            if (open)
                ShowToRoot();
            else
                RemoveFromHierarchy();
            Debug.Log($"[EscUTK] {(open ? "열림" : "닫힘")} — timeScale={Time.timeScale}");
        }

        private void Resume()
        {
            if (!IsOpen) return;
            SetOpen(false);
        }

        // ===== 전체화면 오버레이 (ShowToRoot 패턴) =====

        private void ShowToRoot()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null)
            {
                Debug.LogWarning("[EscUTK] UIRoot 없음 — 오버레이 표시 불가");
                return;
            }
            style.display = DisplayStyle.Flex;
            style.position = Position.Absolute;
            style.left = 0f;
            style.right = 0f;
            style.top = 0f;
            style.bottom = 0f;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            if (parent == null)
                root.Add(this);
            BringToFront();
            // [251차] 개방 즉시 + 지연 재적용(ConstructionWindowUTK 16/120/400ms 선례 — 부착 초 레이아웃 미확정 대비)
            ApplyEscapeFit();
            schedule.Execute(ApplyEscapeFit).StartingIn(16);
            schedule.Execute(ApplyEscapeFit).StartingIn(120);
            schedule.Execute(ApplyEscapeFit).StartingIn(400);
        }
    }
}