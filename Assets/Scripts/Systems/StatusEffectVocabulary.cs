// ============================================================================
// [257차 P-A] 상태이상 시각 어휘 단일 소스 (2026-12-04 257차 라운드 — docs/257_ROUND_SPEC.md Task A-1)
//  · 근거 주석: [63-B] 원장 = StatusEffectBarUTK.EffectColor(:185~205, 14종 hex) — 아이콘 색 어휘.
//    257차에서 병사/몬스터 미니 인디케이터(Task B — GuardHeadUI/MonsterHeadUI 소유)와 플레이어 바가
//    동일 색을 소비하도록 Systems로 이관(단일 소스화) — UI→Systems 참조 허용 계약.
//  · 런타임 상태 없음 — 순수 어휘(색/시각 상수)만 제공.
//  · StatusEffectBarUTK.EffectColor는 본 파일로 위임(시그니처 유지 — 위임 1점 외 변경 없음).
// ============================================================================

using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [257차 P-A] 상태이상 시각 어휘 — 색 14종 + 아이콘 시각 상수의 유일한 진실원.
    /// </summary>
    public static class StatusEffectVocabulary
    {
        // ── 아이콘 시각 상수 — [315:50] 원장(StatusEffectBarUTK 배치 진실치) 이관 ──

        /// <summary>아이콘 한 변(px) — [315:50] 이펙트 원형 44×44. 근거: StatusEffectBarUTK.IconSize 44 원장
        /// (HP/스태미너 게이지 137.6보다 작은 동일 계열 원형 — [63-B] 실측).</summary>
        public const float IconSize = 44f;

        /// <summary>아이콘 간 여백(px) — 사용자 계약 "여백 6px 고정 가로 배열"(1개든 여러 개든 일정 간격).
        /// 근거: StatusEffectBarUTK.IconGap 6 원장([63-B] 사용자 계약).</summary>
        public const float IconGap = 6f;

        /// <summary>상태별 아크/스트로크 색 — [315:50] 4종(출혈·중독·둔화·탈진)은 Figma 진실치 스트로크색,
        /// 나머지 10종은 기존 시맨틱 규약(계획서 §3 매핑) 유지(근거 우선). [63-B] 원장 switch 이관(수치 무변경).</summary>
        public static Color EffectColor(StatusEffectId id)
        {
            switch (id)
            {
                case StatusEffectId.Bleeding: return Hex(0xF85149);   // [315:53] 출혈
                case StatusEffectId.Poisoning: return Hex(0x3FB950);  // [315:54] 중독
                case StatusEffectId.Slowness: return Hex(0x58A6FF);   // [315:55] 둔화
                case StatusEffectId.Exhaustion: return Hex(0xD29922); // [315:56] 탈진
                case StatusEffectId.Fracture: return new Color(0.725f, 0.361f, 0.314f); // #B95C50
                case StatusEffectId.Daze: return new Color(0.557f, 0.604f, 0.651f); // #8E9AA6
                case StatusEffectId.Hunger: return new Color(0.902f, 0.494f, 0.133f); // #E67E22
                case StatusEffectId.Burn: return new Color(0.906f, 0.298f, 0.235f); // #E74C3C
                case StatusEffectId.Hypothermia: return new Color(0.365f, 0.678f, 0.886f); // #5DADE2
                case StatusEffectId.Terror: return new Color(0.608f, 0.349f, 0.714f); // #9B59B6
                case StatusEffectId.Infection: return new Color(0.420f, 0.557f, 0.137f); // #6B8E23
                case StatusEffectId.Weaken: return new Color(0.831f, 0.675f, 0.051f); // #D4AC0D
                case StatusEffectId.Drunkenness: return new Color(0.945f, 0.769f, 0.059f); // #F1C40F
                case StatusEffectId.BrittleDefense: return new Color(0.584f, 0.647f, 0.647f); // #95A5A6
                default: return Color.white;
            }
        }

        // [315:50] 토큰 리터럴 — 원장(StatusEffectBarUTK.Hex 선례) 이관: 8bit 정밀 매칭.
        internal static Color Hex(int rgb) => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);
    }
}
