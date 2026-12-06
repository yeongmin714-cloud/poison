using System.Collections.Generic;
using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [TEST27-68차] 병사 헤드 UI — 머리 위 이름 + Lv + HP바 (MonsterHeadUI 패턴, IMGUI OnGUI).
    /// GuardPlaceholder.CurrentHP/MaxHP를 직접 폴링해 병사가 몬스터 공격에 데미지를 받고 죽는 과정이
    /// 눈에 보인다. CreateGuard에서 AddComponent된다.
    /// [257차 P-B] HP바 바로 위 미니 상태이상 행 — CombatantStatusEffectSystem 폴링·동일 어휘·축소 상수.
    /// </summary>
    public class GuardHeadUI : MonoBehaviour
    {
        /// <summary>[UTK 은퇴 게이트] true면 OnGUI 은퇴 — NameplateOverlayUTK가 대행.</summary>
        public static bool s_retired = false;

        // ── [257차 P-B] 미니 상태이상 행 상수 ──
        // 축소 근거: StatusEffectVocabulary.IconSize(44)의 약 1/3 = 14.67 → 반올림 15px(스펙 "15~16px" 하단).
        // HP바 높이 대비 판정: 본 HP바 h=7px — 15px ≈ 2.1배, HP바 위 한 행으로 가시성을 갖는 최소 크기이며
        // 이름 라인(폰트 11·라인 18px)보다 작아 머리 UI 블록 폭붕괴 없음.
        // 간격: 원장 StatusEffectVocabulary.IconGap 6의 1/3 근사(2px) — 축소 배율(1/3)과 정합.
        internal const float MiniIconSize = 15f;
        internal const float MiniGap = 2f;

        private GuardPlaceholder _guard;
        private Camera _cam;
        private static GUIStyle _labelStyle;
        private CombatantStatusEffectSystem _fx; // [257차 P-B] 폴링 데이터 소스 — 미부착(null)이면 미표기
        private bool _miniLogged;                // [257차 P-B] 첫 표시 로그 1회 캐시 — 상태 변화 재로그 금지

        private void Awake()
        {
            _guard = GetComponentInParent<GuardPlaceholder>();
        }

        private void Update()
        {
            if (_cam == null || !_cam.isActiveAndEnabled)
                _cam = Camera.main;
            // [257차 P-B] 시스템 지연 해결 — GetComponent 폴링(병사 루트). InParent는 자기 자신 포함 폴백.
            if (_fx == null)
                _fx = GetComponent<CombatantStatusEffectSystem>() ?? GetComponentInParent<CombatantStatusEffectSystem>();
        }

        private void OnGUI()
        {
            if (s_retired) return; // [UTK 은퇴] NameplateOverlayUTK 대행 — 원본 그리기 중단
            if (ProjectName.Core.UITransitionState.AnyWindowOpen) return; // [U8 은퇴] 창 열림 시 헤드UI 숨김(겹침 방지)
            if (_guard == null || !_guard.IsAlive || _cam == null) return;

            Vector3 worldPos = transform.position + Vector3.up * 2.2f;
            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) return;   // 카메라 뒤

            float x = sp.x;
            float y = Screen.height - sp.y;   // IMGUI는 좌상단 원점
            float w = 74f, h = 7f;

            // [257차 P-B] 미니 상태이상 행 — HP바 바로 위(사용자 지시 "체력바 위"), 활성 이펙트 있을 때만(0건 미표기).
            // 데이터 소스: CombatantStatusEffectSystem 폴링(GetActiveEffects) — 미부착 시 null → 미표기(시스템 호환).
            IReadOnlyList<StatusEffectId> miniEffects = _fx != null ? _fx.GetActiveEffects() : null;
            bool miniActive = miniEffects != null && miniEffects.Count > 0;
            if (miniActive) LogMiniStatusOnce(miniEffects);

            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                };
                _labelStyle.normal.textColor = Color.white;
            }

            // 배경 → HP 채움(비율색: ≥0.6 녹 / ≥0.3 노랑 / 빨강) — MonsterHeadUI와 동일 규약
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(new Rect(x - w / 2f - 1f, y - 1f, w + 2f, h + 2f), Texture2D.whiteTexture);
            float ratio = _guard.MaxHP > 0f ? Mathf.Clamp01(_guard.CurrentHP / _guard.MaxHP) : 0f;
            GUI.color = ratio >= 0.6f ? new Color(0.30f, 0.85f, 0.30f)
                      : ratio >= 0.3f ? new Color(0.95f, 0.80f, 0.20f)
                      : new Color(0.90f, 0.20f, 0.20f);
            GUI.DrawTexture(new Rect(x - w / 2f, y, w * ratio, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // [257차 P-B] 미니 행(HP바 바로 위) — 활성 시 이름 라인을 미니 행 높이만큼 위로 밀어 중첩 방지.
            // 비활성 시 원좌표 유지(레이아웃 무변경).
            if (miniActive)
                DrawMiniStatusRow(x, y - MiniGap - MiniIconSize, miniEffects);

            // 이름 + Lv (HP바 위)
            float nameY = y - 20f - (miniActive ? MiniIconSize + MiniGap : 0f);
            GUI.Label(new Rect(x - 60f, nameY, 120f, 18f),
                $"{_guard.GuardName} Lv.{_guard.Level}", _labelStyle);
        }

        /// <summary>
        /// [257차 P-B] 미니 상태이상 행 — 축소 색상칸(Size=StatusEffectVocabulary.IconSize의 1/3,
        /// Gap=IconGap의 1/3 근사)을 HP바 바로 위 1행으로 그린다. 색은 동일 어휘
        /// StatusEffectVocabulary.EffectColor 정적 참조(단일 소스).
        /// </summary>
        private static void DrawMiniStatusRow(float centerX, float topY, IReadOnlyList<StatusEffectId> ids)
        {
            float total = ids.Count * MiniIconSize + (ids.Count - 1) * MiniGap;
            float px = centerX - total * 0.5f;
            for (int i = 0; i < ids.Count; i++)
            {
                GUI.color = StatusEffectVocabulary.EffectColor(ids[i]);
                GUI.DrawTexture(new Rect(px, topY, MiniIconSize, MiniIconSize), Texture2D.whiteTexture);
                px += MiniIconSize + MiniGap;
            }
            GUI.color = Color.white;
        }

        /// <summary>[257차 P-B] 첫 표시 1회 로그 — 해시 캐시(_miniLogged)로 상태 변화 시 재로그 금지.</summary>
        private void LogMiniStatusOnce(IReadOnlyList<StatusEffectId> ids)
        {
            if (_miniLogged) return;
            _miniLogged = true;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(ids[i]);
            }
            Debug.Log($"[257차][MiniStatus] guard={_guard.GuardName} 표시 id={sb}");
        }
    }
}
