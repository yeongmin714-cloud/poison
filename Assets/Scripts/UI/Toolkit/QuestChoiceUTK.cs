// U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않는다.
#pragma warning disable 114
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core.Data;
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit Phase U6 Round A — 퀘스트 선택지 윈도우 (UTK).
    /// 원본: Assets/Scripts/UI/QuestChoiceUI.cs (376줄 IMGUI static) — 원본은 절대 수정하지 않는다.
    ///
    /// [251차 Figma 정합 — 314:19 "퀘스트 선택지" 520×480 단일 소스]
    ///  docs/figma_gap_251/creation-log.md §314:19 진실치 전수 반영:
    ///  [R1-글래스] 본체 크롬 글래스 소급 — V8 단일값 #161B22@0.702 r14.4 (251차)
    ///   본체 #13181F r14 스트로크 #30363D@0.502 1.2 · 헤더("퀘스트 선택" 20/700 @(24,24) · "QUEST CHOICE" 14/400 @(24,58) ·
    ///   구분선 472×1 @(24,92)) · 퀘스트 블록(제목 16/700 @(24,116) + 설명 12/400 @(24,146) — QuestChainNode.title/description
    ///   실데이터 바인딩, 목업 텍스트는 구조용) · 선택지 카드 472×64 r10 x24 gap72피치(y196/268/340 — 라벨 15.6/700 @(20,22),
    ///   카드 수는 동적·3개는 목업) · 불가 선택지 = 라벨 #8B949E@0.55 + failMessage 병기 · FooterHint 12/400 @(24,436).
    ///   코너 데칼은 Figma 미표기(MCP 한계) → UTKTheme.AddCornerDecals(14.4,1.8,#58A6FF) 근사(Δ 기록).
    ///  등배수 디자인공간: 창 박스=520×480×k(k=min(rootW/1920,rootH/1080)) 중앙 배치, 내부 raw px +
    ///   FigmaCanvasLayout.ApplyDesignSpace 단일 경로(scale=k + transformOrigin(0,0)) — X/Y 독립 스케일 절대 금지.
    ///   GeometryChanged 재적용(EscMenuUTK.ApplyEscapeFit 227~240행 선례).
    /// [구현]
    ///  ① 선택지 표시 — QuestChainNode.title/description/choices 실측 API 직접 사용.
    ///  ② 조건 — QuestChainManager.Instance.IsChoiceAvailable 실측 호출 (불가 시 회색 + failMessage 툴팁).
    ///  ③ 선택 — QuestChainManager.Instance.CompleteCurrentNode(chainId, index) 실측 호출.
    ///  ④ 결과 — QuestChoice.result.resultText 있으면 3초 표시 후 자동 닫힘 (400ms 폴링).
    ///  각 경로에 [QuestChoiceUTK] UnityEngine.Debug 로그.
    /// [진입점] static Show(chainId, node) / ShowResult(text) / Dismiss() / Toggle(). 순수 VisualElement 트리.
    /// </summary>
    public class QuestChoiceUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static QuestChoiceUTK _instance;
        public static QuestChoiceUTK Instance => _instance;

        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new QuestChoiceUTK();
        }

        /// <summary>선택지 UI 표시 (원본 QuestChoiceUI.Show 대응).</summary>
        public static void Show(string chainId, QuestChainNode node)
        {
            if (string.IsNullOrEmpty(chainId))
            {
                Debug.LogWarning("[QuestChoiceUTK] Show: chainId가 null");
                return;
            }
            if (UIToolkitBootstrap.UIRoot == null)
            {
                Debug.LogWarning("[QuestChoiceUTK] Show: UIRoot is unavailable; initialize UIToolkitBootstrap before opening quest choices.");
                return;
            }
            Ensure();
            _instance.BeginShow(chainId, node);
        }

        /// <summary>결과 텍스트 전용 표시 (선택 후 결과 화면).</summary>
        public static void ShowResult(string text)
        {
            if (UIToolkitBootstrap.UIRoot == null)
            {
                Debug.LogWarning("[QuestChoiceUTK] ShowResult: UIRoot is unavailable; initialize UIToolkitBootstrap before opening quest results.");
                return;
            }
            Ensure();
            _instance.BeginResult(text);
        }

        /// <summary>선택지 UI 닫기 (원본 QuestChoiceUI.Dismiss 대응).</summary>
        public static void Dismiss()
        {
            if (_instance != null)
                _instance.HideNow();
        }

        public static void Toggle()
        {
            if (_instance != null && _instance.IsOpen)
            {
                _instance.Close();
                return;
            }

            Debug.LogWarning("[QuestChoiceUTK] Toggle cannot open choices without context; use Show(chainId, node).");
        }

        // ===== 설정 =====
        private const float WinW = 520f;        // 314:19 프레임 520×480
        private const float WinH = 480f;
        private const long RefreshMs = 400L;
        private const float ResultDisplaySec = 3f;

        // ===== Figma 314:19 진실치(raw px) — docs/figma_gap_251/creation-log.md §314:19 =====
        private const float PadX = 24f;         // 내부 좌측 마진 x=24(헤더/퀘스트 블록/푸터 공통)
        private const float HeaderY = 24f;      // "퀘스트 선택" 20/700 @(24,24)
        private const float SubY = 58f;         // "QUEST CHOICE" 14/400 @(24,58)
        private const float DividerY = 92f;     // 구분선 472×1 @(24,92)
        private const float QuestTitleY = 116f; // 퀘스트 제목 16/700 @(24,116)
        private const float QuestDescY = 146f;  // 설명 12/400 @(24,146)
        private const float CardX = 24f;        // 선택지 카드 x=24
        private const float CardY = 196f;       // 카드 y196/268/340 — gap72 피치
        private const float CardW = 472f;       // 카드 472×64 r10
        private const float CardH = 64f;
        private const float CardPitch = 72f;    // y 피치(196/268/340)
        private const float CardLabelX = 20f;   // 카드 내 라벨 @(20,22) 15.6/700
        private const float CardLabelY = 22f;
        private const float FooterY = 436f;     // FooterHint @(24,436) 12/400

        // ===== 색 — 314:19 진실치(임의색 금지, 명세 값 우선) =====
        private static readonly Color BodyBg = UTKTheme.GlassPanelFill;          // 본체 fill — [R1-글래스] V8 단일값 #161B22@0.702 (구 #13181F 불투명 폐기)
        private static readonly Color Stroke = WithAlpha(Hex(0x30363D), 0.502f); // 본체 스트로크/구분선
        private static readonly Color TextMain = Hex(0xF0F6FC);                  // 주 텍스트/카드 라벨
        private static readonly Color TextSub = Hex(0x8B949E);                   // 보조 텍스트
        private static readonly Color CardBg = Hex(0x1C232C);                    // 카드 fill — §314:19 래퍼런스 토큰 "내부칩 #1C232C"
        private static readonly Color DisabledText = WithAlpha(Hex(0x8B949E), 0.55f); // 314:30 불가 선택지 라벨 #8B949E@0.55

        static Color Hex(int rgb) => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);
        static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        // ===== 상태 =====
        private string _chainId;
        private QuestChainNode _node;
        private QuestChoice[] _choices;
        private bool _showResult;
        private string _resultText;
        private float _resultTimer;

        // ===== 레퍼런스 =====
        private readonly VisualElement _list;
        private readonly VisualElement _designSpace;   // raw 520×480 + scale=k(ApplyDesignSpace 단일 경로)
        private Label _summaryLabel;
        private Label _descriptionLabel;
        private UnityEngine.UIElements.IVisualElementScheduledItem _refreshTask;

        private QuestChoiceUTK() : base("❓ 선택지", new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            // 창 박스 = 314:19 본체 — fill 글래스 #161B22@0.702 r14.4 스트로크 #30363D@0.502 1.2.
            //   크기는 ApplyWindowFit가 Figma rect×k로 재기입한다(수동 스케일 경로 없음).
            style.backgroundColor = new StyleColor(BodyBg);   // 본체 fill 글래스 #161B22@0.702 — [R1-글래스] V8
            UTKTheme.ApplyElementBorder(this, Stroke, 1.2f);
            UTKTheme.ApplyRadius(this, UTKTheme.GlassRadius);   // 본체 r14.4 — [R1-글래스] V8
            DisableWindowShadow();   // [112차 F-A] Figma 프레임 drop shadow 없음 — rim 음각 off

            // Frameless — Figma 헤더(퀘스트 선택/QUEST CHOICE)가 표준 타이틀바를 대체. 닫기는 ESC 스택 경로(푸터 안내).
            _content.style.display = DisplayStyle.None;

            // designSpace — 314:19 본체 raw 520×480 + scale=k + transformOrigin(0,0)
            //   (FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 없음).
            _designSpace = new VisualElement { name = "QuestChoiceView" };
            _designSpace.style.position = Position.Absolute;
            _designSpace.style.left = 0f;
            _designSpace.style.top = 0f;
            _designSpace.style.width = WinW;
            _designSpace.style.height = WinH;
            Add(_designSpace);

            // 코너 데칼 — Figma에 미표기(MCP 한계) → 공용 어휘 근사.
            //   Δ 기록(251차 관행): 14.4 L자 1.8 #58A6FF, 안쪽 모드(Figma 진실치 부재 — 근사).
            UTKTheme.AddCornerDecals(_designSpace, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);

            BuildHeader();
            BuildQuestBlock();
            BuildFooter();

            // 선택지 카드 리스트 — 동적 카드 부모. 슬롯 원점 (24,196) 폭 472, 카드 수만큼 gap72 피치 적층(명세 3개는 목업).
            _list = new VisualElement { name = "QuestChoiceList" };
            _list.style.position = Position.Absolute;
            _list.style.left = CardX;
            _list.style.top = CardY;
            _list.style.width = CardW;
            _list.style.flexDirection = FlexDirection.Column;
            _designSpace.Add(_list);

            RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged);   // 루트 리사이즈 재적용

            ApplyUIToolkitFont(this);

            style.display = DisplayStyle.None;
        }

        // ===== Figma 314:19 요소 빌드 (designSpace 내부 raw px 절대 배치) =====

        private void BuildHeader()
        {
            var title = new Label("퀘스트 선택");                          // 314:20 @(24,24) 20/700 #F0F6FC
            title.name = "QuestChoiceTitle";
            title.style.position = Position.Absolute;
            title.style.left = PadX;
            title.style.top = HeaderY;
            title.style.fontSize = 20f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new StyleColor(TextMain);
            _designSpace.Add(title);

            var subtitle = new Label("QUEST CHOICE");                     // 314:21 @(24,58) 14/400 #8B949E
            subtitle.name = "QuestChoiceSubtitle";
            subtitle.style.position = Position.Absolute;
            subtitle.style.left = PadX;
            subtitle.style.top = SubY;
            subtitle.style.fontSize = 14f;
            subtitle.style.color = new StyleColor(TextSub);
            _designSpace.Add(subtitle);

            var divider = new VisualElement();                            // 314:22 472×1 @(24,92) #30363D@0.502
            divider.name = "HeaderDivider";
            divider.style.position = Position.Absolute;
            divider.style.left = PadX;
            divider.style.top = DividerY;
            divider.style.width = 472f;
            divider.style.height = 1f;
            divider.style.backgroundColor = new StyleColor(Stroke);
            _designSpace.Add(divider);
        }

        private void BuildQuestBlock()
        {
            // 314:23 제목 16/700 @(24,116) — 라벨 텍스트는 Refresh가 QuestChainNode.title 실데이터로 바인딩(목업 금지).
            _summaryLabel = new Label("");
            _summaryLabel.name = "QuestTitleLabel";
            _summaryLabel.style.position = Position.Absolute;
            _summaryLabel.style.left = PadX;
            _summaryLabel.style.top = QuestTitleY;
            _summaryLabel.style.width = 472f;
            _summaryLabel.style.fontSize = 16f;
            _summaryLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _summaryLabel.style.color = new StyleColor(TextMain);
            _summaryLabel.style.whiteSpace = WhiteSpace.Normal;
            _designSpace.Add(_summaryLabel);

            // 314:24 설명 12/400 @(24,146) — QuestChainNode.description 실데이터 바인딩.
            _descriptionLabel = new Label("");
            _descriptionLabel.name = "QuestDescLabel";
            _descriptionLabel.style.position = Position.Absolute;
            _descriptionLabel.style.left = PadX;
            _descriptionLabel.style.top = QuestDescY;
            _descriptionLabel.style.width = 472f;
            _descriptionLabel.style.fontSize = 12f;
            _descriptionLabel.style.color = new StyleColor(TextSub);
            _descriptionLabel.style.whiteSpace = WhiteSpace.Normal;
            _designSpace.Add(_descriptionLabel);
        }

        private void BuildFooter()
        {
            var footer = new Label("ESC 키로 닫기");                       // 314:31 @(24,436) 12/400 #8B949E
            footer.name = "FooterHint";
            footer.style.position = Position.Absolute;
            footer.style.left = PadX;
            footer.style.top = FooterY;
            footer.style.fontSize = 12f;
            footer.style.color = new StyleColor(TextSub);
            _designSpace.Add(footer);
        }

        // ===== 등배수 디자인공간 — 균일 k 중앙 모달 (EscMenuUTK.ApplyEscapeFit 227~240행 선례) =====

        private void OnWindowGeometryChanged(GeometryChangedEvent evt) => ApplyWindowFit();

        /// <summary>
        /// 창 박스 = 520×480 × k 중앙 배치(k=min(rootW/1920, rootH/1080)), designSpace는 raw 유지 +
        /// scale=k. 적용은 FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 절대 금지.
        /// </summary>
        private void ApplyWindowFit()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null) return;
            float rootW = root.resolvedStyle.width;
            float rootH = root.resolvedStyle.height;
            if (rootW <= 1f || rootH <= 1f) return;   // 레이아웃 미확정 — GeometryChanged/스케줄 재적용
            float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));
            if (k <= 0f) return;
            // 중앙 배치 오프셋을 캔버스 좌표로 환산(x×k = 화면 px) — 창 박스=rect×k 균일 계약 유지.
            var centered = new Rect(
                (rootW - WinW * k) * 0.5f / k,
                (rootH - WinH * k) * 0.5f / k,
                WinW, WinH);
            FigmaCanvasLayout.ApplyDesignSpace(this, _designSpace, centered, root);
        }

        // =================== 생명주기 ===================

        public override void Show()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null)
            {
                Debug.LogWarning("[QuestChoiceUTK] Cannot open: UIRoot is unavailable; initialize UIToolkitBootstrap first.");
                return;
            }

            // Keep this window as a direct UIRoot child, independent of other windows.
            if (parent != root)
            {
                if (parent != null)
                    RemoveFromHierarchy();
                root.Add(this);
            }

            base.Show();
            // [314:19] 등배수 피트 — 개방 즉시 + 지연 재적용(16/120/400ms 선례 — 부착 초 레이아웃 미확정 대비)
            ApplyWindowFit();
            schedule.Execute(ApplyWindowFit).StartingIn(16);
            schedule.Execute(ApplyWindowFit).StartingIn(120);
            schedule.Execute(ApplyWindowFit).StartingIn(400);
            StartRefreshLoop();
        }

        public override void Hide()
        {
            base.Hide();
            StopRefreshLoop();
            Debug.Log("[QuestChoiceUTK] 선택지 창 닫힘");
        }

        private void StartRefreshLoop()
        {
            if (_refreshTask != null) return;
            _refreshTask = schedule.Execute(() =>
            {
                if (!IsOpen) return;
                if (_showResult)
                {
                    _resultTimer -= RefreshMs / 1000f;
                    if (_resultTimer <= 0f)
                    {
                        HideNow();
                        return;
                    }
                }
                Refresh();
            }).Every(RefreshMs);
        }

        private void StopRefreshLoop()
        {
            if (_refreshTask != null)
            {
                _refreshTask.Pause();
                _refreshTask = null;
            }
        }

        private void HideNow()
        {
            _chainId = null;
            _node = default;
            _choices = null;
            _showResult = false;
            _resultText = null;
            Close();
        }

        // ===== 진입점 =====

        private void BeginShow(string chainId, QuestChainNode node)
        {
            _chainId = chainId;
            _node = node;
            _choices = node.choices ?? new QuestChoice[0];
            _showResult = false;
            _resultText = null;

            Debug.Log("[QuestChoiceUTK] 선택지 표시: " + node.title + " (" + _choices.Length + "개 선택지)");
            Show();
            Refresh();
        }

        private void BeginResult(string text)
        {
            _resultText = text;
            _showResult = true;
            _resultTimer = ResultDisplaySec;
            Show();
            Refresh();
        }

        // ===== 렌더링 =====

        private void Refresh()
        {
            _list.Clear();
            if (_showResult)
            {
                DrawResult();
                return;
            }
            DrawChoices();
        }

        private void DrawChoices()
        {
            _summaryLabel.text = _node.title;
            _descriptionLabel.text = _node.description ?? "";

            var manager = QuestChainManager.Instance;
            if (manager == null)
                _list.Add(MakeLabel("퀘스트 선택을 사용할 수 없습니다: QuestChainManager가 초기화되지 않았습니다.", UTKColor.TextSecondary, true));

            if (_choices == null || _choices.Length == 0)
                return;

            int index = 0;
            foreach (var choice in _choices)
            {
                int choiceIndex = index;
                bool available = manager != null && manager.IsChoiceAvailable(choice);

                string prefix = ChoicePrefix(choiceIndex) + choice.text;
                if (manager == null)
                {
                    var choiceButton = UTKButton.Create(prefix, () =>
                    {
                        OnChoiceSelected(choiceIndex);
                    }, UTKButton.Variant.Secondary);
                    choiceButton.SetEnabled(false);
                    ApplyChoiceCardStyle(choiceButton);
                    _list.Add(choiceButton);
                }
                else if (!available)
                {
                    // [314:30] 불가 선택지 — 라벨 #8B949E@0.55 + failMessage 병기(카드 fill은 유지).
                    string disabledText = prefix;
                    if (!string.IsNullOrEmpty(choice.condition.failMessage))
                        disabledText += " (" + choice.condition.failMessage + ")";
                    var disabled = new Label(disabledText);
                    ApplyChoiceCardStyle(disabled);
                    disabled.style.color = new StyleColor(DisabledText);
                    _list.Add(disabled);
                }
                else
                {
                    var choiceButton = UTKButton.Create(prefix, () =>
                    {
                        OnChoiceSelected(choiceIndex);
                    }, UTKButton.Variant.Secondary);
                    ApplyChoiceCardStyle(choiceButton);
                    _list.Add(choiceButton);
                }

                index++;
            }

            // FooterHint는 designSpace 고정 요소(314:31 @(24,436)) — 동적 라벨 폐기.
        }

        private void DrawResult()
        {
            _summaryLabel.text = "결과";
            _descriptionLabel.text = "";
            _list.Add(MakeLabel(_resultText ?? "", UTKColor.TextPrimary, true));

            var closeBtn = UTKButton.Create("확인", HideNow, UTKButton.Variant.Primary);
            _list.Add(closeBtn);
        }

        // ===== 선택 처리 =====

        private void OnChoiceSelected(int choiceIndex)
        {
            if (string.IsNullOrEmpty(_chainId) || _choices == null || choiceIndex < 0 || choiceIndex >= _choices.Length)
            {
                Debug.LogWarning("[QuestChoiceUTK] 선택할 수 없는 선택지 인덱스: " + choiceIndex);
                return;
            }

            var manager = QuestChainManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning("[QuestChoiceUTK] 선택 처리 불가: QuestChainManager가 초기화되지 않았습니다.");
                Refresh();
                return;
            }

            var selectedChoice = _choices[choiceIndex];
            if (!manager.IsChoiceAvailable(selectedChoice))
            {
                Debug.LogWarning("[QuestChoiceUTK] 선택 조건을 충족하지 않아 선택할 수 없습니다: " + choiceIndex);
                Refresh();
                return;
            }

            string resultText = null;
            string candidate = selectedChoice.result.resultText;
            if (!string.IsNullOrEmpty(candidate))
                resultText = candidate;

            bool success = manager.CompleteCurrentNode(_chainId, choiceIndex);
            if (!success)
            {
                Debug.LogWarning("[QuestChoiceUTK] 노드 완료 실패: " + _chainId + ", 선택지 " + choiceIndex);
                HideNow();
                return;
            }

            Debug.Log("[QuestChoiceUTK] 선택지 " + choiceIndex + " 처리 완료 (chain=" + _chainId + ")");

            if (!string.IsNullOrEmpty(resultText))
            {
                _resultText = resultText;
                _showResult = true;
                _resultTimer = ResultDisplaySec;
                _choices = null;
                _node = default;
                Refresh();
            }
            else
            {
                HideNow();
            }
        }

        // ===== 헬퍼 =====

        private static Label MakeLabel(string text, Color color, bool wrap)
        {
            var l = new Label(text);
            l.style.fontSize = 13.2f;
            l.style.color = new StyleColor(color);
            if (wrap)
                l.style.whiteSpace = WhiteSpace.Normal;
            return l;
        }

        /// <summary>314:19 선택지 카드 — 472×64 r10, fill 내부칩 #1C232C, 스트로크 없음, 기본 라벨 #F0F6FC @(20,22).</summary>
        private static void ApplyChoiceCardStyle(VisualElement card)
        {
            card.style.width = CardW;
            card.style.height = CardH;
            card.style.backgroundColor = new StyleColor(CardBg);
            card.style.borderTopWidth = 0f;
            card.style.borderBottomWidth = 0f;
            card.style.borderLeftWidth = 0f;
            card.style.borderRightWidth = 0f;
            UTKTheme.ApplyRadius(card, 10f);
            card.style.paddingLeft = CardLabelX;
            card.style.paddingTop = CardLabelY;
            card.style.paddingRight = 12f;
            card.style.marginBottom = CardPitch - CardH;   // gap72 피치 — y196/268/340
            card.style.whiteSpace = WhiteSpace.Normal;
            card.style.fontSize = 15.6f;                   // 카드 라벨 15.6/700 @(20,22) — 버튼/불가 라벨 공통
            card.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.style.color = new StyleColor(TextMain);
            card.style.unityTextAlign = TextAnchor.UpperLeft;
        }

        /// <summary>선택지 번호 접두 원문 — 314:25~27 목업 ①②③ 어휘(동적 카드 수). 10개 초과는 숫자 접두.</summary>
        private static string ChoicePrefix(int index)
        {
            const string Circled = "①②③④⑤⑥⑦⑧⑨";
            return index < Circled.Length
                ? Circled[index] + " "
                : (index + 1) + ". ";
        }
    }
}