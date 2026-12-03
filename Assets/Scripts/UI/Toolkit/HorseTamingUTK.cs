using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Systems;   // HorseMountSystem
using ProjectName.UI;       // UIFont 공용 폰트(Geist Mono 폴백 계약)

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [Phase 5 Figma 302:2] 말 길들이기 미니게임 — 타이밍 챌린지(800×530) 전면 교체 구현.
    /// 단일 소스: Figma 프레임 302:2 "말 길들이기 · 타이밍 챌린지"(REST 실측 2026-12-01) — 모든 좌표/크기/색/타이포 실측값.
    ///   구성: 헤더(제목+HORSE TAMING+divider+닫기) / 타이밍 카드(트랙 704×16 · 성공구간 156×16 · 마커 6×32 · SPACE 키 162×44)
    ///         / 진행도 카드(신뢰 0→100 · 트러스트 바 712×8 · 성공 5회 목표 · 경계심 3단 · 실패 허용 3회 · ESC 중단).
    /// 규약: 성공 5회 = 길들임 / 실패 3회 누적 = 재도전. 신뢰 = 성공 수 × 20(Figma 3회/60% 실측 정합).
    ///       마커는 결정론 스윕(Random 금지 — VFX 계약 승계, 구현 승계). 경계심 3단(낮음/보통/높음) —
    ///       Figma는 '낮음' 상태(#56E39F)만 묘사 → 보통/높음은 팔레트 재용(#58A6FF/#F0F6FC, 임의색 금지 계약 준수 기록).
    /// 계약 무손상: 클래스명·자가부트(RuntimeInitializeOnLoadMethod)·HorseMountSystem.OnTamingRequested 구독·
    ///       Begin(string, Action&lt;bool&gt;) 정적 진입·ESC 중단 — HorseMountSystem.cs 무수정.
    /// 어셈블리 순환 방지: 시스템의 정적 이벤트를 구독해 열리고, 결과는 콜백 반환(기존 승계).
    /// </summary>
    public class HorseTamingUTK : UTKWindowBase
    {
        static HorseTamingUTK _instance;
        static Updater _updater;

        const int TickMs = 16;
        // ── 게임 규칙 상수(Figma 302:2 기준) ──
        const int GoalSuccesses = 5;    // "성공 3회 / 목표 5회" — 목표 성공 5회
        const int MaxFailures = 3;      // "실패 허용 2 / 3" — 허용 실패 총 3회
        const int TrustPerSuccess = 20; // 신뢰 0→100 — Figma 실측(성공 3회 = 60/100)에서 결정론 도출
        const float MarkerSpeed = 1.35f;      // 초당 왕복 주기 배수(결정론 스윕 — 기존 구현 승계)
        // 성공구간 반폭 — Figma 156/704 트랙 실측(=0.1108). 라운드마다 결정론 축소(Random 금지).
        const float ZoneHalfBase = 0.1108f;
        const float ZoneShrinkPerRound = 0.008f;

        // ── Figma 302:2 실측 색(전량 REST 실측 — 임의색 금지) ──
        static readonly Color FrameBg = UTKTheme.GlassPanelFill;   // [G3-302:2] 프레임 fill — #11151B 불투명 → 글래스 GlassPanelFill #161B22@0.702(V8 단일값, 진실원 UTKTheme 공용 상수)
        static readonly Color FrameStroke = Hex(0x30363D);   // 프레임/카드/divider 스트로크 w1 — [G3-302:2] 이후 내부 카드/divider 전용 유지(루트는 GlassPanelStroke로 전환)
        static readonly Color CardBg = Hex(0x192129);        // 타이밍/진행도 카드 fill r10
        static readonly Color TrackBg = Hex(0x0B1119);       // "Long timing track" r8
        static readonly Color TrackStroke = Hex(0x303C49);   // 트랙 스트로크 w1
        static readonly Color ZoneBlue = Hex(0x58A6FF);      // "Success window" r4
        static readonly Color MarkerWhite = Hex(0xF0F6FC);   // "Moving timing marker" r3
        static readonly Color SpaceKeyBg = Hex(0xD8EAFE);    // "Space key" r8
        static readonly Color SpaceKeyStroke = Hex(0xA5D0FF);// 키 스트로크 w1
        static readonly Color SpaceKeyShadow = Hex(0x0A111A);// "Space key shadow" r8
        static readonly Color SpaceKeyText = Hex(0x172A40);  // "SPACE" 텍스트
        static readonly Color Green = Hex(0x56E39F);         // "연속 성공 ×2" / "● 경계심 낮음"
        static readonly Color Muted = Hex(0x9AA7B5);         // 보조 텍스트(HORSE TAMING/캡션)
        static readonly Color Main = Hex(0xF0F6FC);          // 주 텍스트
        static readonly Color CloseBtnBg = Hex(0x242D37);    // 닫기 버튼 r7
        static readonly Color TrustTrackBg = Hex(0x0C131C);  // "Trust track" r4

        static Color Hex(int rgb) => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);

        // ── Figma 302:2 실측 기하(프레임 로컬 px) ──
        static readonly Vector2 WinSize = new Vector2(800f, 530f);   // 프레임 800×530
        const float TrackW = 704f, TrackH = 16f;      // "Long timing track" 704×16 @(49,206)
        const float ZoneW = 156f, ZoneH = 16f;        // "Success window" 156×16
        const float MarkerW = 6f, MarkerH = 32f;      // "Moving timing marker" 6×32
        const float TrustTrackW = 712f, TrustTrackH = 8f; // "Trust track" 712×8 @(45,423)

        // ── UI 노드 ──
        Label _resultLabel;      // 판정 피드백(Figma 캡션 "놓치면 경계심이 높아져요" 위치 재용)
        Label _streakLabel;      // "연속 성공 ×N" — 2연속 이상 표출
        Label _trustValue;       // 신뢰 수치 Geist Mono 27
        VisualElement _trustFill;    // 신뢰 fill 712×8
        Label _successLabel;     // "성공 N회 / 목표 5회"
        Label _waryLabel;        // "● 경계심 낮음/보통/높음"
        Label _failLabel;        // "실패 허용 N / 3"
        VisualElement _zone;     // 성공구간(트랙 자식)
        VisualElement _marker;   // 마커(트랙 자식)

        System.Action<bool> _onComplete;
        string _breed = "말";
        int _round, _successes, _failures, _streak, _trust;
        float _markerT, _markerDir = 1f;
        float _zoneCenter = 0.5f, _zoneHalf = ZoneHalfBase;
        bool _resolved;
        bool _spaceQueued;   // SPACE 버튼 클릭 큐 — 키 입력과 동일 판정 경로

        public HorseTamingUTK() : base("말 길들이기", WinSize)
        {
            SetChrome(UTKWindowChrome.Frameless);
            // [G3-302:2] Figma 302:2 프레임 — fill 글래스 GlassPanelFill / stroke GlassPanelStroke w GlassStrokeWidth / r GlassRadius 유지 / drop shadow 없음(그림자 off 계약)
            style.backgroundColor = new StyleColor(FrameBg);   // [G3-302:2] fill — FrameBg 상수가 UTKTheme.GlassPanelFill 참조로 전환(팔레트 블록 37행, #11151B 폐기 승계)
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = UTKTheme.GlassStrokeWidth;   // [G3-302:2] 1f → 글래스 두께 1.2
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = new StyleColor(UTKTheme.GlassPanelStroke);   // [G3-302:2] 루트 스트로크 #30363D 1px 불투명 → GlassPanelStroke(#30363D@0.5) — 내부 카드/divider FrameStroke #30363D 불투명은 무수정
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = UTKTheme.GlassRadius;   // [G3-302:2] r14.4 = GlassRadius — 진실치 동일, 공용 상수 토큰 경유 승계
            DisableWindowShadow();   // [112차 F-A] Figma 프레임에 drop shadow 없음 → rim 음각 off

            var content = Content;
            if (content == null) return;
            content.style.position = Position.Relative;

            BuildHeader(content);
            BuildTimingCard(content);
            BuildProgressCard(content);
        }

        // ── 공용 라벨 헬퍼(절대 배치 = Figma 좌표 그대로) — WeeklyTaxWindowUTK.MakeLabel 선례 ──
        static Label MakeLabel(VisualElement parent, string text, float x, float y, float fontSize,
            Color color, bool bold = false, bool mono = false)
        {
            var label = new Label(text);
            label.style.position = Position.Absolute;
            label.style.left = x; label.style.top = y;
            label.style.fontSize = fontSize;
            label.style.color = new StyleColor(color);
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            if (mono) label.style.unityFont = GetGeistMonoFont();   // Figma Geist Mono 패밀리 계약(에셋 부재 시 UIFont 폴백 — 선례)
            label.pickingMode = PickingMode.Ignore;
            parent.Add(label);
            return label;
        }

        static VisualElement MakeRect(VisualElement parent, string name, float x, float y, float w, float h,
            Color fill, float radius, Color? stroke = null)
        {
            var el = new VisualElement { name = name };
            el.style.position = Position.Absolute;
            el.style.left = x; el.style.top = y;
            el.style.width = w; el.style.height = h;
            el.style.backgroundColor = new StyleColor(fill);
            el.style.borderTopLeftRadius = el.style.borderTopRightRadius =
                el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = radius;
            if (stroke.HasValue)
            {
                el.style.borderTopWidth = el.style.borderBottomWidth = el.style.borderLeftWidth = el.style.borderRightWidth = 1f;
                el.style.borderTopColor = el.style.borderBottomColor = el.style.borderLeftColor = el.style.borderRightColor = new StyleColor(stroke.Value);
            }
            parent.Add(el);
            return el;
        }

        void BuildHeader(VisualElement content)
        {
            // 헤더 — "말 길들이기" 24B #F0F6FC @(25,27) / "HORSE TAMING" mono12 #9AA7B5 @(176,37) — 302:8/9
            MakeLabel(content, "말 길들이기", 25f, 27f, 24f, Main, bold: true).name = "TamingTitle";
            MakeLabel(content, "HORSE TAMING", 176f, 37f, 12f, Muted, mono: true).name = "TamingEyebrow";
            // divider 752×1 @(25,68) — 302:14
            MakeRect(content, "HeaderDivider", 25f, 68f, 752f, 1f, FrameStroke, 0f);
            // 닫기 버튼 32×32 r7 #242D37 @(745,25) + "×" 25 #9AA7B5 — 302:15/16
            var closeBtn = new Button(() => Finish(false, "도중 포기")) { name = "CloseButton", text = "×" };
            closeBtn.style.position = Position.Absolute;
            closeBtn.style.left = 745f; closeBtn.style.top = 25f;
            closeBtn.style.width = 32f; closeBtn.style.height = 32f;
            closeBtn.style.backgroundColor = new StyleColor(CloseBtnBg);
            closeBtn.style.color = new StyleColor(Muted);
            closeBtn.style.fontSize = 25f;
            closeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            closeBtn.style.paddingLeft = closeBtn.style.paddingRight = 0f;
            closeBtn.style.paddingTop = closeBtn.style.paddingBottom = 0f;
            closeBtn.style.borderTopLeftRadius = closeBtn.style.borderTopRightRadius =
                closeBtn.style.borderBottomLeftRadius = closeBtn.style.borderBottomRightRadius = 7f;
            content.Add(closeBtn);
        }

        void BuildTimingCard(VisualElement content)
        {
            // 타이밍 카드 752×264 @(25,89) — fill #192129 r10 stroke #30363D w1 — 302:17
            var card = MakeRect(content, "TimingChallengeCard", 25f, 89f, 752f, 264f, CardBg, 10f, FrameStroke);

            // "타이밍을 맞춰 교감하세요" 19B @(45,108) / 지문 14 @(45,138) — 302:18/19
            MakeLabel(card, "타이밍을 맞춰 교감하세요", 20f, 19f, 19f, Main, bold: true).name = "TimingTitle";
            MakeLabel(card, "움직이는 막대가 파란 구간에 들어오면 스페이스바를 누르세요.", 20f, 49f, 14f, Muted).name = "TimingGuide";

            // 트랙 704×16 @(카드로컬 24,117) — Figma 프레임 기준 (49,206) — fill #0B1119 r8 stroke #303C49 — 302:20
            var track = MakeRect(card, "TimingTrack", 24f, 117f, TrackW, TrackH, TrackBg, 8f, TrackStroke);

            // 성공구간 156×16 — 트랙 자식, 라운드별 결정론 변주(ResetRound) — 302:21
            _zone = new VisualElement { name = "SuccessWindow" };
            _zone.style.position = Position.Absolute;
            _zone.style.top = 0f; _zone.style.height = ZoneH;
            _zone.style.backgroundColor = new StyleColor(ZoneBlue);
            _zone.style.borderTopLeftRadius = _zone.style.borderTopRightRadius =
                _zone.style.borderBottomLeftRadius = _zone.style.borderBottomRightRadius = 4f;
            _zone.pickingMode = PickingMode.Ignore;
            track.Add(_zone);

            // 마커 6×32 — 트랙 세로 중앙 돌출(top −8) — 302:22
            _marker = new VisualElement { name = "TimingMarker" };
            _marker.style.position = Position.Absolute;
            _marker.style.width = MarkerW; _marker.style.height = MarkerH;
            _marker.style.top = -8f;
            _marker.style.backgroundColor = new StyleColor(MarkerWhite);
            _marker.style.borderTopLeftRadius = _marker.style.borderTopRightRadius =
                _marker.style.borderBottomLeftRadius = _marker.style.borderBottomRightRadius = 3f;
            _marker.pickingMode = PickingMode.Ignore;
            track.Add(_marker);

            // SPACE 키 — shadow 162×44 r8 @(카드로컬 246,202) + 키 본체 @(246,196) — 302:23/24
            // (Figma 프레임 기준 shadow (271,291) / key (271,285) — 카드 (25,89) 차감)
            MakeRect(card, "SpaceKeyShadow", 246f, 202f, 162f, 44f, SpaceKeyShadow, 8f);
            var spaceKey = new Button(QueueSpace) { name = "SpaceKeyButton", text = "SPACE" };
            spaceKey.style.position = Position.Absolute;
            spaceKey.style.left = 246f; spaceKey.style.top = 196f;
            spaceKey.style.width = 162f; spaceKey.style.height = 44f;
            spaceKey.style.backgroundColor = new StyleColor(SpaceKeyBg);
            spaceKey.style.color = new StyleColor(SpaceKeyText);
            spaceKey.style.fontSize = 16f;
            spaceKey.style.unityFont = GetGeistMonoFont();          // Figma Geist Mono 16/700
            spaceKey.style.unityFontStyleAndWeight = FontStyle.Bold;
            spaceKey.style.unityTextAlign = TextAnchor.MiddleCenter;
            spaceKey.style.paddingLeft = spaceKey.style.paddingRight = 0f;
            spaceKey.style.paddingTop = spaceKey.style.paddingBottom = 0f;
            spaceKey.style.borderTopLeftRadius = spaceKey.style.borderTopRightRadius =
                spaceKey.style.borderBottomLeftRadius = spaceKey.style.borderBottomRightRadius = 8f;
            spaceKey.style.borderTopWidth = spaceKey.style.borderBottomWidth =
                spaceKey.style.borderLeftWidth = spaceKey.style.borderRightWidth = 1f;
            spaceKey.style.borderTopColor = spaceKey.style.borderBottomColor =
                spaceKey.style.borderLeftColor = spaceKey.style.borderRightColor = new StyleColor(SpaceKeyStroke);
            card.Add(spaceKey);

            // "눌러서 고삐 당기기" 15B @(449,299) → 카드로컬 (424,210) — 302:26
            MakeLabel(card, "눌러서 고삐 당기기", 424f, 210f, 15f, Main, bold: true).name = "SpaceKeyCaption";
            // 판정 피드백 — Figma 캡션 "놓치면 경계심이 높아져요" 11 @(49,326) → 카드로컬 (24,237) — 302:27
            _resultLabel = MakeLabel(card, "놓치면 경계심이 높아져요", 24f, 237f, 11f, Muted);
            // "연속 성공 ×2" 12B #56E39F @(645,326) → 카드로컬 (620,237) — 302:28
            _streakLabel = MakeLabel(card, "", 620f, 237f, 12f, Green, bold: true);
        }

        void BuildProgressCard(VisualElement content)
        {
            // 진행도 카드 752×132 @(25,373) — fill #192129 r10 stroke #30363D w1 — 302:29
            var card = MakeRect(content, "TamingProgressCard", 25f, 373f, 752f, 132f, CardBg, 10f, FrameStroke);

            // "길들이기 진행도" 15B @(45,390) → 카드로컬 (20,17) — 302:30
            MakeLabel(card, "길들이기 진행도", 20f, 17f, 15f, Main, bold: true).name = "ProgressTitle";
            // 신뢰 수치 — "60" mono27B @(669,383) → (644,10) + "/ 100" mono12 @(708,396) → (683,23) — 302:31/32
            _trustValue = MakeLabel(card, "0", 644f, 10f, 27f, ZoneBlue, bold: true, mono: true);
            _trustValue.name = "TrustValue";
            MakeLabel(card, "/ 100", 683f, 23f, 12f, Muted, mono: true).name = "TrustMax";

            // 트러스트 바 — track 712×8 @(45,423) → 카드로컬 (20,50) fill #0C131C r4 — 302:33
            var trustTrack = MakeRect(card, "TrustTrack", 20f, 50f, TrustTrackW, TrustTrackH, TrustTrackBg, 4f);
            // fill 712×8 — Figma 실측 60% → 427px 폭 — 동적 갱신 — 302:34
            _trustFill = new VisualElement { name = "TrustFill" };
            _trustFill.style.position = Position.Absolute;
            _trustFill.style.left = 0f; _trustFill.style.top = 0f;
            _trustFill.style.height = TrustTrackH;
            _trustFill.style.backgroundColor = new StyleColor(ZoneBlue);
            _trustFill.style.borderTopLeftRadius = _trustFill.style.borderTopRightRadius =
                _trustFill.style.borderBottomLeftRadius = _trustFill.style.borderBottomRightRadius = 4f;
            _trustFill.pickingMode = PickingMode.Ignore;
            trustTrack.Add(_trustFill);

            // "신뢰가 쌓이고 있어요" 13 @(45,445) → (20,72) / "성공 3회 / 목표 5회" 13 @(595,445) → (570,72) — 302:35/36
            MakeLabel(card, "신뢰가 쌓이고 있어요", 20f, 72f, 13f, Muted).name = "TrustCaption";
            _successLabel = MakeLabel(card, "성공 0회  /  목표 5회", 570f, 72f, 13f, Main);
            _successLabel.name = "SuccessCount";

            // divider 712×1 @(45,472) → (20,99) — 302:37
            MakeRect(card, "ProgressDivider", 20f, 99f, 712f, 1f, FrameStroke, 0f);
            // "● 경계심 낮음" 12 @(45,482) → (20,109) — 302:38
            _waryLabel = MakeLabel(card, "●  경계심 낮음", 20f, 109f, 12f, Green);
            _waryLabel.name = "WaryTier";
            // "실패 허용 2 / 3" 12 @(354,482) → (329,109) — 302:39
            _failLabel = MakeLabel(card, "실패 허용  3 / 3", 329f, 109f, 12f, Muted);
            _failLabel.name = "FailAllowance";
            // "ESC 길들이기 중단" 12 @(632,482) → (607,109) — 302:40
            MakeLabel(card, "ESC  길들이기 중단", 607f, 109f, 12f, Muted).name = "EscHint";
        }

        /// <summary>FishingUTK 선례 — 전 씬 자가부트 + 시스템 이벤트 구독(어셈블리 역방향 알림).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            Ensure();
            HorseMountSystem.OnTamingRequested += Begin;
        }

        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new HorseTamingUTK();
            var go = new GameObject("HorseTamingUTK_UPD");
            Object.DontDestroyOnLoad(go);
            _updater = go.AddComponent<Updater>();
            _updater.window = _instance;
            Debug.Log("[HorseTameUTK] 인스턴스 생성");
        }

        class Updater : MonoBehaviour { public HorseTamingUTK window; void Update() { window?.GameTick(); } }

        public static void Begin(string breed, System.Action<bool> onComplete)
        {
            Ensure();
            _instance._breed = breed;
            _instance._onComplete = onComplete;
            _instance._round = 0;
            _instance._successes = 0;
            _instance._failures = 0;
            _instance._streak = 0;
            _instance._trust = 0;
            _instance._resolved = false;
            _instance._spaceQueued = false;
            _instance.ResetRound();
            _instance.SyncProgress();
            _instance._resultLabel.text = "놓치면 경계심이 높아져요";
            _instance._streakLabel.text = "";
            Debug.Log("[HorseTameUTK] 길들이기 시작 — " + _instance._breed);
            _instance.Show();
        }

        void ResetRound()
        {
            _round++;
            _markerT = 0f;
            _markerDir = 1f;
            // 결정론 구간 변주 — 라운드마다 중심/폭 고정 패턴(Random 금지). 기존 스윕 계약 승계.
            //   폭 기준은 Figma 실측(156/704 반폭 0.1108) — 라운드마다 결정론 축소.
            _zoneCenter = _round % 2 == 0 ? 0.35f : 0.62f;
            _zoneHalf = ZoneHalfBase - ZoneShrinkPerRound * (_round - 1);
            _zone.style.left = (_zoneCenter - _zoneHalf) * TrackW;
            _zone.style.width = _zoneHalf * 2f * TrackW;
        }

        public void GameTick()
        {
            if (!IsOpen || _resolved) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Finish(false, "도중 포기"); return; }

            // 결정론 스윕 마커 — 기존 구현 승계(Random 금지)
            _markerT += _markerDir * MarkerSpeed * Time.deltaTime;
            if (_markerT > 1f) { _markerT = 1f; _markerDir = -1f; }
            if (_markerT < 0f) { _markerT = 0f; _markerDir = 1f; }
            _marker.style.left = _markerT * (TrackW - MarkerW);

            // SPACE = 키 입력(Space) + 버튼 클릭 — 동일 판정 경로(큐 병합)
            if (Input.GetKeyDown(KeyCode.Space) || _spaceQueued)
            {
                _spaceQueued = false;
                Judge();
            }
        }

        /// <summary>SPACE 버튼 클릭 진입점 — GameTick의 키 입력과 동일 판정 경로로 큐잉(이중 판정 방지).</summary>
        void QueueSpace()
        {
            if (IsOpen && !_resolved) _spaceQueued = true;
        }

        void Judge()
        {
            bool hit = Mathf.Abs(_markerT - _zoneCenter) <= _zoneHalf;
            if (hit)
            {
                _successes++;
                _streak++;
                _trust = Mathf.Min(_successes * TrustPerSuccess, 100);
                _resultLabel.text = "적중!";
                _streakLabel.text = _streak >= 2 ? "연속 성공  ×" + _streak : "";
            }
            else
            {
                _failures++;
                _streak = 0;
                _resultLabel.text = "놓침 — 경계심이 높아진다";
                _streakLabel.text = "";
            }
            Debug.Log("[HorseTameUTK] 라운드 " + _round + " — " + (hit ? "적중" : "미적중"));
            SyncProgress();

            if (_successes >= GoalSuccesses) { Finish(true, "말이 길들여졌다!"); return; }
            if (_failures >= MaxFailures) { Finish(false, "말이 흥분을 가라앉히지 못했다."); return; }
            ResetRound();
        }

        /// <summary>진행도 카드 동기화 — 신뢰 수치/바/성공 카운트/경계심 3단/실패 허용(Figma 302:31-39).</summary>
        void SyncProgress()
        {
            _trustValue.text = _trust.ToString();
            _trustFill.style.width = TrustTrackW * _trust / 100f;
            _successLabel.text = "성공 " + _successes + "회  /  목표 " + GoalSuccesses + "회";
            // 경계심 3단 — 실패 누적 기준. Figma는 '낮음'(#56E39F)만 묘사 → 보통/높음은 실측 팔레트 재용(임의색 금지 계약 기록).
            if (_failures <= 0) { _waryLabel.text = "●  경계심 낮음"; _waryLabel.style.color = new StyleColor(Green); }
            else if (_failures == 1) { _waryLabel.text = "●  경계심 보통"; _waryLabel.style.color = new StyleColor(ZoneBlue); }
            else { _waryLabel.text = "●  경계심 높음"; _waryLabel.style.color = new StyleColor(MarkerWhite); }
            _failLabel.text = "실패 허용  " + Mathf.Max(MaxFailures - _failures, 0) + " / " + MaxFailures;
        }

        void Finish(bool success, string message)
        {
            if (_resolved) return;
            _resolved = true;
            _resultLabel.text = (success ? "✅ " : "❌ ") + message;
            Debug.Log("[HorseTameUTK] 결과: " + (success ? "성공" : "실패") + " — " + message);
            var cb = _onComplete;
            _onComplete = null;
            Hide();
            cb?.Invoke(success);   // 시스템 콜백(길들임/재도전) — 창 숨김 후 직접 반환
        }

        public override void Show()
        {
            base.Show();
            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null) root.Add(this);
        }

        /// <summary>Geist Mono 로드(Figma 패밀리 계약) — 에셋 미보유 실측(2026-10-24) → UIFont 폴백
        /// (WeeklyTaxWindowUTK/WorldMapWindowUTK GetGeistMonoFont 선례). Resources/Fonts/GeistMono 추가 시 자동 적용.</summary>
        private static Font _geistMono;

        private static Font GetGeistMonoFont()
        {
            if (_geistMono == null)
                _geistMono = Resources.Load<Font>("Fonts/GeistMono");
            return _geistMono != null ? _geistMono : UIFont.Load();
        }
    }
}
