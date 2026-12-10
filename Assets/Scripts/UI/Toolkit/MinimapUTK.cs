using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;        // PlayerInventory 불필요
using ProjectName.Core.Data;   // [15차 A4] BiomeType — 지형 높이 역산
using ProjectName.Systems;     // TemperatureSystem, SoundSystem, TimeWeatherSystem, QuestMarkerSystem, TerrainSplatBaker
using WeatherType = ProjectName.Systems.TimeWeatherSystem.WeatherType;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit Phase U7 Round B — 미니맵 (MinimapUI 614줄 IMGUI → UTK 포팅).
    /// 참조 계획서: docs/UI_TOOLKIT_MIGRATION.md
    /// 원본: Assets/Scripts/UI/Functions/MinimapUI.cs — 절대 수정 금지.
    ///
    /// [구현 방식]
    ///   원본은 IMGUI로 프레임마다 그렸지만 본 UTK는 VisualElement backgroundImage 방식.
    ///   맵 텍스처 = TerrainSplatBaker.LastWorldSplat(통합 월드 스플랫, BakeWorldSplat이 생성)를
    ///   그대로 재사용 — 추가 베이크 없이 게임 지형과 100% 일치 (원본 TryApplyMapTexture 동일 데이터 경로).
    ///   플레이어/영지/퀘스트/시간/날씨/온도/소음 마커는 원본 데이터(실측)를 폴링으로 갱신.
    ///
    /// [배치] 우상단 (사용자 지정 2026-09-18 — 원본 MinimapUI와 동일 위치).
    ///
    /// 상시 노출 — 순수 VisualElement + Updater로 UIRoot 부착 (원본 Update() 관례: TryApplyMapTexture 지연 재시도).
    /// </summary>
    public class MinimapUTK : VisualElement
    {
        // ===== 싱글턴 / 부트스트랩 =====
        private static MinimapUTK _instance;
        public static MinimapUTK Instance => _instance;

        /// <summary>미니맵 인스턴스 보장 + Updater 부착 (U7 스위치오버 호출점용).</summary>
        public static MinimapUTK Ensure()
        {
            if (_instance == null)
            {
                _instance = new MinimapUTK();
                var go = new GameObject("MinimapUTK");
                Object.DontDestroyOnLoad(go);
                go.AddComponent<Updater>().map = _instance;
                Debug.Log("[MinimapUTK] Ensure()로 인스턴스 생성 — 미니맵 준비");
            }
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null) return;
            Ensure();
        }

        // ===== 설정 =====
        // [272차 A2] 원장 371:6 전역 스케일 — 아래 원장 수치는 1.0 기준이므로 전 상수에 ×MinimapScale 선적용
        //   (사용자 "지금의 0.8배"). 월드→맵 좌표 산식(LocalRadius 등)은 무손상 — 픽셀 치수/폰트/여백만 축소.
        // [273차 A] 0.8 → 0.65 2차 축소 — 272차 ×0.8 후에도 원장 371:6 외곽 링 체계 신설로 전체 프레임이
        //   320×0.8=256px(루트 폭)로 구본 264px와 사실상 동일해 체감 축소 불충분(272차 Play 피드백 #1).
        //   0.65: 지형 171.6 / 외곽 프레임 208 / 루트 240.5 — 구본(264px) 대비 −19%. 단일 트림(전 상수 ×Scale 연쇄),
        //   월드→맵 좌표 산식(LocalRadius) 무손상 계약 유지.
        private const float MinimapScale = 0.65f;
        // [272차 A2] 원장 링 체계(1.0 기준): 원형 프레임 320×320 = 반투명 외곽 300 / 안쪽 테두리 272 / 지형 264.
        //   기존 144차 P8-MM 단일 Diameter 체계를 원장 4겹 링으로 재정의 — FrameHeight 370 = 원형 320 + 간격 12 + 하단 바 38.
        private const float FrameSize   = 320f * MinimapScale;   // 208 — 원형 프레임(루트 폭) — [273차 A] 0.65
        private const float FrameHeight = 370f * MinimapScale;   // 240.5 — 루트 총높이(원장 320×370)
        private const float OuterSize   = 300f * MinimapScale;   // 195 — 반투명 외곽 원판
        private const float InnerSize   = 272f * MinimapScale;   // 176.8 — 안쪽 테두리 원판
        // [144차 P8-MM #1] Figma empty-circular-minimap 264×264 — [272차 A2] 원장 지형 264(1.0 기준) 그대로 + 스케일([273차 A] 0.65) → 171.6.
        //   연쇄 확인: 중심/반경/오버레이 배치는 전부 Diameter 기반(radius=Diameter*0.5, 블립 sideLen=Diameter-4 등)이라
        //   그대로 스케일됨. LocalRadius(120f)는 월드 좌표 반경(픽셀 무관) — 무손상([272차 A2] 픽셀만 축소 계약).
        private const float Diameter   = 264f * MinimapScale;    // 171.6
        private const float BarWidth   = 264f * MinimapScale;    // 171.6 — 하단 지역명 바(원장 264×38, 지형과 좌우 정렬)
        private const float BarHeight  = 38f * MinimapScale;     // 24.7
        // [144차 P8-MM #2] Figma bezel 여백 Right/Top 24 — [272차 A2] 여백도 0.8 스케일.
        private const float MarginLeft = 24f * MinimapScale;
        private const float MarginTop  = 24f * MinimapScale;
        // [272차 A2] 플레이어 핀 20×24(1.0) → 16×19.2 — 기존 12² 마커를 원장 핀+후광 체계로 교체(중심 정렬 산식 유지).
        private const float PlayerMarkerSize = 20f * MinimapScale;   // 핀 폭 13 — 좌표 중심정렬(x) 진실치 — [273차 A] 0.65
        private const float PlayerMarkerH    = 24f * MinimapScale;   // 핀 높이 15.6 — y 중심정렬용
        private const float LocalRadius = 120f;
        // [272차 A2] 지형 원점(루트 내) — 링 4겹 동심원 배치 공용: (320−264)/2 = 28(1.0) → 18.2 — [273차 A] 0.65.
        private const float MapOffset = (320f - 264f) * 0.5f * MinimapScale;
        // [272차 A2] 온도/소음 게이지 0.8 스케일 — 기존 160/78/80/4/16/14/1/22/44/60/18/13.2 수치의 ×0.8 승계.
        private const float GaugeH           = 160f * MinimapScale;   // 104 트랙 높이
        private const float GaugeW           = 16f * MinimapScale;    // 10.4 트랙 폭
        private const float GaugeFillSpan    = 78f * MinimapScale;    // 50.7 온도 필 스윙(중심 기준)
        private const float GaugeFillZeroTop = 80f * MinimapScale;    // 52 음수 방향 필 top 기준(트랙 중심)
        private const float GaugeFillMinH    = 4f * MinimapScale;     // 2.6 영점 최소 필 두께
        private const float GaugeInset       = 1f * MinimapScale;     // 0.65 트랙 내 필 인셋
        private const float GaugeSideOffset  = 22f * MinimapScale;    // 14.3 게이지 트랙 바깥 오프셋
        private const float GaugeTextOffset  = 44f * MinimapScale;    // 28.6 수치 라벨 바깥 오프셋
        private const float GaugeTextW       = 60f * MinimapScale;    // 39 라벨 폭
        private const float GaugeTextH       = 18f * MinimapScale;    // 11.7 라벨 높이
        private float _bezelScaleX = 1f;
        private float _bezelScaleY = 1f;

        private VisualElement _mapCanvas;      // 배경 이미지 (월드 스플랫)
        private VisualElement _mapFrame;       // 원형 마스킹용 오버레이 프레임
        private VisualElement _markerHost;     // 영지/퀘스트 마커 (절대배치)
        private VisualElement _playerMarker;   // 플레이어 방향 마커
        private VisualElement _tempFill;
        private VisualElement _soundFill;
        // [272차 A2] _bezel(MinimapBezel.png 텍스처 링) 철수 — 원장 371:6 링 체계(외곽 300 / 안쪽 272 코드 원판)가
        //   144차 P8-MM 3링 텍스처 근사를 대체. 라이트 베젤(#E5E7EB 계열)은 신규 다크 링(#4F5964/#6B7D91)과 부조화.
        private Label _tempText;               // 온도 수치
        private Label _soundText;              // 소음 수치
        private Label _weatherText;            // 날씨 아이콘
        private Label _regionLabel;            // [272차 A2] 하단 지역명 바 텍스트

        // 상태 (원본 시스템 데이터에서 실측)
        private float _temperature = -0.2f;
        private float _soundLevel = 0f;
        private WeatherType _weather = WeatherType.Clear;

        private Transform _playerTransform;

        // [15차 A4] 유닛 블립 풀 + 우클릭 명령
        private readonly System.Collections.Generic.List<VisualElement> _unitBlipPool = new System.Collections.Generic.List<VisualElement>();
        private const int MaxUnitBlips = 40;
        // [272차 A2] UnitBlipSize 8f 단일 상수 철수 — 원장 371:6 블립 이원화(아군 7² / 적 6²)로 BlipStyle.Size 승계.
        private static readonly Color AllyBlipColor = new Color32(88, 166, 255, 255);   // Fluent 액센트
        private static readonly Color EnemyBlipColor = new Color32(240, 113, 120, 255); // 위험 — [272차 A2] 원장 #F07178(구 #F85149)
        // [272차 A2] 블립 스타일 이원화 — 원장 371:6(아군 7² #58A6FF stroke #D8ECFF 1px / 적 6² #F07178 stroke #161B22 1.5px), ×0.8.
        //   풀 슬롯은 아군/적 공유이므로 크기·스트로크는 사용 시점 재적용(FillBlips/PlaceIndoorBlip 참조).
        private readonly struct BlipStyle
        {
            public readonly Color Fill;
            public readonly Color Stroke;
            public readonly float Size;
            public readonly float StrokeWidth;
            public BlipStyle(Color fill, Color stroke, float size, float strokeWidth)
            {
                Fill = fill; Stroke = stroke; Size = size; StrokeWidth = strokeWidth;
            }
        }
        private static readonly BlipStyle AllyBlipStyle = new BlipStyle(
            AllyBlipColor, new Color32(216, 236, 255, 255), 7f * MinimapScale, 1f * MinimapScale);     // stroke #D8ECFF
        private static readonly BlipStyle EnemyBlipStyle = new BlipStyle(
            EnemyBlipColor, new Color32(22, 27, 34, 255), 6f * MinimapScale, 1.5f * MinimapScale);     // stroke #161B22
        // [272차 A2] 원장 371:6 색 토큰 — 링/눈금/문자/핀/하단 바(색은 스케일 무관, 치수만 ×0.8).
        private static readonly Color OuterRingFill     = new Color32(22, 27, 34, 240);     // #161B22 α0.94
        private static readonly Color OuterRingStroke   = new Color32(79, 89, 100, 217);    // #4F5964 α0.85
        private static readonly Color InnerRingFill     = new Color32(15, 20, 27, 255);     // #0F141B
        private static readonly Color InnerRingStroke   = new Color32(107, 125, 145, 128);  // #6B7D91 α0.50
        private static readonly Color MapTintFill       = new Color32(16, 27, 39, 41);      // #101B27 α0.16 — 지도 대비 보정
        private static readonly Color TickMinorColor    = new Color32(79, 89, 100, 217);    // #4F5964 α0.85
        private static readonly Color TickMajorColor    = new Color32(139, 148, 158, 217);  // #8B949E α0.85 — 동·서·남·북 주요 눈금
        private static readonly Color NorthTextColor    = new Color32(140, 194, 255, 255);  // #8CC2FF
        private static readonly Color CardinalTextColor = new Color32(169, 181, 195, 255);  // #A9B5C3
        private static readonly Color PlayerPinFill     = new Color32(88, 166, 255, 255);   // #58A6FF
        private static readonly Color PlayerPinStroke   = new Color32(216, 236, 255, 255);  // #D8ECFF
        private static readonly Color RegionBarFill     = new Color32(22, 27, 34, 235);     // #161B22 α0.92
        private static readonly Color RegionBarStroke   = new Color32(79, 89, 100, 166);    // #4F5964 α0.65
        private static readonly Color RegionNameColor   = new Color32(240, 246, 252, 255);  // #F0F6FC
        private static readonly Color MapChipFill       = new Color32(255, 255, 255, 15);   // #FFFFFF α0.06
        private static readonly Color MapChipStroke     = new Color32(107, 125, 145, 102);  // #6B7D91 α0.40
        private static readonly Color MapKeyTextColor   = new Color32(169, 181, 195, 255);  // #A9B5C3 — '지도'
        private Texture2D _mapTexture;
        private Texture2D _indoorBgApplied;   // [146차 P2] 실내 배경으로 교체 중인 캡처 텍스처(월드 원복 판별)

        private MinimapUTK()
        {
            name = "Minimap";
            AddToClassList("utk-minimap");
            style.position = Position.Absolute;
            style.right = MarginLeft;
            style.top = MarginTop;
            style.width = FrameSize;      // [272차 A2] 루트 = 원장 320×370(1.0) → [273차 A] 0.65 → 208×240.5
            style.height = FrameHeight;

            // [272차 A2] 원장 링 체계 1/2 — 반투명 외곽 300×300(→240) fill #161B22 α0.94 / stroke #4F5964 α0.85 1.2px.
            //   기존 MinimapBezel.png 텍스처 링(144차 P8-MM 3링 근사) 대체 — 코드 원판으로 원장 진실치 직결.
            var outerRing = new VisualElement { name = "MapOuterRing", pickingMode = PickingMode.Ignore };
            outerRing.style.position = Position.Absolute;
            outerRing.style.left = (FrameSize - OuterSize) * 0.5f;
            outerRing.style.top = (FrameSize - OuterSize) * 0.5f;
            outerRing.style.width = OuterSize;
            outerRing.style.height = OuterSize;
            outerRing.style.backgroundColor = new StyleColor(OuterRingFill);
            outerRing.style.borderTopWidth = 1.2f * MinimapScale;
            outerRing.style.borderRightWidth = 1.2f * MinimapScale;
            outerRing.style.borderBottomWidth = 1.2f * MinimapScale;
            outerRing.style.borderLeftWidth = 1.2f * MinimapScale;
            outerRing.style.borderTopColor = new StyleColor(OuterRingStroke);
            outerRing.style.borderRightColor = new StyleColor(OuterRingStroke);
            outerRing.style.borderBottomColor = new StyleColor(OuterRingStroke);
            outerRing.style.borderLeftColor = new StyleColor(OuterRingStroke);
            float outerRadius = OuterSize * 0.5f;
            outerRing.style.borderTopLeftRadius = outerRadius;
            outerRing.style.borderTopRightRadius = outerRadius;
            outerRing.style.borderBottomLeftRadius = outerRadius;
            outerRing.style.borderBottomRightRadius = outerRadius;
            Add(outerRing);

            // [272차 A2] 원장 링 체계 2/2 — 안쪽 테두리 272×272(→217.6) fill #0F141B / stroke #6B7D91 α0.50 1px.
            var innerRing = new VisualElement { name = "MapInnerRing", pickingMode = PickingMode.Ignore };
            innerRing.style.position = Position.Absolute;
            innerRing.style.left = (FrameSize - InnerSize) * 0.5f;
            innerRing.style.top = (FrameSize - InnerSize) * 0.5f;
            innerRing.style.width = InnerSize;
            innerRing.style.height = InnerSize;
            innerRing.style.backgroundColor = new StyleColor(InnerRingFill);
            innerRing.style.borderTopWidth = 1f * MinimapScale;
            innerRing.style.borderRightWidth = 1f * MinimapScale;
            innerRing.style.borderBottomWidth = 1f * MinimapScale;
            innerRing.style.borderLeftWidth = 1f * MinimapScale;
            innerRing.style.borderTopColor = new StyleColor(InnerRingStroke);
            innerRing.style.borderRightColor = new StyleColor(InnerRingStroke);
            innerRing.style.borderBottomColor = new StyleColor(InnerRingStroke);
            innerRing.style.borderLeftColor = new StyleColor(InnerRingStroke);
            float innerRadius = InnerSize * 0.5f;
            innerRing.style.borderTopLeftRadius = innerRadius;
            innerRing.style.borderTopRightRadius = innerRadius;
            innerRing.style.borderBottomLeftRadius = innerRadius;
            innerRing.style.borderBottomRightRadius = innerRadius;
            Add(innerRing);

            // 미니맵 캔버스 — 월드 스플랫 backgroundImage + 원형 프레임
            _mapFrame = new VisualElement();
            // [15차 A4] 미니맵 우클릭 = 선택 병사 이동 명령(월드 좌표 역산)
            _mapFrame.RegisterCallback<PointerDownEvent>(OnMapPointerDown);
            _mapFrame.name = "MapFrame";
            _mapFrame.style.position = Position.Absolute;
            // [272차 A2] 지형 프레임 = 원장 264(1.0) → 211.2, 링 4겹 동심원 중앙 배치(MapOffset=22.4).
            _mapFrame.style.left = MapOffset;
            _mapFrame.style.top = MapOffset;
            _mapFrame.style.width = Diameter;
            _mapFrame.style.height = Diameter;
            // [272차 A2] 구 outer-ring 스트로크(#E5E7EB 1.2px, 144차 P8-MM #4) 철수 — 원장 링 체계로 승계
            //   (외곽 300 stroke #4F5964 α0.85 / 안쪽 272 stroke #6B7D91 α0.50). 지형 프레임은 무스트로크(테두리는 안쪽 원판 담당).
            _mapFrame.style.overflow = Overflow.Hidden;
            _mapFrame.style.backgroundColor = new StyleColor(InnerRingFill);
            // [P27] 원형 미니맵 — 프레임 모서리를 완전 라운드로 마스킹(스타크래프트식 원형 지도)
            float radius = Diameter * 0.5f;
            _mapFrame.style.borderTopLeftRadius = radius;
            _mapFrame.style.borderTopRightRadius = radius;
            _mapFrame.style.borderBottomLeftRadius = radius;
            _mapFrame.style.borderBottomRightRadius = radius;
            Add(_mapFrame);

            // [272차 A2] MinimapBezel.png 베젤 링 오버레이 블록 철수(구 [Figma GitHub-dark] 144차 P8-MM #3~#6 기록 승계) —
            //   bezel-shadow 264/outer-ring 254.4/inner-ring 240 3링 텍스처 근사 + DROP_SHADOW 그림자 포함 매였으나,
            //   원장 371:6 링 체계(외곽 300 fill #161B22 α0.94 stroke #4F5964 α0.85 1.2px / 안쪽 272 fill #0F141B
            //   stroke #6B7D91 α0.50)가 코드 원판으로 직결 대체. 라이트 베젤은 신규 다크 링과 부조화되어 제거.

            _mapCanvas = new VisualElement();
            _mapCanvas.name = "MapCanvas";
            _mapCanvas.style.position = Position.Absolute;
            _mapCanvas.style.left = 0f;
            _mapCanvas.style.top = 0f;
            _mapCanvas.style.width = Diameter;
            _mapCanvas.style.height = Diameter;
            _mapCanvas.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            _mapCanvas.style.opacity = 0.9f;
            _mapFrame.Add(_mapCanvas);

            // [272차 A2] 지도 대비 보정 264×264(→211.2) #101B27 α0.16 — 지형 위 톤 다운 오버레이(원장).
            var mapTint = new VisualElement { name = "MapTint", pickingMode = PickingMode.Ignore };
            mapTint.style.position = Position.Absolute;
            mapTint.style.left = 0f;
            mapTint.style.top = 0f;
            mapTint.style.right = 0f;
            mapTint.style.bottom = 0f;
            mapTint.style.backgroundColor = new StyleColor(MapTintFill);
            _mapFrame.Add(mapTint);

            // [272차 A2] 방위 눈금 32선 호스트 — 지형 프레임 내부(원형 클립 공유). 렌더는 MinimapRouteOverlay
            //   세그먼트 선례(style.rotate 회전 사각형) 계약 유지 — 벡터메시 금지(84차).
            var tickHost = new VisualElement { name = "CompassTicks", pickingMode = PickingMode.Ignore };
            tickHost.style.position = Position.Absolute;
            tickHost.style.left = 0f;
            tickHost.style.top = 0f;
            tickHost.style.right = 0f;
            tickHost.style.bottom = 0f;
            _mapFrame.Add(tickHost);
            BuildCompassTicks(tickHost);

            // 영지/퀘스트 마커 호스트 — 플레이어 중심 로컬뷰 절대배치
            _markerHost = new VisualElement();
            _markerHost.name = "MarkerHost";
            _markerHost.style.position = Position.Absolute;
            _markerHost.style.left = 0f;
            _markerHost.style.top = 0f;
            _markerHost.style.right = 0f;
            _markerHost.style.bottom = 0f;
            _markerHost.pickingMode = PickingMode.Ignore;
            _mapFrame.Add(_markerHost);

            // 플레이어 마커 — 중앙 고정 (로컬뷰: 플레이어는 항상 미니맵 중앙)
            // [272차 A2] 원장 371:6 핀 체계 — 래퍼(16×19.2) = 방향 후광 34×34(→27.2, #58A6FF α0.15/stroke α0.30) +
            //   핀 20×24(→16×19.2, fill #58A6FF / stroke #D8ECFF 1.4→1.12). 좌표 산식은 기존 중심정렬(size/2) 그대로.
            _playerMarker = new VisualElement();
            _playerMarker.name = "PlayerMarker";
            _playerMarker.style.position = Position.Absolute;
            _playerMarker.style.width = PlayerMarkerSize;
            _playerMarker.style.height = PlayerMarkerH;
            var halo = new VisualElement { name = "PlayerHalo", pickingMode = PickingMode.Ignore };
            halo.style.position = Position.Absolute;
            halo.style.left = (PlayerMarkerSize - 34f * MinimapScale) * 0.5f;    // -5.6 — 핀 중심 기준 후광
            halo.style.top = (PlayerMarkerH - 34f * MinimapScale) * 0.5f;        // -4
            halo.style.width = 34f * MinimapScale;
            halo.style.height = 34f * MinimapScale;
            halo.style.backgroundColor = new StyleColor(new Color(88f / 255f, 166f / 255f, 1f, 0.15f));   // #58A6FF α0.15
            halo.style.borderTopWidth = 1f * MinimapScale;    // 스트로크 폭 원장 미기재 — 1px(1.0) 근사
            halo.style.borderRightWidth = 1f * MinimapScale;
            halo.style.borderBottomWidth = 1f * MinimapScale;
            halo.style.borderLeftWidth = 1f * MinimapScale;
            halo.style.borderTopColor = new StyleColor(new Color(88f / 255f, 166f / 255f, 1f, 0.30f));    // #58A6FF α0.30
            halo.style.borderRightColor = new StyleColor(new Color(88f / 255f, 166f / 255f, 1f, 0.30f));
            halo.style.borderBottomColor = new StyleColor(new Color(88f / 255f, 166f / 255f, 1f, 0.30f));
            halo.style.borderLeftColor = new StyleColor(new Color(88f / 255f, 166f / 255f, 1f, 0.30f));
            float haloRadius = 34f * MinimapScale * 0.5f;
            halo.style.borderTopLeftRadius = haloRadius;
            halo.style.borderTopRightRadius = haloRadius;
            halo.style.borderBottomLeftRadius = haloRadius;
            halo.style.borderBottomRightRadius = haloRadius;
            _playerMarker.Add(halo);
            var pin = new VisualElement { name = "PlayerPin", pickingMode = PickingMode.Ignore };
            pin.style.position = Position.Absolute;
            pin.style.left = 0f;
            pin.style.top = 0f;
            pin.style.width = PlayerMarkerSize;
            pin.style.height = PlayerMarkerH;
            pin.style.backgroundColor = new StyleColor(PlayerPinFill);
            pin.style.borderTopWidth = 1.4f * MinimapScale;   // 원장 stroke #D8ECFF 1.4(1.0) → 1.12
            pin.style.borderRightWidth = 1.4f * MinimapScale;
            pin.style.borderBottomWidth = 1.4f * MinimapScale;
            pin.style.borderLeftWidth = 1.4f * MinimapScale;
            pin.style.borderTopColor = new StyleColor(PlayerPinStroke);
            pin.style.borderRightColor = new StyleColor(PlayerPinStroke);
            pin.style.borderBottomColor = new StyleColor(PlayerPinStroke);
            pin.style.borderLeftColor = new StyleColor(PlayerPinStroke);
            float pinRadius = PlayerMarkerSize * 0.3f;        // 라운드 원장 미기재 — 핀 폭 30% 근사
            pin.style.borderTopLeftRadius = pinRadius;
            pin.style.borderTopRightRadius = pinRadius;
            pin.style.borderBottomLeftRadius = pinRadius;
            pin.style.borderBottomRightRadius = pinRadius;
            _playerMarker.Add(pin);
            // Legacy DrawPlayerMarker renders a center-to-forward line — [272차 A2] 0.8 스케일 승계(방향 표시 계약 유지).
            var heading = new VisualElement { name = "PlayerHeading" };
            heading.style.position = Position.Absolute;
            heading.style.left = (PlayerMarkerSize - 3f * MinimapScale) * 0.5f;   // 6.8 — 핀 폭 중앙
            heading.style.top = -7.2f * MinimapScale;                             // -5.76
            heading.style.width = 3f * MinimapScale;                              // 2.4
            heading.style.height = 13.2f * MinimapScale;                          // 10.56
            heading.style.backgroundColor = new StyleColor(Color.white);
            heading.pickingMode = PickingMode.Ignore;
            _playerMarker.Add(heading);
            _mapFrame.Add(_playerMarker);

            // [272차 A2] 구 타임/웨더 행(topRow 264×30, 맵 상단) 철수 — 날씨 아이콘은 신규 하단 지역명 바 우측
            //   클러스터로 정합 이동(원장 371:6 '신규 바 아래/내부' 계약 — TimeWeatherSystem 폴링 데이터 경로 무손상).
            //   시간은 [P27] 글래스 시계(TimeClockGlassUTK) 이관 현행 유지.
            //
            // [272차 A2] 하단 지역명 바 264×38 r8(→211.2×30.4 r6.4) — fill #161B22 α0.92 / stroke #4F5964 α0.65.
            var regionBar = new VisualElement { name = "RegionBar", pickingMode = PickingMode.Ignore };
            regionBar.style.position = Position.Absolute;
            regionBar.style.left = (FrameSize - BarWidth) * 0.5f;   // 22.4 — 지형과 좌우 정렬
            regionBar.style.top = FrameHeight - BarHeight;          // 265.6 — 원형 320 하단 + 간격 12(1.0)
            regionBar.style.width = BarWidth;
            regionBar.style.height = BarHeight;
            regionBar.style.backgroundColor = new StyleColor(RegionBarFill);
            regionBar.style.borderTopWidth = 1f * MinimapScale;     // 스트로크 폭 원장 미기재 — 1px(1.0) 근사
            regionBar.style.borderRightWidth = 1f * MinimapScale;
            regionBar.style.borderBottomWidth = 1f * MinimapScale;
            regionBar.style.borderLeftWidth = 1f * MinimapScale;
            regionBar.style.borderTopColor = new StyleColor(RegionBarStroke);
            regionBar.style.borderRightColor = new StyleColor(RegionBarStroke);
            regionBar.style.borderBottomColor = new StyleColor(RegionBarStroke);
            regionBar.style.borderLeftColor = new StyleColor(RegionBarStroke);
            float regionBarRadius = 8f * MinimapScale;
            regionBar.style.borderTopLeftRadius = regionBarRadius;
            regionBar.style.borderTopRightRadius = regionBarRadius;
            regionBar.style.borderBottomLeftRadius = regionBarRadius;
            regionBar.style.borderBottomRightRadius = regionBarRadius;
            Add(regionBar);

            // 지역명 14px bold #F0F6FC(→11.2) — TerritoryDatabase.ResolveTerritoryAt 실측(Refresh 폴링 배선,
            //   월드맵 HUD 위치줄 동일 소스). '잿빛 숲'은 원장 샘플 — 런타임 기본 폴백 '야외'(선례 준용).
            _regionLabel = new Label("야외");
            _regionLabel.name = "RegionName";
            _regionLabel.style.position = Position.Absolute;
            _regionLabel.style.left = 10f * MinimapScale;      // 8 — 바 좌여백 근사
            _regionLabel.style.top = 0f;
            _regionLabel.style.bottom = 0f;
            _regionLabel.style.width = 120f * MinimapScale;    // 96
            _regionLabel.style.fontSize = 14f * MinimapScale;
            _regionLabel.style.color = new StyleColor(RegionNameColor);
            _regionLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _regionLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            _regionLabel.style.whiteSpace = WhiteSpace.NoWrap;
            regionBar.Add(_regionLabel);

            // 우측 클러스터 — 날씨 아이콘(정합 이동) + M키칩 22×20 r3(→17.6×16 r2.4) + '지도' 11px(→8.8).
            //   1.0 기준 우여백 10 + '지도' 24 + 간격 6 + 칩 22 + 간격 6 = 날씨 우측 68 → ×0.8 = 54.4.
            _weatherText = new Label(string.Empty);
            _weatherText.name = "WeatherIcon";
            _weatherText.style.position = Position.Absolute;
            _weatherText.style.right = 68f * MinimapScale;     // 54.4
            _weatherText.style.top = 0f;
            _weatherText.style.bottom = 0f;
            _weatherText.style.width = 20f * MinimapScale;     // 16
            _weatherText.style.fontSize = 21.6f * MinimapScale;   // 17.28 — [272차 A2] 폰트 0.8 스케일
            _weatherText.style.unityTextAlign = TextAnchor.MiddleCenter;
            regionBar.Add(_weatherText);

            // M키칩 — fill #FFFFFF α0.06 / stroke #6B7D91 α0.40, 'M' 키캡 텍스트(원장 미기재 색 — #F0F6FC 근사).
            var mapChip = new VisualElement { name = "MapKeyChip", pickingMode = PickingMode.Ignore };
            mapChip.style.position = Position.Absolute;
            mapChip.style.right = (10f + 24f + 6f) * MinimapScale;                       // 32
            mapChip.style.top = (BarHeight - 20f * MinimapScale) * 0.5f;                 // 수직 중앙
            mapChip.style.width = 22f * MinimapScale;
            mapChip.style.height = 20f * MinimapScale;
            mapChip.style.backgroundColor = new StyleColor(MapChipFill);
            mapChip.style.borderTopWidth = 1f * MinimapScale;
            mapChip.style.borderRightWidth = 1f * MinimapScale;
            mapChip.style.borderBottomWidth = 1f * MinimapScale;
            mapChip.style.borderLeftWidth = 1f * MinimapScale;
            mapChip.style.borderTopColor = new StyleColor(MapChipStroke);
            mapChip.style.borderRightColor = new StyleColor(MapChipStroke);
            mapChip.style.borderBottomColor = new StyleColor(MapChipStroke);
            mapChip.style.borderLeftColor = new StyleColor(MapChipStroke);
            float mapChipRadius = 3f * MinimapScale;
            mapChip.style.borderTopLeftRadius = mapChipRadius;
            mapChip.style.borderTopRightRadius = mapChipRadius;
            mapChip.style.borderBottomLeftRadius = mapChipRadius;
            mapChip.style.borderBottomRightRadius = mapChipRadius;
            regionBar.Add(mapChip);
            var mapChipLabel = new Label("M");
            mapChipLabel.style.fontSize = 11f * MinimapScale;
            mapChipLabel.style.color = new StyleColor(RegionNameColor);
            mapChipLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            mapChipLabel.style.left = 0f; mapChipLabel.style.right = 0f;
            mapChipLabel.style.top = 0f; mapChipLabel.style.bottom = 0f;
            mapChip.Add(mapChipLabel);

            var mapKeyLabel = new Label("지도");
            mapKeyLabel.style.position = Position.Absolute;
            mapKeyLabel.style.right = 10f * MinimapScale;      // 8
            mapKeyLabel.style.top = 0f;
            mapKeyLabel.style.bottom = 0f;
            mapKeyLabel.style.width = 24f * MinimapScale;      // 19.2
            mapKeyLabel.style.fontSize = 11f * MinimapScale;
            mapKeyLabel.style.color = new StyleColor(MapKeyTextColor);
            mapKeyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            regionBar.Add(mapKeyLabel);

            // 온도 게이지 (좌측) — 상단 값 라벨
            // [272차 A2] 게이지 0.8 스케일 + 지형 원형 중심 정렬(MapOffset 가산 — 루트가 320×370으로 확장됨).
            var tempGauge = new VisualElement();
            tempGauge.name = "TempGauge";
            tempGauge.style.position = Position.Absolute;
            tempGauge.style.left = MapOffset - GaugeSideOffset;              // -17.6(지형 기준) — 기존 -22 ×0.8
            tempGauge.style.top = MapOffset + (Diameter - GaugeH) * 0.5f;
            tempGauge.style.width = GaugeW;
            tempGauge.style.height = GaugeH;
            tempGauge.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.6f));
            Add(tempGauge);

            _tempFill = new VisualElement { name = "TempFill" };
            _tempFill.style.position = Position.Absolute;
            _tempFill.style.left = GaugeInset;
            _tempFill.style.width = GaugeW - GaugeInset * 2f;   // 11.2 — 기존 14 ×0.8
            _tempFill.style.top = GaugeFillSpan;                // 62.4 — 기존 78 ×0.8
            _tempFill.style.height = GaugeFillMinH;             // 3.2 — 기존 4 ×0.8
            _tempFill.style.backgroundColor = new StyleColor(new Color(0.5f, 0.8f, 0.3f, 1f));
            tempGauge.Add(_tempFill);

            _tempText = new Label("0°");
            _tempText.name = "TempText";
            _tempText.style.position = Position.Absolute;
            _tempText.style.left = MapOffset - GaugeTextOffset;   // -12.8 — 게이지 중심 정렬
            _tempText.style.top = MapOffset + (Diameter * 0.5f) - (GaugeTextH * 0.5f);
            _tempText.style.width = GaugeTextW;
            _tempText.style.height = GaugeTextH;
            _tempText.style.fontSize = 13.2f * MinimapScale;      // 10.56 — [272차 A2] 폰트 0.8 스케일
            _tempText.style.color = new StyleColor(new Color(0.5f, 0.8f, 0.3f, 1f));
            _tempText.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(_tempText);

            // 소음 게이지 (우측) — 소음 수치 라벨
            // [272차 A2] 게이지 0.8 스케일 + 지형 원형 중심 정렬(MapOffset 가산).
            var soundGauge = new VisualElement();
            soundGauge.name = "SoundGauge";
            soundGauge.style.position = Position.Absolute;
            soundGauge.style.right = MapOffset - GaugeSideOffset;            // 4.8(지형 우측 바깥) — 기존 -22 ×0.8
            soundGauge.style.top = MapOffset + (Diameter - GaugeH) * 0.5f;
            soundGauge.style.width = GaugeW;
            soundGauge.style.height = GaugeH;
            soundGauge.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.6f));
            Add(soundGauge);

            _soundFill = new VisualElement { name = "SoundFill" };
            _soundFill.style.position = Position.Absolute;
            _soundFill.style.left = GaugeInset;
            _soundFill.style.width = GaugeW - GaugeInset * 2f;   // 11.2
            _soundFill.style.top = GaugeH - GaugeInset;          // 127.2 — 기존 159 ×0.8
            _soundFill.style.height = 0f;
            _soundFill.style.backgroundColor = new StyleColor(new Color(0.3f, 0.8f, 1f, 1f));
            soundGauge.Add(_soundFill);

            _soundText = new Label("0");
            _soundText.name = "SoundText";
            _soundText.style.position = Position.Absolute;
            _soundText.style.right = MapOffset - GaugeTextOffset;   // -12.8 — 게이지 중심 정렬
            _soundText.style.top = MapOffset + (Diameter * 0.5f) - (GaugeTextH * 0.5f);
            _soundText.style.width = GaugeTextW;
            _soundText.style.height = GaugeTextH;
            _soundText.style.fontSize = 13.2f * MinimapScale;       // 10.56 — [272차 A2] 폰트 0.8 스케일
            _soundText.style.color = new StyleColor(new Color(0.3f, 0.8f, 1f, 1f));
            _soundText.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(_soundText);

            UTKWindowBase.ApplyUIToolkitFont(this);

            // 지연 초기화 요청 (텍스처는 부팅 중 스플랫 생성 후 1회 주입)
            _playerTransform = FindPlayer();
        }

        private static Transform FindPlayer()
        {
            var go = GameObject.FindWithTag("Player");
            return go != null ? go.transform : null;
        }

        // =====================================================================
        //  맵 텍스처 주입 (원본 TryApplyMapTexture — 지연 재시도)
        // =====================================================================
        private void TryApplyMapTexture()
        {
            if (_mapTexture != null) return;
            var splat = TerrainSplatBaker.LastWorldSplat;
            if (splat == null) return;

            _mapTexture = splat;
            _mapCanvas.style.backgroundImage = UTKTextureSafe.ToBackground(splat);
            Debug.Log("[MinimapUTK] 지형 텍스처 주입 완료: " + splat.name);
        }

        private void UpdateMapCrop()
        {
            if (_mapCanvas == null) return;

            float side = _mapFrame != null && _mapFrame.contentRect.width > 0f
                ? _mapFrame.contentRect.width
                : Diameter - 4f;
            if (_playerTransform == null || _mapTexture == null)
            {
                // No player: retain the legacy full-map view.
                _mapCanvas.style.left = 0f;
                _mapCanvas.style.top = 0f;
                _mapCanvas.style.width = side;
                _mapCanvas.style.height = side;
                return;
            }

            // Match MinimapUI's UVRect math and TerrainSplatBaker's world mapping:
            // u=0.5+x/W and v=0.5+z/W, with a 2*LocalRadius world-space window.
            float span = Mathf.Clamp01((LocalRadius * 2f) / TerrainSplatBaker.WORLD_SIZE);
            Vector3 p = _playerTransform.position;
            float u = Mathf.Clamp01(0.5f + p.x / TerrainSplatBaker.WORLD_SIZE);
            float v = Mathf.Clamp01(0.5f + p.z / TerrainSplatBaker.WORLD_SIZE);
            float u0 = Mathf.Clamp(u - span * 0.5f, 0f, 1f - span);
            float v0 = Mathf.Clamp(v - span * 0.5f, 0f, 1f - span);
            float imageSide = side / span;

            // A single oversized child, clipped by MapFrame, performs the UV crop without
            // allocating/copying textures. In the old UVRect convention v=0 is the bottom
            // (negative z) and v grows north. UI Toolkit paints textures with row 0 at the
            // top, so the matching northward crop begins at the complementary top offset.
            _mapCanvas.style.left = -u0 * imageSide;
            _mapCanvas.style.top = -(1f - (v0 + span)) * imageSide;
            _mapCanvas.style.width = imageSide;
            _mapCanvas.style.height = imageSide;
        }

        // =====================================================================
        //  [272차 A2] 방위 눈금 32선 + 방위 문자 — 원장 371:6.
        //  렌더 방식: MinimapRouteOverlay 세그먼트 선례(style.rotate 회전 사각형) 계약 유지 — 벡터메시 금지(84차).
        //  기하: 눈금 바깥 끝이 지형 외곽 반경에 접함(중심 반경 = 반경 − 길이/2), 각도 deg 0=북(위)·시계방향+
        //  (UTK y 하향 — MinimapRouteOverlay angleDeg 반전 선례와 동일 좌표계, +z=북=상 규약).
        // =====================================================================
        private static void BuildCompassTicks(VisualElement host)
        {
            const int tickCount = 32;
            const float majorLen = 4.9f;   // 1.0 기준 — 동·서·남·북 주요 눈금(원장)
            const float minorLen = 3.0f;   // 1.0 기준 근사 — 원장 미기재(주요 눈금 대비 짧게)
            const float tickW = 1.2f;      // 1.0 기준 근사 — 외곽 링 스트로크 1.2px 준용
            float half = Diameter * 0.5f;  // 지형 반경(호스트 = 지형 프레임 풀사이즈)
            for (int k = 0; k < tickCount; k++)
            {
                bool major = (k % 8) == 0;
                float len = (major ? majorLen : minorLen) * MinimapScale;
                float w = tickW * MinimapScale;
                float deg = k * (360f / tickCount);
                float rad = deg * Mathf.Deg2Rad;
                float r = half - len * 0.5f;                 // 눈금 중심 반경
                float cx = half + r * Mathf.Sin(rad);
                float cy = half - r * Mathf.Cos(rad);        // deg 0 = 북 = 위(+z=북=상 규약)
                var tick = new VisualElement { name = "CompassTick", pickingMode = PickingMode.Ignore };
                tick.style.position = Position.Absolute;
                tick.style.left = cx - w * 0.5f;
                tick.style.top = cy - len * 0.5f;
                tick.style.width = w;
                tick.style.height = len;
                tick.style.rotate = new Rotate(new Angle(deg, AngleUnit.Degree));
                tick.style.backgroundColor = new StyleColor(major ? TickMajorColor : TickMinorColor);
                host.Add(tick);
            }

            // 방위 문자 — N 11px bold #8CC2FF / E·S·W 11px #A9B5C3(원장), ×0.8. 중심 반경 120(1.0) — 눈금 안쪽.
            float letterR = 120f * MinimapScale;
            float letterW = 24f * MinimapScale;
            float letterH = 14f * MinimapScale;
            string[] letters = { "N", "E", "S", "W" };
            for (int i = 0; i < letters.Length; i++)
            {
                float deg = i * 90f;
                float rad = deg * Mathf.Deg2Rad;
                float cx = half + letterR * Mathf.Sin(rad);
                float cy = half - letterR * Mathf.Cos(rad);
                var letter = new Label(letters[i]) { name = "CompassLetter", pickingMode = PickingMode.Ignore };
                letter.style.position = Position.Absolute;
                letter.style.left = cx - letterW * 0.5f;
                letter.style.top = cy - letterH * 0.5f;
                letter.style.width = letterW;
                letter.style.height = letterH;
                letter.style.fontSize = 11f * MinimapScale;
                letter.style.color = new StyleColor(i == 0 ? NorthTextColor : CardinalTextColor);
                if (i == 0)
                    letter.style.unityFontStyleAndWeight = FontStyle.Bold;
                letter.style.unityTextAlign = TextAnchor.MiddleCenter;
                host.Add(letter);
            }
        }

        // =====================================================================
        //  폴링 갱신 (0.4초 — 원본 Update 프레임 루프 대체)
        // =====================================================================
        private void Refresh()
        {
            TryApplyMapTexture();

            // 시스템 데이터 실측
            var tempSys = TemperatureSystem.Instance;
            _temperature = tempSys != null ? tempSys.CurrentTemperature : -0.2f;

            var soundSys = SoundSystem.Instance;
            if (soundSys != null)
                _soundLevel = soundSys.CurrentNoiseLevel;
            else if (_playerTransform != null)
                _soundLevel = 0.1f;

            var twSys = TimeWeatherSystem.Instance;
            if (twSys != null)
            {
                _weather = twSys.CurrentWeather;
            }

            if (_playerTransform == null)
                _playerTransform = FindPlayer();

            // [146차 P2] 실내/월드 분기 — 실내는 RT 캡처 평면도(크롭 산식 우회), 월드는 기존 경로 그대로.
            //   월드 경로 로직(UpdateMapCrop 본체)은 무수정 단일소스 계약 — 분기 추가만.
            bool indoorNow = IsIndoorMapActive();
            if (indoorNow)
            {
                UpdateIndoorMap();
            }
            else
            {
                RestoreWorldMapIfIndoorApplied();   // 실내 중 교체한 배경 원복(지오메트리는 UpdateMapCrop이 매 리프레시 재적용)
                UpdateMapCrop();
            }

            // 시간/날씨 — [P27] 시간은 글래스 시계로 이관, 미니맵은 날씨 아이콘만
            switch (_weather)
            {
                case WeatherType.Rain:
                case WeatherType.Storm: _weatherText.text = "🌧"; break;
                case WeatherType.Snow:  _weatherText.text = "❄"; break;
                case WeatherType.Night: _weatherText.text = "🌙"; break;
                default:                _weatherText.text = "☀"; break;
            }

            // [272차 A2] 하단 바 지역명 — 월드맵 HUD 위치줄 동일 소스 승계(WorldMapWindowUTK 선례):
            //   TerritoryDatabase.ResolveTerritoryAt(플레이어, 80f) → def.territoryName, 미해석 시 '야외' 폴백.
            {
                string regionName = "야외";
                var td = TerritoryDatabase.Instance;
                if (td != null && _playerTransform != null)
                {
                    var tid = td.ResolveTerritoryAt(_playerTransform.position, 80f);
                    if (tid.HasValue)
                    {
                        var def = td.GetDefinition(tid.Value);
                        if (!string.IsNullOrEmpty(def.territoryName))
                            regionName = def.territoryName;
                    }
                }
                _regionLabel.text = regionName;
            }

            // 온도 색상 + 수치
            Color tempColor = _temperature < -0.1f
                ? Color.Lerp(new Color(0.5f, 0.8f, 0.3f, 1f), new Color(0.2f, 0.5f, 1f, 1f), Mathf.Abs(_temperature))
                : _temperature > 0.1f
                    ? Color.Lerp(new Color(0.5f, 0.8f, 0.3f, 1f), new Color(1f, 0.3f, 0.2f, 1f), _temperature)
                    : new Color(0.5f, 0.8f, 0.3f, 1f);
            _tempText.style.color = new StyleColor(tempColor);
            _tempText.text = _temperature > 0
                ? $"+{_temperature * 50f:F0}°"
                : $"{_temperature * 50f:F0}°";

            // 소음 색상 + 수치
            Color soundLow = new Color(0.3f, 0.8f, 1f, 1f);
            Color soundMid = new Color(1f, 0.8f, 0.2f, 1f);
            Color soundHigh = new Color(1f, 0.2f, 0.2f, 1f);
            Color soundColor = _soundLevel < 0.3f
                ? soundLow
                : _soundLevel < 0.7f
                    ? Color.Lerp(soundLow, soundMid, (_soundLevel - 0.3f) / 0.4f)
                    : Color.Lerp(soundMid, soundHigh, (_soundLevel - 0.7f) / 0.3f);
            _soundText.style.color = new StyleColor(soundColor);
            _soundText.text = Mathf.RoundToInt(_soundLevel * 100f).ToString();

            // Restore legacy fill geometry: signed temperature around midpoint; sound rises from bottom.
            // [272차 A2] 게이지 필 산식 ×0.8 승계(Gauge* 상수) — 부호/분기 판정 로직 무손상.
            float tempMagnitude = Mathf.Abs(_temperature);
            if (_temperature < -0.1f)
            {
                _tempFill.style.top = GaugeFillZeroTop - (GaugeFillSpan * tempMagnitude);
                _tempFill.style.height = GaugeFillSpan * tempMagnitude;
                _tempFill.style.backgroundColor = new StyleColor(Color.Lerp(
                    new Color(0.5f, 0.8f, 0.3f, 1f), new Color(0.2f, 0.5f, 1f, 1f), tempMagnitude));
            }
            else if (_temperature > 0.1f)
            {
                _tempFill.style.top = GaugeFillZeroTop;
                _tempFill.style.height = GaugeFillSpan * tempMagnitude;
                _tempFill.style.backgroundColor = new StyleColor(Color.Lerp(
                    new Color(0.5f, 0.8f, 0.3f, 1f), new Color(1f, 0.3f, 0.2f, 1f), _temperature));
            }
            else
            {
                _tempFill.style.top = GaugeFillSpan;
                _tempFill.style.height = GaugeFillMinH;
                _tempFill.style.backgroundColor = new StyleColor(new Color(0.5f, 0.8f, 0.3f, 1f));
            }

            float soundFillHeight = (GaugeH - GaugeFillMinH) * _soundLevel;
            _soundFill.style.top = GaugeH - soundFillHeight - GaugeInset;
            _soundFill.style.height = soundFillHeight;
            _soundFill.style.backgroundColor = new StyleColor(soundColor);

            // Keep all spatial overlays hidden until UI Toolkit's vertical texture orientation
            // is source-proven against the legacy GUI UVRect path (north/south must not invert).
            // [146차 P2] 실내에서는 UpdateIndoorMap이 핀을 MapToUv로 배치 — 월드 경로 숨김은 실내 중 스킵
            //   (배경 캡처와 핀이 동일 MapToUv 좌표계 — 자기정합, 방향 근거는 UpdateIndoorMap 주석).
            if (!indoorNow)
                _playerMarker.style.display = DisplayStyle.None;

            // 영지/퀘스트 마커 (matching terrain crop이 확보되기 전까지 숨김)
            // [146차 P2] 실내 중 스킵 — 영지/퀘스트 마커는 월드 전용(실내 무표시 계약) + 블립 보존
            //   (ClearMarkers가 _markerHost 전체를 비워 유닛 블립도 떼어낸다).
            if (!indoorNow)
                RefreshMarkers();

            // [125차-38] 목적지 경로 오버레이 갱신 훅(1곳 계약) — UpdateMapCrop 플레이어 중심 크롭과 동기.
            //   세그먼트 좌표는 FillBlips/크롭과 동일 산식(+z=북=상) — 리프레시마다 재계산으로 플레이어 이동 추종.
            //   경로 비활성/플레이어 부재 시 오버레이 측에서 자동 숨김(무동작 호출).
            // [146차 P2] 실내 중 경로 오버레이 비활성(월드 좌표 오염 방지) — null 플레이어 호출 =
            //   오버레이 자동 숨김(경로 '상태'는 유지 — 퇴출 후 월드 복귀 시 즉시 재표시).
            if (indoorNow)
            {
                MinimapRouteOverlay.OnMinimapRefresh(_mapFrame, null, LocalRadius, Diameter - 4f);
            }
            else
            {
                MinimapRouteOverlay.OnMinimapRefresh(_mapFrame,
                    _playerTransform != null ? _playerTransform.position : (Vector3?)null,
                    LocalRadius, Diameter - 4f);
            }
        }

        // =====================================================================
        //  영지/퀘스트 마커 — 원본 DrawMarkerOverlay 실제 데이터 실측
        //  로컬뷰: +x=우, +z=북(위), 플레이어 중앙. radius 밖 마커는 스킵.
        // =====================================================================
        // =====================================================================
        //  [15차 A4] 유닛 블립 — 크롭 수식과 동일 좌표계(북=상, 동=우)
        // =====================================================================
        public void RefreshUnitBlips()
        {
            if (_markerHost == null || _playerTransform == null) return;
            // [146차 P2] 실내 — 절대 좌표(MapToUv) 배치 분기(월드 로컬뷰 상대 산식은 무수정).
            if (IsIndoorMapActive())
            {
                RefreshUnitBlipsIndoor();
                return;
            }
            float side = _mapFrame != null && _mapFrame.contentRect.width > 0f
                ? _mapFrame.contentRect.width
                : Diameter - 4f;
            float half = side * 0.5f;
            Vector3 pp = _playerTransform.position;

            float sideLen = half * 2f;
            int used = 0;
            used = FillBlips(used, half, sideLen, pp,
                UnityEngine.Object.FindObjectsByType<GuardPlaceholder>(FindObjectsSortMode.None),
                AllyBlipStyle);
            used = FillBlips(used, half, sideLen, pp,
                UnityEngine.Object.FindObjectsByType<AnimalAI>(FindObjectsSortMode.None),
                EnemyBlipStyle);

            // 미사용 풀 숨김
            for (int i = used; i < _unitBlipPool.Count; i++)
                _unitBlipPool[i].style.display = DisplayStyle.None;
        }

        private int FillBlips(int used, float half, float sideLen, Vector3 playerPos,
            GuardPlaceholder[] units, BlipStyle blipStyle)
        {
            foreach (var unit in units)
            {
                if (unit == null || !unit.IsAlive || !unit.IsRecruited || used >= MaxUnitBlips) continue;
                Vector3 up = unit.transform.position;
                float dx = up.x - playerPos.x;
                float dz = up.z - playerPos.z;
                if (Mathf.Abs(dx) > LocalRadius || Mathf.Abs(dz) > LocalRadius) continue;
                float px = half + (dx / (2f * LocalRadius)) * sideLen;
                float py = half - (dz / (2f * LocalRadius)) * sideLen;

                VisualElement blip;
                if (used < _unitBlipPool.Count) blip = _unitBlipPool[used];
                else
                {
                    // [272차 A2] 풀 슬롯 신설은 골격만 — 스타일은 사용 시점 BlipStyle 적용(아군/적 공유 풀 계약).
                    blip = new VisualElement { name = "UnitBlip", pickingMode = PickingMode.Ignore };
                    blip.style.position = Position.Absolute;
                    _markerHost.Add(blip);
                    _unitBlipPool.Add(blip);
                }
                // [272차 A2] 원장 블립 스타일(크기/스트로크/색) 사용 시점 재적용 — 풀 슬롯 유형 교차 재사용 대응.
                blip.style.display = DisplayStyle.Flex;
                blip.style.width = blipStyle.Size;
                blip.style.height = blipStyle.Size;
                float blipRadius = blipStyle.Size * 0.5f;
                blip.style.borderTopLeftRadius = blipRadius;
                blip.style.borderTopRightRadius = blipRadius;
                blip.style.borderBottomLeftRadius = blipRadius;
                blip.style.borderBottomRightRadius = blipRadius;
                blip.style.borderTopWidth = blipStyle.StrokeWidth;
                blip.style.borderRightWidth = blipStyle.StrokeWidth;
                blip.style.borderBottomWidth = blipStyle.StrokeWidth;
                blip.style.borderLeftWidth = blipStyle.StrokeWidth;
                blip.style.borderTopColor = new StyleColor(blipStyle.Stroke);
                blip.style.borderRightColor = new StyleColor(blipStyle.Stroke);
                blip.style.borderBottomColor = new StyleColor(blipStyle.Stroke);
                blip.style.borderLeftColor = new StyleColor(blipStyle.Stroke);
                blip.style.left = px - blipStyle.Size * 0.5f;
                blip.style.top = py - blipStyle.Size * 0.5f;
                blip.style.backgroundColor = new StyleColor(blipStyle.Fill);
                used++;
            }
            return used;
        }

        private int FillBlips(int used, float half, float sideLen, Vector3 playerPos,
            AnimalAI[] units, BlipStyle blipStyle)
        {
            foreach (var unit in units)
            {
                if (unit == null || !unit.IsAlive || used >= MaxUnitBlips) continue;
                Vector3 up = unit.transform.position;
                float dx = up.x - playerPos.x;
                float dz = up.z - playerPos.z;
                if (Mathf.Abs(dx) > LocalRadius || Mathf.Abs(dz) > LocalRadius) continue;
                float px = half + (dx / (2f * LocalRadius)) * sideLen;
                float py = half - (dz / (2f * LocalRadius)) * sideLen;

                VisualElement blip;
                if (used < _unitBlipPool.Count) blip = _unitBlipPool[used];
                else
                {
                    // [272차 A2] 풀 슬롯 신설은 골격만 — 스타일은 사용 시점 BlipStyle 적용(아군/적 공유 풀 계약).
                    blip = new VisualElement { name = "UnitBlip", pickingMode = PickingMode.Ignore };
                    blip.style.position = Position.Absolute;
                    _markerHost.Add(blip);
                    _unitBlipPool.Add(blip);
                }
                // [272차 A2] 원장 블립 스타일(크기/스트로크/색) 사용 시점 재적용 — 풀 슬롯 유형 교차 재사용 대응.
                blip.style.display = DisplayStyle.Flex;
                blip.style.width = blipStyle.Size;
                blip.style.height = blipStyle.Size;
                float blipRadius = blipStyle.Size * 0.5f;
                blip.style.borderTopLeftRadius = blipRadius;
                blip.style.borderTopRightRadius = blipRadius;
                blip.style.borderBottomLeftRadius = blipRadius;
                blip.style.borderBottomRightRadius = blipRadius;
                blip.style.borderTopWidth = blipStyle.StrokeWidth;
                blip.style.borderRightWidth = blipStyle.StrokeWidth;
                blip.style.borderBottomWidth = blipStyle.StrokeWidth;
                blip.style.borderLeftWidth = blipStyle.StrokeWidth;
                blip.style.borderTopColor = new StyleColor(blipStyle.Stroke);
                blip.style.borderRightColor = new StyleColor(blipStyle.Stroke);
                blip.style.borderBottomColor = new StyleColor(blipStyle.Stroke);
                blip.style.borderLeftColor = new StyleColor(blipStyle.Stroke);
                blip.style.left = px - blipStyle.Size * 0.5f;
                blip.style.top = py - blipStyle.Size * 0.5f;
                blip.style.backgroundColor = new StyleColor(blipStyle.Fill);
                used++;
            }
            return used;
        }

        // =====================================================================
        //  [146차 P2] 실내 평면도 분기 — RT 캡처 배경 + MapToUv 절대 배치
        //  (월드 경로 UpdateMapCrop/RefreshMarkers/월드 블립 산식 무수정 — 단일소스 계약)
        // =====================================================================

        /// <summary>[146차 P2] 실내 미니맵 모드 판정 단일 소스 — IndoorSceneTransition.IsIndoor(동일 UI
        ///   어셈블리 직접 참조) 또는 테스트씬 경유(Test_21은 UITransitionState.IndoorActive=true만 세팅 —
        ///   IsIndoor=false 실측)는 유효 캡처 존재를 조건으로 실내 판정. Refresh/RefreshUnitBlips 공용.</summary>
        private static bool IsIndoorMapActive()
        {
            return ProjectName.UI.IndoorSceneTransition.IsIndoor
                || (UITransitionState.IndoorActive && IndoorMinimapBaker.HasCapture);
        }

        /// <summary>[146차 P2] 실내 배경+핀 갱신 — 정사각 RT를 지름에 맞춰 중앙 배치(UpdateMapCrop
        ///   플레이어 중심 크롭 산식 우회: 실내는 방 전체가 시야 계약 — 본체는 무변경).
        ///   방향 근거: 캡처 카메라 Euler(90,0,0)로 화면 위=+z(북) — px=u·side, py=(1−v)·side는
        ///   UpdateMapCrop 크롭/MinimapRouteOverlay(py=half−dz·k)의 +z=북=상 규약과 동일 좌표계.</summary>
        private void UpdateIndoorMap()
        {
            var tex = IndoorMinimapBaker.LatestTexture;
            var bounds = IndoorMinimapBaker.LatestBounds;
            if (tex == null)
            {
                // 캡처 소실(리빌드 공백 프레임 등) — 배경 유지, 핀만 숨김(무음 — 크래시 금지 계약)
                _playerMarker.style.display = DisplayStyle.None;
                return;
            }

            // 배경 — 텍스처 교체 시에만 재적용(UTKTextureSafe 캐시 — 매 리프레시 재래핑 방지)
            if (!ReferenceEquals(_indoorBgApplied, tex))
            {
                _mapCanvas.style.backgroundImage = UTKTextureSafe.ToBackground(tex);
                _indoorBgApplied = tex;
            }

            // 지름에 맞춘 중앙 배치 — 정사각 RT(512²) → 원형 프레임에 1:1 수용(월드 크롭 지오메트리 대체)
            float side = _mapFrame != null && _mapFrame.contentRect.width > 0f
                ? _mapFrame.contentRect.width
                : Diameter - 4f;
            _mapCanvas.style.left = 0f;
            _mapCanvas.style.top = 0f;
            _mapCanvas.style.width = side;
            _mapCanvas.style.height = side;

            // 플레이어 핀 — MapToUv 절대 매핑(기존 핀 배치 코드 재사용 — 로컬 UV만 교체)
            if (_playerTransform != null && bounds.size.x > 0f && bounds.size.z > 0f)
            {
                Vector2 uv = IndoorMinimapBaker.MapToUv(_playerTransform.position, bounds);
                _playerMarker.style.display = DisplayStyle.Flex;
                _playerMarker.style.left = uv.x * side - PlayerMarkerSize * 0.5f;
                _playerMarker.style.top = (1f - uv.y) * side - PlayerMarkerH * 0.5f;   // [272차 A2] 핀 20×24 이원화 — y 중심은 핀 높이 기준
            }
            else
            {
                _playerMarker.style.display = DisplayStyle.None;
            }
        }

        /// <summary>[146차 P2] 월드 복귀 원복 — 실내 중 교체한 배경만 복구. 프레임 지오메트리는
        ///   UpdateMapCrop이 매 리프레시 재적용(월드 경로 상태 복원 계약)하므로 여기서 손대지 않는다.</summary>
        private void RestoreWorldMapIfIndoorApplied()
        {
            if (_indoorBgApplied == null) return;
            _indoorBgApplied = null;
            if (_mapTexture != null)
                _mapCanvas.style.backgroundImage = UTKTextureSafe.ToBackground(_mapTexture);
        }

        /// <summary>[146차 P2] 실내 유닛 블립 — MapToUv 절대 매핑(월드 로컬뷰 상대 산식과 분리).
        ///   필터/풀 운용은 기존 FillBlips 계약 동일(IsAlive/IsRecruited, MaxUnitBlips 상한).</summary>
        private void RefreshUnitBlipsIndoor()
        {
            var bounds = IndoorMinimapBaker.LatestBounds;
            if (IndoorMinimapBaker.LatestTexture == null || bounds.size.x <= 0f || bounds.size.z <= 0f)
            {
                for (int i = 0; i < _unitBlipPool.Count; i++)
                    _unitBlipPool[i].style.display = DisplayStyle.None;
                return;
            }
            float side = _mapFrame != null && _mapFrame.contentRect.width > 0f
                ? _mapFrame.contentRect.width
                : Diameter - 4f;
            int used = 0;
            used = FillBlipsIndoor(used, side, bounds,
                UnityEngine.Object.FindObjectsByType<GuardPlaceholder>(FindObjectsSortMode.None),
                AllyBlipStyle);
            used = FillBlipsIndoor(used, side, bounds,
                UnityEngine.Object.FindObjectsByType<AnimalAI>(FindObjectsSortMode.None),
                EnemyBlipStyle);
            for (int i = used; i < _unitBlipPool.Count; i++)
                _unitBlipPool[i].style.display = DisplayStyle.None;
        }

        private int FillBlipsIndoor(int used, float side, Bounds bounds, GuardPlaceholder[] units, BlipStyle blipStyle)
        {
            foreach (var unit in units)
            {
                if (unit == null || !unit.IsAlive || !unit.IsRecruited || used >= MaxUnitBlips) continue;
                used = PlaceIndoorBlip(used, side, bounds, unit.transform.position, blipStyle);
            }
            return used;
        }

        private int FillBlipsIndoor(int used, float side, Bounds bounds, AnimalAI[] units, BlipStyle blipStyle)
        {
            foreach (var unit in units)
            {
                if (unit == null || !unit.IsAlive || used >= MaxUnitBlips) continue;
                used = PlaceIndoorBlip(used, side, bounds, unit.transform.position, blipStyle);
            }
            return used;
        }

        /// <summary>블립 1개 절대 배치 — 풀 슬롯 재사용+재부착(월드 경로 ClearMarkers가 떼어낸 슬롯 복원).</summary>
        private int PlaceIndoorBlip(int used, float side, Bounds bounds, Vector3 worldPos, BlipStyle blipStyle)
        {
            VisualElement blip;
            if (used < _unitBlipPool.Count)
            {
                blip = _unitBlipPool[used];
            }
            else
            {
                // [272차 A2] 풀 슬롯 신설은 골격만 — 스타일은 사용 시점 BlipStyle 적용(아군/적 공유 풀 계약).
                blip = new VisualElement { name = "UnitBlip", pickingMode = PickingMode.Ignore };
                blip.style.position = Position.Absolute;
                _unitBlipPool.Add(blip);
            }
            if (blip.parent == null) _markerHost.Add(blip);   // 풀 슬롯 재부착 — 실내 진입 시 떼어진 슬롯 복원
            Vector2 uv = IndoorMinimapBaker.MapToUv(worldPos, bounds);
            // [272차 A2] 원장 블립 스타일(크기/스트로크/색) 사용 시점 재적용 — 풀 슬롯 유형 교차 재사용 대응.
            blip.style.display = DisplayStyle.Flex;
            blip.style.width = blipStyle.Size;
            blip.style.height = blipStyle.Size;
            float blipRadius = blipStyle.Size * 0.5f;
            blip.style.borderTopLeftRadius = blipRadius;
            blip.style.borderTopRightRadius = blipRadius;
            blip.style.borderBottomLeftRadius = blipRadius;
            blip.style.borderBottomRightRadius = blipRadius;
            blip.style.borderTopWidth = blipStyle.StrokeWidth;
            blip.style.borderRightWidth = blipStyle.StrokeWidth;
            blip.style.borderBottomWidth = blipStyle.StrokeWidth;
            blip.style.borderLeftWidth = blipStyle.StrokeWidth;
            blip.style.borderTopColor = new StyleColor(blipStyle.Stroke);
            blip.style.borderRightColor = new StyleColor(blipStyle.Stroke);
            blip.style.borderBottomColor = new StyleColor(blipStyle.Stroke);
            blip.style.borderLeftColor = new StyleColor(blipStyle.Stroke);
            blip.style.left = uv.x * side - blipStyle.Size * 0.5f;
            blip.style.top = (1f - uv.y) * side - blipStyle.Size * 0.5f;
            blip.style.backgroundColor = new StyleColor(blipStyle.Fill);
            return used + 1;
        }

        /// <summary>[15차 A4] 미니맵 우클릭 → 클릭 지점의 월드 좌표 역산 → 선택 병사 이동 명령.</summary>
        private void OnMapPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 1) return;
            // [146차 P2] 실내 평면도 클릭 — 월드 좌표 역산 산식이 성립하지 않아 명령 무시(월드 좌표 오염 방지).
            if (IsIndoorMapActive()) return;
            if (_playerTransform == null) return;
            var rts = RTSCommandSystem.Instance;
            if (rts == null || rts.SelectedCount == 0) return;   // 선택 없음 → 명령 없음(카메라 점프 미구현)

            float sideLen = _mapFrame != null && _mapFrame.contentRect.width > 0f
                ? _mapFrame.contentRect.width
                : Diameter - 4f;
            Vector2 local = evt.localPosition;
            float dx = ((local.x / sideLen) - 0.5f) * 2f * LocalRadius;
            float dz = -((local.y / sideLen) - 0.5f) * 2f * LocalRadius;
            Vector3 world = new Vector3(_playerTransform.position.x + dx, _playerTransform.position.y, _playerTransform.position.z + dz);
            try { world.y = 1f + TerrainGenerator.GetHeightAt(world.x, world.z, BiomeType.Plains, 42); }
            catch { /* 지형 조회 실패 시 플레이어 y 폴백 */ }
            rts.IssueMoveCommandAtWorld(world);
        }

        private void RefreshMarkers()
        {
            if (_markerHost == null) return;
            ClearMarkers();

            // Keep terrain-dependent markers off: the legacy UVRect uses bottom-origin UVs,
            // while UI Toolkit backgroundImage's vertical mapping is not source-proven here.
            // Local crop is rendered, but dots wait until north/south alignment can be guaranteed.
        }

        private void ClearMarkers()
        {
            for (int i = _markerHost.childCount - 1; i >= 0; i--)
                _markerHost[i].RemoveFromHierarchy();
        }


        // =====================================================================
        //  Updater — UIRoot 부착 + 0.4초 폴링
        // =====================================================================
        private class Updater : MonoBehaviour
        {
            public MinimapUTK map;
            private float _tick = 0.4f;
            private float _blipTick = 0.25f;   // [15차 A4] 유닛 블립 전용 고속 틱

            private void Update()
            {
                var root = UIToolkitBootstrap.UIRoot;
                if (root != null && map != null && map.parent == null)
                    root.Add(map);

                if (map == null) return;
                _tick -= Time.unscaledDeltaTime;
                if (_tick <= 0f)
                {
                    _tick = 0.4f;
                    if (map.parent != null)
                        map.Refresh();
                }
                // [15차 A4] 유닛 블립 고속 틱(0.25s) — 유닛 이동 추종
                _blipTick -= Time.unscaledDeltaTime;
                if (_blipTick <= 0f)
                {
                    _blipTick = 0.25f;
                    if (map.parent != null)
                        map.RefreshUnitBlips();
                }
            }
        }
    }
}