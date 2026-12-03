using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core.Data;
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit Phase U4 Round A-2 — 영지 상세 정보 팝업 (UTK).
    /// 참조 계획서: docs/UI_TOOLKIT_MIGRATION.md
    /// 원본: Assets/Scripts/UI/TerritoryInfoPopup.cs (458줄) — 원본은 절대 수정하지 않는다.
    ///
    /// [구현]
    ///  ① 영지 상세: 이름/국가/난이도/소유주/병사/영주/지병/상태/재화(추정) — 원본 데이터 경로 실측 연동.
    ///  ② 재화는 TerritoryState에 treasury 공개 필드가 없어 난이도 링 기반 추정 지수 표기
    ///     (원본 GuardTaskSystem.AppendTreasuryInfo / TerritoryInfoPopup 방식과 동일 추정).
    ///  ③ 닫기 버튼 + ESC(UTKWindowManager)로 닫힘.
    ///  ④ static Open(territoryId) — 호출 시 특정 영지로 포커스 갱신.
    ///  각 경로에 [TerrInfoUTK] Debug.Log 실측 로그.
    /// [C4-315:155] 글래스 크롬 오버라이드 신설 + 카드 스트로크 플루언트 통일 (251차 C4) — 시맨틱색·기능 무수정
    /// [진입점] static Open(TerritoryId) / Ensure(). 순수 VisualElement 트리, 1회성 표시(g리드 없음).
    /// </summary>
    public class TerritoryInfoPopupUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static TerritoryInfoPopupUTK _instance;
        public static TerritoryInfoPopupUTK Instance => _instance;

        /// <summary>팩토리 — UIRoot 중앙 배치. 멱등.</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new TerritoryInfoPopupUTK();
        }

        /// <summary>영지 상세 팝업 열기. 특정 영지로 포커스 전환 (원본 TerritoryInfoPopup.Show 대응).</summary>
        public static void Open(TerritoryId territoryId)
        {
            Ensure();
            _instance.SetTerritory(territoryId);
            _instance.Show();
        }

        /// <summary>현재 표시 중인 영지 (원본 CurrentTerritoryId 대응).</summary>
        public static TerritoryId CurrentTerritoryId => _instance != null ? _instance._territoryId : default;

        // ===== 설정 =====
        private const float WinW = 420f;
        private const float WinH = 430f;

        // =====================================================================
        //  [C4-315:155] 창 크롬 스타일 — 시각 전용(기능 로직과 무관), 이 창 한정.
        //  공용 UTKTheme/UTKWindowBase·Theme.uss·타 UTK 창은 절대 수정하지 않는다.
        // =====================================================================

        // [C4-315:155] 글래스 크롬 오버라이드 신설 + 카드 스트로크 플루언트 통일 (251차 C4) — 시맨틱색·기능 무수정.
        // [R1-글래스] 본체 크롬 글래스 — fill #161B22@0.702 · r14.4 · 보더 1.2 #30363D@0.502 (Figma 315:155).
        private static class GlassChrome
        {
            public static readonly Color Body      = UTKTheme.GlassPanelFill;               // 창 본체 fill — #161B22@0.702 (공용 상수 참조)
            public static readonly Color ChromeSub = new Color32(0x1C, 0x23, 0x2C, 0xB3);   // 타이틀바/닫기버튼 fill #1C232C@0.702 — 창 로컬 알파 칩
            public static readonly Color Edge      = UTKTheme.GlassPanelStroke;             // 테두리/구분선 #30363D@0.502 (공용 상수 참조)
        }

        // ===== 상태 =====
        private TerritoryId _territoryId;

        // ===== 레퍼런스 =====
        private readonly VisualElement _rows;

        private TerritoryInfoPopupUTK() : base("영지 상세 정보", new Vector2(WinW, WinH))
        {
            _content.style.flexGrow = 1f;
            _content.style.flexDirection = FlexDirection.Column;

            _rows = new VisualElement();
            _rows.name = "TerrInfoRows";
            _rows.style.flexGrow = 1f;
            _rows.style.flexDirection = FlexDirection.Column;
            _content.Add(_rows);

            ApplyUIToolkitFont(this);

            ApplyGlassChrome();   // [C4-315:155] 창 크롬(본체/타이틀바/닫기버튼) 글래스 리스타일 — 이 창 한정

            // 위치는 Show에서 중앙 배치.
            style.display = DisplayStyle.None;
        }

        public void SetTerritory(TerritoryId territoryId)
        {
            _territoryId = territoryId;
        }

        // ===== 생명주기 =====

        public override void Show()
        {
            base.Show();
            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            // 화면 중앙 배치 (원본 창 중앙 관례)
            float w = WinW, h = WinH;
            style.left = Mathf.Max(4f, (root != null ? root.resolvedStyle.width : 1600f) * 0.5f - w * 0.5f);
            style.top = Mathf.Max(4f, (root != null ? root.resolvedStyle.height : 900f) * 0.5f - h * 0.5f);
            RefreshRows();
            Debug.Log($"[TerrInfoUTK] ℹ️ 영지 정보 열림: {_territoryId}");
        }

        public override void Hide()
        {
            base.Hide();
            Debug.Log("[TerrInfoUTK] 영지 정보 팝업 닫힘");
        }

        // ===== 내용 갱신 =====

        private void RefreshRows()
        {
            _rows.Clear();

            var db = TerritoryDatabase.Instance;
            if (db == null)
            {
                _rows.Add(MakeRow("데이터:", "데이터베이스 없음"));
                AddCloseButton();
                return;
            }

            TerritoryDefinition def = db.GetDefinition(_territoryId);
            TerritoryState state = db.GetState(_territoryId);

            if (def.id.nation == NationType.None)
            {
                _rows.Add(MakeRow("정보:", "영지 데이터 없음"));
                AddCloseButton();
                return;
            }

            _rows.Add(MakeTitle(GetTitle(def)));

            _rows.Add(MakeRow("국가:", GetNationDisplay(def.nation)));
            _rows.Add(MakeRow("난이도:", GetDifficultyDisplay(def.difficulty)));
            _rows.Add(MakeRow("소유주:", GetOwnerDisplay(def, state)));
            _rows.Add(MakeRow("병사:", GetGuardDisplay(def, state)));
            _rows.Add(MakeRow("영주:", $"{def.lord.lordName}  (입맛: {def.lord.preferredFood})"));
            _rows.Add(MakeRow("지병:", string.IsNullOrEmpty(def.lord.chronicDisease) ? "없음" : def.lord.chronicDisease));
            _rows.Add(MakeRow("상태:", GetStatusDisplay(def, state)));
            _rows.Add(MakeRow("재화:", GetTreasuryEstimate(def, state)));

            AddCloseButton();
        }

        private void AddCloseButton()
        {
            var actionBar = new VisualElement();
            actionBar.name = "TerrInfoActionBar";
            actionBar.style.marginTop = 8f;
            actionBar.style.paddingTop = 8f;
            actionBar.style.borderTopWidth = 1f;
            actionBar.style.borderTopColor = new StyleColor(new Color32(46, 52, 61, 255));
            actionBar.style.flexDirection = FlexDirection.Row;
            actionBar.style.justifyContent = Justify.FlexEnd;
            actionBar.Add(UTKButton.Create("닫기", () => Hide(), UTKButton.Variant.Danger));
            _rows.Add(actionBar);
        }

        // ===== 표시 헬퍼 =====

        private static VisualElement MakeTitle(string text)
        {
            var card = MakeCard("TerrInfoHeaderCard", new Color32(22, 27, 34, 255));
            card.style.marginBottom = 4f;
            card.style.paddingTop = 12f;
            card.style.paddingBottom = 12f;
            card.style.paddingLeft = 14f;
            card.style.paddingRight = 14f;

            var l = new Label(text);
            l.AddToClassList("utk-title-label");
            l.style.fontSize = 16.8f;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = new StyleColor(UTKColor.AccentRare);
            l.style.whiteSpace = WhiteSpace.Normal;
            card.Add(l);
            return card;
        }

        private static VisualElement MakeRow(string label, string value)
        {
            var row = MakeCard("TerrInfoRowCard", new Color32(33, 38, 45, 255));
            row.style.marginTop = 2f;
            row.style.marginBottom = 2f;
            row.style.paddingTop = 7f;
            row.style.paddingBottom = 7f;
            row.style.paddingLeft = 10f;
            row.style.paddingRight = 10f;
            row.style.flexDirection = FlexDirection.Row;

            var lab = new Label(label);
            lab.style.width = 70f;
            lab.style.fontSize = 13.2f;
            lab.style.color = new StyleColor(UTKColor.TextSecondary);

            var val = new Label(value ?? "");
            val.style.flexGrow = 1f;
            val.style.fontSize = 13.2f;
            val.style.color = new StyleColor(UTKColor.TextPrimary);
            val.style.whiteSpace = WhiteSpace.Normal;

            row.Add(lab);
            row.Add(val);
            return row;
        }

        private static VisualElement MakeCard(string name, Color32 background)
        {
            var card = new VisualElement();
            card.name = name;
            card.style.backgroundColor = new StyleColor(background);
            card.style.borderTopLeftRadius = 8f;
            card.style.borderTopRightRadius = 8f;
            card.style.borderBottomLeftRadius = 8f;
            card.style.borderBottomRightRadius = 8f;
            card.style.borderTopWidth = 1f;
            card.style.borderRightWidth = 1f;
            card.style.borderBottomWidth = 1f;
            card.style.borderLeftWidth = 1f;
            var stroke = new StyleColor(UTKTheme.GlassPanelStroke);   // [C4-315:155] #30363D@0.502 플루언트 토큰 (구 #2E343D 불투명 폐기) — 카드 배경은 불투명 유지
            card.style.borderTopColor = stroke;
            card.style.borderRightColor = stroke;
            card.style.borderBottomColor = stroke;
            card.style.borderLeftColor = stroke;
            return card;
        }

        private static string GetTitle(TerritoryDefinition def)
        {
            string prefix = def.nation switch
            {
                NationType.East => "동",
                NationType.West => "서",
                NationType.South => "남",
                NationType.North => "북",
                NationType.Empire => "황제국",
                NationType.Dracula => "드라큘라",
                _ => "?"
            };
            return $"[{prefix}] {def.territoryName}";
        }

        private static string GetNationDisplay(NationType nation)
        {
            return nation switch
            {
                NationType.East => "🏁 동 (East)",
                NationType.West => "🏁 서 (West)",
                NationType.South => "🏁 남 (South)",
                NationType.North => "🏁 북 (North)",
                NationType.Empire => "👑 황제국 (Empire)",
                NationType.Dracula => "🧛 드라큘라",
                _ => "알 수 없음"
            };
        }

        private static string GetDifficultyDisplay(TerritoryDifficulty difficulty)
        {
            return difficulty switch
            {
                TerritoryDifficulty.Ring1 => "⭐ (Ring 1)",
                TerritoryDifficulty.Ring2 => "⭐⭐ (Ring 2)",
                TerritoryDifficulty.Ring3 => "⭐⭐⭐ (Ring 3)",
                TerritoryDifficulty.Ring4 => "⭐⭐⭐⭐ (Ring 4)",
                TerritoryDifficulty.Empire => "👑 (Empire)",
                _ => "알 수 없음"
            };
        }

        private static string GetOwnerDisplay(TerritoryDefinition def, TerritoryState state)
        {
            if (state == null) return "미점령";
            return state.ownership switch
            {
                TerritoryOwnership.Unoccupied => "미점령",
                TerritoryOwnership.PlayerOwned => "👤 플레이어",
                TerritoryOwnership.LordOwned => $"🔴 {def.lord.lordName}",
                TerritoryOwnership.Contested => "⚔️ 전쟁 중",
                _ => "알 수 없음"
            };
        }

        private static string GetGuardDisplay(TerritoryDefinition def, TerritoryState state)
        {
            int baseCount = def.guardCount;
            if (state == null) return $"{baseCount}명";

            float aliveRatio = state.guardAliveRatio;
            int alive = Mathf.Max(0, Mathf.RoundToInt(baseCount * aliveRatio));

            string levelRange = def.difficulty switch
            {
                TerritoryDifficulty.Ring1 => "Lv.1~10",
                TerritoryDifficulty.Ring2 => "Lv.11~20",
                TerritoryDifficulty.Ring3 => "Lv.21~30",
                TerritoryDifficulty.Ring4 => "Lv.31~40",
                TerritoryDifficulty.Empire => "Lv.50",
                _ => "Lv.?"
            };

            return aliveRatio < 1f ? $"{alive}~{baseCount}명 ({levelRange})" : $"{baseCount}명 ({levelRange})";
        }

        private static string GetStatusDisplay(TerritoryDefinition def, TerritoryState state)
        {
            if (state == null) return "평화";
            if (state.isUnderAttack) return "⚔️ 전쟁 중";
            if (state.ownership == TerritoryOwnership.Contested) return "⚔️ 분쟁 중";

            if (state.ownership == TerritoryOwnership.PlayerOwned)
            {
                float loyalty = state.loyaltyToPlayer;
                if (loyalty < 30f) return "⚠️ 불안정 (충성도 낮음)";
                if (loyalty < 70f) return "🔶 보통 (충성도 중간)";
                return "✅ 안정 (충성도 높음)";
            }
            return "평화";
        }

        /// <summary>
        /// 재화 추정 지수 — TerritoryState에 treasury 공개 필드가 없어
        /// 난이도 링 기반 추정 표기 (원본 GuardTaskSystem.AppendTreasuryInfo 방식 동일).
        /// </summary>
        private static string GetTreasuryEstimate(TerritoryDefinition def, TerritoryState state)
        {
            int index = 1 + (int)def.difficulty; // Ring1=1 ~ Empire=5
            return $"유력 (추정 지수 {index})";
        }

        // =====================================================================
        //  [C4-315:155] 창 크롬 스타일 — 시각 전용(기능 로직과 무관), 이 창 한정.
        //  =====================================================================

        /// <summary>창 크롬(본체/타이틀바/닫기버튼) 글래스 리스타일 — 생성 시 1회.
        /// 본체 fill #161B22@0.702 · 4면 보더 1.2 #30363D@0.502 · r14.4 (Figma 315:155 — 공용 크롬 위 창 한정 오버라이드).</summary>
        private void ApplyGlassChrome()
        {
            // ── 본체 [315:155] — fill 글래스 #161B22@0.702 · 보더 1.2 #30363D@0.502 · r14.4 ──
            style.backgroundColor = GlassChrome.Body;
            style.backgroundImage = new StyleBackground(StyleKeyword.None);
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = UTKTheme.GlassStrokeWidth;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = GlassChrome.Edge;
            style.borderTopLeftRadius = UTKTheme.GlassRadius;
            style.borderTopRightRadius = UTKTheme.GlassRadius;
            style.borderBottomLeftRadius = UTKTheme.GlassRadius;
            style.borderBottomRightRadius = UTKTheme.GlassRadius;

            // ── 타이틀바 [315:156] — fill 글래스 칩 #1C232C@0.702 · 하단 보더 1 #30363D@0.502 ──
            var titleBar = this.Q("TitleBar");
            if (titleBar != null)
            {
                titleBar.style.backgroundColor = GlassChrome.ChromeSub;
                titleBar.style.borderBottomWidth = 1f;
                titleBar.style.borderBottomColor = GlassChrome.Edge;
            }

            // ── 닫기버튼 [315:158] — fill 글래스 칩 #1C232C@0.702 · 보더 0 · r4 ──
            var closeBtn = this.Q<Button>("CloseButton");
            if (closeBtn != null)
            {
                closeBtn.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                closeBtn.style.backgroundColor = GlassChrome.ChromeSub;
                closeBtn.style.borderTopWidth = closeBtn.style.borderBottomWidth = closeBtn.style.borderLeftWidth = closeBtn.style.borderRightWidth = 0f;
                closeBtn.style.borderTopColor = closeBtn.style.borderBottomColor = closeBtn.style.borderLeftColor = closeBtn.style.borderRightColor = new StyleColor(GlassChrome.ChromeSub);
                closeBtn.style.borderTopLeftRadius = 4f;
                closeBtn.style.borderTopRightRadius = 4f;
                closeBtn.style.borderBottomLeftRadius = 4f;
                closeBtn.style.borderBottomRightRadius = 4f;
            }
        }
    }
}