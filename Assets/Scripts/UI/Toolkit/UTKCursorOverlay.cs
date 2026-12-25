using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// P22-2 — UTK 화면 커서 오버레이.
    /// 3D 월드 앵커 방식(카메라 앞 3D 아이콘)은 카메라 각도/거리에 따라 안 보이거나 어긋나는
    /// 근본 결함이 있어 폐기하고, UIRoot 직속 아이콘이 마우스 패널 좌표를 추적하는
    /// **화면 스페이스 커서**로 재설계 — 항상 정확히 마우스 위치에 보인다.
    ///
    /// F-UI 전환 (2026-09-23) → [621차 v2 원작 재제작]: 3dicons 기반 9종을 **Figma 원작 플랫 벡터 10종**으로 전면 교체
    ///   (저작권 우려 해소 — 3dicons 파생 재배열 폐기). primary(↑화살=기본) / mine(곡괭이=채굴) / wood(도끼=벌목 —
    ///   cursor_mine 재사용 폐기, 전용 분리 [621차]) / gather(잎+열매=채집) / interact(말풍선=상호작용)
    ///   / shop(동전+지폐=상점) / attack(과녁+화살=공격) / cook(불꽃=요리) / monster(돋보기=정보) / door(열쇠=문).
    ///   HoverTargetClassifier가 몬스터 vs 적병사 vs NPC를 구분(UTKCursorOverlay가
    ///   Ctrl 상태와 조합해 최종 아이콘 결정). 아이콘 = Figma export 베이크 PNG(프리미티브 금지 규약).
    /// 종류는 HoverTargetClassifier 판정(250ms 폴링 — 매 프레임 레이캐스트 부하 회피).
    /// OS 커서는 CursorVisibilityController가 계속 숨김. PointerOverUI에서는 아이콘 반투명.
    /// </summary>
    public class UTKCursorOverlay : VisualElement
    {
        private static UTKCursorOverlay _instance;

        private const float Size = 32f;   // [621차] 44→32 — "커서가 너무 크다" 축소(원작 플랫 벡터 v2 교체 세트)
        private readonly VisualElement _icon;
        private readonly Texture2D _primary, _mine, _gather, _interact, _shop, _attack, _cook, _monster, _door, _wood;
        private HoverTargetClassifier.TargetKind _lastKind = HoverTargetClassifier.TargetKind.None;
        private int _lastSelectionCount = -1;
        private bool _lastCtrlHeld;

        // [168-P2] 활 조준 정합 — 리티클(BowAimReticleUTK)이 단일 소스로 위임한 구간 홀드.
        //   리티클 표시/릴리즈 핀 동안 커서 자체 16ms 추적 쓰기를 억제해 두 경로의 차이가 노출되지 않게 함.
        private static bool _alignHoldActive;
        private static float _alignHoldUntil;

        public static UTKCursorOverlay Ensure()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null) return null;
            if (_instance != null && _instance.panel != null) return _instance;
            if (_instance != null) _instance.RemoveFromHierarchy();
            _instance = new UTKCursorOverlay();
            root.Add(_instance);
            Debug.Log("[UTKCursorOverlay][621차 v2] 화면 커서 오버레이 부착 — OS 커서 대체 (Figma 원작 플랫 벡터 10종)");
            return _instance;
        }

        private UTKCursorOverlay()
        {
            name = "UTKCursorOverlay";
            pickingMode = PickingMode.Ignore;           // 클릭은 실제 마우스로 — 오버레이는 시각 전용
            style.position = Position.Absolute;
            style.width = Size;
            style.height = Size;
            style.left = 0f;
            style.top = 0f;

            _icon = new VisualElement();
            _icon.pickingMode = PickingMode.Ignore;     // [P23] 기본값 Position은 픽커블 — 44px 아이콘이 모든 포인터 이벤트(클릭/드래그)를 흡수하는 버그. 루트와 동일하게 시각 전용 유지
            _icon.style.width = Size;
            _icon.style.height = Size;
            _icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            _icon.style.opacity = 0.92f;
            Add(_icon);

            _primary  = Resources.Load<Texture2D>("UI/cursor_primary");
            _mine     = Resources.Load<Texture2D>("UI/cursor_mine");
            _gather   = Resources.Load<Texture2D>("UI/cursor_gather");
            _interact = Resources.Load<Texture2D>("UI/cursor_interact");
            _shop     = Resources.Load<Texture2D>("UI/cursor_shop");
            _attack   = Resources.Load<Texture2D>("UI/cursor_attack");
            _cook     = Resources.Load<Texture2D>("UI/cursor_cook");
            _monster  = Resources.Load<Texture2D>("UI/cursor_monster");
            _door     = Resources.Load<Texture2D>("UI/cursor_door");
            // [2026-10-11 벌목 도끼 커서 수리 → [621차 전용 분리] HoverTargetClassifier의 Wood 판정(22차)이 오버레이에
            //   배선돼 있지 않았다 — 22차가 도끼 커서를 폐기된 ContextCursorSystem.BuildAxe에 붙여
            //   P22-2 대체(UTKCursorOverlay) 후 커서가 아예 안 나왔던 것이 근본 원인(테스트 15 실측).
            //   구: 도끼 계열 에셋 = 채굴 매핑 커서(cursor_mine) 재사용 → 신규: Figma 원작 전용 도끼 커서(cursor_wood).
            _wood     = Resources.Load<Texture2D>("UI/cursor_wood");

            SetIcon(_primary);

            // [P22-2] 마우스 추적 — 16ms 스케줄(매 프레임)
            schedule.Execute(UpdatePosition).Every(16);
            // [P22-2] 컨텍스트 아이콘 판정 — 250ms 폴링(매 프레임 레이캐스트 부하 회피)
            schedule.Execute(UpdateKind).Every(250);
        }

        private void UpdatePosition()
        {
            var root = UIToolkitBootstrap.UIRoot;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (root == null || mouse == null) return;

            // UTKDragDrop.GetPanelPointerPos와 동일 수식 — 패널 스케일 무관 정확 좌표
            var screen = mouse.position.ReadValue();
            float scale = root.worldBound.width / (float)Screen.width;
            if (scale <= 0f) scale = 1f;

            // [168-P2] 활 조준 정합 — 리티클(단일 소스: ScreenToPanel+WorldToLocal)이 AlignCenterToScreenPoint로
            //   위치를 위임한 홀드 구간에서는 수동 스케일 수식 쓰기를 생략(경로 이중화 어긋남 방지).
            if (_alignHoldActive && Time.unscaledTime < _alignHoldUntil) return;
            _alignHoldActive = false;

            float px = screen.x * scale;
            float py = root.worldBound.height - screen.y * scale;

            style.left = px - Size * 0.5f;   // 아이콘 중심 = 마우스 포인터
            style.top = py - Size * 0.5f;
            BringToFront();

            // [P25-B] 기본 숨김 게이트 — 16ms(빠른 응답)로 갱신. Ctrl 홀드(컨텍스트 아이콘)
            //   또는 UI 호버(화살표 반투명)에서만 표시. 활 드로 중엔 리티클이 대체하므로 숨김.
            UpdateVisibility();
        }

        /// <summary>[168-P2] 활 조준 정합 — BowAimReticleUTK.PositionAtScreenPoint가 산출한 루트로컬
        ///   조준점을 커서 오버레이 중심에도 적용해 두 요소가 같은 픽셀에 겹치게 한다. 리티클 경로
        ///   (RuntimePanelUtils.ScreenToPanel + root.WorldToLocal)가 단일 소스; 커서의 수동 스케일 수식
        ///   (worldBound.width/Screen.width + 수동 Y플립)은 루트 오프셋/비균등 스케일에서 드리프트하므로
        ///   드로/릴리즈 핀 구간엔 리티클 값을 그대로 쓴다. UI.Toolkit 내부 호출이라 직접 호출 가능
        ///   (Systems→UI 역전 없음). 홀드는 드로 16ms 틱마다 갱신 + 릴리즈 핀 1회 → 페이드 400ms 커버.</summary>
        public static void AlignCenterToScreenPoint(Vector2 rootPoint)
        {
            if (_instance == null || _instance.panel == null) return;
            _alignHoldActive = true;
            _alignHoldUntil = Time.unscaledTime + 0.5f;   // [168-P2] 드로 틱 갱신 + 릴리즈 페이드(400ms) 커버
            _instance.style.left = rootPoint.x - Size * 0.5f;   // 아이콘 중심 = 리티클 중심(동일 픽셀)
            _instance.style.top = rootPoint.y - Size * 0.5f;
            _instance.BringToFront();
        }

        /// <summary>[P25-B → 2026-10-11 수리] 표시 조건: ①Ctrl 홀드 or ②UI 호버 or ③상호작용 대상 호버
        ///  or ④활 드로(리티클 대체). 기존엔 Ctrl 홀드 중 아니면 아이콘이 아예 숨겨져 "대상을 봐도
        ///  커서 변화가 없다"는 보고(도끼 커서 안 됨)의 원인이 됐다 — 대상 위에선 Ctrl 없이도 표시.
        ///  기본 화살표(Terrain/None)는 기존대로 숨김 유지.</summary>
        private void UpdateVisibility()
        {
            bool drawing = ProjectName.Systems.BowAimState.Drawing;
            if (drawing)
            {
                if (_icon.style.display != DisplayStyle.None) _icon.style.display = DisplayStyle.None;
                return;
            }
            bool ctrlHeld = IsCtrlHeld();
            bool overUI = ProjectName.Core.UITransitionState.PointerOverUI;
            bool interactiveHover = IsInteractiveKind(_lastKind);
            bool show = ctrlHeld || overUI || interactiveHover;
            _icon.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _icon.style.opacity = overUI ? 0.45f : 0.92f;
        }

        /// <summary>상호작용 가능 대상(컨텍스트 아이콘을 Ctrl 없이 표시할 종류).</summary>
        private static bool IsInteractiveKind(HoverTargetClassifier.TargetKind kind)
        {
            switch (kind)
            {
                case HoverTargetClassifier.TargetKind.Mine:
                case HoverTargetClassifier.TargetKind.Wood:
                case HoverTargetClassifier.TargetKind.Gather:
                case HoverTargetClassifier.TargetKind.Door:
                case HoverTargetClassifier.TargetKind.Cook:
                case HoverTargetClassifier.TargetKind.Shop:
                case HoverTargetClassifier.TargetKind.Monster:
                case HoverTargetClassifier.TargetKind.EnemyGuard:
                case HoverTargetClassifier.TargetKind.NPC:
                case HoverTargetClassifier.TargetKind.TrainingHall:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Ctrl 홀드 여부 — [F-UI] UpdateKind/UpdateVisibility 공용.</summary>
        private static bool IsCtrlHeld()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null
                && (kb.ctrlKey.isPressed
                    || kb.leftCtrlKey.isPressed
                    || kb.rightCtrlKey.isPressed);
        }

        private void UpdateKind()
        {
            // [2026-10-11 수리] 숨김 상태에서도 분석 유지 — "대상 호버 시 Ctrl 없이 표시"가
            //   표시 판정(_lastKind)에 의존하므로 숨김 중 분류 생략 시 닭-달걀 순환으로 영구 숨김이 됐었다.
            //   250ms 폴링 유지(비용 동일 — 레이캐스트 1회).
            if (ProjectName.Systems.BowAimState.Drawing) return;

            bool overUI = ProjectName.Core.UITransitionState.PointerOverUI;
            if (overUI)
            {
                if (_lastKind != HoverTargetClassifier.TargetKind.None)
                {
                    SetIcon(_primary);
                    _lastKind = HoverTargetClassifier.TargetKind.None;
                }
                _lastSelectionCount = -1;
                _lastCtrlHeld = false;
                return;
            }

            var kind = HoverTargetClassifier.ClassifyAt(
                UnityEngine.InputSystem.Mouse.current != null
                    ? UnityEngine.InputSystem.Mouse.current.position.ReadValue()
                    : Vector2.zero);
            int selectionCount = GuardSelectionManager.Instance != null
                ? GuardSelectionManager.Instance.SelectedCount
                : 0;
            bool ctrl = IsCtrlHeld();

            // Icon depends on target, guard selection, and Ctrl state. Refresh when any changes,
            // even if the pointer remains over the same target.
            if (kind == _lastKind
                && selectionCount == _lastSelectionCount
                && ctrl == _lastCtrlHeld) return;
            _lastKind = kind;
            _lastSelectionCount = selectionCount;
            _lastCtrlHeld = ctrl;
            switch (kind)
            {
                case HoverTargetClassifier.TargetKind.Mine:     SetIcon(_mine); break;
                case HoverTargetClassifier.TargetKind.Wood:     SetIcon(_wood); break;
                case HoverTargetClassifier.TargetKind.Gather:   SetIcon(_gather); break;
                // 선택 병사가 있으면 몬스터는 강제 공격 아이콘이 Ctrl보다 우선.
                case HoverTargetClassifier.TargetKind.Monster:  SetIcon(selectionCount > 0 ? _attack : (ctrl ? _monster : _attack)); break;
                // 적 병사: 기본 공격(과녁) / Ctrl 홀드 시 상호작용(말풍선)
                case HoverTargetClassifier.TargetKind.EnemyGuard: SetIcon(ctrl ? _interact : _attack); break;
                case HoverTargetClassifier.TargetKind.Ally:     SetIcon(_interact); break;
                case HoverTargetClassifier.TargetKind.NPC:      SetIcon(_interact); break;
                case HoverTargetClassifier.TargetKind.Door:     SetIcon(_door); break;
                case HoverTargetClassifier.TargetKind.Cook:     SetIcon(_cook); break;
                case HoverTargetClassifier.TargetKind.TrainingHall: SetIcon(_interact); break;   // [125차] 훈련소 — interact 아이콘 재사용
                case HoverTargetClassifier.TargetKind.Shop:     SetIcon(_shop); break;
                // 폴백 적 태그(보스 등) → 공격
                case HoverTargetClassifier.TargetKind.Enemy:    SetIcon(_attack); break;
                case HoverTargetClassifier.TargetKind.Farm:     SetIcon(_primary); break;
                default: SetIcon(_primary); break;
            }
        }

        private void SetIcon(Texture2D tex)
        {
            _icon.style.backgroundImage = UTKTextureSafe.ToBackground(tex);
            _icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
        }
    }
}