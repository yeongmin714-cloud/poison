// [271차 Phase A] 이벤트 발생 영상 패널 UTK — Figma 246:141 전수 진실치(docs/271_EVENT_FIGMA_SPEC.md §1, 판독 2026-12-08).
// 골격 선례: DynamicEventUTK(UTKWindowBase·Ensure/Show/Close·UTKWindowManager 배타·Updater 스케줄 루프).
// 창 312×396 r14.4 #13181F@1.00 stroke #2F363C@0.50(불투명 다크 패널 — 글래스 크롬 아님) + 4모서리 L장식.
// DynamicEventUTK(일반 이벤트 팝업)와 배타 공존 — 영지 방어(전투) 이벤트는 본 패널 우선(스펙 §3, 호출부 개방 판정).
// 영상 장면 = RenderTexture 실시간 피드(시크 불가 계약) → 재생 버튼/도구는 클릭 무기능 장식(위조 금지).
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [271차 Phase A] 이벤트 발생 영상 패널(246:141 — 312×396 r14.4).
    /// 데이터 매핑(스펙 §1.3): 장면=이벤트 카메라 RT(공격받는 병사 추적 실시간) / 장면 위치=교전 영지명·성문 /
    /// 유형 칩='영지 방어'(WarMarchSimulation 방어측 교전) / 경과=이벤트 경과 시간 / 제목·설명=교전 요약 동적 문장.
    /// [진입점] static Ensure() / Show(EventVideoContext) / Close() / SetFeed(RenderTexture) / TickProgress(elapsed, total).
    /// 시간 표기 'MM:SS / MM:SS' — 경과/총지속(실시간 피드 계약 — 시크 불가).
    /// </summary>
    public class EventVideoPanelUTK : UTKWindowBase
    {
        /// <summary>이벤트 영상 컨텍스트 — 최소 구조체(Core 의존 0 — Phase C 배선 시 채움).</summary>
        public struct EventVideoContext
        {
            public string locationLabel;     // 장면 위치 "{영지명} · {위치}"
            public string typeName;          // 유형 칩 "영지 방어"
            public string title;             // 제목(예: "북부 성문에 적군 출현")
            public string description;       // 설명(2행 — 누가/어디서/누구에게)
            public RenderTexture feed;       // 이벤트 카메라 RT(부재 가능 — null → 장면 #0B0E14 유지)
            public float durationSeconds;    // 이벤트 총 지속(시간 라벨 우측)
        }

        // ===== 싱글턴 / 팩토리 =====
        private static EventVideoPanelUTK _instance;
        public static EventVideoPanelUTK Instance => _instance;

        /// <summary>현재 배선된 피드 존재 여부(이벤트 카메라 드라이버 판정용).</summary>
        public bool HasFeed => _feed != null;

        // ===== 진실치 토큰(246:141 — 테스트 핀 대상) =====
        private const float WinW = 312f;
        private const float WinH = 396f;
        private const float WinRadius = 14.4f;
        private const float PlayerW = 280f;
        private const float PlayerH = 256f;
        private const float SceneH = 214f;
        private const float PlaySize = 44f;
        private const float PlayRadius = 22f;
        private const float TrackW = 260f;

        // ===== 색 토큰(246:141 전수) =====
        private static readonly Color WinFill = new Color32(0x13, 0x18, 0x1F, 0xFF);      // 창 fill #13181F@1.00
        private static readonly Color WinStroke = new Color32(0x2F, 0x36, 0x3C, 0x80);    // 창 stroke #2F363C@0.50
        private static readonly Color Accent = new Color32(0x58, 0xA6, 0xFF, 0xFF);       // #58A6FF
        private static readonly Color PlayerFill = new Color32(0x0B, 0x0E, 0x14, 0xFF);   // 플레이어 fill #0B0E14
        private static readonly Color TrackFill = new Color32(0x30, 0x36, 0x3D, 0xFF);    // 탐색 막대 전체 #30363D
        private static readonly Color IconWhite = new Color32(0xF0, 0xF6, 0xFC, 0xFF);    // 아이콘 #F0F6FC
        private static readonly Color IconGrey = new Color32(0x8B, 0x94, 0x9E, 0xFF);     // 보조 아이콘/설명 #8B949E

        private const long TickMs = 250L;    // Updater 주기(DynamicEventUTK RefreshMs 선례) — Every(long) 인자 정합

        // ===== 상태 =====
        private EventVideoContext _current;
        private float _showTime;
        private RenderTexture _feed;
        private IVisualElementScheduledItem _tickTask;

        // ===== 레퍼런스 =====
        private readonly VisualElement _sceneArea;     // 장면 영역 280×214 — RT 배치 슬롯
        private readonly Label _locationLabel;
        private readonly VisualElement _progressFill;  // 재생된 구간 #58A6FF(폭=경과율)
        private readonly VisualElement _progressDot;   // 위치 점 6²(x=경과율×254)
        private readonly Label _timeLabel;             // '00:08 / 00:32'
        private readonly Label _typeChipLabel;         // 유형 칩 '영지 방어'
        private readonly Label _elapsedLabel;          // '방금 발생'/'NN초 경과'
        private readonly Label _titleLabel;
        private readonly Label _descLabel;

        private EventVideoPanelUTK()
            : base("📹 이벤트 영상", new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            // ── 창 크롬(246:141) — Frameless 후 재정의(불투명 다크 패널 + r14.4 + stroke #2F363C@0.50) ──
            style.backgroundColor = new StyleColor(WinFill);
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1f;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = new StyleColor(WinStroke);
            SetRadius(this, WinRadius);
            style.overflow = Overflow.Hidden;

            // _content를 절대 배치 기준으로(패널-로컬 좌표 = 진실치 좌표 직결)
            _content.style.position = Position.Absolute;
            _content.style.left = 0f; _content.style.top = 0f; _content.style.right = 0f; _content.style.bottom = 0f;

            // 4모서리 L장식(8×8 = 세로 1×8 + 가로 8×1, #58A6FF) — DynamicEventUTK 동일 공용 어휘(inside 모드 계약)
            UTKTheme.AddCornerDecals(this, 8f, 1.0f, "#58A6FF", outsideCorner: false);

            // ── §1.1 이벤트 영상 플레이어 @(16,16) 280×256 r7.2 #0B0E14 stroke #58A6FF@0.25 ──
            var player = MakeBox("EventPlayer", 16f, 16f, PlayerW, PlayerH);
            player.style.backgroundColor = new StyleColor(PlayerFill);
            SetBorder(player, 1f, new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 0.25f));
            SetRadius(player, 7.2f);
            _content.Add(player);

            // 장면 영역 @(0,0) 280×214 — 실시간 카메라 피드(RenderTexture) 배치 슬롯(피드 부재 시 #0B0E14 유지)
            _sceneArea = MakeBox("EventScene", 0f, 0f, PlayerW, SceneH);
            _sceneArea.style.backgroundColor = new StyleColor(PlayerFill);
            player.Add(_sceneArea);

            // 이벤트 기록 칩 @(10,10) 72×20 r4 #0B0E14@0.60 — 점 4² @(7,8) + '이벤트 기록' 10px @(16,4)
            var recordChip = MakeBox("RecordChip", 10f, 10f, 72f, 20f);
            recordChip.style.backgroundColor = new StyleColor(new Color(PlayerFill.r, PlayerFill.g, PlayerFill.b, 0.60f));
            SetRadius(recordChip, 4f);
            var recDot = MakeBox("RecordDot", 7f, 8f, 4f, 4f);
            recDot.style.backgroundColor = new StyleColor(Accent);
            SetRadius(recDot, 2f);
            recordChip.Add(recDot);
            var recLabel = MakeLabel("RecordLabel", "이벤트 기록", 10f, IconWhite);
            recLabel.style.left = 16f; recLabel.style.top = 4f;
            recordChip.Add(recLabel);
            _sceneArea.Add(recordChip);

            // 재생 버튼 @(118,85) 44×44 r22 — VisualElement(Button 아님, pickingMode Ignore) = 클릭 무기능 장식
            //   (실시간 피드 계약 — 시크 불가 → 재생 조작 UI 위조 금지, DynamicEventUTK 정적 표시 선례 준용)
            var playButton = MakeBox("PlayButtonHost", 118f, 85f, PlaySize, PlaySize);
            playButton.style.backgroundColor = new StyleColor(new Color(PlayerFill.r, PlayerFill.g, PlayerFill.b, 0.60f));
            SetBorder(playButton, 1f, Accent);
            SetRadius(playButton, PlayRadius);
            playButton.pickingMode = PickingMode.Ignore;
            var playGlyph = BuildPlayGlyph(16f, IconWhite);
            playGlyph.style.position = Position.Absolute;
            playGlyph.style.left = 14f; playGlyph.style.top = 14f;
            playButton.Add(playGlyph);
            _sceneArea.Add(playButton);

            // 장면 위치 @(12,185) — map-pin 12²(#58A6FF) + 라벨 11px(핀 우측 5px) — 동적 "{영지명} · {위치}"
            var pinGlyph = BuildMapPinGlyph(12f, Accent);
            pinGlyph.style.position = Position.Absolute;
            pinGlyph.style.left = 12f; pinGlyph.style.top = 185f;
            _sceneArea.Add(pinGlyph);
            _locationLabel = MakeLabel("SceneLocationLabel", "", 11f, IconWhite);
            _locationLabel.style.left = 12f + 12f + 5f; _locationLabel.style.top = 185f;
            _sceneArea.Add(_locationLabel);

            // ── 재생 컨트롤 @(0,214) 280×42 ──
            // 탐색 막대 @(10,4) 260×3: 전체 #30363D r2 → 진행 #58A6FF r2(폭=경과율) → 위치 점 6²(x=경과율×254)
            var track = MakeBox("SeekTrack", 10f, 4f, TrackW, 3f);
            track.style.backgroundColor = new StyleColor(TrackFill);
            SetRadius(track, 2f);
            _progressFill = new VisualElement { name = "SeekProgress" };
            _progressFill.style.position = Position.Absolute;
            _progressFill.style.left = 0f; _progressFill.style.top = 0f;
            _progressFill.style.width = 0f; _progressFill.style.height = 3f;
            _progressFill.style.backgroundColor = new StyleColor(Accent);
            _progressFill.style.borderTopRightRadius = _progressFill.style.borderBottomRightRadius = 2f;
            track.Add(_progressFill);
            _progressDot = MakeBox("SeekDot", 0f, -1.5f, 6f, 6f);   // 점 6² — 막대(3) 중앙 정렬(top −1.5)
            _progressDot.style.backgroundColor = new StyleColor(Accent);
            SetRadius(_progressDot, 3f);
            track.Add(_progressDot);
            player.Add(track);

            // 재생 도구 @(10,15) 260×16: 재생 아이콘 10² + 시간 '00:08 / 00:32' 10px + volume·maximize 14² #8B949E(장식)
            var toolsRow = MakeBox("PlayTools", 10f, 15f, TrackW, 16f);
            var toolPlay = BuildPlayGlyph(10f, IconWhite);
            toolPlay.style.position = Position.Absolute;
            toolPlay.style.left = 0f; toolPlay.style.top = 3f;
            toolsRow.Add(toolPlay);
            _timeLabel = MakeLabel("TimeLabel", FormatClockPair(0f, 0f), 10f, IconWhite);
            _timeLabel.style.left = 16f; _timeLabel.style.top = 2f;
            toolsRow.Add(_timeLabel);
            var volumeGlyph = BuildVolumeGlyph(14f, IconGrey);
            volumeGlyph.style.position = Position.Absolute;
            volumeGlyph.style.left = 216f; volumeGlyph.style.top = 1f;
            toolsRow.Add(volumeGlyph);
            var maximizeGlyph = BuildMaximizeGlyph(14f, IconGrey);
            maximizeGlyph.style.position = Position.Absolute;
            maximizeGlyph.style.left = 240f; maximizeGlyph.style.top = 1f;
            toolsRow.Add(maximizeGlyph);
            player.Add(toolsRow);

            // ── §1.2 이벤트 정보 @(16,284) 280×96 ──
            // 분류 @(0,0): 유형 칩 58×19 r4 #58A6FF@0.08 + stroke #58A6FF@0.25 '영지 방어' 11px @(7,3)
            var typeChip = MakeBox("TypeChip", 0f, 0f, 58f, 19f);
            typeChip.style.backgroundColor = new StyleColor(new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 0.08f));
            SetBorder(typeChip, 1f, new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 0.25f));
            SetRadius(typeChip, 4f);
            _typeChipLabel = MakeLabel("TypeChipLabel", "", 11f, Accent);
            _typeChipLabel.style.left = 7f; _typeChipLabel.style.top = 3f;
            typeChip.Add(_typeChipLabel);
            _content.Add(typeChip);

            // '방금 발생' 11px @(236,4.5) — 우측 경과 표기(동적: 방금/NN초 경과)
            _elapsedLabel = MakeLabel("ElapsedLabel", FormatElapsedLabel(0f), 11f, IconGrey);
            _elapsedLabel.style.left = 236f; _elapsedLabel.style.top = 4f;
            _content.Add(_elapsedLabel);

            // 제목 @(0,30) 16px 280×22 / 설명 @(0,60) 13px 280×36(2행, whiteSpace Normal)
            _titleLabel = MakeLabel("EventTitle", "", 16f, IconWhite);
            _titleLabel.style.left = 0f; _titleLabel.style.top = 30f;
            _titleLabel.style.width = 280f; _titleLabel.style.height = 22f;
            _content.Add(_titleLabel);
            _descLabel = MakeLabel("EventDesc", "", 13f, IconGrey);
            _descLabel.style.left = 0f; _descLabel.style.top = 60f;
            _descLabel.style.width = 280f; _descLabel.style.height = 36f;
            _descLabel.style.whiteSpace = WhiteSpace.Normal;   // 2행 흐름(원장 whiteSpace Normal)
            _content.Add(_descLabel);

            // 기본 숨김 — 좌상단 기록용 원점(테스트 핀 아님, 표시 위치는 매니저/호출부 계약)
            style.display = DisplayStyle.None;
            style.left = 720f;
            style.top = 260f;
        }

        // ===== 생명주기(DynamicEventUTK 선례) =====
        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new EventVideoPanelUTK();
        }

        /// <summary>이벤트 영상 패널 표시 — Show() 내부에서 UTKWindowManager.Register 배타(DynamicEventUTK 선례).
        /// 영지 방어(전투) 이벤트는 본 패널 우선(스펙 §3) — 호출부가 일반 팝업(DynamicEventUTK) 대신 본 패널을 개방.</summary>
        public static void Show(EventVideoContext ctx)
        {
            if (ctx.feed == null && string.IsNullOrEmpty(ctx.title))
            {
                Debug.LogWarning("[EvtVideoUTK] Show: ctx가 비어있음(피드·제목 모두 null)");
                return;
            }
            Ensure();
            _instance._current = ctx;
            _instance._showTime = Time.time;
            _instance.ApplyContext(ctx);
            _instance.Show();          // base.Show() → UTKWindowManager.Register — 단독 배타 그룹(기존 어휘)
            Debug.Log("[EvtVideoUTK] 📹 이벤트 영상 패널 표시: " + (string.IsNullOrEmpty(ctx.typeName) ? "-" : ctx.typeName)
                      + " / " + (string.IsNullOrEmpty(ctx.title) ? "-" : ctx.title));
        }

        /// <summary>[271차] 시스템 경계용 단순 시그니처 오버로드 — Systems 어셈블리가 EventVideoContext 타입을
        /// 참조할 수 없는 asmdef 제약(단방향 Core→Systems→UI)이라 문자열+RT만 전달하고 본 어셈블리 내부에서
        /// EventVideoContext를 조립(유일한 조립 지점). 기존 Show(EventVideoContext) 무손상 위임(핀 계약 유지).</summary>
        public static void ShowSimple(string locationLabel, string typeName, string title, string description,
            UnityEngine.RenderTexture feed, float durationSeconds)
        {
            Show(new EventVideoContext
            {
                locationLabel = locationLabel,
                typeName = typeName,
                title = title,
                description = description,
                feed = feed,
                durationSeconds = durationSeconds,
            });
        }

        public static void Close()
        {
            if (_instance != null)
                _instance.Hide();
        }

        public override void Show()
        {
            base.Show();
            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            style.left = 720f;
            style.top = 260f;
            StartTickLoop();
        }

        public override void Hide()
        {
            base.Hide();
            StopTickLoop();
            SetFeed(null);             // 피드 해제 — 장면 영역 #0B0E14 유지(RT 파괴는 이벤트 카메라 소유 계약)
        }

        // ===== Updater(스케줄 루프 — DynamicEventUTK Refresh 선례) =====
        private void StartTickLoop()
        {
            if (_tickTask != null) return;
            _tickTask = schedule.Execute(() =>
            {
                if (!IsOpen) return;
                float total = _current.durationSeconds;
                float elapsed = Time.time - _showTime;
                if (total > 0f && elapsed > total + 2f)
                {
                    Debug.Log("[EvtVideoUTK] 이벤트 지속 종료로 영상 패널 닫음(경과 " + (int)elapsed + "s)");
                    Close();
                    return;
                }
                TickProgress(elapsed, total);
            }).Every(TickMs);
        }

        private void StopTickLoop()
        {
            if (_tickTask == null) return;
            _tickTask.Pause();
            _tickTask = null;
        }

        // ===== 공개 갱신 API =====
        /// <summary>장면 영역 피드 배선 — RT는 StyleBackground(Texture) 직배선(UTKTextureSafe.ToBackground는
        /// Texture2D 사본 캐시 어휘 — 실시간 RT 프레임은 매 프레임 갱신이므로 사본 캐시 대상 아님).
        /// rt null → 배경 해제(StyleKeyword.Null) + 장면 영역 #0B0E14 유지(스펙 §3 규약).</summary>
        public void SetFeed(RenderTexture rt)
        {
            _feed = rt;
            if (rt == null)
            {
                _sceneArea.style.backgroundImage = UTKTextureSafe.ToBackground(null);   // StyleKeyword.Null 어휘
                return;
            }
            _sceneArea.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(rt));   // ToBackground(FromTexture2D) 동일 래핑 어휘 — RT 전용
        }

        /// <summary>진행 갱신 — 탐색 막대 폭·위치 점 x·시간 라벨('MM:SS / MM:SS')·우측 경과 라벨.
        /// 내부 Updater(250ms)가 Time.time − 표시시각으로 자동 호출, 이벤트 카메라 드라이버 직접 호출도 허용.</summary>
        public void TickProgress(float elapsed, float total)
        {
            float ratio = ElapsedRatio(elapsed, total);
            _progressFill.style.width = ratio * TrackW;      // 재생된 구간 — 폭=경과율
            _progressDot.style.left = ratio * (TrackW - 6f); // 위치 점 x=경과율×254(점 6² — 막대 260 내 체류)
            _timeLabel.text = FormatClockPair(elapsed, total);
            _elapsedLabel.text = FormatElapsedLabel(elapsed);
        }

        // ===== 컨텍스트 채움 =====
        private void ApplyContext(EventVideoContext ctx)
        {
            _typeChipLabel.text = string.IsNullOrEmpty(ctx.typeName) ? "영지 방어" : ctx.typeName;
            _locationLabel.text = string.IsNullOrEmpty(ctx.locationLabel) ? "-" : ctx.locationLabel;
            _titleLabel.text = string.IsNullOrEmpty(ctx.title) ? "-" : ctx.title;
            _descLabel.text = string.IsNullOrEmpty(ctx.description) ? "-" : ctx.description;
            SetFeed(ctx.feed);
            TickProgress(0f, ctx.durationSeconds);
        }

        // ===== 순수 시간 포맷(테스트 행동 대상) =====
        /// <summary>'MM:SS' 변환 — 내림(경과 시계 계약). 음수/NaN 가드 → 00:00.</summary>
        public static string FormatTime(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f) seconds = 0f;
            int total = Mathf.FloorToInt(seconds);
            return $"{total / 60:00}:{total % 60:00}";
        }

        /// <summary>'MM:SS / MM:SS' 쌍 — 좌=경과/우=총지속(실시간 피드 계약 — 시크 불가).</summary>
        public static string FormatClockPair(float elapsed, float total)
            => FormatTime(elapsed) + " / " + FormatTime(total);

        /// <summary>경과율 계산 — 0..1 클램프(탐색 막대 폭·점 x 공용). total ≤ 0 → 0.</summary>
        public static float ElapsedRatio(float elapsed, float total)
        {
            if (total <= 0f) return 0f;
            float r = elapsed / total;
            return r < 0f ? 0f : (r > 1f ? 1f : r);
        }

        /// <summary>우측 경과 표기 — '방금 발생'(1초 미만) / 'NN초 경과'(원장 동적 표기 계약).</summary>
        public static string FormatElapsedLabel(float elapsed)
            => elapsed < 1f ? "방금 발생" : $"{(int)elapsed}초 경과";

        // ===== 글리프 근사(절차 — 기존 Build*Glyph 사각/바 조합 어휘 준용, 벡터 전사 금지) =====
        /// <summary>재생(▶) 글리프 — 우측 향한 픽셀 삼각형(세로 바 4본). DynamicEventUTK.BuildPlayGlyph 동일 어휘
        ///   (246:168 16² / 246:179 10²).</summary>
        private static VisualElement BuildPlayGlyph(float size, Color color)
        {
            var host = new VisualElement { name = "PlayGlyph" };
            host.style.width = size;
            host.style.height = size;
            host.pickingMode = PickingMode.Ignore;
            float barWidth = size * 0.14f;
            float[] heights = { 0.92f, 0.66f, 0.4f, 0.16f };   // 좌→우 높이 감소(우측 향한 삼각형)
            for (int i = 0; i < heights.Length; i++)
            {
                var bar = new VisualElement();
                bar.style.width = barWidth;
                bar.style.height = size * heights[i];
                bar.style.backgroundColor = new StyleColor(color);
                bar.style.position = Position.Absolute;
                bar.style.left = i * barWidth * 1.45f;
                bar.style.top = size * (1f - heights[i]) * 0.5f;
                bar.pickingMode = PickingMode.Ignore;
                host.Add(bar);
            }
            return host;
        }

        /// <summary>volume 글리프 — 스피커 몸체 + 2음파 바(DynamicEventUTK.BuildVolumeGlyph 동일 어휘, 246:201-202 14²).</summary>
        private static VisualElement BuildVolumeGlyph(float size, Color color)
        {
            var host = new VisualElement { name = "VolumeGlyph" };
            host.style.width = size;
            host.style.height = size;
            host.pickingMode = PickingMode.Ignore;
            var body = new VisualElement();
            body.style.width = size * 0.28f;
            body.style.height = size * 0.5f;
            body.style.backgroundColor = new StyleColor(color);
            body.style.position = Position.Absolute;
            body.style.left = size * 0.07f;
            body.style.top = size * 0.25f;
            body.pickingMode = PickingMode.Ignore;
            host.Add(body);
            float[] waveHeights = { 0.36f, 0.68f };
            for (int i = 0; i < waveHeights.Length; i++)
            {
                var wave = new VisualElement();
                wave.style.width = size * 0.09f;
                wave.style.height = size * waveHeights[i];
                wave.style.backgroundColor = new StyleColor(color);
                wave.style.position = Position.Absolute;
                wave.style.left = size * (0.55f + i * 0.24f);
                wave.style.top = size * (1f - waveHeights[i]) * 0.5f;
                wave.pickingMode = PickingMode.Ignore;
                host.Add(wave);
            }
            return host;
        }

        /// <summary>maximize 글리프 — 4코너 L자 브래킷(AddCornerDecals 2면 보더 트릭 어휘, 246:204-205 14²).</summary>
        private static VisualElement BuildMaximizeGlyph(float size, Color color)
        {
            var host = new VisualElement { name = "MaximizeGlyph" };
            host.style.width = size;
            host.style.height = size;
            host.pickingMode = PickingMode.Ignore;
            float box = size * 0.75f;
            float inset = (size - box) * 0.5f;
            float weight = size * 0.107f;
            void Bracket(string cornerName, bool top, bool left)
            {
                var bracket = new VisualElement { name = cornerName };
                bracket.style.position = Position.Absolute;
                bracket.style.width = box * 0.42f;
                bracket.style.height = box * 0.42f;
                var side = new StyleColor(color);
                bracket.style.borderTopColor = side;
                bracket.style.borderBottomColor = side;
                bracket.style.borderLeftColor = side;
                bracket.style.borderRightColor = side;
                bracket.style.borderTopWidth = top ? weight : 0f;
                bracket.style.borderBottomWidth = top ? 0f : weight;
                bracket.style.borderLeftWidth = left ? weight : 0f;
                bracket.style.borderRightWidth = left ? 0f : weight;
                if (left) bracket.style.left = inset; else bracket.style.right = inset;
                if (top) bracket.style.top = inset; else bracket.style.bottom = inset;
                bracket.pickingMode = PickingMode.Ignore;
                host.Add(bracket);
            }
            Bracket("MaximizeTL", true, true);
            Bracket("MaximizeTR", true, false);
            Bracket("MaximizeBL", false, true);
            Bracket("MaximizeBR", false, false);
            return host;
        }

        /// <summary>map-pin 글리프 — 원형 헤드 + 하부 기둥 바(사각/바 조합 근사 어휘 — 원 stroke 벡터 전사 금지).</summary>
        private static VisualElement BuildMapPinGlyph(float size, Color color)
        {
            var host = new VisualElement { name = "MapPinGlyph" };
            host.style.width = size;
            host.style.height = size;
            host.pickingMode = PickingMode.Ignore;
            var head = new VisualElement();
            head.style.width = size * 0.67f;        // 원형 헤드(≈8/12)
            head.style.height = size * 0.67f;
            head.style.backgroundColor = new StyleColor(color);
            head.style.position = Position.Absolute;
            head.style.left = size * 0.17f;
            head.style.top = 0f;
            head.style.borderTopLeftRadius = head.style.borderTopRightRadius = head.style.borderBottomLeftRadius = head.style.borderBottomRightRadius = size * 0.5f;
            head.pickingMode = PickingMode.Ignore;
            host.Add(head);
            var stem = new VisualElement();
            stem.style.width = size * 0.17f;        // 하부 기둥(기둥 바 어휘)
            stem.style.height = size * 0.5f;
            stem.style.backgroundColor = new StyleColor(color);
            stem.style.position = Position.Absolute;
            stem.style.left = size * 0.42f;
            stem.style.top = size * 0.5f;
            stem.pickingMode = PickingMode.Ignore;
            host.Add(stem);
            return host;
        }

        // ===== 조립 헬퍼 =====
        private static VisualElement MakeBox(string name, float x, float y, float w, float h)
        {
            var ve = new VisualElement { name = name };
            ve.style.position = Position.Absolute;
            ve.style.left = x; ve.style.top = y;
            ve.style.width = w; ve.style.height = h;
            return ve;
        }

        private static Label MakeLabel(string name, string text, float fontSize, Color color)
        {
            var label = new Label(text) { name = name };
            label.style.position = Position.Absolute;
            label.style.fontSize = fontSize;
            label.style.color = new StyleColor(color);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        private static void SetRadius(VisualElement ve, float r)
        {
            ve.style.borderTopLeftRadius = r;
            ve.style.borderTopRightRadius = r;
            ve.style.borderBottomLeftRadius = r;
            ve.style.borderBottomRightRadius = r;
        }

        private static void SetBorder(VisualElement ve, float width, Color color)
        {
            ve.style.borderTopWidth = ve.style.borderBottomWidth = ve.style.borderLeftWidth = ve.style.borderRightWidth = width;
            ve.style.borderTopColor = ve.style.borderBottomColor = ve.style.borderLeftColor = ve.style.borderRightColor = new StyleColor(color);
        }
    }
}
