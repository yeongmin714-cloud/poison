using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;       // PlayerInventory
using ProjectName.Core.Data;  // PoisonFoodSystem — 공유 계약(Core.Data static)

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// 264차 — 음식 독뿌리기 상호작용 창 (UI Toolkit).
    /// 진실원장: Figma 358:94 PoisonFood_Interaction_264 (= 315:138 동일 구조, docs/264_POISON_FOOD_FIGMA_BRIEF.md §6 실측치).
    /// 구조 레퍼런스: SoldierInteractUTK(동일 폴더) — UTKWindowBase 상속·UTKWindowManager 배타 등록(Show 경유)·렌더 레시피 동일 패턴.
    ///
    /// [진입점]
    ///  InventoryWindow 좌측 그리드 음식 우클릭 → PoisonFoodWindowUTK.Open(slot, anchorScreenPos)
    ///  (장비/Potion/Drug/Herb 게이트 블록과 AutoRoute else-if 사이 Food 분기 — IsPoisonPotion 무관,
    ///   독 든 음식(id에 _poisoned)도 개방하되 창 내부 독뿌리기 슬롯이 비활성 렌더).
    ///
    /// [구조 — 315:138/358:94 재현 계약, 신규 발명 금지]
    ///  본체 = 원형 디스크 320×320 r160, fill #13181F + 스트로크 #30363D α0.502 w1 (358:96 실측).
    ///  CenterChip 96×96 r48 #171D25 @(112,112) — 음식 displayName Bold14 #F0F6FC 1행만
    ///  (Lv행은 음식엔 레벨 없으므로 미표기 — 문자열 발명 금지).
    ///  액션 슬롯 = "독약 뿌리기" 1개만 렌더 — 108×34 r17 @(106,38)(315:138 top 슬롯 자리 = 358:94 하이라이트 슬롯):
    ///    활성   = fill #254665 + 라벨 #DCE9F5 Bold12 (358:94 하이라이트 슬롯 토큰)
    ///    비활성 = fill #171D25 + 라벨 #8B949E (독약 0개 또는 이미 _poisoned — 재독 방지.
    ///             ApplyPoisonToSlot이 false를 주므로 UI는 CountPoisonPotions()>0 && !id.Contains("_poisoned")로 활성 판정).
    ///  클릭 → PoisonFoodSystem.ApplyPoisonToSlot(slot)(Core.Data static 공유 계약) →
    ///         성공 시 창 닫기 + InventoryWindow.RefreshInventory 인벤 갱신 훅.
    ///
    /// [마우스 닫기] SoldierInteractUTK 기존 규약 준용 — 중앙칩 하단 V5 원형 닫기버튼
    ///  (UTKCloseButton 32×32 @(144,212)) + ESC 스택(UTKWindowManager — Show 시 배타 등록).
    ///  대상이 월드 오브젝트가 아니므로 자동닫기 폴링(SoldierInteractUTK 200ms PollTick)은 불요.
    ///
    /// [등배수 디자인공간] SoldierInteractUTK 동일 — 창 박스=320×320×k(k=min(rootW/1920,rootH/1080)),
    ///  내부 raw px + FigmaCanvasLayout.ApplyDesignSpace 단일 경로(scale=k + transformOrigin(0,0)) —
    ///  X/Y 독립 스케일 절대 금지. 배치 = 개방 시 전달받은 우클릭 슬롯 인근 스크린 좌표 앵커 중심, 화면 경계 8px 클램프.
    ///
    /// [규약] UnityEngine.Debug / IStyle 4면 개별 속성 / IMGUI(GUI.xxx) 금지 / §3 문장·358:94 토큰 외 색·문자열 발명 금지.
    /// </summary>
    public class PoisonFoodWindowUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static PoisonFoodWindowUTK _instance;
        public static PoisonFoodWindowUTK Instance => _instance;

        public static void Ensure()
        {
            if (_instance == null)
                _instance = new PoisonFoodWindowUTK();
        }

        /// <summary>음식 독뿌리기 창 열기 — 정적 진입점(인벤 음식 우클릭 경유).
        /// anchorScreenPos = 우클릭 슬롯 중심의 스크린 좌표(GUIUtility.GUIToScreenPoint 계열 — y 상승 좌표계).</summary>
        public static void Open(PlayerInventory.ItemSlot slot, Vector2 anchorScreenPos)
        {
            if (slot == null || slot.item == null) return;
            Ensure();
            _instance.OpenForSlot(slot, anchorScreenPos);
        }

        // ===== 설정 — 358:94/358:96 실측치(docs/264_POISON_FOOD_FIGMA_BRIEF.md §6) =====
        private const float WinW = 320f;                  // 358:96 원형 디스크 프레임 320×320
        private const float WinH = 320f;

        // ── [358:94] CenterChip 96×96 r48 @(112,112) — 중앙 음식칩 ──
        private const float CenterChipX = 112f;
        private const float CenterChipY = 112f;
        private const float CenterChipSize = 96f;
        private const float CenterChipRadius = 48f;
        private const float ChipNameY = 28f;      // 이름행 전역 y140(315:138 원본 자리) — 칩 로컬
        private const float ChipLabelW = 96f;     // 칩 전체폭 + 중앙 정렬(SoldierInteractUTK 동일 근사)

        // ── [358:94] 액션 슬롯 108×34 r17 @(106,38) — 독약 뿌리기(하이라이트 슬롯 자리) ──
        private const float ActionSlotX = 106f;
        private const float ActionSlotY = 38f;
        private const float ActionSlotW = 108f;
        private const float ActionSlotH = 34f;
        private const float ActionSlotRadius = 17f;
        private const float ActionLabelSize = 12f;   // 하이라이트 슬롯 라벨 Bold12(358:94)

        // ── V5 원형 닫기버튼 @(144,212) — SoldierInteractUTK 마우스 닫기 규약 승계 ──
        private const float CloseBtnX = 144f;
        private const float CloseBtnY = 212f;

        // ===== 문장 원장(§3 전수 — 이 외 발명 금지) =====
        private const string ActionLabelText = "독약 뿌리기";
        private const string PoisonedIdSuffix = "_poisoned";   // 독 든 음식 id 마커(공유 계약)

        // ===== 색 — 358:94 실측치(임의색 금지) =====
        private static readonly Color DiskFill = new Color32(0x13, 0x18, 0x1F, 0xFF);          // #13181F — 디스크 fill(358:96)
        private static readonly Color DiskStroke = new Color32(0x30, 0x36, 0x3D, 0x80);        // #30363D α0.502 — 디스크 스트로크(α128/255)
        private static readonly Color ChipFill = new Color32(0x17, 0x1D, 0x25, 0xFF);          // #171D25 — 칩/비활성 슬롯 fill(358:94)
        private static readonly Color TextMain = new Color32(0xF0, 0xF6, 0xFC, 0xFF);          // #F0F6FC — 칩 이름(358:94)
        private static readonly Color SlotActiveFill = new Color32(0x25, 0x46, 0x65, 0xFF);    // #254665 — 하이라이트 슬롯 fill(358:94)
        private static readonly Color SlotActiveLabel = new Color32(0xDC, 0xE9, 0xF5, 0xFF);   // #DCE9F5 — 하이라이트 슬롯 라벨
        private static readonly Color SlotDisabledLabel = new Color32(0x8B, 0x94, 0x9E, 0xFF); // #8B949E — 비활성 라벨(358:94 Lv행 토큰 재용)

        // ===== 상태 =====
        private PlayerInventory.ItemSlot _slot;   // 대상 음식 슬롯(우클릭 지점 — ApplyPoisonToSlot 대상)
        private Vector2 _anchorScreenPos;         // 개방 시 전달된 슬롯 중심 스크린 좌표(y 상승) — 배치 앵커
        private bool? _actionEnabled;             // 마지막 렌더 활성 플래그(null=미렌더 — 첫 갱신 무조건 기입)

        // ===== UI 참조 =====
        private Label _nameLabel;                      // [358:94] 칩 이름행 — 음식 displayName 바인딩
        private Button _actionButton;                  // [358:94] 독약 뿌리기 슬롯(활성/비활성 2상태)
        private readonly VisualElement _designSpace;   // raw 320×320 + scale=k(ApplyDesignSpace 단일 경로)

        private PoisonFoodWindowUTK() : base("음식 상호작용", new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            // 창 박스 = 358:96 원형 디스크 — fill #13181F 불투명 + 스트로크 #30363D α0.502 w1.
            //   크기/위치는 ApplyWindowFit가 Figma rect×k로 재기입한다(수동 스케일 경로 없음).
            style.backgroundColor = new StyleColor(DiskFill);
            UTKTheme.ApplyElementBorder(this, DiskStroke, 1f);
            UTKTheme.ApplyRadius(this, 160f);   // 320×320 r160 = 원형 디스크(4면 동일 반경)
            DisableWindowShadow();   // Figma 프레임 drop shadow 없음 — rim 음각 off(SoldierInteractUTK 선례)

            // Frameless — 원형 디스크는 타이틀바 없음. 닫기 = ESC 스택(UTKWindowManager) + V5 원형 닫기버튼.
            _content.style.display = DisplayStyle.None;

            // designSpace — 358:96 본체 raw 320×320 + scale=k + transformOrigin(0,0)
            //   (FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 없음).
            _designSpace = new VisualElement { name = "PoisonFoodView" };
            _designSpace.style.position = Position.Absolute;
            _designSpace.style.left = 0f;
            _designSpace.style.top = 0f;
            _designSpace.style.width = WinW;
            _designSpace.style.height = WinH;
            Add(_designSpace);

            BuildCenterChip();
            BuildActionSlot();

            RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged);   // 루트 리사이즈 재적용

            ApplyUIToolkitFont(this);

            style.display = DisplayStyle.None;
        }

        // =====================================================================
        //  Figma 358:94 요소 빌드 (designSpace 내부 raw px 절대 배치)
        // =====================================================================

        /// <summary>[358:94] CenterChip 96×96 r48 @(112,112) #171D25 — 중앙 음식 정보칩.
        ///  이름행 Bold14 #F0F6FC 1행만(음식엔 레벨 없음 → Lv행 미표기 — 문자열 발명 금지).
        ///  V5 원형 닫기버튼 @(144,212) — SoldierInteractUTK 마우스 닫기 규약 승계.</summary>
        private void BuildCenterChip()
        {
            var chip = new VisualElement();
            chip.name = "CenterChip";
            chip.style.position = Position.Absolute;
            chip.style.left = CenterChipX;
            chip.style.top = CenterChipY;
            chip.style.width = CenterChipSize;
            chip.style.height = CenterChipSize;
            chip.style.backgroundColor = new StyleColor(ChipFill);   // #171D25 — 358:94
            UTKTheme.ApplyRadius(chip, CenterChipRadius);            // r48
            _designSpace.Add(chip);

            // 이름행 Bold14 #F0F6FC — 315:138 이름 자리(칩 로컬 y28) 유지, Lv행 미표기. 칩 전체폭 + 중앙 정렬.
            _nameLabel = new Label("");
            _nameLabel.name = "FoodName";
            _nameLabel.style.position = Position.Absolute;
            _nameLabel.style.left = 0f;
            _nameLabel.style.top = ChipNameY;
            _nameLabel.style.width = ChipLabelW;
            _nameLabel.style.fontSize = 14f;
            _nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _nameLabel.style.color = new StyleColor(TextMain);
            _nameLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _nameLabel.style.whiteSpace = WhiteSpace.Normal;
            chip.Add(_nameLabel);

            // V5 원형 닫기버튼 32×32 @(144,212) — 마우스 닫기 수단(SoldierInteractUTK 동일 배치·토큰).
            var closeBtn = UTKCloseButton.CreateCloseButton(() => Close(), 32f);
            closeBtn.name = "CloseButton";
            closeBtn.style.position = Position.Absolute;
            closeBtn.style.left = CloseBtnX;
            closeBtn.style.top = CloseBtnY;
            _designSpace.Add(closeBtn);
        }

        /// <summary>[358:94] 독약 뿌리기 슬롯 1개 — 108×34 r17 @(106,38)(하이라이트 슬롯 자리).
        ///  런타임 적응: 활성/비활성 색 전환은 RefreshActionSlot 담당(생성 시 기본 토큰 없음 — 즉시 갱신).
        ///  호버 토큰은 358:94 원장에 없으므로 별도 hover 색 미지정(토큰 발명 방지).</summary>
        private void BuildActionSlot()
        {
            _actionButton = UTKButton.Create(ActionLabelText, OnApplyPoisonClicked, UTKButton.Variant.Secondary);
            _actionButton.name = "Btn-Poison";
            _actionButton.style.position = Position.Absolute;
            _actionButton.style.left = ActionSlotX;
            _actionButton.style.top = ActionSlotY;
            _actionButton.style.width = ActionSlotW;
            _actionButton.style.height = ActionSlotH;
            _actionButton.style.fontSize = ActionLabelSize;
            _actionButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            _actionButton.style.unityTextAlign = TextAnchor.MiddleCenter;   // 라벨 중앙 정렬 — 좌우 패딩 0
            _actionButton.style.paddingLeft = 0f;
            _actionButton.style.paddingRight = 0f;
            UTKTheme.ApplyRadius(_actionButton, ActionSlotRadius);   // r17
            _designSpace.Add(_actionButton);
        }

        // =====================================================================
        //  생명주기
        // =====================================================================

        /// <summary>대상 슬롯 지정 후 열기 — 이미 열려있으면 대상/앵커만 교체.</summary>
        public void OpenForSlot(PlayerInventory.ItemSlot slot, Vector2 anchorScreenPos)
        {
            if (slot == null || slot.item == null) return;
            _slot = slot;
            _anchorScreenPos = anchorScreenPos;
            _actionEnabled = null;   // 재개방 — 활성 상태 강제 재렌더(대상 교체 시 판정 변화 반영)
            if (IsOpen)
            {
                // 다른 슬롯으로 대상 교체 — UI 즉시 갱신 (base.Show는 IsOpen 시 no-op)
                RefreshChip();
                RefreshActionSlot();
                ApplyWindowFit();
            }
            Show();
        }

        public override void Show()
        {
            bool wasOpen = IsOpen;
            base.Show();   // UTKWindowManager 배타 등록(Show 경유 — CoGroup null = 단독 배타)
            if (wasOpen) return;

            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            else if (root == null)
            {
                // 개방 실패 경로 선심 — UIRoot 미부트 시 창이 계층에 부착 불가(무음 표시 실패) — 1행 경고.
                Debug.LogWarning("[PoisonFoodWindowUTK] 개방 실패 — UIToolkitBootstrap.UIRoot null(창 미부착)");
            }

            RefreshChip();
            RefreshActionSlot();
            // 등배수 피트 — 개방 즉시 + 지연 재적용(16/120/400ms — SoldierInteractUTK 선례, 부착 초 레이아웃 미확정 대비).
            ApplyWindowFit();
            schedule.Execute(ApplyWindowFit).StartingIn(16);
            schedule.Execute(ApplyWindowFit).StartingIn(120);
            schedule.Execute(ApplyWindowFit).StartingIn(400);
            Debug.Log("[PoisonFoodWindowUTK] 음식 상호작용 창 열림: " +
                      (_slot != null && _slot.item != null ? _slot.item.displayName : "(슬롯 없음)"));
        }

        public override void Hide()
        {
            base.Hide();
            _slot = null;   // 창 닫힘 — 대상 해제(재개방 시 Open 경유 재지정)
            Debug.Log("[PoisonFoodWindowUTK] 음식 상호작용 창 닫힘");
        }

        // =====================================================================
        //  표시 갱신
        // =====================================================================

        /// <summary>[358:94] 칩 이름행 — 음식 displayName 바인딩(빈 displayName 시 id 폴백 —
        ///  SoldierInteractUTK.BuildItemRow 동일 규칙, 목업 주입 금지).</summary>
        private void RefreshChip()
        {
            if (_slot == null || _slot.item == null)
            {
                _nameLabel.text = "";
                return;
            }
            _nameLabel.text = !string.IsNullOrEmpty(_slot.item.displayName) ? _slot.item.displayName : _slot.item.id;
        }

        /// <summary>독뿌리기 슬롯 활성/비활성 렌더 — 공유 계약 판정:
        ///  활성 = PoisonFoodSystem.CountPoisonPotions()>0 && 슬롯 아이템 id에 "_poisoned" 없음(재독 방지).
        ///  활성 토큰 = fill #254665 + 라벨 #DCE9F5(358:94 하이라이트) / 비활성 = fill #171D25 + 라벨 #8B949E.</summary>
        private void RefreshActionSlot()
        {
            if (_actionButton == null) return;

            bool poisoned = _slot != null && _slot.item != null &&
                            !string.IsNullOrEmpty(_slot.item.id) && _slot.item.id.Contains(PoisonedIdSuffix);
            bool active = PoisonFoodSystem.CountPoisonPotions() > 0 && !poisoned;

            if (_actionEnabled.HasValue && _actionEnabled.Value == active) return;   // 동일 상태 중복 기입 없음
            _actionEnabled = active;
            _actionButton.style.backgroundColor = new StyleColor(active ? SlotActiveFill : ChipFill);
            _actionButton.style.color = new StyleColor(active ? SlotActiveLabel : SlotDisabledLabel);
        }

        // =====================================================================
        //  동작
        // =====================================================================

        /// <summary>독약 뿌리기 클릭 — PoisonFoodSystem.ApplyPoisonToSlot(공유 계약 — Core.Data static).
        ///  성공 시 창 닫기 + 인벤 갱신 훅(InventoryWindow.RefreshInventory). 실패 시 창 유지(시스템 측 거부).</summary>
        private void OnApplyPoisonClicked()
        {
            // 가드 — 슬롯 무효/빈 슬롯 무시 + 비활성 상태 클릭 무시(재독 방지 — ApplyPoisonToSlot 이중 방어)
            if (_slot == null || _slot.item == null) return;
            if (!_actionEnabled.HasValue || !_actionEnabled.Value) return;

            // 슬롯 인덱스 해석 — 참조 동일성 스캔(개방 후 슬롯 이동에도 안전, GetAllSlots 라이브 배열 규약)
            int slotIndex = -1;
            var slots = PlayerInventory.Instance != null ? PlayerInventory.Instance.GetAllSlots() : null;
            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (ReferenceEquals(slots[i], _slot)) { slotIndex = i; break; }
                }
            }
            if (slotIndex < 0) { Debug.Log("[PoisonFood] 독뿌리기 거부 — 슬롯 참조 상실(개방 후 인벤 변동)"); return; }

            // [264차] 시그니처 정합 — Core 규약 ApplyPoisonToSlot(int slotIndex, out string error)
            if (!PoisonFoodSystem.ApplyPoisonToSlot(slotIndex, out var applyError))
            {
                Debug.Log($"[PoisonFood] 독뿌리기 거부 — {applyError}");
                return;
            }

            // 성공 — 창 닫기 + 인벤 갱신 훅(Unity 파괴 객체 판정은 ?. 대신 명시 null 비교 — fake-null 방지)
            Close();
            if (InventoryWindow.Instance != null)
                InventoryWindow.Instance.RefreshInventory();
        }

        // ===== 등배수 디자인공간 — 균일 k + 우클릭 슬롯 앵커 배치 (SoldierInteractUTK.ApplyWindowFit 선례) =====

        private void OnWindowGeometryChanged(GeometryChangedEvent evt) => ApplyWindowFit();

        /// <summary>
        /// 창 박스 = 320×320 × k(k=min(rootW/1920, rootH/1080)), designSpace는 raw 유지 + scale=k.
        /// 적용은 FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 절대 금지.
        /// 배치 = 개방 시 전달받은 우클릭 슬롯 중심 앵커 단일 경로 — 스크린 좌표(y 상승)를 UI 패널 좌표(y 하강)로
        /// 변환(root.worldBound.height − y×scale)해 창 중심을 앵커에 두고 화면 경계 8px 클램프.
        /// </summary>
        private void ApplyWindowFit()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null) return;
            float rootW = root.resolvedStyle.width;
            float rootH = root.resolvedStyle.height;
            if (rootW <= 1f || rootH <= 1f) return;   // 레이아웃 미확정 — GeometryChanged/스케줄 재적용
            float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));
            if (k <= 0f) return;

            // 스크린 좌표(y 상승) → UI 패널 좌표(y 하강) 변환 — SoldierInteractUTK.TryGuardAnchorPx 동일 환산
            float scale = root.worldBound.width / (float)Screen.width;
            if (scale <= 0f) scale = 1f;
            float px = _anchorScreenPos.x * scale;
            float py = root.worldBound.height - _anchorScreenPos.y * scale;

            float winW = resolvedStyle.width > 0f ? resolvedStyle.width : WinW * k;
            float winH = resolvedStyle.height > 0f ? resolvedStyle.height : WinH * k;

            // 창 중심 = 앵커(우클릭 슬롯 인근) — 화면 경계 클램프(8px 여백 — SoldierInteractUTK 동일)
            float left = Mathf.Clamp(px - winW * 0.5f, 8f, Mathf.Max(8f, root.worldBound.width - winW - 8f));
            float top = Mathf.Clamp(py - winH * 0.5f, 8f, Mathf.Max(8f, root.worldBound.height - winH - 8f));

            // 화면 px → 캔버스 좌표 환산(x×k = 화면 px) — 창 박스=rect×k 균일 계약 유지.
            var placed = new Rect(left / k, top / k, WinW, WinH);
            FigmaCanvasLayout.ApplyDesignSpace(this, _designSpace, placed, root);
        }
    }
}
