// ============================================================================
// [258차 Phase C] 데일리 룰렛 스케줄러 — 게임 시각 9:00 상태이상 1종 랜덤 추첨·플레이어 적용
//  · 스펙: docs/258_ROUND_SPEC.md Phase C (2026-12-05 사용자 확정 — 매일 오전 자동 발동).
//  · 훅: TimeManager.OnTimeChanged(hour, minute) — 구독/해지 선례 TimeOfDayEffects(Start/OnDestroy 경유).
//    본 시스템은 TimeManager.GetOrCreate()로 획득해 Awake에서 구독한다(자기생성 선례 — TimeManager.GetOrCreate).
//  · 발동: hour == 9 최초 도달 시 — 일차 식별자(TimeManager.CurrentDay) 가드로 1일 1회.
//    수면 스킵(SleepFor)으로 9시를 건너뛴 날은 OnTimeChanged(9, x) 자체가 없어 무발동(낙오 없음 — 스펙 명시).
//  · 랜덤: 14종 균등 확률 — 풀 표에 각 id가 정확히 1회씩 포함(균등은 구성으로 보장). 롤은
//    UnityEngine.Random.Range(0, Pool.Length) — 런타임 무작위 관행(WorldEventManager 선례),
//    결정론 검증은 PickResult(roll) 순수 함수로 분리(EditMode 주입 훅 — 63-B TickCore 선례).
//  · 흐름: 선정 → OnRouletteStarted(result) 발화 → UI 위젯 연출 → 위젯이 NotifyRouletteFinished(result) 호출
//    → PlayerStatusEffectSystem.AddEffect(result, DurationOf(result)) 적용.
//    ⚠ Systems→UI 참조 금지(asmdef 방향 계약) — 본 파일은 UI 타입을 전혀 모른다.
//  · 지속시간: 14종 상수 표(기본 균일 600초 실시간 — switch 표로 개별 조정 가능). 근거 주석은 DurationOf 참조.
//  · 세이브 연동(일차 카운터 영속화)은 별도 후속 — 본 라운드는 세션 메모리 가드까지만(스펙 §C-3).
//  · 씬 배선: 자가부트([RuntimeInitializeOnLoadMethod(AfterSceneLoad)] GetOrCreate — PlayerStatusEffectSystem
//    자가부트 선례)로 씬 오브젝트 배치 불필요 → 씬 수정(별도 승인 대상) 없음.
// ============================================================================

using System;
using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [258차 Phase C] DailyRouletteSystem — 9:00 상태이상 룰렛 발동·적용 스케줄러.
    /// UI 위젯(DailyRouletteUTK)이 구독하는 OnRouletteStarted를 발화하고, 연출 종료 통보를 받아 적용한다.
    /// </summary>
    public class DailyRouletteSystem : MonoBehaviour
    {
        public static DailyRouletteSystem Instance { get; private set; }

        // ── [258차] 발동 계약 상수 ──

        /// <summary>발동 시각 — 게임 시각 9시(사용자 확정 2026-12-05). 분 무관(9시대 최초 도달 1회).</summary>
        internal const int RouletteTriggerHour = 9;

        // ── [258차] 세션 메모리 상태(정적 — 1일 1회 가드 + 연출 완료 대기) ──

        /// <summary>마지막 발동 일차 — 세션 메모리 가드(세이브 미연동, 스펙 §C-3). MinValue = 미발동.</summary>
        private static int _lastTriggeredDay = int.MinValue;
        private static StatusEffectId _pendingResult;
        private static bool _awaitingNotify;

        private TimeManager _timeManager;

        // ── [258차] UI 위젯 발화 이벤트(UI→Systems 단방향 — 위젯이 구독) ──

        /// <summary>룰렛 선정 완료 — 위젯이 구독해 연출을 시작한다. 시스템은 UI를 참조하지 않는다.</summary>
        public static event Action<StatusEffectId> OnRouletteStarted;

        // ── [258차] 14종 균등 풀 + 순수 선정 함수 ──

        /// <summary>추첨 풀 — StatusEffectId 14종 원장(PlayerStatusEffectSystem:24) 순서 그대로.
        /// 각 id 정확히 1회 포함 → 균등 확률(구성 보장). 그림판 칸 순서도 본 순서(칸 index = (int)id).</summary>
        internal static readonly StatusEffectId[] RoulettePool =
        {
            StatusEffectId.Bleeding, StatusEffectId.Poisoning, StatusEffectId.Slowness, StatusEffectId.Exhaustion,
            StatusEffectId.Fracture, StatusEffectId.Daze, StatusEffectId.Hunger, StatusEffectId.Burn,
            StatusEffectId.Hypothermia, StatusEffectId.Terror, StatusEffectId.Infection, StatusEffectId.Weaken,
            StatusEffectId.Drunkenness, StatusEffectId.BrittleDefense
        };

        /// <summary>[258차] 균등 선정 순수 함수 — roll을 풀 길이로 랩 정규화해 조회(음수/초과 roll 안전).
        /// 런타임 롤은 Random.Range(0, RoulettePool.Length), EditMode 검증은 본 함수 직접 주입.</summary>
        internal static StatusEffectId PickResult(int roll)
        {
            int n = RoulettePool.Length;
            return RoulettePool[((roll % n) + n) % n];
        }

        // ── [258차] 지속시간 표 — 기본 균일 600초 실시간 ──

        /// <summary>룰렛 상태이상 기본 지속(초, 실시간) — 600초(10분). [258차] 스펙 §C-1 "기본 균일 600초 실시간".</summary>
        internal const float RouletteDurationSeconds = 600f;

        /// <summary>[258차] 지속시간 표 — 14종 전부 RouletteDurationSeconds(600초)로 시작.
        /// 개별 조정이 필요해지면 해당 case만 수치를 바꾼다(표 형태 유지 — 스펙 §C-1). 균일치는 전 case 동일값.</summary>
        internal static float DurationOf(StatusEffectId id)
        {
            switch (id)
            {
                case StatusEffectId.Bleeding: return RouletteDurationSeconds;
                case StatusEffectId.Poisoning: return RouletteDurationSeconds;
                case StatusEffectId.Slowness: return RouletteDurationSeconds;
                case StatusEffectId.Exhaustion: return RouletteDurationSeconds;
                case StatusEffectId.Fracture: return RouletteDurationSeconds;
                case StatusEffectId.Daze: return RouletteDurationSeconds;
                case StatusEffectId.Hunger: return RouletteDurationSeconds;
                case StatusEffectId.Burn: return RouletteDurationSeconds;
                case StatusEffectId.Hypothermia: return RouletteDurationSeconds;
                case StatusEffectId.Terror: return RouletteDurationSeconds;
                case StatusEffectId.Infection: return RouletteDurationSeconds;
                case StatusEffectId.Weaken: return RouletteDurationSeconds;
                case StatusEffectId.Drunkenness: return RouletteDurationSeconds;
                case StatusEffectId.BrittleDefense: return RouletteDurationSeconds;
                default: return RouletteDurationSeconds;
            }
        }

        // ── [258차] 싱글턴/자가부트 ──

        /// <summary>멱등 획득 — 자기생성(TimeManager.GetOrCreate 선례). EditMode DDOL 예외 방지 가드 동일.</summary>
        public static DailyRouletteSystem GetOrCreate()
        {
            if (Instance == null)
            {
                var go = new GameObject("[DailyRouletteSystem]");
                Instance = go.AddComponent<DailyRouletteSystem>();
                // [QA 수리 선례] EditMode 테스트 GetOrCreate 경로 DDOL 예외 방지 — Play 동작 불변(TimeManager 선례).
                if (Application.isPlaying)
                    DontDestroyOnLoad(go);
            }
            return Instance;
        }

        /// <summary>[258차] 자가부트 — 씬 배치 없이 세션 시작 시 생성(PlayerStatusEffectSystem 자가부트 선례).
        /// 씬 오브젝트 배선 불필요 → 씬 수정 승인 대상 회피(보고: 코드만으로 완결).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => GetOrCreate();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _timeManager = TimeManager.GetOrCreate();
            if (_timeManager != null)
            {
                _timeManager.OnTimeChanged += HandleTimeChanged;
            }
        }

        private void OnDestroy()
        {
            if (_timeManager != null)
            {
                _timeManager.OnTimeChanged -= HandleTimeChanged;   // 해지 — TimeOfDayEffects 선례
            }
            if (Instance == this)
                Instance = null;
        }

        // ── [258차] 시간 훅 ──

        /// <summary>[258차] TimeManager.OnTimeChanged 처리 — hour==9 최초 도달 시 1일 1회 발동.
        /// internal 직접 호출 경로 = EditMode 테스트 주입(63-B TickCore 선례 — AddComponent-Awake 미호출 규약).</summary>
        internal void HandleTimeChanged(int hour, int minute)
        {
            if (hour != RouletteTriggerHour)
                return;

            // 일차 식별자 — 세션 가드. Play에서는 Awake가 _timeManager를 채우고, EditMode 테스트는
            // TimeManager.Instance(GetOrCreate로 생성) 또는 0(부재 — day 0 가정)로 결정된다.
            var tm = _timeManager != null ? _timeManager : TimeManager.Instance;
            int day = tm != null ? tm.CurrentDay : 0;

            if (day == _lastTriggeredDay)
                return;   // 1일 1회 가드 — 같은 날 9시대 재도달 무발동

            _lastTriggeredDay = day;
            StartRoulette(PickResult(UnityEngine.Random.Range(0, RoulettePool.Length)));
        }

        /// <summary>[258차] 발동 — 선정 → 마커 로그 1행 → 이벤트 발화(UI 위젯이 연출). 테스트 직접 주입 허용(internal).</summary>
        internal void StartRoulette(StatusEffectId result)
        {
            _pendingResult = result;
            _awaitingNotify = true;
            // 마커 로그 — 스펙 §C-2: "[258차][Roulette] day=<n> result=<id>" 발동 시 1행.
            Debug.Log($"[258차][Roulette] day={_lastTriggeredDay} result={result}");
            OnRouletteStarted?.Invoke(result);
        }

        // ── [258차] 연출 완료 통보(UI → Systems 허용 방향) ──

        /// <summary>[258차] 위젯 연출 종료 통보 — 대기 중이고 결과가 일치할 때만 PlayerStatusEffectSystem에 적용.
        /// 이중 통보/불일치 통보는 무시(방어). 위젯 조기 닫힘 폴백 경로도 본 메서드로 수렴한다.</summary>
        public static void NotifyRouletteFinished(StatusEffectId result)
        {
            if (!_awaitingNotify)
                return;   // 대기 중 아님 — 이중 통보 무시
            if (_pendingResult != result)
            {
                Debug.LogWarning($"[258차][Roulette] 통보 불일치 무시 — pending={_pendingResult} reported={result}");
                return;
            }
            _awaitingNotify = false;
            PlayerStatusEffectSystem.AddEffect(result, DurationOf(result));
        }

        // ── [258차] 테스트 격리(63-B ResetForTest 선례) — 런타임 호출 금지 ──

        /// <summary>[258차] 테스트 전용 리셋 — 세션 가드/대기 상태/이벤트 구독 초기화. 런타임 경로 호출 금지.</summary>
        internal static void ResetForTest()
        {
            _lastTriggeredDay = int.MinValue;
            _pendingResult = default;
            _awaitingNotify = false;
            OnRouletteStarted = null;   // 구독 잔존 방지 — 테스트 간 이벤트 오염 차단(63-B 선례)
        }
    }
}
