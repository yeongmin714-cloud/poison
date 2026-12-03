using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [315:64] P25-C1 — 활 조준 리티클 (BotW 스타일 화면 스페이스 오버레이).
    /// 좌클릭 드로 중 마우스 위치에 표시: 중앙 점 + 4 꺾쇠 브래킷 + 파워 링 + 잔여 화살 개수.
    /// 드로 파워 0→1에 따라 브래킷이 중앙으로 수렴. 릴리즈(발사) 후 0.4s 페이드아웃(유지감).
    /// 상태는 Systems.BowAimState 폴링(16ms) — UI→Systems 단방향 의존(계층 규칙).
    /// 시각 요소 = 베이크 PNG(점/꺾쇠) + UTKCircularGauge(파워 링) — 프리미티브/IMGUI 라인 금지(P22-6).
    /// </summary>
    public class BowAimReticleUTK : VisualElement
    {
        private static BowAimReticleUTK _instance;

        // [315:64 / 251차] HUD 앵커 예외 — 등배수 디자인공간(ApplyDesignSpace) 미적용 요소.
        // 모달 창이 아닌 화면 좌표 마우스 추적 오버레이라 scale 환산 없이 원좌표 유지
        // (StatusEffectBarUTK [315:50] 선례 — Figma 315:64 "활 조준 리티클" 200×200 진실치 직결).
        private const float RootSize = 200f;
        private const float CenterX = RootSize * 0.5f;      // 100
        private const float CenterY = RootSize * 0.5f;
        private const float BaseOffset = 66f;               // [315:67~70] 브래킷 반경(파워 0) — 0.55 수렴 계수(동작 무손상 유지)
        private const float FadeMs = 400f;                  // 릴리즈 후 페이드아웃

        private readonly VisualElement _dot;
        private readonly VisualElement _bracketTL, _bracketTR, _bracketBL, _bracketBR;
        private readonly UTKCircularGauge _ring;
        private readonly Label _countLabel;
        private readonly Label _emptyLabel;

        private bool _visible;          // 현재 리티클 표시 중 여부
        private float _fadeStart = -1f; // 페이드아웃 시작(ms) — -1 = 페이드 아님

        public static BowAimReticleUTK Ensure()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null) return null;
            if (_instance != null && _instance.panel != null) return _instance;
            if (_instance != null) _instance.RemoveFromHierarchy();
            _instance = new BowAimReticleUTK();
            root.Add(_instance);
            Debug.Log("[BowAimReticleUTK][P25-C1] 조준 리티클 오버레이 부착");
            return _instance;
        }

        private BowAimReticleUTK()
        {
            name = "BowAimReticleUTK";
            pickingMode = PickingMode.Ignore;   // 클릭은 실제 입력으로 — 시각 전용
            style.position = Position.Absolute;
            style.width = RootSize;
            style.height = RootSize;
            style.left = 0f;
            style.top = 0f;
            style.display = DisplayStyle.None;  // 기본 숨김

            var dotTex = Resources.Load<Texture2D>("UI/ReticleDot");
            var brTL = Resources.Load<Texture2D>("UI/ReticleBracketTL");
            var brTR = Resources.Load<Texture2D>("UI/ReticleBracketTR");
            var brBL = Resources.Load<Texture2D>("UI/ReticleBracketBL");
            var brBR = Resources.Load<Texture2D>("UI/ReticleBracketBR");

            // 중앙 점
            _dot = makeIcon(dotTex, 20f);   // [테스트47]+[315:66] CenterDot 20×20 @(90,90) — 게임색은 베이크 PNG 소유(#F0F6FC 진실치 Δ 기록)
            _dot.style.left = CenterX - 10f;
            _dot.style.top = CenterY - 10f;
            Add(_dot);

            // 파워 링(UTKCircularGauge — 시계방향 fill)
            _ring = new UTKCircularGauge();
            _ring.pickingMode = PickingMode.Ignore;
            _ring.style.position = Position.Absolute;
            _ring.style.width = 56f;   // [테스트47]+[315:65] PowerRing 56×56 @(72,72) — 스트로크 #58A6FF = UTKTheme.Accent
            _ring.style.height = 56f;
            _ring.style.left = CenterX - 28f;
            _ring.style.top = CenterY - 28f;
            _ring.FillColor = new Color(UTKTheme.Accent.r, UTKTheme.Accent.g, UTKTheme.Accent.b, 0.92f);
            Add(_ring);

            // 꺾쇠 브래킷 4개
            _bracketTL = makeIcon(brTL, 64f);
            _bracketTR = makeIcon(brTR, 64f);
            _bracketBL = makeIcon(brBL, 64f);
            _bracketBR = makeIcon(brBR, 64f);
            Add(_bracketTL); Add(_bracketTR); Add(_bracketBL); Add(_bracketBR);

            // 잔여 화살 개수 라벨 — 리티클 우상단
            _countLabel = new Label();
            _countLabel.pickingMode = PickingMode.Ignore;
            _countLabel.style.position = Position.Absolute;
            _countLabel.style.left = CenterX + 46f;
            _countLabel.style.top = CenterY - 82f;
            _countLabel.style.fontSize = 16f;   // [315:71] ArrowCount 16/700(구 14.4 — Figma 토큰 수리)
            _countLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _countLabel.style.color = new StyleColor(UTKTheme.TextMain);
            _countLabel.style.backgroundColor = new StyleColor(UTKTheme.PanelSub);
            _countLabel.style.borderTopLeftRadius = UTKTheme.RadiusBadge;
            _countLabel.style.borderTopRightRadius = UTKTheme.RadiusBadge;
            _countLabel.style.borderBottomLeftRadius = UTKTheme.RadiusBadge;
            _countLabel.style.borderBottomRightRadius = UTKTheme.RadiusBadge;
            _countLabel.style.paddingLeft = 7f;
            _countLabel.style.paddingRight = 7f;
            _countLabel.style.paddingTop = 3f;
            _countLabel.style.paddingBottom = 3f;
            _countLabel.style.borderTopWidth = 1f;
            _countLabel.style.borderBottomWidth = 1f;
            _countLabel.style.borderLeftWidth = 1f;
            _countLabel.style.borderRightWidth = 1f;
            _countLabel.style.borderTopColor = new StyleColor(UTKTheme.Stroke);
            _countLabel.style.borderBottomColor = new StyleColor(UTKTheme.Stroke);
            _countLabel.style.borderLeftWidth = 2f;
            _countLabel.style.borderLeftColor = new StyleColor(UTKTheme.Accent);
            _countLabel.style.borderRightColor = new StyleColor(UTKTheme.Stroke);
            _countLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _countLabel.text = "×0";
            Add(_countLabel);

            // Empty-ammunition state is separate from the numeric badge so zero is unambiguous.
            _emptyLabel = new Label("NO ARROWS");
            _emptyLabel.name = "BowAimEmptyState";
            _emptyLabel.pickingMode = PickingMode.Ignore;
            _emptyLabel.style.position = Position.Absolute;
            _emptyLabel.style.left = CenterX - 40f;
            _emptyLabel.style.top = CenterY + 48f;
            _emptyLabel.style.fontSize = 12f;
            _emptyLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _emptyLabel.style.color = new StyleColor(UTKTheme.Danger);
            _emptyLabel.style.backgroundColor = new StyleColor(UTKTheme.PanelSub);
            _emptyLabel.style.borderTopLeftRadius = UTKTheme.RadiusBadge;
            _emptyLabel.style.borderTopRightRadius = UTKTheme.RadiusBadge;
            _emptyLabel.style.borderBottomLeftRadius = UTKTheme.RadiusBadge;
            _emptyLabel.style.borderBottomRightRadius = UTKTheme.RadiusBadge;
            _emptyLabel.style.borderTopWidth = 1f;
            _emptyLabel.style.borderBottomWidth = 1f;
            _emptyLabel.style.borderLeftWidth = 1f;
            _emptyLabel.style.borderRightWidth = 1f;
            _emptyLabel.style.borderTopColor = new StyleColor(UTKTheme.Danger);
            _emptyLabel.style.borderBottomColor = new StyleColor(UTKTheme.Stroke);
            _emptyLabel.style.borderLeftColor = new StyleColor(UTKTheme.Stroke);
            _emptyLabel.style.borderRightColor = new StyleColor(UTKTheme.Stroke);
            _emptyLabel.style.paddingLeft = 8f;
            _emptyLabel.style.paddingRight = 8f;
            _emptyLabel.style.paddingTop = 4f;
            _emptyLabel.style.paddingBottom = 4f;
            _emptyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _emptyLabel.style.display = DisplayStyle.None;
            Add(_emptyLabel);

            UpdateBrackets(0f);
            schedule.Execute(UpdateTick).Every(16);
        }

        private void UpdateTick()
        {
            // ① 릴리즈 이벤트 소비 + 페이드아웃 시작
            if (BowAimState.ReleasePending && _visible)
            {
                bool fired = BowAimState.ReleaseFired;
                if (fired)
                {
                    // Pin the fade at the same release-frame pixel used by the solver before
                    // consuming the one-shot event; later 16ms display samples cannot move it.
                    if (BowAimState.TryGetReleaseAimScreenPoint(out Vector2 releasePoint))
                        UpdateReleasePosition();
                    _fadeStart = Time.time * 1000f;   // 발사 후 0.4s 유지감
                }
                else
                {
                    HideNow();                              // 탭 캔슬 — 즉시 숨김
                }
                BowAimState.ResetRelease();
            }

            // ② 페이드아웃 진행
            if (_fadeStart >= 0f)
            {
                float elapsed = Time.time * 1000f - _fadeStart;
                if (elapsed >= FadeMs) HideNow();
                else style.opacity = 1f - elapsed / FadeMs;

                // A quick new draw may begin before the prior shot's visual fade ends.
                // Keep its raw aim sample fresh even while preserving the existing fade.
                if (BowAimState.Drawing)
                    UpdatePosition();
                return;
            }

            // ③ 드로 상태 반영
            bool drawing = BowAimState.Drawing;
            if (drawing && !_visible)
            {
                _visible = true;
                style.display = DisplayStyle.Flex;
                style.opacity = 1f;
            }
            if (!drawing || !_visible) return;

            UpdatePosition();
            _ring.Fraction = BowAimState.Power;
            _ring.CommitIfDirty();
            UpdateBrackets(BowAimState.Power);
            int count = ArrowManager.Instance != null ? ArrowManager.Instance.GetTotalArrowCount() : 0;
            _emptyLabel.style.display = count <= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _countLabel.style.display = count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (count <= 0) return;

            // [F 고품질] 지금 발사될 화살 종류 표기 — 마법/강화/일반 + 개수. 색상도 티어별.
            var type = ArrowManager.Instance.GetNextArrowType();
            _countLabel.text = "×" + count;
            _countLabel.style.color = new StyleColor(UTKTheme.TextMain);
            _countLabel.style.borderLeftColor = new StyleColor(UTKTheme.Stroke);
            switch (type)
            {
                case ProjectName.Core.ArrowData.ArrowType.Magic:
                    _countLabel.text = "◆×" + count;
                    _countLabel.style.color = new StyleColor(UTKTheme.Gold);
                    _countLabel.style.borderLeftColor = new StyleColor(UTKTheme.Gold);
                    break;
                case ProjectName.Core.ArrowData.ArrowType.Reinforced:
                    _countLabel.text = "●×" + count;
                    _countLabel.style.color = new StyleColor(UTKTheme.Accent);
                    _countLabel.style.borderLeftColor = new StyleColor(UTKTheme.Accent);
                    break;
            }
        }

        private void HideNow()
        {
            _visible = false;
            _fadeStart = -1f;
            style.display = DisplayStyle.None;
        }

        private void UpdatePosition()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null || root.panel == null) return;
            // Ordinary draw ticks publish the displayed reticle sample. Once release is
            // pending, keep the reticle pinned to the immutable release pixel instead.
            var screen = ArrowManager.GetAimScreenPoint();
            if (BowAimState.ReleasePending
                && BowAimState.TryGetReleaseAimScreenPoint(out Vector2 releasePoint))
                screen = releasePoint;
            else
                BowAimState.SetAimScreenPoint(screen);
            PositionAtScreenPoint(root, screen);
        }

        private void UpdateReleasePosition()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null || root.panel == null
                || !BowAimState.TryGetReleaseAimScreenPoint(out Vector2 releasePoint)) return;
            PositionAtScreenPoint(root, releasePoint);
        }

        private void PositionAtScreenPoint(VisualElement root, Vector2 screen)
        {
            if (root == null || root.panel == null) return;
            // [176차] 조준 3자 정합 수리 — 기존 ScreenToPanel(마우스 바텀-레프트 원점을 그대로 투입)은
            // 패널(탑-레프트) 좌표로의 Y 플립이 빠져 수직 미러가 됐고, 드로 중 오버레이 강제 정렬
            // (AlignCenterToScreenPoint)까지 겹쳐 "조준선=커서≠실제 커서 레이"가 됐다(사용자 리포트:
            // 조준선·커서 불일치 + 화살 한방향). UTKCursorOverlay·UTKDragDrop.GetPanelPointerPos와 동일한
            // Play 검증 수식(스케일+Y 플립)으로 단일화한다. 릴리즈 픽셀→ScreenPointToRay(바텀-레프트 원점)
            // 솔버 경로는 무수정 — 수리 후 화살=커서=조준선 3자 일치.
            float scale = root.worldBound.width / (float)Screen.width;
            if (scale <= 0f) scale = 1f;
            var rootPoint = new Vector2(screen.x * scale, root.worldBound.height - screen.y * scale);
            style.left = rootPoint.x - RootSize * 0.5f;   // 리티클 중심 = 마우스(조준점)
            style.top = rootPoint.y - RootSize * 0.5f;
            // [168-P2] 활 조준 정합 — 같은 루트로컬 조준점을 커서 오버레이에도 위임(두 요소가 같은 픽셀에 겹침).
            UTKCursorOverlay.AlignCenterToScreenPoint(rootPoint);
            BringToFront();
        }

        /// <summary>파워 0→1: 브래킷이 중앙으로 55% 수렴.</summary>
        private void UpdateBrackets(float power)
        {
            float o = BaseOffset * (1f - power * 0.55f);
            _bracketTL.style.left = CenterX - o;            _bracketTL.style.top = CenterY - o;
            _bracketTR.style.left = CenterX + o - 64f;      _bracketTR.style.top = CenterY - o;
            _bracketBL.style.left = CenterX - o;            _bracketBL.style.top = CenterY + o - 64f;
            _bracketBR.style.left = CenterX + o - 64f;      _bracketBR.style.top = CenterY + o - 64f;
        }

        private VisualElement makeIcon(Texture2D tex, float size)
        {
            var el = new VisualElement();
            el.pickingMode = PickingMode.Ignore;   // [P23 규약] 오버레이 자식은 픽커블 금지
            el.style.position = Position.Absolute;
            el.style.width = size;
            el.style.height = size;
            if (tex != null)
            {
                el.style.backgroundImage = UTKTextureSafe.ToBackground(tex);
                el.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            }
            return el;
        }
    }
}