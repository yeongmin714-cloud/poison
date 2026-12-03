using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 Figma 314:19] QuestChoiceUTK 정합 계약 핀 — 소스 문자열 핀(EscMenuFigma314Tests 관행).
    /// 단일 소스: Figma 프레임 314:19 "퀘스트 선택지"(520×480) — docs/figma_gap_251/creation-log.md §314:19 진실치 전량 핀.
    ///  ① 계약 무손상 — static Show(chainId,node)/ShowResult/Dismiss/Toggle · OnChoiceSelected · QuestChainManager
    ///     IsChoiceAvailable/CompleteCurrentNode 실측 호출 · failMessage 병기 · 결과 3초 자동닫기(400ms 폴링) 승계
    ///  ② 등배수 디자인공간 — FigmaCanvasLayout.ApplyDesignSpace 단일 경로(창 박스=rect×k, 내부 raw + scale=k) +
    ///     균일 k 중앙 배치 + GeometryChanged 재적용. scale/transformOrigin 직접 기입(이원화) 금지, 구 고정좌표 폐기.
    ///  ③ 기하 핀 — 520×480 / 헤더(24,24)(24,58)(24,92) / 퀘스트 블록(24,116)(24,146) / 카드 472×64 r10 x24
    ///     y196 gap72피치 / 카드 라벨 15.6/700 @(20,22) / 푸터(24,436) / 코너 데칼 근사(Δ 기록)
    ///  ④ 색 핀 — #161B22@0.702(글래스,[R1-글래스])/#30363D@0.502/#F0F6FC/#8B949E/#1C232C/불가 라벨 @0.55 임의색 금지
    ///  ⑤ 실데이터 바인딩 — node.title/description · choice.text · failMessage 런타임 바인딩,
    ///     314:19 목업 텍스트(카라의 부탁 등)를 소스에 위조 금지
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class QuestChoiceFigma314Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/QuestChoiceUTK.cs";

        static string Src(string p) => System.IO.File.ReadAllText(p);

        // ── ① 계약 무손상 ──
        [Test]
        public void C1_Contract_Preserved()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("public class QuestChoiceUTK : UTKWindowBase"),
                "[314:19 계약] 클래스명/베이스 유지(UTKWindowBase 파생).");
            Assert.That(src, Does.Contain("public static QuestChoiceUTK Instance"),
                "[314:19 계약] 싱글턴 인스턴스 접근자 유지(QuestWindowUTK.cs:973 사용).");
            Assert.That(src, Does.Contain("public static void Show(string chainId, QuestChainNode node)"),
                "[314:19 계약] Show(chainId,node) 진입점 유지.");
            Assert.That(src, Does.Contain("public static void ShowResult(string text)"),
                "[314:19 계약] ShowResult(text) 진입점 유지.");
            Assert.That(src, Does.Contain("public static void Dismiss()"),
                "[314:19 계약] Dismiss() 진입점 유지.");
            Assert.That(src, Does.Contain("public static void Toggle()"),
                "[314:19 계약] Toggle() 진입점 유지.");
            Assert.That(src, Does.Contain("private void OnChoiceSelected(int choiceIndex)"),
                "[314:19 계약] OnChoiceSelected 선택 처리 경로 유지.");
            Assert.That(src, Does.Contain("manager.IsChoiceAvailable(choice)"),
                "[314:19 계약] QuestChainManager.IsChoiceAvailable 실측 호출(렌더 가드) 유지.");
            Assert.That(src, Does.Contain("manager.IsChoiceAvailable(selectedChoice)"),
                "[314:19 계약] OnChoiceSelected 내 재검증 호출 유지.");
            Assert.That(src, Does.Contain("manager.CompleteCurrentNode(_chainId, choiceIndex)"),
                "[314:19 계약] QuestChainManager.CompleteCurrentNode 실측 호출 유지.");
            Assert.That(src, Does.Contain("choice.condition.failMessage"),
                "[314:19 계약] 불가 선택지 failMessage 병기 유지(314:30 목업 원문과 동일 포맷).");
            Assert.That(src, Does.Contain("private const long RefreshMs = 400L;"),
                "[314:19 계약] 결과 3초 자동닫기 폴링 400ms 유지.");
            Assert.That(src, Does.Contain("private const float ResultDisplaySec = 3f;"),
                "[314:19 계약] 결과 표시 시간 3초 유지.");
            Assert.That(src, Does.Contain("UTKWindowChrome.Frameless"),
                "[314:19 계약] 프레임리스 크롬 — Figma 헤더가 표준 타이틀바 대체(레스토랑 초기가 모달 선례).");
        }

        // ── ② 등배수 디자인공간 — ApplyDesignSpace 단일 경로 ──
        [Test]
        public void C2_DesignSpace_SinglePath_UniformK()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("FigmaCanvasLayout.ApplyDesignSpace(this, _designSpace, centered, root)"),
                "[314:19 계약] 디자인공간 적용 = FigmaCanvasLayout.ApplyDesignSpace 단일 경로(창 박스=rect×k, 내부 raw + scale=k).");
            Assert.That(src, Does.Contain("float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));"),
                "[314:19 계약] 균일 k = min(rootW/1920, rootH/1080) — X/Y 독립 스케일 없음.");
            Assert.That(src, Does.Contain("(rootW - WinW * k) * 0.5f / k"),
                "[314:19 계약] 중앙 배치 모달 — 오프셋 캔버스 좌표 환산(EscMenuUTK.ApplyEscapeFit 227~240행 선례).");
            Assert.That(src, Does.Contain("RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged)"),
                "[314:19 계약] GeometryChanged 재적용 — 루트 리사이즈 대응.");
            Assert.That(src, Does.Contain("schedule.Execute(ApplyWindowFit).StartingIn(16);"),
                "[314:19 계약] 개방 즉시+지연 재적용(16/120/400ms 선례) — 부착 초 레이아웃 미확정 대비.");
            // 이원화 금지 — scale/transformOrigin은 ApplyDesignSpace 전용(로컬 직접 기입 금지)
            Assert.That(src, Does.Not.Contain("_designSpace.style.scale"),
                "[314:19 계약] designSpace scale 직접 기입 금지 — ApplyDesignSpace 단일 소스.");
            Assert.That(src, Does.Not.Contain(".style.transformOrigin"),
                "[314:19 계약] transformOrigin 직접 기입 금지 — ApplyDesignSpace가 origin(0,0) 일괄.");
            Assert.That(src, Does.Not.Contain("FigmaCanvasLayout.Apply("),
                "[314:19 계약] 구 Apply(X/Y 독립 스케일) 경로 폐기 — 등배수 단일 경로만.");
            Assert.That(src, Does.Not.Contain("FigmaCanvasLayout.ScaleRect("),
                "[314:19 계약] X/Y 독립 스케일 보조 경로 폐기.");
            // 구 고정 좌표 폐기 — 하드코딩 left/top 배치는 ApplyDesignSpace와 이원화
            Assert.That(src, Does.Not.Contain("style.left = 700f"),
                "[314:19 계약] 구 고정 좌표(700,260) 폐기 — 중앙 배치는 ApplyWindowFit 단일 경로.");
            Assert.That(src, Does.Not.Contain("style.top = 260f"),
                "[314:19 계약] 구 고정 좌표(700,260) 폐기.");
        }

        // ── ③ Figma 실측 기하 핀 ──
        [Test]
        public void C3_Figma_Geometry_Measured_Pins()
        {
            string src = Src(SrcPath);
            // 본체 520×480 r14(창 박스=raw×k — ApplyDesignSpace 계약)
            Assert.That(src, Does.Contain("const float WinW = 520f;"), "[314:19 기하] 프레임 폭 520.");
            Assert.That(src, Does.Contain("const float WinH = 480f;"), "[314:19 기하] 프레임 높이 480.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(this, UTKTheme.GlassRadius)"), "[314:19 기하] 본체 r14.4 — [R1-글래스] V8.");
            // 헤더 2행 + 구분선
            Assert.That(src, Does.Contain("const float HeaderY = 24f;"), "[314:19 기하] 퀘스트 선택 @(24,24).");
            Assert.That(src, Does.Contain("title.style.top = HeaderY;"), "[314:19 기하] 퀘스트 선택 y=24.");
            Assert.That(src, Does.Contain("title.style.fontSize = 20f;"), "[314:19 기하] 퀘스트 선택 20/700.");
            Assert.That(src, Does.Contain("const float SubY = 58f;"), "[314:19 기하] QUEST CHOICE @(24,58).");
            Assert.That(src, Does.Contain("subtitle.style.fontSize = 14f;"), "[314:19 기하] QUEST CHOICE 14/400.");
            Assert.That(src, Does.Contain("const float DividerY = 92f;"), "[314:19 기하] 구분선 @(24,92).");
            Assert.That(src, Does.Contain("divider.style.width = 472f;"), "[314:19 기하] 구분선 472×1.");
            Assert.That(src, Does.Contain("divider.style.height = 1f;"), "[314:19 기하] 구분선 두께 1.");
            // 퀘스트 블록(실데이터 바인딩 대상 라벨)
            Assert.That(src, Does.Contain("const float QuestTitleY = 116f;"), "[314:19 기하] 퀘스트 제목 @(24,116).");
            Assert.That(src, Does.Contain("_summaryLabel.style.top = QuestTitleY;"), "[314:19 기하] 제목 라벨 y=116.");
            Assert.That(src, Does.Contain("_summaryLabel.style.fontSize = 16f;"), "[314:19 기하] 퀘스트 제목 16/700.");
            Assert.That(src, Does.Contain("const float QuestDescY = 146f;"), "[314:19 기하] 설명 @(24,146).");
            Assert.That(src, Does.Contain("_descriptionLabel.style.fontSize = 12f;"), "[314:19 기하] 설명 12/400.");
            // 선택지 카드 472×64 r10 x24 gap72피치(y196/268/340)
            Assert.That(src, Does.Contain("const float CardX = 24f;"), "[314:19 기하] 카드 x=24.");
            Assert.That(src, Does.Contain("_list.style.left = CardX;"), "[314:19 기하] 카드 슬롯 x=24.");
            Assert.That(src, Does.Contain("const float CardY = 196f;"), "[314:19 기하] 카드 y 시작 196.");
            Assert.That(src, Does.Contain("_list.style.top = CardY;"), "[314:19 기하] 카드 슬롯 y=196.");
            Assert.That(src, Does.Contain("const float CardW = 472f;"), "[314:19 기하] 카드 폭 472.");
            Assert.That(src, Does.Contain("const float CardH = 64f;"), "[314:19 기하] 카드 높이 64.");
            Assert.That(src, Does.Contain("card.style.width = CardW;"), "[314:19 기하] 카드 폭 적용 472.");
            Assert.That(src, Does.Contain("card.style.height = CardH;"), "[314:19 기하] 카드 높이 적용 64.");
            Assert.That(src, Does.Contain("const float CardPitch = 72f;"), "[314:19 기하] 카드 gap72 피치 — y196/268/340.");
            Assert.That(src, Does.Contain("card.style.marginBottom = CardPitch - CardH;"), "[314:19 기하] 피치 72 적용.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(card, 10f)"), "[314:19 기하] 카드 r10.");
            // 카드 라벨 15.6/700 @(20,22)
            Assert.That(src, Does.Contain("const float CardLabelX = 20f;"), "[314:19 기하] 카드 라벨 x=20.");
            Assert.That(src, Does.Contain("card.style.paddingLeft = CardLabelX;"), "[314:19 기하] 카드 라벨 좌측 x=20.");
            Assert.That(src, Does.Contain("const float CardLabelY = 22f;"), "[314:19 기하] 카드 라벨 y=22.");
            Assert.That(src, Does.Contain("card.style.paddingTop = CardLabelY;"), "[314:19 기하] 카드 라벨 상단 y=22.");
            Assert.That(src, Does.Contain("card.style.fontSize = 15.6f;"), "[314:19 기하] 카드 라벨 15.6/700.");
            // 푸터 힌트
            Assert.That(src, Does.Contain("const float FooterY = 436f;"), "[314:19 기하] FooterHint @(24,436).");
            Assert.That(src, Does.Contain("footer.style.top = FooterY;"), "[314:19 기하] 푸터 y=436.");
            Assert.That(src, Does.Contain("footer.style.fontSize = 12f;"), "[314:19 기하] 푸터 12/400.");
            // 코너 데칼 근사(Figma 미표기 — Δ 기록 관행)
            Assert.That(src, Does.Contain("UTKTheme.AddCornerDecals(_designSpace, 14.4f, 1.8f, \"#58A6FF\""),
                "[314:19 기하] 코너 데칼 근사(Δ 기록 — Figma 미표기/MCP 한계, 공용 어휘).");
        }

        // ── ④ Figma 실측 색 핀(임의색 금지) ──
        [Test]
        public void C4_Figma_Color_Measured_Pins()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "[314:19 색] 본체 fill #161B22@0.702 — [R1-글래스] V8.");
            Assert.That(src, Does.Contain("[R1-글래스] 본체 크롬 글래스 소급"), "[R1-글래스] 마커 주석 착지.");
            Assert.That(src, Does.Contain("Hex(0x30363D)"), "[314:19 색] 본체/구분선 스트로크 #30363D.");
            Assert.That(src, Does.Contain("0.502f"), "[314:19 색] 스트로크 알파 @0.502.");
            Assert.That(src, Does.Contain("Hex(0xF0F6FC)"), "[314:19 색] 주 텍스트/카드 라벨 #F0F6FC.");
            Assert.That(src, Does.Contain("Hex(0x8B949E)"), "[314:19 색] 보조 텍스트 #8B949E.");
            Assert.That(src, Does.Contain("Hex(0x1C232C)"), "[314:19 색] 카드 fill 내부칩 #1C232C.");
            Assert.That(src, Does.Contain("0.55f"), "[314:19 색] 불가 선택지 라벨 알파 @0.55(314:30).");
            // 구 카드 임의색 폐기 — 명세 값 우선(근거 우선)
            Assert.That(src, Does.Not.Contain("0x21262D"),
                "[314:19 색] 구 카드 fill #21262D(임의색) 폐기 — 내부칩 #1C232C 단일.");
        }

        // ── ⑤ 실데이터 바인딩 — 목업 위조 금지 ──
        [Test]
        public void C5_RealData_Binding_NoMock()
        {
            string src = Src(SrcPath);
            // 런타임 라벨 = 실데이터만(QuestChainNode/QuestChoice 실측 API)
            Assert.That(src, Does.Contain("_summaryLabel.text = _node.title;"),
                "[314:19 데이터] 퀘스트 제목 = QuestChainNode.title 실데이터 바인딩.");
            Assert.That(src, Does.Contain("_descriptionLabel.text = _node.description ?? \"\";"),
                "[314:19 데이터] 퀘스트 설명 = QuestChainNode.description 실데이터 바인딩.");
            Assert.That(src, Does.Contain("ChoicePrefix(choiceIndex) + choice.text"),
                "[314:19 데이터] 카드 라벨 = choice.text 실데이터 + 명세 ①②③ 접두 원문.");
            // 정적 헤더/푸터 원문(314:20/21/31)
            Assert.That(src, Does.Contain("new Label(\"퀘스트 선택\")"), "[314:20 원문] 헤더 제목.");
            Assert.That(src, Does.Contain("new Label(\"QUEST CHOICE\")"), "[314:21 원문] 헤더 부제.");
            Assert.That(src, Does.Contain("new Label(\"ESC 키로 닫기\")"), "[314:31 원문] FooterHint.");
            // 314:19 목업 텍스트 위조 금지 — 목업은 Figma 구조 진실치용, 런타임 실데이터만
            Assert.That(src, Does.Not.Contain("열매 10개 채집"),
                "[314:19 데이터] 목업 선택지 ① 위조 금지 — choice.text 실데이터만.");
            Assert.That(src, Does.Not.Contain("상인에게 개입 요청"),
                "[314:19 데이터] 목업 선택지 ② 위조 금지.");
            Assert.That(src, Does.Not.Contain("야간 몰래 이동"),
                "[314:19 데이터] 목업 선택지 ③(불가) 위조 금지 — 불가 판정은 IsChoiceAvailable 실측.");
            Assert.That(src, Does.Not.Contain("카라의 부탁"),
                "[314:19 데이터] 목업 퀘스트 제목 위조 금지 — node.title 실데이터만.");
        }
    }
}
