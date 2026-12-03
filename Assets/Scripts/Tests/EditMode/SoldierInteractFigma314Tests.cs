using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [R2-원형] 상호작용창 원형 디스크 재구성 — Figma 315:138 (251차)
    /// [251차 SoldierInteractUTK 정합 계약 핀 — 소스 문자열 핀(EscMenuFigma314Tests 관행)]
    /// 단일 소스: Figma 프레임 315:138 "병사 상호작용 (원형)"(320×320 원형 디스크) —
    ///  docs/figma_gap_251/creation-log.md §315:138 진실치 전량 핀(구 314:32 사각 360×400 폐지).
    ///  ① 계약 무손상 — 정적 진입점(Open/OpenWithItemMode)/ItemMode/아군·적병사 분기/브리지(OnInfoClicked)/
    ///     뇌물·포섭/장비 착용(EquipAllyItem)/음식·물약 지급 전부 승계
    ///  ② 등배수 디자인공간 — FigmaCanvasLayout.ApplyDesignSpace 단일 경로 + 균일 k + GeometryChanged/Show 즉시
    ///     16/120/400ms 재적용. _designSpace 직접 scale·transformOrigin 기입(이원화) 및 50%폭 경로 잔존 금지
    ///  ③ 기하 핀 — 320×320 원형 r160 / CenterChip 96×96 r48 @(112,112) / 육각 링 pill 108×34 r17
    ///     (반경 105 60° 간격 top 시계방향 — (106,38)(196.9,90.5)(196.9,195.5)(106,248)(15.1,195.5)(15.1,90.5)) /
    ///     닫기버튼 32×32 @(144,212) / 아이템 중앙 오버레이 @(52,52) 216×216 r14
    ///  ④ 색 핀 — GlassPanelFill(#161B22@0.702)/GlassPanelStroke(#30363D@0.5)/#F0F6FC/#8B949E/#58A6FF/#1C232C/#0B0E14 임의색 금지
    ///  ⑤ 링 라벨/필색/분기 — 아군 6 pill(상태보기=Primary 액센트)/적병사 구성 분기(말걸기=우상/포섭=좌상/뇌물=하단)/
    ///     칩 2줄 실데이터 바인딩/Frameless+V5 원형 닫기버튼
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class SoldierInteractFigma314Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/SoldierInteractUTK.cs";

        static string Src(string p) => System.IO.File.ReadAllText(p);

        // ── ① 계약 무손상 ──
        [Test]
        public void C1_Contract_Preserved()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("public class SoldierInteractUTK : UTKWindowBase"),
                "[315:138 계약] 클래스명/베이스 유지 — UTK 윈도우 라이프사이클(Show/Hide/ESC 스택) 승계.");
            Assert.That(src, Does.Contain("public static void Open(GuardPlaceholder guard)"),
                "[315:138 계약] F키 브리지 정적 진입점 유지.");
            Assert.That(src, Does.Contain("public static void OpenWithItemMode(GuardPlaceholder guard, ItemMode mode)"),
                "[315:138 계약] InteractionPanelUTK 물약/음식주기 위임 진입점 유지.");
            Assert.That(src, Does.Contain("_instance.ShowItemSection(mode);"),
                "[315:138 계약] OpenWithItemMode → ShowItemSection 즉시 전환 유지.");
            Assert.That(src, Does.Contain("public enum ItemMode { None, Food, Drug, Equipment }"),
                "[315:138 계약] ItemMode public 승격 시그니처 유지(202차).");
            Assert.That(src, Does.Contain("public void OpenForGuard(GuardPlaceholder guard)"),
                "[315:138 계약] 대상 지정 개방 경로 유지.");
            Assert.That(src, Does.Contain("_guard.BeginTalk();"),
                "[315:138 계약] 대화하기/말걸기 → BeginTalk 래퍼 경로 유지.");
            Assert.That(src, Does.Contain("_guard.BeginRecruit();"),
                "[315:138 계약] 포섭하기 → BeginRecruit 래퍼 경로 유지.");
            Assert.That(src, Does.Contain("if (_guard == null || _guard.IsAlly) return;"),
                "[315:138 계약] 뇌물주기 아군 금지 가드 유지.");
            Assert.That(src, Does.Contain("_guard.AttemptBribe();"),
                "[315:138 계약] 뇌물주기 → AttemptBribe 경로 유지.");
            Assert.That(src, Does.Contain("SoldierInteractBridge.Raise(_guard);"),
                "[315:138 계약] 정보보기 → SoldierInteractBridge(GuardInfoUTK) 브리지 유지.");
            Assert.That(src, Does.Contain("SoldierInteractBridge.OnInteractRequested += guard => Open(guard);"),
                "[315:138 계약] F키 브리지 구독(BootstrapBridge) 유지.");
        }

        // ── ② 등배수 디자인공간 — ApplyDesignSpace 단일 경로 ──
        [Test]
        public void C2_DesignSpace_SinglePath_UniformK()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("FigmaCanvasLayout.ApplyDesignSpace(this, _designSpace, placed, root)"),
                "[315:138 계약] 디자인공간 적용 = FigmaCanvasLayout.ApplyDesignSpace 단일 경로(창 박스=rect×k, 내부 raw + scale=k).");
            Assert.That(src, Does.Contain("float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));"),
                "[315:138 계약] 균일 k = min(rootW/1920, rootH/1080) — X/Y 독립 스케일 없음(창 상수만 320×320 변경).");
            Assert.That(src, Does.Contain("RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged)"),
                "[315:138 계약] GeometryChanged 재적용 — 루트 리사이즈 대응.");
            Assert.That(src, Does.Contain("schedule.Execute(ApplyWindowFit).StartingIn(16);"),
                "[315:138 계약] 개방 즉시+지연 재적용(16/120/400ms 선례) — 부착 초 레이아웃 미확정 대비.");
            Assert.That(src, Does.Contain("schedule.Execute(ApplyWindowFit).StartingIn(400);"),
                "[315:138 계약] 400ms 재적용 — 늦은 레이아웃 확정 대비(EscMenuUTK/QuestChoiceUTK 선례).");
            // 이원화 금지 — scale/transformOrigin은 ApplyDesignSpace 전용(SoldierInteractUTK 로컬 직접 기입 금지)
            Assert.That(src, Does.Not.Contain("_designSpace.style.scale"),
                "[315:138 계약] designSpace scale 직접 기입 금지 — ApplyDesignSpace 단일 소스.");
            Assert.That(src, Does.Not.Contain(".style.transformOrigin"),
                "[315:138 계약] transformOrigin 직접 기입 금지 — ApplyDesignSpace가 origin(0,0) 일괄.");
            // 구 wrap-row 50%폭 경로 폐기 — 육각 링 RingSlots 고정좌표
            // [176차 함정] 낱 토큰 금지 어서션은 주석 리터럴에 오실패 — 라인 스캔(Figma124 선례)으로 실제 호출 라인만 검사.
            Assert.That(CodeLines(src, l => l.Contains("LengthUnit.Percent")), Is.Empty,
                "[315:138 계약] 50%폭 wrap 경로 잔존 금지 — 육각 링 RingSlots 고정좌표.");
        }

        // ── ③ Figma 실측 기하 핀 — 315:138 원형 디스크 ──
        [Test]
        public void C3_Figma_Geometry_Measured_Pins()
        {
            string src = Src(SrcPath);
            // 본체 — 원형 디스크 320×320
            Assert.That(src, Does.Contain("const float WinW = 320f;"), "[315:138 기하] 프레임 폭 320.");
            Assert.That(src, Does.Contain("const float WinH = 320f;"), "[315:138 기하] 프레임 높이 320.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(this, 160f)"),
                "[315:138 기하] 본체 r160 = 320×320 원형 디스크(4면 동일 반경).");
            Assert.That(src, Does.Contain("UTKTheme.ApplyElementBorder(this, UTKTheme.GlassPanelStroke, 1.2f)"),
                "[315:138 기하] 본체 스트로크 GlassPanelStroke 1.2.");
            // CenterChip — 96×96 r48 @(112,112) [315:139]
            Assert.That(src, Does.Contain("const float CenterChipX = 112f;"), "[315:139 기하] 칩 @(112,112) x.");
            Assert.That(src, Does.Contain("const float CenterChipY = 112f;"), "[315:139 기하] 칩 @(112,112) y.");
            Assert.That(src, Does.Contain("const float CenterChipSize = 96f;"), "[315:139 기하] 칩 96×96.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(chip, CenterChipRadius)"),
                "[315:139 기하] 칩 r48(원).");
            // 칩 라벨 — 이름행 y28(전역 140 [315:146])/Lv·체력행 y48(전역 160 [315:147]) 중앙 정렬
            Assert.That(src, Does.Contain("const float ChipNameY = 28f;"), "[315:146 기하] 이름행 전역 y140 — 칩 로컬 28.");
            Assert.That(src, Does.Contain("const float ChipSubY = 48f;"), "[315:147 기하] Lv/체력행 전역 y160 — 칩 로컬 48.");
            Assert.That(src, Does.Contain("_headerLabel.style.fontSize = 14f;"), "[315:146 기하] 칩 이름행 14/700.");
            Assert.That(src, Does.Contain("_chipSubLabel.style.fontSize = 12f;"), "[315:147 기하] 칩 Lv/체력행 12.");
            Assert.That(src, Does.Contain("_headerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;"),
                "[315:146 기하] 칩 라벨 중앙 정렬(Δ x 근사 재현 — 칩 전체폭).");
            // 육각 링 — pill 108×34 r17, 반경 105 60° 간격 [315:140~145]
            Assert.That(src, Does.Contain("const float RingPillW = 108f;"), "[315:140~145 기하] pill 폭 108.");
            Assert.That(src, Does.Contain("const float RingPillH = 34f;"), "[315:140~145 기하] pill 높이 34.");
            Assert.That(src, Does.Contain("const float RingPillRadius = 17f;"), "[315:140~145 기하] pill r17.");
            Assert.That(src, Does.Contain("const float RingLabelSize = 12.6f;"), "[315:140~145 기하] 라벨 12.6/700.");
            Assert.That(src, Does.Contain("new Vector2(106f, 38f)"), "[315:140 기하] 상태보기(top) @(106,38).");
            Assert.That(src, Does.Contain("new Vector2(196.9f, 90.5f)"), "[315:141 기하] 대화하기(우상) @(196.9,90.5).");
            Assert.That(src, Does.Contain("new Vector2(196.9f, 195.5f)"), "[315:142 기하] 물약주기(우하) @(196.9,195.5).");
            Assert.That(src, Does.Contain("new Vector2(106f, 248f)"), "[315:143 기하] 음식주기(하단) @(106,248).");
            Assert.That(src, Does.Contain("new Vector2(15.1f, 195.5f)"), "[315:144 기하] 장비주기(좌하) @(15.1,195.5).");
            Assert.That(src, Does.Contain("new Vector2(15.1f, 90.5f)"), "[315:145 기하] 정보보기(좌상) @(15.1,90.5).");
            Assert.That(src, Does.Contain("button.style.width = RingPillW;"), "[315:138 기하] 링 pill 좌표 = RingSlots 진실치.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(button, RingPillRadius)"), "[315:138 기하] 링 pill r17.");
            Assert.That(src, Does.Contain("button.style.unityTextAlign = TextAnchor.MiddleCenter;"),
                "[315:138 기하] 링 라벨 중앙 정렬.");
            // V5 원형 닫기버튼 — 32×32 @(144,212) (칩 하단 중앙 4px 간격)
            Assert.That(src, Does.Contain("const float CloseBtnX = 144f;"), "[V5 기하] 닫기버튼 @(144,212) x.");
            Assert.That(src, Does.Contain("const float CloseBtnY = 212f;"), "[V5 기하] 닫기버튼 @(144,212) y.");
            Assert.That(src, Does.Contain("UTKCloseButton.CreateCloseButton(() => Close(), 32f)"),
                "[V5 기하] 닫기버튼 32×32 원형 — UTKCloseButton 진실치 팩토리.");
            // 아이템 섹션 — 디스크 중앙 오버레이 @(52,52) 216×216 r14
            Assert.That(src, Does.Contain("const float ItemOverlayX = 52f;"), "[Δ 기하] 아이템 오버레이 @(52,52) x.");
            Assert.That(src, Does.Contain("const float ItemOverlaySize = 216f;"),
                "[Δ 기하] 아이템 오버레이 216×216(원 내접 226 근사) — 원형 수용 불가 → 중앙 오버레이 전환.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(_itemSection, 14f)"),
                "[Δ 기하] 아이템 오버레이 r14.");
            // 폐지 확인 — 구 314:32 사각 지오메트리 잔존 금지(주석 리터럴 오탐 차단 — 라인 스캔)
            Assert.That(CodeLines(src, l => l.Contains("const float BtnW") || l.Contains("const float BtnH")
                || l.Contains("const float GridY") || l.Contains("const float FooterY") || l.Contains("const float PadX")), Is.Empty,
                "[315:138 기하] 구 2×3 그리드/푸터/패딩 상수 잔존 금지 — 315:138 원형 진실치 단일 소스.");
            Assert.That(CodeLines(src, l => l.Contains("AddCornerDecals")), Is.Empty,
                "[Δ 기하] 코너 데칼 폐지 — 원형 디스크에 L자 부자연.");
        }

        // ── ④ Figma 실측 색 핀(임의색 금지) ──
        [Test]
        public void C4_Figma_Color_Measured_Pins()
        {
            string src = Src(SrcPath);
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"),
                "[315:138 색] 본체 fill = UTKTheme.GlassPanelFill(#161B22@0.702 공용 상수 참조).");
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelStroke"),
                "[315:138 색] 본체/오버레이 스트로크 = UTKTheme.GlassPanelStroke(#30363D@0.5).");
            Assert.That(src, Does.Contain("Hex(0xF0F6FC)"), "[315:138 색] 주 텍스트 #F0F6FC.");
            Assert.That(src, Does.Contain("Hex(0x8B949E)"), "[315:147 색] 보조 텍스트(Lv/체력행) #8B949E.");
            Assert.That(src, Does.Contain("Hex(0x58A6FF)"), "[315:140 색] 상태보기 fill 액센트 #58A6FF.");
            Assert.That(src, Does.Contain("Hex(0x1C232C)"), "[315:139/141~145 색] 칩/Secondary pill fill #1C232C.");
            Assert.That(src, Does.Contain("Hex(0x0B0E14)"), "[315:140 색] 액센트 버튼 텍스트 #0B0E14.");
            Assert.That(src, Does.Contain("Hex(0xE3B341)"), "[색] 아이템 섹션 제목 골드(기존 유지).");
            // 구 314:32 사각 본체 색 잔존 금지
            Assert.That(src, Does.Not.Contain("Hex(0x13181F)"),
                "[315:138 색] 구 본체 fill #13181F 잔존 금지 — 글래스 GlassPanelFill 승계.");
            Assert.That(src, Does.Not.Contain("GitHubDark"),
                "[315:138 색] 구 GitHub-dark 팔레트 잔존 금지 — 315:138 진실치 단일 소스.");
        }

        // ── ⑤ 링 라벨/필색/분기/아이템 연계 ──
        [Test]
        public void C5_Ring_Labels_Fills_Branch_Wiring()
        {
            string src = Src(SrcPath);
            // 아군 육각 링 6 pill 라벨 원문(315:140~145 — Figma 노드 재독 검증치, 이모지 접두 폐지)
            Assert.That(src, Does.Contain("\"상태보기\""), "[315:140 라벨] Btn-Status 원문.");
            Assert.That(src, Does.Contain("\"대화하기\""), "[315:141 라벨] Btn-Talk 원문.");
            Assert.That(src, Does.Contain("\"물약주기\""), "[315:142 라벨] Btn-Potion 원문.");
            Assert.That(src, Does.Contain("\"음식주기\""), "[315:143 라벨] Btn-Food 원문.");
            Assert.That(src, Does.Contain("\"장비주기\""), "[315:144 라벨] Btn-Equipment 원문.");
            Assert.That(src, Does.Contain("\"정보보기\""), "[315:145 라벨] Btn-Info 원문.");
            // 필색 — Primary/Secondary variant 경유(상태보기만 액센트/다크텍스트, 나머지 내부칩/주텍스트)
            Assert.That(src, Does.Contain("AddRingButton(\"Btn-Status\", \"상태보기\", OnInfoClicked, UTKButton.Variant.Primary, 0)"),
                "[315:140 필색] 상태보기 top 슬롯 Primary #58A6FF/텍스트 #0B0E14.");
            Assert.That(src, Does.Contain("AddRingButton(\"Btn-Talk\", \"대화하기\", OnTalkClicked, UTKButton.Variant.Secondary, 1)"),
                "[315:141 필색] 대화하기 우상 슬롯 Secondary #1C232C/텍스트 #F0F6FC.");
            Assert.That(src, Does.Contain("AddRingButton(\"Btn-Equipment\", \"장비주기\", () => ShowItemSection(ItemMode.Equipment), UTKButton.Variant.Secondary, 4)"),
                "[315:144 필색] 장비주기 좌하 슬롯 Secondary(202차 배선 승계).");
            Assert.That(src, Does.Contain("AddRingButton(\"Btn-Info\", \"정보보기\", OnInfoClicked, UTKButton.Variant.Secondary, 5)"),
                "[315:145 필색] 정보보기 좌상 슬롯 Secondary — 상태보기와 동일 브리지.");
            Assert.That(src, Does.Contain("StyleButton(button, variant)"),
                "[315:138 필색] 링 pill 필색 = StyleButton(variant) 단일 경로(Primary/Secondary 토큰).");
            // 적병사 분기 — 동일 링 토큰, 버튼 구성만 분기(대칭 배치: 말걸기 우상/포섭 좌상/뇌물 하단/정보보기 좌하)
            Assert.That(src, Does.Contain("if (_guard != null && _guard.IsAlly)"),
                "[315:138 분기] 아군/적병사 2분기 유지(P30-B).");
            Assert.That(src, Does.Contain("AddRingButton(\"Btn-Talk\", \"말걸기\", OnTalkClicked, UTKButton.Variant.Secondary, 1)"),
                "[315:138 분기] 적병사 말걸기 = 우상 슬롯(대화하기 동일 슬롯·BeginTalk 동일 콜백).");
            Assert.That(src, Does.Contain("AddRingButton(\"Btn-Recruit\", \"포섭하기\", OnRecruitClicked, UTKButton.Variant.Secondary, 5)"),
                "[315:138 분기] 적병사 포섭하기 = 좌상 슬롯(말걸기 좌우 대칭).");
            Assert.That(src, Does.Contain("뇌물주기 ({bribeCost}골드)"),
                "[315:138 분기] 적병사 뇌물주기 — 뇌물 단가 실데이터 표시 유지(하단 슬롯).");
            Assert.That(src, Does.Contain("AddRingButton(\"Btn-Info\", \"정보보기\", OnInfoClicked, UTKButton.Variant.Secondary, 4)"),
                "[315:138 분기] 적병사 정보보기 = 좌하 슬롯 — 우하 공백(5버튼 대칭).");
            // 아이템 섹션 연계(런타임 상태) — 3모드 + 지급 분기 전부 승계
            Assert.That(src, Does.Contain("ShowItemSection(ItemMode.Drug)"), "[315:138 연계] 물약주기 → 약 모드.");
            Assert.That(src, Does.Contain("ShowItemSection(ItemMode.Food)"), "[315:138 연계] 음식주기 → 음식 모드.");
            Assert.That(src, Does.Contain("ShowItemSection(ItemMode.Equipment)"), "[315:138 연계] 장비주기 → 장비 모드.");
            Assert.That(src, Does.Contain("_guard.EquipAllyItem(item);"), "[315:138 연계] 장비 착용 경로 유지(202차).");
            Assert.That(src, Does.Contain("_guard.GiveAllyFood(item);"), "[315:138 연계] 아군 음식 경로 유지.");
            Assert.That(src, Does.Contain("_guard.ApplyAllyPotion(item);"), "[315:138 연계] 아군 물약 버프 경로 유지.");
            Assert.That(src, Does.Contain("_guard.GiveFood(item);"), "[315:138 연계] 적병사 음식 경로 유지.");
            Assert.That(src, Does.Contain("_guard.GiveDrug(item);"), "[315:138 연계] 적병사 물약 경로 유지.");
            // 칩 2줄 실데이터 바인딩(315:146~147) — 목업 텍스트 주입 금지
            Assert.That(src, Does.Contain("_headerLabel.text = $\"병사 · {_guard.GuardName}\";"),
                "[315:146 바인딩] 칩 이름행 = GuardName 실측 프로퍼티 바인딩.");
            Assert.That(src, Does.Contain("_chipSubLabel.text = $\"Lv.{_guard.Level} · 체력 {_guard.HP:0}/{_guard.MaxHP:0}\";"),
                "[315:147 바인딩] 칩 Lv/체력행 = Level/HP·MaxHP 실측 프로퍼티 바인딩.");
            // [176차 함정] 목업명 "카엘"은 주석(구조용 기록)에만 존재 — 라인 스캔으로 실제 코드 라인만 금지.
            Assert.That(CodeLines(src, l => l.Contains("카엘")), Is.Empty,
                "[315:138 바인딩] 목업 병사명(\"병사 · 카엘\") 런타임 주입 금지 — 데이터 위조 방지(구조용 텍스트는 Figma 전용).");
            // Frameless — 원형 디스크는 타이틀바 없음(251차 승계) + V5 원형 닫기버튼(마우스 닫기 수단)
            Assert.That(src, Does.Contain("UTKWindowChrome.Frameless"),
                "[315:138 구조] Frameless 크롬 — 닫기 = ESC 스택 + 자동닫기 폴링 + 중앙칩 하단 V5 원형 닫기버튼.");
            Assert.That(src, Does.Contain("UTKCloseButton.CreateCloseButton"),
                "[315:138 구조] 닫기버튼 = UTKCloseButton(288:7 진실치 — 32×32 r16 원형 fill #161B22@0.8).");
            // 폐지 확인 — 구 푸터/타이틀 잔존 금지(주석 리터럴 오탐 차단 — 라인 스캔)
            Assert.That(CodeLines(src, l => l.Contains("FooterHint") || l.Contains("SoldierTitle")
                || l.Contains("SoldierSubtitle") || l.Contains("HeaderDivider")), Is.Empty,
                "[Δ 폐지] 타이틀/부제/구분선/FooterHint 원형 프레임 미표기 폐지 — 315:138 단일 소스.");
        }

        // [Figma124 선례] 라인 스캔 — 주석 행 제거 후 실제 코드 라인만 필터(낱 토큰 금지 어서션의 주석 리터럴 오탐 차단).
        private static IEnumerable<string> CodeLines(string source, Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => !l.StartsWith("//", StringComparison.Ordinal) && predicate(l));
        }
    }
}
