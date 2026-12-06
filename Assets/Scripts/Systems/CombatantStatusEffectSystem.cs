// ============================================================================
// [257차 P-A] 전투원(병사/몬스터) 상태이상 시스템 (2026-12-04 257차 라운드 — docs/257_ROUND_SPEC.md Task A-2)
//  · 플레이어 상태이상(PlayerStatusEffectSystem 492행)은 전체 static 싱글톤 — 병사/몬스터는 다수 존재하므로
//    인스턴스 저장소로 일반화한 컴포넌트(스펙 2번 항목).
//  · API 시그니처 체계는 static Player API(AddEffect/RemoveEffect/HasEffect/GetRemainingSeconds/
//    GetDurationSeconds/GetActiveEffects/OnChanged)와 동일 — 인스턴스 멤버로 승격(부착 대상별 상태).
//  · 부착 경로(모두 멱등 Ensure): GuardPlaceholder.Awake(스폰 전 수렴 — GuardManager:395 AddComponent 실측) +
//    MonsterSpawner.CreateMonster(몬스터 스폰 유일 funnel — :518 AnimalAI 부착 실측) + 가스/폭탄 부여 확장부.
//  · DoT: Burn/Poisoning = 초당 피해 → 부착 대상 IDamageable.TakeDamage — 수치는 가스/폭탄 기존 계약 참조:
//    PoisoningDps 1.5·BurnDps 5 = PlayerStatusEffectSystem §2 DOT 원장(가스 중독 12s·폭탄 화상 4s 부여와
//    동일 수치 체계 — 1초 주기 강틱 규약도 선례 승계).
//  · Daze/Slowness = 이동속도 계수(Getter로 제공) — GuardPlaceholder 속도 산식 1점 훅이 소비(전면 리스타일 금지).
//  · PlayerStatusEffectSystem 무수정 계약 — 본 파일은 원장을 참조만 하고 시그니처/동작을 변경하지 않음.
// ============================================================================

using System;
using System.Collections.Generic;
using ProjectName.Core;
using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [257차 P-A] 전투원 상태이상 — 인스턴스 저장소(Dictionary) + 틱(Update deltaTime) + DoT + 이동 계수 Getter.
    /// EditMode 계약: AddComponent 시 Awake 미호출 규약 — 상태는 필드 초기자로 완전 자립(정적 의존 없음).
    /// </summary>
    public class CombatantStatusEffectSystem : MonoBehaviour
    {
        // ── [257차 P-A] 핵심 API — static Player API와 동일 시그니처 체계(인스턴스 승격) ──

        /// <summary>추가/제거/만료 시 1회 발화(Task B 미니 인디케이터 구독 보조) — 멱등 갱신(재추가) 시 미발화.</summary>
        public event Action OnChanged;

        /// <summary>상태이상 추가 — 멱등. 이미 활성이면 remaining/duration 갱신(중첩 아님), 신규 추가 시 OnChanged.</summary>
        public void AddEffect(StatusEffectId id, float duration)
        {
            if (duration <= 0f) duration = 5f; // 방어 — 명시 지속 누락 시 5초 폴백(PlayerStatusEffectSystem 폴백 선례)
            if (_effects.TryGetValue(id, out var existing))
            {
                existing.Remaining = duration;
                existing.Duration = duration;
                return;   // 멱등 갱신 — OnChanged 미발화(원장 규약 승계)
            }
            _effects[id] = new EffectState { Remaining = duration, Duration = duration };
            _activeOrder.Add(id);
            NotifyChanged();
        }

        /// <summary>수동 해제(공용 치료 경로 대비) — 비활성 해제 무시(멱등), 해제 시 OnChanged.</summary>
        public void RemoveEffect(StatusEffectId id) => Deactivate(id);

        /// <summary>활성 여부.</summary>
        public bool HasEffect(StatusEffectId id) => _effects.ContainsKey(id);

        /// <summary>남은 시간(초) — 비활성 시 0.</summary>
        public float GetRemainingSeconds(StatusEffectId id) => _effects.TryGetValue(id, out var s) ? s.Remaining : 0f;

        /// <summary>현재 구간 전체 지속(초) — 비활성 시 0.</summary>
        public float GetDurationSeconds(StatusEffectId id) => _effects.TryGetValue(id, out var s) ? s.Duration : 0f;

        /// <summary>활성 목록 — 추가 순 스냅샷(원장 GetActiveEffects 선례).</summary>
        public IReadOnlyList<StatusEffectId> GetActiveEffects() => new List<StatusEffectId>(_activeOrder);

        /// <summary>이동속도 계수 — Daze/Slowness 다중 활성 시 최소값, 비활성 1. GuardPlaceholder 속도 훅이 소비.</summary>
        public float GetMoveSpeedMultiplier()
        {
            float m = 1f;
            if (HasEffect(StatusEffectId.Slowness)) m = Mathf.Min(m, SlownessMoveMultiplier);
            if (HasEffect(StatusEffectId.Daze)) m = Mathf.Min(m, DazeMoveMultiplier);
            return m;
        }

        // ── [257차 P-A] 계약 부여 헬퍼 — 가스/폭탄 확장부가 소비(수치 단일 소스) ──

        /// <summary>가스 독 계약 부여 — Poisoning 12s + Daze 8s(GasCloudLauncher 플레이어 분기 원장과 동일 수치).</summary>
        public void AddPoisonGasContract()
        {
            AddEffect(StatusEffectId.Poisoning, 12f);
            AddEffect(StatusEffectId.Daze, 8f);
        }

        /// <summary>폭탄 화상 계약 부여 — Burn 4s(Bomb Molotov 플레이어 분기 원장과 동일 수치).</summary>
        public void AddBurnBombContract()
        {
            AddEffect(StatusEffectId.Burn, 4f);
        }

        // ── [257차 P-A] 멱등 Ensure — 부착(자동 부착 경로 + 부여 확장 경로 공용) ──

        /// <summary>대상 GameObject에 멱등 부착 — 기존 컴포넌트 재사용, 없을 때만 AddComponent. 대상 null이면 null.</summary>
        public static CombatantStatusEffectSystem Ensure(GameObject target)
        {
            if (target == null) return null;
            var fx = target.GetComponent<CombatantStatusEffectSystem>();
            if (fx != null) return fx;
            return target.AddComponent<CombatantStatusEffectSystem>();
        }

        /// <summary>대상의 이동 계수 조회 편의 — 미부착/부착 대상 아님(preview 단계)이면 1. GuardPlaceholder 훅 단일 소스.</summary>
        public static float MoveSpeedMultiplierOf(GameObject target)
        {
            var fx = target != null ? target.GetComponent<CombatantStatusEffectSystem>() : null;
            return fx != null ? fx.GetMoveSpeedMultiplier() : 1f;
        }

        // ── [257차 P-A] 수치(가스/폭탄 기존 계약 참조 — 원장 주석 유지) ──

        private const float PoisoningDps = 1.5f;  // PlayerStatusEffectSystem §2 PoisoningDps 원장 — 가스 중독 계약 수치 체계
        private const float BurnDps = 5f;         // PlayerStatusEffectSystem §2 BurnDps 원장 — 폭탄 화상 계약 수치 체계
        private const float DazeMoveMultiplier = 0.6f;    // 신규 상수 — Play 체감 후 트림 대상(상수만 수정, 원장 수치 규약 선례)
        private const float SlownessMoveMultiplier = 0.5f; // PlayerStatusEffectSystem.SlownessSpeedPenalty 주석 원장(BuffManager "Slowness" 0.5 선례)
        private const string DotWeaponType = "status";    // 원장 DotWeaponType 선례 — GasHitHelper.IsGasWeaponType 미일치로 경직 재발화 없음

        private sealed class EffectState
        {
            public float Remaining;  // 남은 초
            public float Duration;   // 현재 구간 전체 지속(분모)
            public float DotTimer;   // DoT 1초 주기 누적기
        }

        private readonly Dictionary<StatusEffectId, EffectState> _effects = new Dictionary<StatusEffectId, EffectState>();
        private readonly List<StatusEffectId> _activeOrder = new List<StatusEffectId>(); // 추가 순 보존
        private readonly List<StatusEffectId> _expiredScratch = new List<StatusEffectId>(); // 프레임 내 만료 스캐치
        private IDamageable _damageable;   // DoT 대상 — 부착 대상 루트 IDamageable(병사=GuardPlaceholder / 몬스터=AnimalAI)

        private void Update() => Tick(Time.deltaTime);

        /// <summary>유일 시간 주입부 — EditMode(Time.deltaTime=0) 제약과 분리된 순수 훅(테스트는 직접 주입).</summary>
        internal void Tick(float dt)
        {
            if (dt <= 0f) return;   // 일시정지/EditMode 안전(원장 TickCore 선례)
            TickDurations(dt);
            TickDots(dt);
        }

        private void TickDurations(float dt)
        {
            // 역방향 순회 — 만료 판정은 스캐치에 모아 루프 밖에서 일괄 해제(원장 TickDurations 선례)
            for (int i = _activeOrder.Count - 1; i >= 0; i--)
            {
                if (!_effects.TryGetValue(_activeOrder[i], out var state)) continue;
                state.Remaining -= dt;
                if (state.Remaining <= 0f) _expiredScratch.Add(_activeOrder[i]);
            }
            for (int i = 0; i < _expiredScratch.Count; i++)
                Deactivate(_expiredScratch[i]);
            _expiredScratch.Clear();
        }

        private void TickDots(float dt)
        {
            TickDotOne(StatusEffectId.Poisoning, PoisoningDps, dt);
            TickDotOne(StatusEffectId.Burn, BurnDps, dt);
        }

        private void TickDotOne(StatusEffectId id, float dps, float dt)
        {
            if (!_effects.TryGetValue(id, out var state)) return; // DoT 없는 종류 — 무시
            state.DotTimer += dt;
            while (state.DotTimer >= 1f) // [257차 P-A] 1초 주기 강틱 — 원장(§1 DOT 틱 규약) 선례 승계
            {
                state.DotTimer -= 1f;
                DealDot(dps);
            }
        }

        private void DealDot(float dps)
        {
            if (_damageable == null) _damageable = GetComponentInParent<IDamageable>();
            if (_damageable == null) return; // 대상 부재 — 조용히 스킵(편의 경로 안전)
            // hitDirection=zero — 순수 대미지(넉백 분기 미진입, 원장 DealDot 선례).
            _damageable.TakeDamage(dps, Vector3.zero, DotWeaponType);
        }

        private void Deactivate(StatusEffectId id)
        {
            if (!_effects.Remove(id)) return; // 비활성 해제 무시(멱등)
            _activeOrder.Remove(id);
            NotifyChanged();
        }

        /// <summary>구독자 예외가 만료/DoT 흐름을 끊지 않도록 흡수(원장 NotifyChanged 선례).</summary>
        private void NotifyChanged()
        {
            try { OnChanged?.Invoke(); }
            catch (Exception ex) { Debug.LogWarning($"[CombatantStatusEffectSystem] OnChanged 구독자 예외 흡수: {ex.Message}"); }
        }

        /// <summary>테스트 전용 리셋 — EditMode 상태 격리. 런타임 경로에서 호출 금지(원장 선례).</summary>
        internal void ResetForTest()
        {
            _effects.Clear();
            _activeOrder.Clear();
            _expiredScratch.Clear();
            _damageable = null;
            OnChanged = null;
        }
    }
}
