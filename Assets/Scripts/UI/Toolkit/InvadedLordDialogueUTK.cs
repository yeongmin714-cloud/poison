using ProjectName.Core;
using ProjectName.Systems;
using ProjectName.Core.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// 대상 영주를 향한 심문/처분 대화 패널 (침략 encounter 전용).
    /// [C3-315:123] 크롬색 플루언트 토큰 통일 (251차 C3) — 시맨틱색·기능 무수정.
    /// [R1-글래스] 본체 크롬 글래스 소급 — V8 단일값 #161B22@0.702 r14.4 (251차)
    /// 공용 UTKTheme 크롬 위 창 한정 플루언트 오버라이드(ApplyFluentChrome)로 Figma 315:123 정합 — 시각 전용.
    /// </summary>
    public sealed class InvadedLordDialogueUTK : UTKWindowBase
    {
        private const float Width = 520f;
        private const float Height = 300f;
        private static InvadedLordDialogueUTK _instance;

        private readonly Label _lordLabel;
        private readonly Label _line;
        private readonly VisualElement _choices;
        private InvadedLordEncounter _encounter;

        // =====================================================================
        //  [C3-315:123] Figma 315:123 플루언트 크롬 토큰 — 이 창 한정 인라인 오버라이드(시각 전용).
        //  공용 UTKTheme/UTKButton·타 UTK 창은 절대 수정하지 않는다(타 창 렌더 파손 방지).
        //  버튼 3종(Danger/Secondary/Primary)은 공용 UTKButton variant 그대로 — 색이 Figma와 일치.
        // =====================================================================
        private static class FluentChrome
        {
            public static readonly Color Body      = UTKTheme.GlassPanelFill;               // 창 본체 fill — [R1-글래스] V8 단일값 #161B22@0.702 (구 #13181F 불투명 폐기)
            public static readonly Color ChromeSub = new Color32(0x1C, 0x23, 0x2C, 0xB3);   // 타이틀바/닫기버튼 fill #1C232C@0.702 — [R1-글래스] 알파 칩 (구 불투명 폐기)
            public static readonly Color Edge      = new Color32(0x30, 0x36, 0x3D, 0x80);   // 테두리/구분선 #30363D@0.502 — Figma 스트로크

            private static Color Hex(uint rgb) =>
                new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);
        }

        private InvadedLordDialogueUTK() : base("영주와 대화", new Vector2(Width, Height))
        {
            style.width = Width;
            style.minWidth = Width;
            style.height = Height;
            style.minHeight = Height;
            _content.style.flexDirection = FlexDirection.Column;
            _content.style.paddingLeft = 18f;
            _content.style.paddingRight = 18f;
            _content.style.paddingTop = 16f;
            _content.style.paddingBottom = 16f;
            _lordLabel = new Label("영주") { name = "InvadedLordName" };
            _lordLabel.style.fontSize = 22f;
            _lordLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lordLabel.style.color = new StyleColor(UTKTheme.Gold);
            _content.Add(_lordLabel);

            _line = new Label("") { name = "InvadedLordDialogueLine" };
            _line.style.marginTop = 14f;
            _line.style.whiteSpace = WhiteSpace.Normal;
            _line.style.fontSize = 16f;
            _line.style.flexGrow = 1f;
            _line.style.color = new StyleColor(UTKTheme.TextMain);
            _content.Add(_line);

            _choices = new VisualElement { name = "InvadedLordChoices" };
            _choices.style.flexDirection = FlexDirection.Row;
            _choices.style.justifyContent = Justify.SpaceBetween;
            _choices.style.marginTop = 14f;
            _content.Add(_choices);
            ApplyFluentChrome();   // [C3-315:123] 창 크롬(본체/타이틀바/닫기버튼) 플루언트 리스타일 — 이 창 한정
        }

        public static InvadedLordDialogueUTK Open(InvadedLordEncounter encounter)
        {
            if (encounter == null) return null;
            if (_instance == null) _instance = new InvadedLordDialogueUTK();
            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && _instance.parent == null) root.Add(_instance);
            _instance._encounter = encounter;
            _instance._lordLabel.text = "👑 " + encounter.LordName;
            _instance.BuildChoices();
            _instance.UpdateDialogue();
            _instance.Show();
            return _instance;
        }

        private void BuildChoices()
        {
            _choices.Clear();
            AddChoice("처형하기", OnExecute, UTKButton.Variant.Danger);
            AddChoice("추궁하기", OnInterrogate, UTKButton.Variant.Secondary);
            AddChoice("풀어주기", OnRelease, UTKButton.Variant.Primary);
        }

        private void AddChoice(string text, System.Action callback, UTKButton.Variant variant)
        {
            var button = UTKButton.Create(text, callback, variant);
            button.name = "InvadedLordChoice_" + text;
            button.style.width = 148f;
            button.style.height = 42f;
            _choices.Add(button);
        }

        private void OnExecute()
        {
            if (!CanResolve()) return;
            if (_encounter.Resolve(true))
            {
                _line.text = _encounter.LordName + "의 처형이 집행되었다.";
                SetChoicesEnabled(false);
                Debug.Log("[InvadedLordDialogueUTK] ExecuteLord — " + _encounter.TerritoryKey);
            }
        }

        private void OnRelease()
        {
            if (!CanResolve()) return;
            if (_encounter.Resolve(false))
            {
                _line.text = _encounter.LordName + "을(를) 풀어주었다.";
                SetChoicesEnabled(false);
                Debug.Log("[InvadedLordDialogueUTK] SpareLord — " + _encounter.TerritoryKey);
            }
        }

        private void OnInterrogate()
        {
            if (_encounter == null || _encounter.State == InvadedLordEncounter.EncounterState.Resolved) return;
            string line = _encounter.State == InvadedLordEncounter.EncounterState.Defeated
                ? _encounter.LordName + "은(는) 무너진 채 자신의 선택에 대해 답했다. (추궁 결과는 대화에만 반영됨)"
                : _encounter.LordName + "은(는) " + (_encounter.IsInCombat ? "전투 중에는" : "아직 제압되지 않아") + " 추궁에 응하지 않는다.";
            _line.text = line;
            Debug.Log("[InvadedLordDialogueUTK] Interrogate (scripted only) — " + _encounter.TerritoryKey);
        }

        private bool CanResolve()
        {
            if (_encounter == null || _encounter.State == InvadedLordEncounter.EncounterState.Resolved) return false;
            if (_encounter.State == InvadedLordEncounter.EncounterState.Defeated) return true;
            _line.text = _encounter.LordName + "은(는) 아직 제압되지 않았다. 먼저 공격해 굴복시켜야 한다.";
            return false;
        }

        private void SetChoicesEnabled(bool enabled)
        {
            foreach (var child in _choices.Children())
                if (child is Button button) button.SetEnabled(enabled);
        }

        private void UpdateDialogue()
        {
            if (_encounter == null) return;
            _line.text = _encounter.State == InvadedLordEncounter.EncounterState.Defeated
                ? _encounter.LordName + "은(는) 패배했다. 처분을 선택하거나 추궁할 수 있다."
                : "이 영주의 처분을 결정하거나, 공격하기를 선택해 결투를 시작할 수 있다.";
        }

        public override void Hide()
        {
            base.Hide();
            _encounter = null;
        }

        // =====================================================================
        //  [C3-315:123] 창 크롬 스타일 — 시각 전용(기능 로직과 무관), 이 창 한정.
        //  공용 UTKTheme/UTKWindowBase·Theme.uss·타 UTK 창은 절대 수정하지 않는다.
        // =====================================================================

        // [C3-315:123] 크롬색 플루언트 토큰 통일 (251차 C3) — 시맨틱색·기능 무수정.
        // [R1-글래스] 본체 크롬 글래스 소급 — V8 단일값 #161B22@0.702 r14.4 (251차)
        /// <summary>창 크롬(본체/타이틀바/닫기버튼) 플루언트 리스타일 — 생성 시 1회.
        /// 본체 반경 r14 + 4면 보더 1.2 #30363D@0.502 (Figma 315:123 — 공용 크롬 r8/2px/불투명 보더 오버라이드).</summary>
        private void ApplyFluentChrome()
        {
            // ── 본체 [315:123] — fill 글래스 #161B22@0.702 · 보더 1.2 #30363D@0.502 · r14.4 ──
            style.backgroundColor = FluentChrome.Body;
            style.backgroundImage = new StyleBackground(StyleKeyword.None);
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1.2f;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = FluentChrome.Edge;
            style.borderTopLeftRadius = UTKTheme.GlassRadius;
            style.borderTopRightRadius = UTKTheme.GlassRadius;
            style.borderBottomLeftRadius = UTKTheme.GlassRadius;
            style.borderBottomRightRadius = UTKTheme.GlassRadius;   // 메인 반경 r14.4 — [R1-글래스] V8 (구 r14 폐기)

            // ── 타이틀바 [315:124~125] — fill 글래스 칩 #1C232C@0.702 · 하단 보더 1 #30363D@0.502 · 상단만 r14(하단 0 — TitleDivider 배치) ──
            var titleBar = this.Q("TitleBar");
            if (titleBar != null)
            {
                titleBar.style.backgroundColor = FluentChrome.ChromeSub;
                titleBar.style.borderTopLeftRadius = 14f;
                titleBar.style.borderTopRightRadius = 14f;   // 상단 좌우 r14 — 하단 0(기본값, TitleDivider 1px 경계선 유지)
                titleBar.style.borderBottomWidth = 1f;
                titleBar.style.borderBottomColor = FluentChrome.Edge;
            }

            // ── 닫기버튼 [315:126] — fill 글래스 칩 #1C232C@0.702 · 보더 0 · r4 유지 ──
            var closeBtn = this.Q<Button>("CloseButton");
            if (closeBtn != null)
            {
                closeBtn.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                closeBtn.style.backgroundColor = FluentChrome.ChromeSub;
                closeBtn.style.borderTopWidth = closeBtn.style.borderBottomWidth = closeBtn.style.borderLeftWidth = closeBtn.style.borderRightWidth = 0f;
                closeBtn.style.borderTopColor = closeBtn.style.borderBottomColor = closeBtn.style.borderLeftColor = closeBtn.style.borderRightColor = new StyleColor(FluentChrome.ChromeSub);
                closeBtn.style.borderTopLeftRadius = 4f;
                closeBtn.style.borderTopRightRadius = 4f;
                closeBtn.style.borderBottomLeftRadius = 4f;
                closeBtn.style.borderBottomRightRadius = 4f;            // 작은배지 r4 — Figma 315:126
            }
        }
    }
}
