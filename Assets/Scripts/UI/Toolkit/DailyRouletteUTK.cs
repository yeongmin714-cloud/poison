// ============================================================================
// [258차 Phase B v2] 데일리 룰렛 UTK 위젯 — 슬롯머신형(단일 세로 릴) 상태이상 추첨 창
//  · 스펙: docs/258_ROUND_SPEC.md 5차 확정(슬롯머신형 재확정) + 슬롯 v2 진실원장(루트 프레임 349:99).
//    구 빠칭코 크랭크-회전판 디자인(그림판 14칸 원주 배치·포인터·크랭크)은 전면 폐기 — v2 슬롯 구성으로 재제작.
//  · 형태(349:99 진실치): 캐비닛 #8A1E17+골드 트림 / 크라운(무문구) / 마퀴 스트립 / 베젤+다크 유리창
//    #0B0E13 / 단일 릴(오목 패널 250×344 #05070A 349:214 + 하우징 210×332 건메탈 #232A33 349:215,
//    세로 3칸 — 중앙 윈바=당첨 260×106 팝아웃(하우징 양측 ~25px 돌출, #F0F6FC 보더 w3+드롭섀도
//    a0.45 +8px 하단 349:252/253), 상·하칸=α0.55 필러 349:237/238) / 측면 레버(받침 52px) /
//    결과 배너 글래스 #161B22@0.702 r14 / 받침대+코인 트레이 / 하단 로스터 그리드(오목 트레이
//    470×200 #05070A 349:261 — 14칩 7×2 54×64 원장색 α0.80+원장 라벨 11px, 당첨 칩=전면 농도+
//    #F0F6FC 보더 w2 349:265).
//  · 연출(5차 확정): 릴 그림 띠가 세로 스크롤 → 감속 정지 → 표시창(3칸) 중앙 윈바에 걸린 그림이 결과.
//    스크롤 중 위아래 흐림(잔상) — UTK 근사: 상·하 디머 스트립(상시) + 회전중 유리 오버레이.
//    릴 대칸(위=c-1/아래=c+1)은 밴드 순서 따름 — 시안의 상·하칸 특정 종류(중독/둔화)는 정지 스냅샷 장식 필러.
//  · 문구(4차 확정 유지): 타이틀/부제 없음, 발동 시각 문구 없음, 원인 규정 문구 없음, 조작 버튼 없음
//    (슬롯 v2 확정 — 개시 오버레이/하단 버튼 전면 삭제, 자동 개시·자동 연출만).
//  · 벡터메시 금지(84차 계약) — rect/circle/border 조합만. 심볼 = StatusEffectBarUTK.BuildGlyphWithColor
//    (id, 흰색) 위임 — 도형 신규 창작 금지, 인게이지 바 글리프 단일 소스.
//  · 색 단일 소스: 칩/릴 칸 배경 = StatusEffectVocabulary.EffectColor(id)(257차 어휘 원장).
//    결과 한글명 = StatusEffectBarUTK.DisplayName(id) 위임(315차 바 라벨 선례 — 어휘 원장 라벨 표 추가 금지).
//  · 릴 기하(진실치 유도): 칸 높이 106(윈바와 동일) + 칸 간격 7 → 피치 113. 하우징 332 = 3×106 + 2×7
//    (3칸 정확히 수납), 오목 패널 344 = 332 + 2×6, 유리창 356 = 344 + 2×6. 윈바 260 = 210 + 2×25 돌출.
//  · 릴 밴드: (SpinFullLoops+3)루프 × 14칸 — 스크롤 구간 [시작, 정지] 전체에서 뷰포트(하우징 332)를
//    항상 덮는 여유 루프(커버리지 수학은 Pin4 계약테스트가 검증). 정지 밴드 top = 결과 칸이
//    중앙 윈바에 오도록 역산(순수 함수 분리 — 단위테스트 대상). 이동 방향 = 아래로(밴드 top 증가).
//  · 배선(UI→Systems 단방향, 구판과 동일 계약): DailyRouletteSystem.OnRouletteStarted 구독 →
//    연출 시작 → 연출 종료 시 DailyRouletteSystem.NotifyRouletteFinished(result) 호출. 위젯은 시스템
//    인스턴스를 소유하지 않고 전역 이벤트/정적 경로만 접근한다(시스템은 위젯을 모른다 — asmdef 방향 계약).
//  · 창 배타: UTKWindowBase.Show → UTKWindowManager.Register 배타(254차) — 개방 시 기존 열린 창 자동 닫힘.
//  · 창 크롬: 글래스 #161B22@0.702 · r14.4 · 보더 1.2 #30363D@0.502(공용 UTKTheme 토큰 — 불투명 패널 금지).
//  · UTK 근사(시안 대응 표기): 드롭섀도=동형 어두운 rect +8px 하단, 원통 음영/비네트=반투명 검정 스트립,
//    유리 하이라이트=전창 백색 a0.06 최상위 오버레이(배경 슬라이스 에셋 미사용).
// ============================================================================

using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;            // SoundManager — [260차] 룰렛 틱/정지음(UI asmdef → Core 참조 실측 완료)
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [258차 Phase B v2] DailyRouletteUTK — 슬롯머신형 데일리 추첨 창(프레임리스 글래스 모달).
    /// 상태 3종: 대기(릴 정지 + 자동 개시 대기) / 회전중(세로 스크롤+잔상) / 결과확정(윈바 하이라이트+로스터 칩+배너).
    /// </summary>
    public class DailyRouletteUTK : UTKWindowBase
    {
        // ── 창 배치 진실치 ──
        private const float WinW = 498f;          // 창 폭(로스터 트레이 470 + 좌우 패딩 14)
        private const float WinH = 757f;          // 창 높이(캐비닛 430 + 배너/받침/로스터)

        // ── 릴 기하(349:214/215/252 진실치) ──
        private const float RecessPanelW = 250f;  // 오목 패널 폭 #05070A
        private const float RecessPanelH = 344f;  // 오목 패널 높이
        private const float HousingW = 210f;      // 릴 하우징 폭(건메탈 #232A33) — 칸 폭
        private const float HousingH = 332f;      // 릴 하우징 높이 = 3칸 수납(3×106 + 2×7)
        internal const float CellHeight = 106f;   // 칸 높이 = 중앙 윈바 높이(349:252)
        internal const float CellPitch = 113f;    // 칸 피치 = 106 + 간격 7
        internal const float WinBarW = 260f;      // 중앙 윈바 폭(팝아웃)
        internal const float WinBarH = 106f;      // 중앙 윈바 높이
        internal const float WinBarOverhang = 25f;// 하우징 양측 돌출(260 = 210 + 2×25)
        internal const int CellCount = 14;        // 칸 수 — StatusEffectId 14종 원장(PlayerStatusEffectSystem:24)

        // ── [258차 v2] 릴 스크롤 연출 상수(단위테스트 핀 대상) ──
        /// <summary>스크롤 지속(초) — 스펙 부록 "2.5~3초 감속 정지" 범위 중앙값 2.8초 채택(구판 계약 승계).</summary>
        internal const float SpinDurationSeconds = 2.8f;
        /// <summary>감속 지수 — ease-out 1-(1-t)^3: 고속 시작 → 지수 감속 → 단일 칸 폴인 정지.</summary>
        internal const float SpinDecelExponent = 3f;
        /// <summary>정지 랩 정렬 완회 루프 수 — 결과 칸 도달 전 최소 연출 길이 보장(아래 방향 스크롤).</summary>
        internal const int SpinFullLoops = 2;
        /// <summary>밴드 루프 수 = 스크롤 완회 2 + 정지 하단 여유 1 + 시작 상단 여유 2 — 뷰포트 커버리지 보장.</summary>
        internal const int BandLoopCount = SpinFullLoops + 3;
        /// <summary>루프 1회 길이(px) = 14칸 × 피치 113 = 1582.</summary>
        internal const float ReelLoopPx = CellCount * CellPitch;
        /// <summary>밴드 전체 높이(px) = 5루프 × 1582 = 7910.</summary>
        internal const float BandHeightPx = BandLoopCount * CellCount * CellPitch;
        /// <summary>릴 뷰포트 중앙 y(하우징 로컬) — 중앙 윈바 중심 = 하우징 정중앙.</summary>
        internal const float ViewportCenterY = HousingH * 0.5f;
        /// <summary>대기 자동 개시 지연(ms) — 슬롯 v2 확정: 조작 버튼 없음, 자동 개시만(최소 노출 후).</summary>
        private const long AutoSpinDelayMs = 900;
        /// <summary>스크롤 스텝 주기(ms) — 프레임 근사 폴링(StatusEffectBarUTK PollMs 선례).</summary>
        private const long SpinStepMs = 16;
        /// <summary>[260차] 틱 간격(스텝 수) — 틱≈8발/초 튜닝 상수(16ms 스텝 × 8 ≈ 7.8발/초).</summary>
        internal const int TickEverySteps = 8;
        /// <summary>[260차] 자동 닫힘 지연(초) — 사용자 확정: 연출 종료·결과 표시 후 3초.</summary>
        internal const float AutoCloseDelaySeconds = 3f;
        /// <summary>레버 기울기(도) — 개시 시 당김(-) → 감속과 함께 복귀(레버 당김 연출 근사).</summary>
        private const float LeverPullDeg = 18f;

        // ── 로스터 그리드(349:261/265 진실치) ──
        private const float RosterTrayW = 470f;   // 오목 트레이 폭
        private const float RosterTrayH = 200f;   // 오목 트레이 높이
        private const float RosterChipW = 54f;    // 칩 폭(7열)
        private const float RosterChipH = 64f;    // 칩 높이(2행)
        internal const float RosterChipAlpha = 0.80f; // 칩 배경 알파(원장색 α0.80 — 당첨 칩은 1.0)

        // ── 창 크롬/기기 토큰 — 슬롯 v2 진실치 + GitHub-dark 공용 글래스 ──
        private static class Chrome
        {
            public static readonly Color Body = UTKTheme.GlassPanelFill;                  // 창 본체 글래스 #161B22@0.702
            public static readonly Color Edge = UTKTheme.GlassPanelStroke;                // 보더 #30363D@0.502
            public static readonly Color Cabinet = Hex(0x8A1E17);                         // 캐비닛 본체(레트로 레드)
            public static readonly Color CabinetShade = Hex(0x5E1410);                    // 캐비닛 음영(받침대 — 본체 어두운판)
            public static readonly Color Gold = UTKTheme.Gold;                            // 골드 트림 #E3B341(공용 토큰)
            public static readonly Color GlassWindow = Hex(0x0B0E13);                     // 다크 유리창
            public static readonly Color Recess = Hex(0x05070A);                          // 오목 패널/로스터 트레이
            public static readonly Color Housing = Hex(0x232A33);                         // 릴 하우징 건메탈
            public static readonly Color WinBarBorder = Hex(0xF0F6FC);                    // 윈바/당첨 칩 보더
            public static readonly Color Metal = Hex(0x8B949E);                           // 레버 스틸(텍스트 딤 톤 공용)
            public static readonly Color Border = Hex(0x30363D);                          // 구조 보더
            public static readonly Color TextMain = Hex(0xF0F6FC);                        // 텍스트 주색
            public static readonly Color TextDim = Hex(0x8B949E);                         // 보조 톤
        }

        private static Color Hex(int rgb) => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);

        // ── 상태 ──
        /// <summary>[258차] 연출 상태 — internal 노출은 EditMode 계약테스트 판독용(IVT — NPCDialoguePanelUTK 선례).</summary>
        internal enum SpinState { Waiting, Spinning, Result }
        private SpinState _state = SpinState.Waiting;
        private StatusEffectId? _pendingResult;
        private bool _notified;
        private float _spinStartRealtime;
        private int _spinSteps;             // [260차] 틱 카운터 — TickEverySteps 배수마다 틱음
        private bool _autoCloseScheduled;   // [260차] 자동 닫힘 스케줄 중복 방지 가드

        // ── 레퍼런스 ──
        private readonly VisualElement[] _chips = new VisualElement[CellCount];
        private readonly StatusEffectId[] _chipIds = new StatusEffectId[CellCount];
        private VisualElement _band;          // 릴 그림 띠(세로 스크롤 대상)
        private VisualElement _winBar;        // 중앙 윈바(고정 팝아웃 프레임)
        private VisualElement _winGlow;       // 결과확정 글로우(윈바 뒤)
        private VisualElement _winBrighten;   // 결과확정 밝게(윈바 내부)
        private VisualElement _ghost;         // 회전중 잔상 오버레이(위아래 흐림 근사)
        private VisualElement _lever;         // 측면 레버 그룹(개시 당김 연출)
        private Label _resultLabel;           // 결과 배너 라벨

        private static DailyRouletteUTK _instance;

        // ===== 싱글턴 / 자가부트 =====

        /// <summary>멱등 팩토리 — StatusEffectBarUTK.Ensure 선례. UIRoot 미준비 시 Show 경로에서 부착.</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new DailyRouletteUTK();
        }

        /// <summary>[258차] 자가부트 — 씬 배치 없는 세션 상주 위젯(StatusEffectBarUTK Bootstrap 선례).
        /// 이벤트 구독은 생성자에서 수행 → 발화 시점을 놓치지 않는다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => Ensure();

        /// <summary>[258차] 테스트 판독용 싱글턴 접근(IVT).</summary>
        internal static DailyRouletteUTK InstanceForTest => _instance;

        /// <summary>[258차] 테스트 격리 — 구독 해지 + 싱글턴 해제(63-B ResetForTest 선례). 런타임 호출 금지.</summary>
        internal static void ResetForTest()
        {
            if (_instance == null) return;
            _instance.UnsubscribeForTest();
            if (_instance.IsOpen) _instance.Hide();
            _instance = null;
        }

        // ===== 생성/구성 =====

        private DailyRouletteUTK() : base(string.Empty, new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            name = "DailyRouletteWindow";
            _content.style.flexDirection = FlexDirection.Column;
            _content.style.alignItems = Align.Center;
            _content.style.paddingLeft = _content.style.paddingRight = 14f;
            _content.style.paddingTop = _content.style.paddingBottom = 12f;

            BuildMachineArea();
            BuildResultBanner();
            BuildBase();
            BuildRosterGrid();
            ApplyGlassChrome();
            ApplyUIToolkitFont(this);

            // [258차] 배선 — 시스템 발화 구독(단방향). 연출 종료 통보는 NotifyFinishedOnce 경유.
            DailyRouletteSystem.OnRouletteStarted += OnRouletteStarted;
        }

        /// <summary>[258차] 창 크롬 글래스 — 프레임리스 기본(#161B22 불투명)을 공용 글래스 토큰으로 교체.
        /// fill #161B22@0.702 · 보더 1.2 #30363D@0.502 · r14.4(불투명 패널 금지 계약 — TerritoryInfoPopup 선례).</summary>
        private void ApplyGlassChrome()
        {
            style.backgroundColor = Chrome.Body;
            style.backgroundImage = new StyleBackground(StyleKeyword.None);
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = UTKTheme.GlassStrokeWidth;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = Chrome.Edge;
            style.borderTopLeftRadius = style.borderTopRightRadius = UTKTheme.GlassRadius;
            style.borderBottomLeftRadius = style.borderBottomRightRadius = UTKTheme.GlassRadius;
        }

        // ===== 머신 영역(캐비닛 + 릴 + 윈바 + 레버) =====

        private void BuildMachineArea()
        {
            var area = new VisualElement();
            area.name = "RouletteMachineArea";
            area.style.width = RosterTrayW;      // 로스터와 동일 폭 — 기기 중앙 정렬 기준
            area.style.height = 430f;
            _content.Add(area);

            BuildCabinet(area);
            BuildLever(area);
        }

        /// <summary>캐비닛 #8A1E17 — 크라운(무문구) + 마퀴 스트립 + 베젤/다크 유리창 + 릴(오목 패널·하우징·밴드·윈바).</summary>
        private void BuildCabinet(VisualElement area)
        {
            var cabinet = new VisualElement();
            cabinet.name = "RouletteCabinet";
            cabinet.style.position = Position.Absolute;
            cabinet.style.left = (RosterTrayW - 300f) * 0.5f;   // 85 — 머신 영역 중앙
            cabinet.style.top = 0f;
            cabinet.style.width = 300f;
            cabinet.style.height = 430f;
            cabinet.style.backgroundColor = new StyleColor(Chrome.Cabinet);
            cabinet.style.borderTopWidth = cabinet.style.borderBottomWidth = 1.2f;
            cabinet.style.borderLeftWidth = cabinet.style.borderRightWidth = 1.2f;
            cabinet.style.borderTopColor = cabinet.style.borderBottomColor = new StyleColor(Chrome.Gold);   // 골드 트림
            cabinet.style.borderLeftColor = cabinet.style.borderRightColor = new StyleColor(Chrome.Gold);
            cabinet.style.borderTopLeftRadius = cabinet.style.borderTopRightRadius = 12f;
            cabinet.style.borderBottomLeftRadius = cabinet.style.borderBottomRightRadius = 8f;
            area.Add(cabinet);

            // 크라운(무문구) — 골드 장식 블록.
            var crown = new VisualElement();
            crown.name = "RouletteCrown";
            crown.style.position = Position.Absolute;
            crown.style.left = 40f; crown.style.top = 6f;
            crown.style.width = 220f; crown.style.height = 22f;
            crown.style.backgroundColor = new StyleColor(Chrome.Gold);
            crown.style.borderTopWidth = crown.style.borderBottomWidth = 1.2f;
            crown.style.borderLeftWidth = crown.style.borderRightWidth = 1.2f;
            crown.style.borderTopColor = crown.style.borderBottomColor = new StyleColor(new Color(0f, 0f, 0f, 0.4f));
            crown.style.borderLeftColor = crown.style.borderRightColor = new StyleColor(new Color(0f, 0f, 0f, 0.4f));
            crown.style.borderTopLeftRadius = crown.style.borderTopRightRadius = 6f;
            crown.style.borderBottomLeftRadius = crown.style.borderBottomRightRadius = 2f;
            crown.pickingMode = PickingMode.Ignore;
            cabinet.Add(crown);

            // 크라운 접촉 그림자 a0.35(349:258).
            var crownShadow = new VisualElement();
            crownShadow.name = "RouletteCrownShadow";
            crownShadow.style.position = Position.Absolute;
            crownShadow.style.left = 30f; crownShadow.style.top = 28f;
            crownShadow.style.width = 240f; crownShadow.style.height = 5f;
            crownShadow.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.35f));
            crownShadow.pickingMode = PickingMode.Ignore;
            cabinet.Add(crownShadow);

            // 마퀴 스트립 — 오목 띠 + 골드 벌브 도트 9개.
            var marquee = new VisualElement();
            marquee.name = "RouletteMarquee";
            marquee.style.position = Position.Absolute;
            marquee.style.left = 15f; marquee.style.top = 38f;
            marquee.style.width = 270f; marquee.style.height = 16f;
            marquee.style.backgroundColor = new StyleColor(Chrome.Recess);
            marquee.style.borderTopWidth = marquee.style.borderBottomWidth = 1.2f;
            marquee.style.borderLeftWidth = marquee.style.borderRightWidth = 1.2f;
            marquee.style.borderTopColor = marquee.style.borderBottomColor = new StyleColor(Chrome.Border);
            marquee.style.borderLeftColor = marquee.style.borderRightColor = new StyleColor(Chrome.Border);
            marquee.style.borderTopLeftRadius = marquee.style.borderTopRightRadius = 8f;
            marquee.style.borderBottomLeftRadius = marquee.style.borderBottomRightRadius = 8f;
            marquee.style.flexDirection = FlexDirection.Row;
            marquee.style.justifyContent = Justify.Center;
            marquee.style.alignItems = Align.Center;
            marquee.style.paddingLeft = marquee.style.paddingRight = 8f;
            marquee.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < 9; i++)
            {
                var bulb = new VisualElement();
                bulb.name = $"RouletteBulb_{i}";
                bulb.style.width = 6f; bulb.style.height = 6f;
                bulb.style.backgroundColor = new StyleColor(Chrome.Gold);
                bulb.style.borderTopLeftRadius = bulb.style.borderTopRightRadius = 3f;
                bulb.style.borderBottomLeftRadius = bulb.style.borderBottomRightRadius = 3f;
                bulb.style.marginLeft = 11f; bulb.style.marginRight = 11f;   // 간격 22px — IStyle.itemSpacing 부재(CS1061) 마진 대체
                bulb.pickingMode = PickingMode.Ignore;
                marquee.Add(bulb);
            }
            cabinet.Add(marquee);

            BuildReelWindow(cabinet);

            // 캐비닛 측면 비네트 a0.25(349:263/264) — 유리창 위 얹기.
            var vinL = new VisualElement();
            vinL.name = "RouletteCabinetVignetteL";
            vinL.style.position = Position.Absolute;
            vinL.style.left = 0f; vinL.style.top = 0f;
            vinL.style.width = 10f; vinL.style.height = 430f;
            vinL.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.25f));
            vinL.pickingMode = PickingMode.Ignore;
            cabinet.Add(vinL);
            var vinR = new VisualElement();
            vinR.name = "RouletteCabinetVignetteR";
            vinR.style.position = Position.Absolute;
            vinR.style.left = 290f; vinR.style.top = 0f;
            vinR.style.width = 10f; vinR.style.height = 430f;
            vinR.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.25f));
            vinR.pickingMode = PickingMode.Ignore;
            cabinet.Add(vinR);
        }

        /// <summary>다크 유리창 #0B0E13 + 단일 릴(오목 패널 → 하우징 → 밴드 → 음영/디머/잔상 → 윈바 팝아웃 → 유리 하이라이트).</summary>
        private void BuildReelWindow(VisualElement cabinet)
        {
            var glass = new VisualElement();
            glass.name = "RouletteGlassWindow";
            glass.style.position = Position.Absolute;
            glass.style.left = 15f; glass.style.top = 62f;
            glass.style.width = 270f; glass.style.height = 356f;
            glass.style.backgroundColor = new StyleColor(Chrome.GlassWindow);
            glass.style.borderTopWidth = glass.style.borderBottomWidth = 1.2f;
            glass.style.borderLeftWidth = glass.style.borderRightWidth = 1.2f;
            glass.style.borderTopColor = glass.style.borderBottomColor = new StyleColor(Chrome.Border);
            glass.style.borderLeftColor = glass.style.borderRightColor = new StyleColor(Chrome.Border);
            glass.style.borderTopLeftRadius = glass.style.borderTopRightRadius = 10f;
            glass.style.borderBottomLeftRadius = glass.style.borderBottomRightRadius = 10f;
            glass.pickingMode = PickingMode.Ignore;
            cabinet.Add(glass);

            // 오목 패널 250×344 #05070A(349:214) + 내부 그림자 링 a0.30(349:235 — 어두운 보더 근사).
            var recess = new VisualElement();
            recess.name = "RouletteRecessPanel";
            recess.style.position = Position.Absolute;
            recess.style.left = 10f; recess.style.top = 6f;
            recess.style.width = RecessPanelW; recess.style.height = RecessPanelH;
            recess.style.backgroundColor = new StyleColor(Chrome.Recess);
            recess.style.borderTopWidth = recess.style.borderBottomWidth = 2f;
            recess.style.borderLeftWidth = recess.style.borderRightWidth = 2f;
            recess.style.borderTopColor = recess.style.borderBottomColor = new StyleColor(new Color(0f, 0f, 0f, 0.30f));
            recess.style.borderLeftColor = recess.style.borderRightColor = new StyleColor(new Color(0f, 0f, 0f, 0.30f));
            recess.style.borderTopLeftRadius = recess.style.borderTopRightRadius = 8f;
            recess.style.borderBottomLeftRadius = recess.style.borderBottomRightRadius = 8f;
            recess.pickingMode = PickingMode.Ignore;
            glass.Add(recess);

            // 릴 하우징 210×332 건메탈 #232A33(349:215) — 밴드 클립 뷰포트(overflow hidden).
            var housing = new VisualElement();
            housing.name = "RouletteReelHousing";
            housing.style.position = Position.Absolute;
            housing.style.left = 20f; housing.style.top = 6f;
            housing.style.width = HousingW; housing.style.height = HousingH;
            housing.style.backgroundColor = new StyleColor(Chrome.Housing);
            housing.style.borderTopWidth = housing.style.borderBottomWidth = 1.2f;
            housing.style.borderLeftWidth = housing.style.borderRightWidth = 1.2f;
            housing.style.borderTopColor = housing.style.borderBottomColor = new StyleColor(Hex(0x141A1F));
            housing.style.borderLeftColor = housing.style.borderRightColor = new StyleColor(Hex(0x141A1F));
            housing.style.borderTopLeftRadius = housing.style.borderTopRightRadius = 6f;
            housing.style.borderBottomLeftRadius = housing.style.borderBottomRightRadius = 6f;
            housing.style.overflow = Overflow.Hidden;   // 릴 밴드 클립 — 3칸 표시창
            housing.pickingMode = PickingMode.Ignore;
            recess.Add(housing);

            BuildReelBand(housing);

            // 원통 음영 — 하우징 좌우 측면 스트립(349:246~251 근사).
            var cylL = new VisualElement();
            cylL.name = "RouletteCylinderShadeL";
            cylL.style.position = Position.Absolute;
            cylL.style.left = 0f; cylL.style.top = 0f;
            cylL.style.width = 8f; cylL.style.height = HousingH;
            cylL.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.25f));
            cylL.pickingMode = PickingMode.Ignore;
            housing.Add(cylL);
            var cylR = new VisualElement();
            cylR.name = "RouletteCylinderShadeR";
            cylR.style.position = Position.Absolute;
            cylR.style.left = HousingW - 8f; cylR.style.top = 0f;
            cylR.style.width = 8f; cylR.style.height = HousingH;
            cylR.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.25f));
            cylR.pickingMode = PickingMode.Ignore;
            housing.Add(cylR);

            // 상·하칸 필러 디머 — 시안 α0.55 필러 근사(유리창색 a0.45 오버레이 → 유효 0.55).
            var dimTop = new VisualElement();
            dimTop.name = "RouletteCellDimTop";
            dimTop.style.position = Position.Absolute;
            dimTop.style.left = 0f; dimTop.style.top = 0f;
            dimTop.style.width = HousingW; dimTop.style.height = ViewportCenterY - CellHeight * 0.5f;
            dimTop.style.backgroundColor = new StyleColor(new Color(Chrome.GlassWindow.r, Chrome.GlassWindow.g, Chrome.GlassWindow.b, 0.45f));
            dimTop.pickingMode = PickingMode.Ignore;
            housing.Add(dimTop);
            var dimBottom = new VisualElement();
            dimBottom.name = "RouletteCellDimBottom";
            dimBottom.style.position = Position.Absolute;
            dimBottom.style.left = 0f;
            dimBottom.style.top = ViewportCenterY + CellHeight * 0.5f;
            dimBottom.style.width = HousingW; dimBottom.style.height = ViewportCenterY - CellHeight * 0.5f;
            dimBottom.style.backgroundColor = new StyleColor(new Color(Chrome.GlassWindow.r, Chrome.GlassWindow.g, Chrome.GlassWindow.b, 0.45f));
            dimBottom.pickingMode = PickingMode.Ignore;
            housing.Add(dimBottom);

            // 잔상 오버레이 — 회전중 전면 흐림 근사(스크롤 중 위아래 흐림).
            _ghost = new VisualElement();
            _ghost.name = "RouletteGhostOverlay";
            _ghost.style.position = Position.Absolute;
            _ghost.style.left = 0f; _ghost.style.top = 0f;
            _ghost.style.width = HousingW; _ghost.style.height = HousingH;
            _ghost.style.backgroundColor = new StyleColor(new Color(Chrome.GlassWindow.r, Chrome.GlassWindow.g, Chrome.GlassWindow.b, 0.30f));
            _ghost.style.display = DisplayStyle.None;
            _ghost.pickingMode = PickingMode.Ignore;
            housing.Add(_ghost);

            // 창 좌우 비네트 a0.30(349:256/257) — 유리창 좌우 에지.
            var gVinL = new VisualElement();
            gVinL.name = "RouletteWindowVignetteL";
            gVinL.style.position = Position.Absolute;
            gVinL.style.left = 0f; gVinL.style.top = 0f;
            gVinL.style.width = 12f; gVinL.style.height = 356f;
            gVinL.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.30f));
            gVinL.pickingMode = PickingMode.Ignore;
            glass.Add(gVinL);
            var gVinR = new VisualElement();
            gVinR.name = "RouletteWindowVignetteR";
            gVinR.style.position = Position.Absolute;
            gVinR.style.left = 258f; gVinR.style.top = 0f;
            gVinR.style.width = 12f; gVinR.style.height = 356f;
            gVinR.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.30f));
            gVinR.pickingMode = PickingMode.Ignore;
            glass.Add(gVinR);

            // 중앙 윈바 팝아웃 — 결과확정 글로우(윈바 뒤, 349:253 근사) + 드롭섀도(a0.45 +8px 하단) + 윈바 본체.
            _winGlow = new VisualElement();
            _winGlow.name = "RouletteWinGlow";
            _winGlow.style.position = Position.Absolute;
            _winGlow.style.left = 5f - 6f; _winGlow.style.top = 125f - 6f;
            _winGlow.style.width = WinBarW + 12f; _winGlow.style.height = WinBarH + 12f;
            _winGlow.style.borderTopLeftRadius = _winGlow.style.borderTopRightRadius = 10f;
            _winGlow.style.borderBottomLeftRadius = _winGlow.style.borderBottomRightRadius = 10f;
            _winGlow.style.display = DisplayStyle.None;
            _winGlow.pickingMode = PickingMode.Ignore;
            glass.Add(_winGlow);

            var winShadow = new VisualElement();
            winShadow.name = "RouletteWinShadow";
            winShadow.style.position = Position.Absolute;
            winShadow.style.left = 5f; winShadow.style.top = 125f + 8f;   // 드롭섀도 +8px 하단
            winShadow.style.width = WinBarW; winShadow.style.height = WinBarH;
            winShadow.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.45f));
            winShadow.style.borderTopLeftRadius = winShadow.style.borderTopRightRadius = 8f;
            winShadow.style.borderBottomLeftRadius = winShadow.style.borderBottomRightRadius = 8f;
            winShadow.pickingMode = PickingMode.Ignore;
            glass.Add(winShadow);

            _winBar = new VisualElement();
            _winBar.name = "RouletteWinBar";
            _winBar.style.position = Position.Absolute;
            _winBar.style.left = 5f;                                   // 하우징 좌측에서 -25(팝아웃) = 유리창 x 5
            _winBar.style.top = 125f;                                  // 하우징 y 12 + 중앙 칸 top 113
            _winBar.style.width = WinBarW; _winBar.style.height = WinBarH;
            _winBar.style.backgroundColor = new StyleColor(Color.clear);   // 릴 칸이 비쳐 통과 — 정지 칸 = 결과
            _winBar.style.borderTopWidth = _winBar.style.borderBottomWidth = 3f;
            _winBar.style.borderLeftWidth = _winBar.style.borderRightWidth = 3f;
            _winBar.style.borderTopColor = _winBar.style.borderBottomColor = new StyleColor(Chrome.WinBarBorder);
            _winBar.style.borderLeftColor = _winBar.style.borderRightColor = new StyleColor(Chrome.WinBarBorder);
            _winBar.style.borderTopLeftRadius = _winBar.style.borderTopRightRadius = 8f;
            _winBar.style.borderBottomLeftRadius = _winBar.style.borderBottomRightRadius = 8f;
            _winBar.style.flexDirection = FlexDirection.Column;
            _winBar.style.justifyContent = Justify.Center;
            _winBar.style.alignItems = Align.Center;
            _winBar.pickingMode = PickingMode.Ignore;
            glass.Add(_winBar);

            _winBrighten = new VisualElement();
            _winBrighten.name = "RouletteWinBrighten";
            _winBrighten.style.width = WinBarW - 6f; _winBrighten.style.height = WinBarH - 6f;
            _winBrighten.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.18f));
            _winBrighten.style.borderTopLeftRadius = _winBrighten.style.borderTopRightRadius = 6f;
            _winBrighten.style.borderBottomLeftRadius = _winBrighten.style.borderBottomRightRadius = 6f;
            _winBrighten.style.display = DisplayStyle.None;
            _winBrighten.pickingMode = PickingMode.Ignore;
            _winBar.Add(_winBrighten);

            // 유리 하이라이트 — 전창 a0.06 최상위(349:259, 반사 스트립 금지 대체).
            var highlight = new VisualElement();
            highlight.name = "RouletteGlassHighlight";
            highlight.style.position = Position.Absolute;
            highlight.style.left = 0f; highlight.style.top = 0f;
            highlight.style.width = 270f; highlight.style.height = 356f;
            highlight.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.06f));
            highlight.style.borderTopLeftRadius = highlight.style.borderTopRightRadius = 10f;
            highlight.style.borderBottomLeftRadius = highlight.style.borderBottomRightRadius = 10f;
            highlight.pickingMode = PickingMode.Ignore;
            glass.Add(highlight);
        }

        /// <summary>릴 그림 띠 — (SpinFullLoops+3)루프 × 14칸, 칸 k = id(k%14) 원장 순서(위→아래 오름차순).
        /// 세로 스크롤 = 본 요소 translate.y 주입(ApplyBandTop). 하우징 overflow hidden으로 3칸만 노출.</summary>
        private void BuildReelBand(VisualElement housing)
        {
            _band = new VisualElement();
            _band.name = "RouletteReelBand";
            _band.style.position = Position.Absolute;
            _band.style.left = 0f; _band.style.top = 0f;
            _band.style.width = HousingW;
            _band.style.height = BandHeightPx;
            _band.pickingMode = PickingMode.Ignore;
            housing.Add(_band);

            for (int k = 0; k < BandLoopCount * CellCount; k++)
            {
                var id = (StatusEffectId)(k % CellCount);   // 칸 순서 = StatusEffectId 원장 순서(칸 index = (int)id)
                var cell = new VisualElement();
                cell.name = $"RouletteReelCell_{k}_{id}";
                cell.style.position = Position.Absolute;
                cell.style.left = 0f;
                cell.style.top = k * CellPitch;
                cell.style.width = HousingW;
                cell.style.height = CellHeight;
                cell.style.backgroundColor = new StyleColor(StatusEffectVocabulary.EffectColor(id));   // [258차] 색 단일 소스
                cell.style.flexDirection = FlexDirection.Column;
                cell.style.justifyContent = Justify.Center;
                cell.style.alignItems = Align.Center;
                cell.pickingMode = PickingMode.Ignore;

                // [258차] 심볼 위임 — StatusEffectBarUTK.BuildGlyphWithColor(id, 흰색). 로직 복제 없음.
                // 심볼 내 짙은 점(#141A1F)은 BuildXxxGlyph 내부 고정색으로 유지된다.
                var glyph = StatusEffectBarUTK.BuildGlyphWithColor(id, Color.white);
                glyph.pickingMode = PickingMode.Ignore;
                cell.Add(glyph);

                _band.Add(cell);
            }
        }

        /// <summary>측면 레버 — 받침(캐비닛 우측 외측 확장) + 스틸 + 손잡이 구슬. 개시 시 당김 기울기 연출.</summary>
        private void BuildLever(VisualElement area)
        {
            var bracket = new VisualElement();
            bracket.name = "RouletteLeverBracket";
            bracket.style.position = Position.Absolute;
            bracket.style.left = 379f; bracket.style.top = 196f;   // 캐비닛 우측 에지(385)와 6px 겹침 — 외측 확장
            bracket.style.width = 56f; bracket.style.height = 24f;
            bracket.style.backgroundColor = new StyleColor(Chrome.Housing);
            bracket.style.borderTopWidth = bracket.style.borderBottomWidth = 1.2f;
            bracket.style.borderLeftWidth = bracket.style.borderRightWidth = 1.2f;
            bracket.style.borderTopColor = bracket.style.borderBottomColor = new StyleColor(Chrome.Border);
            bracket.style.borderLeftColor = bracket.style.borderRightColor = new StyleColor(Chrome.Border);
            bracket.style.borderTopLeftRadius = bracket.style.borderTopRightRadius = 4f;
            bracket.style.borderBottomLeftRadius = bracket.style.borderBottomRightRadius = 4f;
            bracket.pickingMode = PickingMode.Ignore;
            area.Add(bracket);

            _lever = new VisualElement();
            _lever.name = "RouletteLever";
            _lever.style.position = Position.Absolute;
            _lever.style.left = 392f; _lever.style.top = 108f;
            _lever.style.width = 28f; _lever.style.height = 112f;
            _lever.pickingMode = PickingMode.Ignore;

            var stick = new VisualElement();
            stick.name = "RouletteLeverStick";
            stick.style.position = Position.Absolute;
            stick.style.left = 10f; stick.style.top = 18f;
            stick.style.width = 8f; stick.style.height = 80f;
            stick.style.backgroundColor = new StyleColor(Chrome.Metal);
            stick.style.borderTopLeftRadius = stick.style.borderTopRightRadius = 4f;
            stick.style.borderBottomLeftRadius = stick.style.borderBottomRightRadius = 4f;
            stick.pickingMode = PickingMode.Ignore;
            _lever.Add(stick);

            var knob = new VisualElement();
            knob.name = "RouletteLeverKnob";
            knob.style.position = Position.Absolute;
            knob.style.left = 4f; knob.style.top = 0f;
            knob.style.width = 20f; knob.style.height = 20f;
            knob.style.backgroundColor = new StyleColor(UTKTheme.Danger);
            knob.style.borderTopWidth = knob.style.borderBottomWidth = 1.2f;
            knob.style.borderLeftWidth = knob.style.borderRightWidth = 1.2f;
            knob.style.borderTopColor = knob.style.borderBottomColor = new StyleColor(new Color(0f, 0f, 0f, 0.4f));
            knob.style.borderLeftColor = knob.style.borderRightColor = new StyleColor(new Color(0f, 0f, 0f, 0.4f));
            knob.style.borderTopLeftRadius = knob.style.borderTopRightRadius = 10f;
            knob.style.borderBottomLeftRadius = knob.style.borderBottomRightRadius = 10f;
            knob.pickingMode = PickingMode.Ignore;
            _lever.Add(knob);

            area.Add(_lever);
        }

        // ===== 결과 배너(글래스 r14) + 받침대/코인 트레이 + 하단 로스터 그리드 =====

        /// <summary>결과 배너 — 글래스 #161B22@0.702 r14(349 진실치). 결과확정 시 상태이상명 표기.</summary>
        private void BuildResultBanner()
        {
            var wrap = new VisualElement();
            wrap.name = "RouletteBannerArea";
            wrap.style.marginTop = 10f;
            wrap.style.width = RosterTrayW;
            wrap.style.height = 51f;
            _content.Add(wrap);

            var banner = new VisualElement();
            banner.name = "RouletteResultBanner";
            banner.style.width = RosterTrayW;
            banner.style.height = 46f;
            banner.style.backgroundColor = new StyleColor(Chrome.Body);          // #161B22@0.702 — 공용 글래스 토큰
            banner.style.borderTopWidth = banner.style.borderBottomWidth = UTKTheme.GlassStrokeWidth;
            banner.style.borderLeftWidth = banner.style.borderRightWidth = UTKTheme.GlassStrokeWidth;
            banner.style.borderTopColor = banner.style.borderBottomColor = new StyleColor(Chrome.Edge);
            banner.style.borderLeftColor = banner.style.borderRightColor = new StyleColor(Chrome.Edge);
            banner.style.borderTopLeftRadius = banner.style.borderTopRightRadius = UTKTheme.GlassRadius;
            banner.style.borderBottomLeftRadius = banner.style.borderBottomRightRadius = UTKTheme.GlassRadius;
            banner.style.flexDirection = FlexDirection.Column;
            banner.style.justifyContent = Justify.Center;
            banner.style.alignItems = Align.Center;
            wrap.Add(banner);

            // 배너 하단 접촉 그림자 a0.30(349:262).
            var contact = new VisualElement();
            contact.name = "RouletteBannerShadow";
            contact.style.position = Position.Absolute;
            contact.style.left = 8f; contact.style.top = 46f;
            contact.style.width = RosterTrayW - 16f; contact.style.height = 5f;
            contact.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.30f));
            contact.pickingMode = PickingMode.Ignore;
            wrap.Add(contact);

            _resultLabel = new Label(string.Empty);
            _resultLabel.name = "RouletteResult";
            _resultLabel.style.fontSize = 20f;
            _resultLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _resultLabel.style.color = new StyleColor(Chrome.TextMain);
            _resultLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _resultLabel.style.display = DisplayStyle.None;   // 결과확정에서만 표시
            banner.Add(_resultLabel);
        }

        /// <summary>받침대 + 코인 트레이 — 캐비닛 하단 베이스 블록.</summary>
        private void BuildBase()
        {
            var baseBlock = new VisualElement();
            baseBlock.name = "RouletteBase";
            baseBlock.style.marginTop = 6f;
            baseBlock.style.width = 300f;
            baseBlock.style.height = 26f;
            baseBlock.style.backgroundColor = new StyleColor(Chrome.CabinetShade);
            baseBlock.style.borderTopLeftRadius = baseBlock.style.borderTopRightRadius = 2f;
            baseBlock.style.borderBottomLeftRadius = baseBlock.style.borderBottomRightRadius = 8f;
            _content.Add(baseBlock);

            var tray = new VisualElement();
            tray.name = "RouletteCoinTray";
            tray.style.position = Position.Absolute;
            tray.style.left = 118f; tray.style.top = 7f;
            tray.style.width = 64f; tray.style.height = 12f;
            tray.style.backgroundColor = new StyleColor(Chrome.Recess);
            tray.style.borderTopWidth = tray.style.borderBottomWidth = 1.2f;
            tray.style.borderLeftWidth = tray.style.borderRightWidth = 1.2f;
            tray.style.borderTopColor = tray.style.borderBottomColor = new StyleColor(Chrome.Border);
            tray.style.borderLeftColor = tray.style.borderRightColor = new StyleColor(Chrome.Border);
            tray.style.borderTopLeftRadius = tray.style.borderTopRightRadius = 6f;
            tray.style.borderBottomLeftRadius = tray.style.borderBottomRightRadius = 6f;
            baseBlock.Add(tray);
        }

        /// <summary>하단 로스터 그리드(349:261) — 오목 트레이 470×200 + 14칩 7×2(54×64, 원장색 α0.80 + 원장 라벨 11px).
        /// 7열 랩: 내부폭 438 = 7×54 + 6×10 정확히 일치 → 8번째 칩에서 자동 랩(2행).</summary>
        private void BuildRosterGrid()
        {
            var tray = new VisualElement();
            tray.name = "RouletteRosterTray";
            tray.style.marginTop = 10f;
            tray.style.width = RosterTrayW;
            tray.style.height = RosterTrayH;
            tray.style.backgroundColor = new StyleColor(Chrome.Recess);
            tray.style.borderTopWidth = tray.style.borderBottomWidth = 2f;
            tray.style.borderLeftWidth = tray.style.borderRightWidth = 2f;
            tray.style.borderTopColor = tray.style.borderBottomColor = new StyleColor(new Color(0f, 0f, 0f, 0.30f));
            tray.style.borderLeftColor = tray.style.borderRightColor = new StyleColor(new Color(0f, 0f, 0f, 0.30f));
            tray.style.borderTopLeftRadius = tray.style.borderTopRightRadius = 10f;
            tray.style.borderBottomLeftRadius = tray.style.borderBottomRightRadius = 10f;
            tray.style.flexDirection = FlexDirection.Row;
            tray.style.flexWrap = Wrap.Wrap;
            tray.style.justifyContent = Justify.Center;
            tray.style.alignItems = Align.Center;
            tray.style.alignContent = Align.Center;
            tray.style.paddingLeft = tray.style.paddingRight = 16f;
            tray.style.paddingTop = tray.style.paddingBottom = 16f;
            _content.Add(tray);

            for (int i = 0; i < CellCount; i++)
            {
                var id = (StatusEffectId)i;
                _chipIds[i] = id;
                var c = StatusEffectVocabulary.EffectColor(id);
                var chip = new VisualElement();
                chip.name = $"RouletteChip_{id}";
                chip.style.width = RosterChipW;
                chip.style.height = RosterChipH;
                chip.style.backgroundColor = new StyleColor(new Color(c.r, c.g, c.b, RosterChipAlpha));   // 원장색 α0.80
                chip.style.borderTopLeftRadius = chip.style.borderTopRightRadius = 8f;
                chip.style.borderBottomLeftRadius = chip.style.borderBottomRightRadius = 8f;
                chip.style.flexDirection = FlexDirection.Column;
                chip.style.justifyContent = Justify.Center;
                chip.style.alignItems = Align.Center;
                chip.style.marginLeft = chip.style.marginRight = 5f;    // 칩 간격 10px — itemSpacing 부재 마진 대체
                chip.style.marginTop = chip.style.marginBottom = 5f;
                chip.pickingMode = PickingMode.Ignore;

                var glyph = StatusEffectBarUTK.BuildGlyphWithColor(id, Color.white);
                glyph.pickingMode = PickingMode.Ignore;
                chip.Add(glyph);

                var label = new Label(StatusEffectBarUTK.DisplayName(id));   // 원장 라벨 11px — 라벨 단일 소스 위임
                label.name = $"RouletteChipLabel_{id}";
                label.style.fontSize = 11f;
                label.style.color = new StyleColor(Chrome.TextMain);
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.marginTop = 3f;   // 아이콘-라벨 간격 3px — itemSpacing 부재 마진 대체
                label.pickingMode = PickingMode.Ignore;
                chip.Add(label);

                _chips[i] = chip;
                tray.Add(chip);
            }
        }

        // ===== 공개/생명주기 =====

        public override void Show()
        {
            base.Show();
            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            // 화면 중앙 배치(창 중앙 관례 — TerritoryInfoPopup 선례). 폴백 = 1920×1080 베이스라인.
            float rw = root != null ? root.resolvedStyle.width : 1920f;
            float rh = root != null ? root.resolvedStyle.height : 1080f;
            style.left = Mathf.Max(4f, rw * 0.5f - WinW * 0.5f);
            style.top = Mathf.Max(4f, rh * 0.5f - WinH * 0.5f);
            // [262차 Phase E] fit-scale — 개방 시점 1회 계산(모달 1회성 — 폴링 리스케일 불요).
            // 비율 유지 등가 스케일: scale = min(1, (루트 가용 높이 − 마진 40) / WinH). WinW/WinH·내부 배치
            // 상수 무변경(349:99 진실원 불변 — 스케일만). transform-origin 기본 center이므로 left/top의
            // 스케일 전 크기 중앙 계산과 무관하게 시각 중앙 유지(스케일은 레이아웃 박스를 바꾸지 않음).
            float fitScale = Mathf.Min(1f, Mathf.Max(0.1f, (rh - 40f) / WinH));
            style.scale = new Scale(new Vector3(fitScale, fitScale, 1f));
        }

        protected override void OnWindowClosed()
        {
            // [258차] 조기 닫힘 폴백 — 대기/스크롤 중 창이 닫히면 연출을 건너뛰고 즉시 통보(효과 누락 방지).
            // 결과확정 이후의 닫힘은 _notified 가드로 무작동.
            NotifyFinishedOnce();
        }

        // ===== 배선/연출 =====

        /// <summary>[258차] 시스템 발화 수신 — 창 개방(배타 자동) + 연출 준비. 시스템 인스턴스 소유 없음.</summary>
        private void OnRouletteStarted(StatusEffectId result)
        {
            if (_state == SpinState.Spinning)
                return;   // 스크롤 중 재입력 가드 — 시스템 1일 1회 계약상 미발생(방어)
            Show();
            PrepareSpin(result);
        }

        private void PrepareSpin(StatusEffectId result)
        {
            _pendingResult = result;
            _notified = false;
            _state = SpinState.Waiting;
            _autoCloseScheduled = false;   // [260차] 자동 닫힘 가드 리셋(재개시 대비)
            ApplyBandTop(StartBandTopPx(CellIndexOf(result)));   // 스크롤 시작 위치(완회 2루프 위)
            ApplyLeverTilt(0f);
            ClearHighlight();
            _resultLabel.text = string.Empty;
            _resultLabel.style.display = DisplayStyle.None;
            _ghost.style.display = DisplayStyle.None;
            schedule.Execute(StartSpin).StartingIn(AutoSpinDelayMs);   // 자동 개시(조작 버튼 없음 — 슬롯 v2 확정)
        }

        private void StartSpin()
        {
            if (_state != SpinState.Waiting || _pendingResult == null)
                return;
            _state = SpinState.Spinning;
            _ghost.style.display = DisplayStyle.Flex;   // 스크롤 중 잔상
            _spinStartRealtime = Time.unscaledTime;
            _spinSteps = 0;   // [260차] 틱 카운터 리셋
            schedule.Execute(SpinStep).Every(SpinStepMs);
        }

        private void SpinStep()
        {
            if (_state != SpinState.Spinning)
                return;
            _spinSteps++;   // [260차] 틱 카운트 — TickEverySteps 배수마다 릴 틱음(CraftingWindowUTK 738행 선례 연산자 형식)
            if (_spinSteps % TickEverySteps == 0) SoundManager.Instance?.PlayUI("roulette_tick");
            StepTo((Time.unscaledTime - _spinStartRealtime) / SpinDurationSeconds);
        }

        /// <summary>진행 적용 — t=1에서 랩 정렬 최종 top 스냅 후 결과확정. 지수 감속 곡선 경유(아래 방향 스크롤).</summary>
        private void StepTo(float t)
        {
            float final = FinalBandTopPx(CellIndexOf(_pendingResult));
            if (t >= 1f)
            {
                ApplyBandTop(final);
                FinishSpin();
                return;
            }
            float p = SpinProgress(Mathf.Clamp01(t));
            ApplyBandTop(final - SpinFullLoops * ReelLoopPx * (1f - p));   // 시작 top → 최종 top
            ApplyLeverTilt(p);
        }

        private void FinishSpin()
        {
            if (_state != SpinState.Result) SoundManager.Instance?.PlayUI("roulette_stop");   // [260차] 정지음 — 중복 진입 가드(멱등)
            _state = SpinState.Result;
            _ghost.style.display = DisplayStyle.None;
            ApplyLeverTilt(1f);   // 레버 복귀
            var result = _pendingResult.Value;
            HighlightResult(result);
            _resultLabel.text = StatusEffectBarUTK.DisplayName(result);   // [258차] 라벨 단일 소스 위임(315차 바 선례)
            _resultLabel.style.color = new StyleColor(StatusEffectVocabulary.EffectColor(result));
            _resultLabel.style.display = DisplayStyle.Flex;
            NotifyFinishedOnce();
            ScheduleAutoClose();   // [260차] 연출 종료·결과 표시 후 3초 자동 닫힘
        }

        /// <summary>[258차] 연출 종료 통보 — 1회 보장. 시스템이 AddEffect를 수행(위젯은 통보만).</summary>
        private void NotifyFinishedOnce()
        {
            if (_notified || _pendingResult == null)
                return;
            _notified = true;
            if (_state == SpinState.Spinning)
                _state = SpinState.Result;   // 조기 닫힘 — 스크롤 스텝 차단
            DailyRouletteSystem.NotifyRouletteFinished(_pendingResult.Value);
        }

        /// <summary>[260차] 자동 닫힘 스케줄 — 연출 종료·결과 표시 후 AutoCloseDelaySeconds 경과 시 Close(1회 가드).</summary>
        private void ScheduleAutoClose()
        {
            if (_autoCloseScheduled)
                return;
            _autoCloseScheduled = true;
            schedule.Execute(AutoCloseCallback).StartingIn((long)(AutoCloseDelaySeconds * 1000));
        }

        /// <summary>[260차] 자동 닫힘 콜백 — 개방·결과확정 게이트 통과 시에만 Close(UTKWindowBase.Close 멱등 — B3 실측 `if (!_isOpen) return;`).</summary>
        private void AutoCloseCallback()
        {
            _autoCloseScheduled = false;
            if (!IsOpen || _state != SpinState.Result)
                return;
            Close();
        }

        private void ApplyBandTop(float top)
        {
            _band.style.translate = new Translate(new Length(0f, LengthUnit.Pixel), new Length(top, LengthUnit.Pixel));
            AppliedBandTopForTest = top;
        }

        private void ApplyLeverTilt(float progress01)
        {
            if (_lever == null) return;
            var rot = new Rotate(new Angle(-LeverPullDeg * (1f - Mathf.Clamp01(progress01)), AngleUnit.Degree));
            _lever.style.rotate = rot;
        }

        /// <summary>결과확정 하이라이트 — 로스터 당첨 칩(전면 농도+#F0F6FC 보더 w2, 349:265) + 윈바 글로우/밝게/당첨 심볼.</summary>
        private void HighlightResult(StatusEffectId result)
        {
            var chip = _chips[CellIndexOf(result)];
            if (chip != null)
            {
                var c = StatusEffectVocabulary.EffectColor(result);
                chip.style.backgroundColor = new StyleColor(c);   // α1.0 전면 농도
                chip.style.borderTopWidth = chip.style.borderBottomWidth = 2f;
                chip.style.borderLeftWidth = chip.style.borderRightWidth = 2f;
                chip.style.borderTopColor = chip.style.borderBottomColor = new StyleColor(Chrome.WinBarBorder);
                chip.style.borderLeftColor = chip.style.borderRightColor = new StyleColor(Chrome.WinBarBorder);
            }

            var glowColor = StatusEffectVocabulary.EffectColor(result);
            if (_winGlow != null)
            {
                _winGlow.style.backgroundColor = new StyleColor(new Color(glowColor.r, glowColor.g, glowColor.b, 0.30f));
                _winGlow.style.display = DisplayStyle.Flex;
            }
            if (_winBrighten != null)
                _winBrighten.style.display = DisplayStyle.Flex;

            var glyph = StatusEffectBarUTK.BuildGlyphWithColor(result, Color.white);
            glyph.name = "RouletteWinGlyph";
            glyph.pickingMode = PickingMode.Ignore;
            _winBar.Add(glyph);
        }

        private void ClearHighlight()
        {
            for (int i = 0; i < CellCount; i++)
            {
                var chip = _chips[i];
                if (chip == null) continue;
                var c = StatusEffectVocabulary.EffectColor(_chipIds[i]);
                chip.style.backgroundColor = new StyleColor(new Color(c.r, c.g, c.b, RosterChipAlpha));
                chip.style.borderTopWidth = chip.style.borderBottomWidth = 0f;
                chip.style.borderLeftWidth = chip.style.borderRightWidth = 0f;
            }
            if (_winGlow != null)
                _winGlow.style.display = DisplayStyle.None;
            if (_winBrighten != null)
                _winBrighten.style.display = DisplayStyle.None;
            if (_winBar != null)
            {
                for (int i = _winBar.childCount - 1; i >= 0; i--)
                {
                    var child = _winBar[i];
                    if (child != null && child.name == "RouletteWinGlyph")
                        child.RemoveFromHierarchy();
                }
            }
        }

        // ===== 순수 함수(단위테스트 대상) =====

        /// <summary>[258차] 칸 index 랩 정규화 — StatusEffectId 원장 순서 = 릴 밴드 칸 순서((int)id).</summary>
        private static int WrapIndexOf(int i) => ((i % CellCount) + CellCount) % CellCount;

        /// <summary>[258차] 칸 index — 랩 정규화 포함(음수/초과 id 안전).</summary>
        internal static int CellIndexOf(StatusEffectId? id) => WrapIndexOf((int)id.GetValueOrDefault());

        /// <summary>[258차] 스크롤 진행 곡선(순수 함수) — 1-(1-t)^3 ease-out(지수 감속): 고속 시작 → 느린 폴인 정지.
        /// t는 [0,1]로 클램프(경과 초과/음수 입력 안전).</summary>
        internal static float SpinProgress(float t01)
        {
            t01 = Mathf.Clamp01(t01);
            return 1f - Mathf.Pow(1f - t01, SpinDecelExponent);
        }

        /// <summary>[258차] 정지 밴드 top(순수 함수) — 결과 칸이 중앙 윈바(뷰포트 중앙)에 오도록 역산.
        /// 칸 k의 밴드 로컬 중심 y = k·피치 + 칸높이/2. 정지 칸 = k = CellCount + cellIndex(2번째 루프)로 고정해
        /// 밴드 상하 여유 루프가 뷰포트를 덮게 한다. top = 뷰포트중앙 - 칸높이/2 - k·피치.</summary>
        internal static float FinalBandTopPx(int cellIndex)
            => ViewportCenterY - CellHeight * 0.5f - (CellCount + WrapIndexOf(cellIndex)) * CellPitch;

        /// <summary>[258차] 스크롤 시작 밴드 top — 정지 top에서 완회 루프만큼 위(스크롤 거리 = SpinFullLoops·루프길이).</summary>
        internal static float StartBandTopPx(int cellIndex) => FinalBandTopPx(cellIndex) - SpinFullLoops * ReelLoopPx;

        /// <summary>[258차] 주어진 밴드 top에서 중앙 윈바에 걸린 칸 index(순수 함수) — 수렴 검증/디버그 판독용.</summary>
        internal static int CenterCellIndexAt(float bandTop)
            => WrapIndexOf(Mathf.RoundToInt((ViewportCenterY - CellHeight * 0.5f - bandTop) / CellPitch));

        // ===== 테스트 격리 훅(63-B ResetForTest 선례 — 런타임 호출 금지) =====

        /// <summary>[258차] 정적 이벤트 구독 해지 — 테스트 간 이벤트 오염 차단용 명시 해제 경로.</summary>
        internal void UnsubscribeForTest() => DailyRouletteSystem.OnRouletteStarted -= OnRouletteStarted;

        internal SpinState StateForTest => _state;
        internal StatusEffectId? PendingResultForTest => _pendingResult;
        internal VisualElement BandForTest => _band;
        internal VisualElement WinBarForTest => _winBar;
        internal VisualElement WinGlowForTest => _winGlow;
        internal VisualElement GhostOverlayForTest => _ghost;
        internal Label ResultLabelForTest => _resultLabel;
        internal VisualElement ChipForTest(int cellIndex) => _chips[WrapIndexOf(cellIndex)];
        internal float AppliedBandTopForTest { get; private set; }

        /// <summary>[258차] 스크롤 개시 주입 — 대기 지연/스케줄러 없이 즉시 개시(TickCore 순수 주입 선례).</summary>
        internal void StartSpinForTest() => StartSpin();

        /// <summary>[258차] 스크롤 경과 주입 — 실시간 경과 대신 t를 직접 진행(EditMode Time.unscaledTime 정지 극복).</summary>
        internal void AdvanceSpinForTest(float elapsedSeconds) => StepTo(elapsedSeconds / SpinDurationSeconds);
    }
}
