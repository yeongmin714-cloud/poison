using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [247차] 테스트 전용 패널 — 하루 스킵 토글 + 창고 열기(Test_24_TerritoryProduction 전용).
    /// ⚠ 테스트 전용 장치 — HUDUTK/창고 창과 달리 Figma 정합 대상 아님(좌상단 소형 패널).
    ///
    ///  하루 스킵 = TimeManager 실제 진행 경로:
    ///   OnDayStart는 Update의 IsDay(06~18) 전이 감지(:228-232)로만 발화한다 — 낮 중 GameTime을
    ///   다음 날 06시로 직행 점프하면 전이가 없어 OnDayStart가 누락된다(실측 원인).
    ///   그래서 낮 중에는 ①18:00:01로 점프(밤 진입 — OnNightStart 발화) ②1프레임 대기
    ///   ③다음 날 06:00:01로 점프(IsDay false→true 전이 — OnDayStart 발화, 급료/공물/원정 구독자 정상)의
    ///   2단계 점프로 진행한다. 밤 중에는 ③만 수행(단일 점프).
    /// </summary>
    public sealed class TestTerritoryProduction247PanelUTK : MonoBehaviour
    {
        private const string WarehouseTerritoryKey = "East_01";   // TestTerritoryProductionSetup.TerritoryKey와 동일
        private const float AutoSkipIntervalSec = 5f;   // [247차] 토글 ON — 5초 간격 자동 하루 진행
        private const float DayStartSec = 6f * 3600f + 1f;   // 06:00:01 — IsDay 전이 보장 마진(+1s)
        private const float NightStartSec = 18f * 3600f + 1f; // 18:00:01 — 밤 경계 마진(+1s)
        private const float DayLengthSec = 86400f;

        private Button _skipToggle;
        private Label _statusLabel;
        private Label _hintLabel;
        private bool _autoSkipOn;
        private Coroutine _skipLoop;
        private float _statusNextRefresh;

        /// <summary>Setup(리플렉션)이 부착 후 재호출해도 멱등(중복 AddComponent 방지).</summary>
        public static void Ensure(GameObject host)
        {
            if (host == null) return;
            if (host.GetComponent<TestTerritoryProduction247PanelUTK>() != null) return;
            host.AddComponent<TestTerritoryProduction247PanelUTK>();
        }

        private void OnEnable()
        {
            StartCoroutine(BuildUiWhenReady());
        }

        private void OnDisable()
        {
            StopAutoSkip();
        }

        private IEnumerator BuildUiWhenReady()
        {
            // UTK 루트 준비 대비 — Setup이 Ensure를 이미 호출하지만 타이밍 방어(최대 5s 재시도)
            for (int attempt = 0; attempt < 50; attempt++)
            {
                try
                {
                    var root = UIToolkitBootstrap.UIRoot;
                    if (root != null) { BuildUi(root); yield break; }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[247차][패널] UTK 루트 조회 실패(재시도 {attempt + 1}): {e.Message}");
                }
                yield return new WaitForSeconds(0.1f);
            }
            Debug.LogWarning("[247차][패널] ⚠️ UTK 루트 5초 내 미준비 — 패널 생성 포기(하루 스킵 토글 부재)");
        }

        private void BuildUi(VisualElement root)
        {
            var panel = new VisualElement();
            panel.name = "Test247Panel";
            // [247차] 테스트 전용 패널 — GitHub-dark 톤(UTKTheme 계열) 소형 카드. IStyle 4면 개별 규약 준수.
            panel.style.position = Position.Absolute;
            panel.style.left = 8f;
            panel.style.top = 8f;
            panel.style.width = 268f;
            panel.style.backgroundColor = new Color(0.086f, 0.106f, 0.133f, 0.94f); // #161B22
            panel.style.borderTopLeftRadius = 6f;
            panel.style.borderTopRightRadius = 6f;
            panel.style.borderBottomLeftRadius = 6f;
            panel.style.borderBottomRightRadius = 6f;
            panel.style.borderTopWidth = 1f;
            panel.style.borderRightWidth = 1f;
            panel.style.borderBottomWidth = 1f;
            panel.style.borderLeftWidth = 1f;
            panel.style.borderTopColor = new Color(0.18f, 0.22f, 0.28f, 1f);
            panel.style.borderRightColor = new Color(0.18f, 0.22f, 0.28f, 1f);
            panel.style.borderBottomColor = new Color(0.18f, 0.22f, 0.28f, 1f);
            panel.style.borderLeftColor = new Color(0.18f, 0.22f, 0.28f, 1f);
            // 패딩 4면 개별
            panel.style.paddingLeft = 10f;
            panel.style.paddingRight = 10f;
            panel.style.paddingTop = 8f;
            panel.style.paddingBottom = 10f;
            panel.style.flexDirection = FlexDirection.Column;

            var title = new Label("[247차] 배치 병사 생산 검증 — 테스트 전용");
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.94f, 0.96f, 0.99f, 1f);
            title.style.marginBottom = 6f;
            panel.Add(title);

            _skipToggle = UTKButton.Create("⏩ 하루 스킵: 꺼짐", ToggleAutoSkip, UTKButton.Variant.Primary);
            panel.Add(_skipToggle);

            var warehouseBtn = UTKButton.Create("📦 창고 열기/닫기(East_01)", ToggleWarehouse, UTKButton.Variant.Secondary);
            warehouseBtn.style.marginTop = 6f;
            panel.Add(warehouseBtn);

            _statusLabel = new Label("Day ? · ??:??:??");
            _statusLabel.style.color = new Color(0.7f, 0.8f, 0.9f, 1f);
            _statusLabel.style.marginTop = 8f;
            _statusLabel.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(_statusLabel);

            _hintLabel = new Label("토글 ON → 5초 간격 자동 하루 진행(클릭 시 즉시 1회). 원정 사이클은 채집/채광/사냥 병사가 저장고에 적립한다.");
            _hintLabel.style.color = new Color(0.55f, 0.6f, 0.66f, 1f);
            _hintLabel.style.whiteSpace = WhiteSpace.Normal;
            _hintLabel.style.marginTop = 2f;
            panel.Add(_hintLabel);

            root.Add(panel);
            Debug.Log("[247차][패널] ✅ 테스트 전용 패널 생성 완료 — 하루 스킵 토글 + 창고 열기(좌상단)");
        }

        private void ToggleWarehouse()
        {
            try
            {
                WarehouseWindowUTK.Toggle(WarehouseTerritoryKey);   // [247차] 저장고 UI — 품목 증가 육안 검증 진입점
                Debug.Log($"[247차][패널] 창고 창 토글 — {WarehouseTerritoryKey} (250ms 폴링 갱신 — WarehouseWindowUTK 선례)");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[247차][패널] 창고 창 토글 실패: {e.Message}");
            }
        }

        private void ToggleAutoSkip()
        {
            try
            {
                if (_autoSkipOn)
                {
                    StopAutoSkip();
                    Debug.Log("[247차] 하루 스킵 토글 — 꺼짐");
                }
                else
                {
                    _autoSkipOn = true;
                    // [247차] 토글 ON — 클릭 즉시 1회 스킵 수행 후 5초 간격 반복
                    _skipLoop = StartCoroutine(SkipOnceThenLoop());
                    Debug.Log("[247차] 하루 스킵 토글 — 켜짐(즉시 1회 + 5초 간격 자동)");
                }
                RefreshToggleLabel();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[247차][패널] 토글 실패: {e.Message}");
            }
        }

        private void StopAutoSkip()
        {
            _autoSkipOn = false;
            if (_skipLoop != null)
            {
                StopCoroutine(_skipLoop);
                _skipLoop = null;
            }
            RefreshToggleLabel();
        }

        private void RefreshToggleLabel()
        {
            if (_skipToggle != null)
                _skipToggle.text = _autoSkipOn ? "⏩ 하루 스킵: 켜짐" : "⏩ 하루 스킵: 꺼짐";
        }

        private IEnumerator SkipOnceThenLoop()
        {
            yield return SkipToNextDayStart();
            while (_autoSkipOn)
            {
                yield return new WaitForSeconds(AutoSkipIntervalSec);
                if (!_autoSkipOn) yield break;
                yield return SkipToNextDayStart();
            }
        }

        /// <summary>
        /// [247차] 하루 스킵 1회 — TimeManager 실제 진행 경로(GameTime 점프 + Update 전이 발화).
        /// 급료/공물/원정 등 OnDayStart 구독자 부작용이 정상 발화되는 "진짜 경로"만 사용한다.
        /// </summary>
        private IEnumerator SkipToNextDayStart()
        {
            var tm = TimeManager.Instance != null ? TimeManager.Instance : TimeManager.GetOrCreate();
            if (tm == null)
            {
                Debug.LogError("[247차] 하루 스킵 실패 — TimeManager 부재");
                yield break;
            }
            // [247차] IsTimeFrozen은 정적 멤버(CS0176) — 타입명 TimeManager로 한정 접근, IsSleeping만 인스턴스(tm)
            if (TimeManager.IsTimeFrozen || tm.IsSleeping)
            {
                Debug.LogWarning("[247차] 하루 스킵 보류 — 시간 동결/수면 중(실제 경로 보호)");
                yield break;
            }

            int dayBefore = tm.CurrentDay;

            // ① 낮 중이면 밤 경계(18:00:01)로 선행 점프 — IsDay 전이가 OnDayStart 발화의 유일 경로
            if (tm.IsDay)
            {
                float secondsToNight = NightStartSec - tm.GameTime;
                if (secondsToNight > 0f)
                {
                    tm.GameTime += secondsToNight;   // 당일 18:00:01 진입 — 다음 Update에서 OnNightStart
                    yield return null;               // Update 전이 감지 1프레임 확정
                }
            }

            // ② 다음 날(또는 오늘 새벽) 06:00:01까지 점프 — IsDay false→true 전이 → OnDayStart 발화
            float target = ComputeNextDayStartTime(tm.GameTime);
            float delta = target - tm.GameTime;
            if (delta > 0f)
            {
                tm.GameTime += delta;
                yield return null;               // Update에서 OnDayStart 발화 확정
            }

            Debug.Log($"[247차] Day {tm.CurrentDay} 스킵 ({dayBefore}→{tm.CurrentDay}) — TimeManager 실제 진행 경로(GameTime 점프 + IsDay 전이 발화)");
        }

        /// <summary>
        /// 다음 "낮 시작(06:00:01)"의 연속 게임초 축 좌표. 순수 함수 — 테스트 핀 대상.
        ///  gameTime &lt; 21601(새벽) → 오늘 06:00:01(일차 증가 없음, OnDayStart만 발화)
        ///  gameTime ≥ 21601(낮/밤) → 다음 날 06:00:01(일차 +1, OnDayStart 발화)
        /// </summary>
        public static float ComputeNextDayStartTime(float gameTime)
        {
            float delta = Mathf.CeilToInt((gameTime - DayStartSec) / DayLengthSec) * DayLengthSec;
            return DayStartSec + delta;
        }

        private void Update()
        {
            // 상태 라벨 폴링 — 0.5s 간격(창고 창 250ms 폴링 선례의 절반 빈도, 테스트용이라 충분)
            if (_statusLabel == null || Time.unscaledTime < _statusNextRefresh) return;
            _statusNextRefresh = Time.unscaledTime + 0.5f;
            try
            {
                var tm = TimeManager.Instance;
                var gts = GuardTaskSystem.Instance;
                if (tm != null)
                {
                    string cycle = gts != null && gts.IsCycleRunning ? "원정 진행 중" : "원정 대기";
                    string skip = _autoSkipOn ? $"자동 스킵 켜짐({AutoSkipIntervalSec:0}s)" : "자동 스킵 꺼짐";
                    _statusLabel.text = $"Day {tm.CurrentDay} · {tm.GetFormattedTime()} · {cycle} · {skip}";
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[247차][패널] 상태 갱신 실패: {e.Message}");
            }
        }
    }
}
