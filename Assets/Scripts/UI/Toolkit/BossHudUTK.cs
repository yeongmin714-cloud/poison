// [272차 Phase A3] 보스 HUD UTK — 원장 371:58 "보스 HUD · 이름과 체력"(480×78 r10) 전수 토큰.
// 골격 선례: DynamicEventUTK/EventVideoPanelUTK(UTKWindowBase·Ensure+Updater·Frameless 크롬 재스타일)
//   + FishingUTK(persistent CoGroup — 시스템 상태 연동 자동 개폐 HUD, 사용자 토글 창 아님).
// 표출 조건(스펙 §Phase A3): 플레이어 현재 교전 대상(PlayerCombat.CurrentTarget)이 태그 Boss 또는 Lord
//   (StealthAssassination.cs:215 판별 선례 — CompareTag)이면서 전투 상태(대상 생존)일 때만 Show, 그 외 즉시 숨김.
// 데이터 소스: NameplateOverlayUTK의 몬스터/영주 HP 바인딩과 동일 계열 재사용 —
//   몬스터=AnimalAI(CurrentHP/MaxHP/Level + MonsterDatabase.displayName + MonsterLevelManager.GetLevelDisplay
//   "Lv." 파싱 선례) / 영주=InvadedLordEncounter(CurrentHP/MaxHP/LordName, 레벨 데이터 부재 → "Lv.?" 폴백 선례).
// 닫기 버튼/ESC 미설치(자동 제어만) — 기존 창 위계와 무간섭(하단 [272차] Register 우회 근거 참조).
using System;
using ProjectName.Core;
using ProjectName.Systems;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [272차 Phase A3] 보스 HUD(원장 371:58 — 480×78 r10).
    /// 상단 중앙(top 36) 고정, 다른 HUD와 겹침 금지 위계 준용(TimeDisplay/미니맵=우상단, HUDUTK 게이지=좌하단).
    /// [진입점] static Ensure() / ShowHud() / HideHud() / IsHudVisible. 자가부트 RuntimeInitializeOnLoad
    /// (FishingUTK 선례 — GameSetup 미경유 씬 누락 방지). Updater MonoBehaviour가 매 프레임
    /// 교전 상태를 폴링해 자동 개폐 + 이름·레벨·HP 실시간 바인딩(사용자 조작 경로 없음).
    /// </summary>
    public class BossHudUTK : UTKWindowBase
    {
        // [272차] persistent(전투 자동 개폐 HUD — FishingUTK 선례) — 다른 창 개방 시 닫히면 교전 HUD가 파손되고,
        //   본 HUD 표출로 다른 창이 닫히는 것도 간섭. 배타 양쪽 면책(UTKWindowManager.ApplyCoGroupExclusivity 계약).
        protected internal override string CoGroup => "persistent";

        // ===== 싱글턴 / 팩토리 =====
        private static BossHudUTK _instance;
        public static BossHudUTK Instance => _instance;

        // ===== 진실치 토큰(원장 371:58 — 테스트 핀 대상) =====
        private const float WinW = 480f;        // 창 480×78
        private const float WinH = 78f;
        private const float WinRadius = 10f;    // 창 r10
        private const float TopY = 36f;         // 상단 중앙 top ~36px
        private const float ChipW = 42f;        // BOSS칩 42×24 r4
        private const float ChipH = 24f;
        private const float ChipRadius = 4f;
        private const float LvChipW = 43f;      // Lv칩 43×22 r4
        private const float LvChipH = 22f;
        private const float LvChipRadius = 4f;
        private const float BarW = 450f;        // 체력바 450×16 r8
        private const float BarH = 16f;
        private const float BarTrackRadius = 8f;
        private const float BarFillRadius = 6f; // 필 r6
        private const float GlossW = 326.5f;    // 하단 광택 326.5×1.0(필 상단)
        private const float GlossH = 1.0f;

        // ===== 색 토큰(원장 371:58 전수) =====
        private static readonly Color WinFill = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0.92f);   // 창 fill #161B22@0.92
        private static readonly Color WinStroke = new Color(0x6B / 255f, 0x62 / 255f, 0x51 / 255f, 0.80f); // 창 stroke #6B6251@0.80 1px
        private static readonly Color ChipFill = new Color(0xD4 / 255f, 0xB4 / 255f, 0x7B / 255f, 0.13f);  // BOSS칩 fill #D4B47B@0.13
        private static readonly Color ChipStroke = new Color(0xD4 / 255f, 0xB4 / 255f, 0x7B / 255f, 0.35f); // BOSS칩 stroke #D4B47B@0.35 1px
        private static readonly Color ChipText = new Color(0xE3 / 255f, 0xC5 / 255f, 0x8F / 255f, 1f);     // 'BOSS' #E3C58F
        private static readonly Color NameText = new Color(0xF0 / 255f, 0xF6 / 255f, 0xFC / 255f, 1f);     // 이름 #F0F6FC
        private static readonly Color LvChipFill = new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 0.12f); // Lv칩 fill #58A6FF@0.12
        private static readonly Color LvText = new Color(0x8C / 255f, 0xC2 / 255f, 0xFF / 255f, 1f);       // 'Lv.N' #8CC2FF
        private static readonly Color BarTrackFill = new Color(0x1F / 255f, 0x24 / 255f, 0x2C / 255f, 1f); // 트랙 fill #1F242C
        private static readonly Color BarTrackStroke = new Color(0x4F / 255f, 0x59 / 255f, 0x64 / 255f, 1f); // 트랙 stroke #4F5964 1px
        private static readonly Color BarFillColor = new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 1f); // 필 #58A6FF 단일(원장 GRAD — 스펙 §A3 본 라운드 단일 시작, 다음 라운드 튜닝 여지)
        private static readonly Color GlossColor = new Color(1f, 1f, 1f, 0.20f);                           // 광택 #FFFFFF@0.20

        // ===== 레퍼런스 =====
        private readonly VisualElement _bossChip;
        private readonly Label _bossChipLabel;
        private readonly Label _nameLabel;
        private readonly VisualElement _lvChip;
        private readonly Label _lvChipLabel;
        private readonly VisualElement _barTrack;
        private readonly VisualElement _hpFill;
        private readonly VisualElement _gloss;

        // ===== 바인딩 상태 =====
        private bool _hudVisible;
        private float _lastRootW = -1f;
        private string _lastName;
        private string _lastLevel;
        private float _lastFillW = -1f;

        private BossHudUTK() : base("BOSS HUD", new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            // ── 창 크롬(371:58) — Frameless 후 재정의(타이틀바/닫기 버튼 미설치 계약) ──
            style.backgroundColor = new StyleColor(WinFill);
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1f;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = new StyleColor(WinStroke);
            SetRadius(this, WinRadius);
            style.overflow = Overflow.Hidden;
            pickingMode = PickingMode.Ignore;   // [272차] HUD — 게임 월드 클릭 통과(조작 경로 없음)

            // _content를 절대 배치 기준으로(패널-로컬 좌표 = 원장 좌표 직결 — EventVideoPanelUTK 선례)
            _content.style.position = Position.Absolute;
            _content.style.left = 0f; _content.style.top = 0f; _content.style.right = 0f; _content.style.bottom = 0f;
            _content.pickingMode = PickingMode.Ignore;

            // ── BOSS칩 @(15,12) 42×24 r4 — fill #D4B47B@0.13 / stroke #D4B47B@0.35 1px / 'BOSS' 10px bold #E3C58F ──
            //   좌우 여백 15 = (480−450)/2(체력바 좌우 정렬 기준) 근사, 상단 여백 12 근사(원장 좌표 미기재 분).
            _bossChip = MakeBox("BossChip", 15f, 12f, ChipW, ChipH);
            _bossChip.style.backgroundColor = new StyleColor(ChipFill);
            SetBorder(_bossChip, 1f, ChipStroke);
            SetRadius(_bossChip, ChipRadius);
            _bossChipLabel = MakeLabel("BossChipLabel", "BOSS", 10f, ChipText);
            _bossChipLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bossChipLabel.style.left = 0f; _bossChipLabel.style.right = 0f;
            _bossChipLabel.style.top = 0f; _bossChipLabel.style.bottom = 0f;
            _bossChipLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _bossChip.Add(_bossChipLabel);
            _content.Add(_bossChip);

            // ── 이름 @(65,12) 18px bold #F0F6FC — 기본 개체명 바인딩('숲의 지배자·회색송곳니'는 원장 샘플) ──
            //   x 65 = 칩 우측 15+42+8 근사, 폭 = Lv칩 좌측(422) − 8 간격까지 349.
            _nameLabel = MakeLabel("BossName", "", 18f, NameText);
            _nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _nameLabel.style.left = 65f; _nameLabel.style.top = 12f;
            _nameLabel.style.width = 349f; _nameLabel.style.height = ChipH;
            _nameLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            _nameLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _content.Add(_nameLabel);

            // ── Lv칩 @(422,13) 43×22 r4 — fill #58A6FF@0.12 / 'Lv.N' 12px bold #8CC2FF ──
            //   x 422 = 480 − 15(우여백) − 43 우측 정렬 근사.
            _lvChip = MakeBox("BossLvChip", 422f, 13f, LvChipW, LvChipH);
            _lvChip.style.backgroundColor = new StyleColor(LvChipFill);
            SetRadius(_lvChip, LvChipRadius);
            _lvChipLabel = MakeLabel("BossLvChipLabel", "", 12f, LvText);
            _lvChipLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lvChipLabel.style.left = 0f; _lvChipLabel.style.right = 0f;
            _lvChipLabel.style.top = 0f; _lvChipLabel.style.bottom = 0f;
            _lvChipLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _lvChip.Add(_lvChipLabel);
            _content.Add(_lvChip);

            // ── 체력바 @(15,47) 450×16 r8 — 트랙 fill #1F242C + stroke #4F5964 1px ──
            _barTrack = MakeBox("BossHpTrack", 15f, 47f, BarW, BarH);
            _barTrack.style.backgroundColor = new StyleColor(BarTrackFill);
            SetBorder(_barTrack, 1f, BarTrackStroke);
            SetRadius(_barTrack, BarTrackRadius);
            _barTrack.style.overflow = Overflow.Hidden;   // r8 트랙 코너 클립
            _content.Add(_barTrack);

            // 필 — r6 #58A6FF 단일(원장 GRAD — 스펙 §A3: 본 라운드는 트랙-필 원장 스케일만 검증, 필 색 단일 시작).
            //   인셋 2 — 원장 스케일 역산(75% → 334.5) = 내폭 446(450−2×2) 기준. 필 높이 12·r6 = 자기높이/2 pill.
            _hpFill = new VisualElement { name = "BossHpFill" };
            _hpFill.style.position = Position.Absolute;
            _hpFill.style.left = 2f; _hpFill.style.right = 2f;
            _hpFill.style.top = 2f; _hpFill.style.bottom = 2f;
            _hpFill.style.width = 0f;
            _hpFill.style.backgroundColor = new StyleColor(BarFillColor);
            SetRadius(_hpFill, BarFillRadius);
            _hpFill.pickingMode = PickingMode.Ignore;
            _barTrack.Add(_hpFill);

            // 하단 광택 326.5×1.0 #FFFFFF@0.20 — 필 상단 하이라이트 라인(트랙 내 좌 인셋 4·상단 2 근사,
            //   폭 326.5 = 원장 실측치 — 75% 필 334.5보다 8 좁은 광택 대역).
            _gloss = MakeBox("BossHpGloss", 4f, 2f, GlossW, GlossH);
            _gloss.style.backgroundColor = new StyleColor(GlossColor);
            _barTrack.Add(_gloss);

            // 기본 숨김 — 표출은 Updater 교전 폴링이 유일 제어 경로(자동 제어만 계약)
            style.display = DisplayStyle.None;
            style.left = 0f;
            style.top = TopY;
        }

        // ===== 생명주기(FishingUTK Ensure+Updater 선례) =====

        /// <summary>싱글턴 + 교전 폴링 Updater 보장(멱등).</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new BossHudUTK();
            var go = new GameObject("BossHudUTK_UPD");
            // [272차] EditMode 가드 — DontDestroyOnLoad는 에디터 컨텍스트 예외(UTKWindowManager.Ensure [254차 P-4 후속2] 선례).
            if (Application.isPlaying)
                UnityEngine.Object.DontDestroyOnLoad(go);
            var updater = go.AddComponent<Updater>();
            updater.hud = _instance;
        }

        /// <summary>[272차] 전 씬 자가부트 — FishingUTK/HUDUTK 선례(GameSetup 미경유 씬에서도 폴링 보장).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => Ensure();

        /// <summary>[272차] HUD 표출 — UTKWindowManager.Register 의도적 우회(기존 창 위계 무간섭 계약):
        ///   ① ESC 스택 미편입(ESC 미설치 — 자동 제어만, ESC가 교전 HUD를 닫지 않음)
        ///   ② AnyWindowOpen 게이트 오염 방지(Register는 플래그를 무조건 true로 — NameplateOverlayUTK U8 전체 숨김
        ///      게이트·상호작용 스테이션 등 다수 판정이 오염됨)
        ///   ③ 창 배타 발화 방지(persistent CoGroup과 무관하게 Register 자체가 간섭 — FishingUTK와 달리
        ///      교전 중 다른 창/이름표가 살아있어야 하므로 게이트 오염이 즉시 유해).
        ///   대신 display 전환 + BringToFront + 그림자 비활성만 수행(자동 제어 전용 경로).</summary>
        public void ShowHud()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            ApplyPlacement();
            style.display = DisplayStyle.Flex;
            BringToFront();
            DisableWindowShadow();   // [272차] 원장 토큰 외 장식 배제 — HUD 창 그림자 미사용(멱등)
            _hudVisible = true;
        }

        /// <summary>[272차] HUD 숨김(즉시) — Register 우회 경유 Unregister 불필요(스택 미편입).</summary>
        public void HideHud()
        {
            _hudVisible = false;
            style.display = DisplayStyle.None;
            _hpFill.style.width = 0f;       // 다음 교전 시 잔상 방지
            _lastFillW = -1f;
            _lastName = null;
            _lastLevel = null;
        }

        /// <summary>표시 여부(UTKWindowBase.IsOpen과 별개 — Register 우회로 _isOpen을 쓰지 않는다).</summary>
        public bool IsHudVisible => _hudVisible;

        // ===== 배치(상단 중앙 — 다른 HUD와 겹침 금지 위계 준용) =====
        private void ApplyPlacement()
        {
            float rootW = parent != null ? parent.worldBound.width : 0f;
            if (Mathf.Abs(rootW - _lastRootW) < 0.5f) return;   // 스타일 체멀 방지 — 폭 변화 시만 재계산
            _lastRootW = rootW;
            style.left = rootW > WinW ? (rootW - WinW) * 0.5f : 0f;
            style.top = TopY;
        }

        // ===== 교전 판정 + 바인딩 =====

        /// <summary>
        /// [272차] 교전 대상 평가 — PlayerCombat.CurrentTarget(자동 조준/공격 대상 = 현재 교전 대상 소스)이
        /// 태그 Boss/Lord(StealthAssassination.cs:215 CompareTag 판별 선례)이면서 생존(전투 상태)일 때 true.
        /// 이름·레벨·HP는 NameplateOverlayUTK 몬스터/영주 바인딩 동일 소스에서 해석한다.
        /// </summary>
        private bool TryEvaluateEngagement(out string entityName, out string levelText, out float hpRatio)
        {
            entityName = null;
            levelText = "Lv.?";
            hpRatio = 0f;

            var combat = PlayerCombat.Instance;
            if (combat == null) return false;
            ProjectName.Systems.IDamageable target = combat.CurrentTarget;   // 교전 대상 소스(자동 조준 선택 적)
            if (target == null || !target.IsAlive) return false;   // 전투 상태 게이트 — 대상 부재/사망 시 미표출

            MonoBehaviour targetBehaviour = target as MonoBehaviour;   // PlayerCombat.UpdateTargetState 선례
            if (targetBehaviour == null) return false;
            GameObject targetGo = targetBehaviour.gameObject;
            if (!ShouldShow(target.IsAlive, targetGo.tag)) return false;   // 태그 판정(Boss/Lord — 순수 헬킨 경유)

            // 이름/레벨 소스 해석 — NameplateOverlayUTK 몬스터(AnimalAI)·영주(InvadedLordEncounter) 바인딩 계열 재사용
            AnimalAI ai = targetGo.GetComponentInParent<AnimalAI>();
            if (ai != null)
            {
                entityName = ResolveMonsterDisplayName(ai);
                levelText = ResolveMonsterLevelText(ai);   // MonsterLevelManager.GetLevelDisplay "Lv." 파싱 선례
            }
            else
            {
                InvadedLordEncounter lord = targetGo.GetComponentInParent<InvadedLordEncounter>();
                entityName = lord != null ? lord.LordName : targetGo.name;   // 영주=LordName, 기타=개체명 폴백
                levelText = "Lv.?";   // 영주는 레벨 데이터 부재 — 구 ResolveLevelText 폴백 문자열 계승
            }

            hpRatio = target.MaxHP > 0f ? Mathf.Clamp01(target.CurrentHP / target.MaxHP) : 0f;
            return true;
        }

        /// <summary>바인딩 적용 — 이름/레벨/HP 폭 변경 시만 스타일 갱신(프레임 GC·체멀 최소).</summary>
        private void ApplyBinding(string entityName, string levelText, float hpRatio)
        {
            if (!string.Equals(entityName, _lastName, StringComparison.Ordinal))
            {
                _lastName = entityName;
                _nameLabel.text = entityName ?? "-";
            }
            if (!string.Equals(levelText, _lastLevel, StringComparison.Ordinal))
            {
                _lastLevel = levelText;
                _lvChipLabel.text = levelText;
            }
            float fillW = FillWidthForRatio(hpRatio);
            if (Mathf.Abs(fillW - _lastFillW) >= 0.5f)
            {
                _lastFillW = fillW;
                _hpFill.style.width = fillW;
            }
        }

        /// <summary>몬스터 표시명 — NameplateOverlayUTK.ResolveDisplayName 동일 계약(MonsterDatabase.displayName).</summary>
        private static string ResolveMonsterDisplayName(AnimalAI ai)
        {
            string id = ai != null ? ai.MonsterId : null;
            if (string.IsNullOrEmpty(id)) return "?";
            MonsterDef def = MonsterDatabase.Get(id);
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            return id;
        }

        /// <summary>몬스터 레벨 표기 — NameplateOverlayUTK.ResolveLevelText 선례(GetLevelDisplay → "Lv." 이후 절취).</summary>
        private static string ResolveMonsterLevelText(AnimalAI ai)
        {
            MonsterLevelManager mgr = MonsterLevelManager.Instance;
            if (mgr == null || ai == null) return "Lv.?";
            string raw = mgr.GetLevelDisplay(ai.Level);   // "🟢 Lv.5"
            int idx = raw.IndexOf("Lv.", StringComparison.Ordinal);
            return idx >= 0 ? raw.Substring(idx) : raw;
        }

        // ===== 순수 판정/스케일 헬퍼(EditMode 행동 검증 대상 — EventVideoPanelUTK 선례) =====

        /// <summary>순수 판정 — 보스/영주 태그(StealthAssassination.cs:215 CompareTag 선례의 문자열 등가).</summary>
        public static bool IsBossOrLordTag(string tag)
            => tag == "Boss" || tag == "Lord";

        /// <summary>순수 판정 — 표출 조건: 교전 대상 생존(전투 상태) && 태그 Boss/Lord. 그 외 숨김(즉시).</summary>
        public static bool ShouldShow(bool engagedTargetAlive, string targetTag)
            => engagedTargetAlive && IsBossOrLordTag(targetTag);

        /// <summary>순수 스케일 — 체력바 필 폭 = 비율×(BarW−4) 내폭 446 기준([272차] 트랙-필 원장 스케일 계약: 75% → 334.5/450).</summary>
        public static float FillWidthForRatio(float ratio)
        {
            float r = Mathf.Clamp01(ratio);
            return r * (BarW - 4f);   // [272차] 내폭 446(450−2×2 필 인셋) 기준 — 원장 75% 필 334.5 역산 스케일
        }

        /// <summary>순수 포맷 — 'Lv.N'(N=레벨 값 — A1 배지와 동일 이원화 형식).</summary>
        public static string FormatLevelText(int level) => "Lv." + level;

        // ===== 교전 폴링 Updater(FishingUTK 선례 — 시스템 상태 연동 자동 개폐) =====
        private class Updater : MonoBehaviour
        {
            public BossHudUTK hud;

            private void Update()
            {
                if (hud == null) return;
                var root = UIToolkitBootstrap.UIRoot;
                if (root == null) return;                       // UIRoot 미준비 씬(GNB 등) — 조용히 대기
                if (hud.parent == null)
                    root.Add(hud);

                // [272차] 메뉴 개방 게이트 — NameplateOverlayUTK U8 게이트 선례(창 열리면 HUD 숨김, 겹침 금지 위계)
                if (ProjectName.Core.UITransitionState.AnyWindowOpen)
                {
                    if (hud.IsHudVisible) hud.HideHud();
                    return;
                }

                bool shouldShow = hud.TryEvaluateEngagement(out string entityName, out string levelText, out float hpRatio);
                if (shouldShow && !hud.IsHudVisible)
                    hud.ShowHud();
                else if (!shouldShow && hud.IsHudVisible)
                    hud.HideHud();                               // 그 외 숨김(즉시)

                if (hud.IsHudVisible)
                {
                    hud.ApplyPlacement();                        // 상단 중앙 유지(해상도 변화 대응 — 폭 변화 시만 갱신)
                    hud.ApplyBinding(entityName, levelText, hpRatio);
                }
            }

            private void OnDestroy()
            {
                if (hud != null)
                    hud.RemoveFromHierarchy();
            }
        }

        // ===== 조립 헬퍼(EventVideoPanelUTK 동일 어휘) =====
        private static VisualElement MakeBox(string name, float x, float y, float w, float h)
        {
            var ve = new VisualElement { name = name };
            ve.style.position = Position.Absolute;
            ve.style.left = x; ve.style.top = y;
            ve.style.width = w; ve.style.height = h;
            ve.pickingMode = PickingMode.Ignore;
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
