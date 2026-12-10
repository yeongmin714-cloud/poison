// [270차 Phase C] 아이템 설명창 서술형 전환 헬퍼 — 분리형 StatsGrid(회복량/지속 시간/부가 효과 행) 폐지에 따라
// 설명 문장 1건에서 효과 키워드만 강조색 리치텍스트로 감싼다(3창 공용 순수 함수 — 렌더/데이터 결합 없음).
// 강조색 #58A6FF = UTKTheme.Accent 동일치(기존 액센트 단일소스 계약 — 헬퍼가 상수 보유, 호출부 스타일 결합 없음).
using System.Text;
using UnityEngine;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [270차 Phase C] 설명 텍스트 효과 키워드 하이라이터 — 순수 함수 단일소스(요리/물약/장비 3창 공용).
    /// 사용자 지시: 항목 분리 설명이 아니라 아이템 전체 서술 설명 1건 + 효과 구절만 다른 색으로 표시.
    /// </summary>
    public static class CraftDescriptionHighlighter
    {
        /// <summary>[270차 Phase C] 효과 강조 키워드 사전 — ItemCategory·상태이상 어휘 정합(스태미너/스태는 최장 일치 우선).</summary>
        public static readonly string[] EffectKeywords =
        {
            "포만감", "친밀도", "회복", "체력", "중독", "화상", "공격력", "방어력", "이동속도",
            "스태미너", "스태", "허기", "은신", "지속 시간", "즉시", "저항", "해독", "에너지", "집중",
        };

        /// <summary>[270차 Phase C] 효과 강조색 — #58A6FF(UTKTheme.Accent 동일치).</summary>
        public static readonly Color EffectHighlight = new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 1f);

        /// <summary>[270차 Phase C] 강조색 hex 문자열 — 리치텍스트 color 태그 결합용.</summary>
        public const string EffectHighlightHex = "#58A6FF";

        private const string ColorOpen = "<color=" + EffectHighlightHex + ">";   // <color=#58A6FF>
        private const string ColorClose = "</color>";

        /// <summary>[270차 Phase C] 서술형 설명 → 효과 키워드 강조 리치텍스트.
        /// 최장 일치 우선(스태미너 우선, 스태 분할 방지) · 원문에 이미 존재하는 '<...>' 태그 내부는 재처리 금지(중복 치환 방지) ·
        /// null/빈 입력 → 빈 문자열. 외부 상태 변경 없음(사전은 길이순 사본 정렬).</summary>
        public static string BuildHighlighted(string description)
        {
            if (string.IsNullOrEmpty(description))
                return string.Empty;

            var ordered = new string[EffectKeywords.Length];   // 최장 일치 우선 — 길이 내림차순 사본(원본 배열 보존)
            System.Array.Copy(EffectKeywords, ordered, ordered.Length);
            System.Array.Sort(ordered, (a, b) => b.Length.CompareTo(a.Length));

            var sb = new StringBuilder(description.Length + 32);
            bool inTag = false;   // 원문 리치텍스트 태그 내부 — 키워드 치환 스킵(중복 치환 방지)
            for (int i = 0; i < description.Length;)
            {
                char c = description[i];
                if (c == '<') { inTag = true; sb.Append(c); i++; continue; }
                if (c == '>') { inTag = false; sb.Append(c); i++; continue; }
                if (!inTag)
                {
                    string hit = MatchAt(description, i, ordered);
                    if (hit != null)
                    {
                        sb.Append(ColorOpen).Append(hit).Append(ColorClose);
                        i += hit.Length;
                        continue;
                    }
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        /// <summary>[270차 Phase C] position에서의 최장 키워드 매칭 — ordinal 비교(한글 정확 일치).</summary>
        private static string MatchAt(string source, int position, string[] ordered)
        {
            for (int i = 0; i < ordered.Length; i++)
            {
                string keyword = ordered[i];
                if (position + keyword.Length <= source.Length &&
                    string.CompareOrdinal(source, position, keyword, 0, keyword.Length) == 0)
                    return keyword;
            }
            return null;
        }
    }
}
