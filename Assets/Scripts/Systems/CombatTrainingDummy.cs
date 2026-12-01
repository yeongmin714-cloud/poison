using System.Collections;
using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [연습더미] 실내 전투 부트용 최소 공격 연습 더미 — 기둥 프리미티브 + Collider + IDamageable.
    /// 기존 훈련용 IDamageable 전무(Assets 전수 조사 실측)에 따른 신설. 맞으면 데미지가 누적되는 게
    /// 전부인 최소 기능(HP 소진 시 쓰러짐 → 자동 재기로 연습 루프 유지). PlayerCombat 좌클릭
    /// 공격 체인(자동조준/근접 스윕 폴백 → AttackTarget → TakeDamage)의 소비처 역할.
    /// PlayerCombat과 동일 ProjectName.Systems 어셈블리 — IDamageable 단일 소스 정합.
    /// </summary>
    public sealed class CombatTrainingDummy : MonoBehaviour, IDamageable
    {
        [SerializeField] private float _maxHP = 100f;

        private float _currentHP;
        private bool _down;
        private Collider _hitCollider;

        public float MaxHP => _maxHP;
        public float CurrentHP => _currentHP;
        public bool IsDead => _down;
        public bool IsAlive => !_down;

        /// <summary>팩토리 — 바닥 지점을 받아 기둥 더미 1기 생성(프리미티브라 메시/머티리얼 의존 없음).</summary>
        public static CombatTrainingDummy Create(Vector3 floorPoint)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "CombatTrainingDummy";
            // 프리미티브 원기둥(직경 1×높이 2, 중심 피벗) → 반경 0.3/높이 1.6 기둥. 바닥 지점 + 반높이.
            go.transform.localScale = new Vector3(0.6f, 0.8f, 0.6f);
            go.transform.position = floorPoint + new Vector3(0f, 0.8f, 0f);
            return go.AddComponent<CombatTrainingDummy>();
        }

        private void Awake()
        {
            _currentHP = _maxHP;
            _hitCollider = GetComponentInChildren<Collider>();
        }

        public void TakeDamage(DamageInfo info)
        {
            TakeDamage(info.amount, info.knockback, info.type.ToString());
        }

        public void TakeDamage(float amount, Vector3 hitDirection, string weaponType = "melee")
        {
            if (_down) return;
            _currentHP = Mathf.Max(0f, _currentHP - amount);
            Debug.Log($"[CombatTrainingDummy] 피해 {amount:0}({weaponType}) → HP {_currentHP:0}/{_maxHP:0}");
            if (_currentHP <= 0f)
                Collapse();
        }

        /// <summary>HP 소진 — 콜라이더 비활성 + 쓰러짐 회전 후 4초 뒤 자동 재기(HP/자세 복원).</summary>
        private void Collapse()
        {
            _down = true;
            if (_hitCollider != null) _hitCollider.enabled = false;
            transform.Rotate(70f, 0f, 0f, Space.Self);
            Debug.Log("[CombatTrainingDummy] 더미 쓰러짐 — 4초 후 재기");
            StartCoroutine(ReviveAfterDelay());
        }

        private IEnumerator ReviveAfterDelay()
        {
            yield return new WaitForSeconds(4f);
            transform.rotation = Quaternion.identity;
            if (_hitCollider != null) _hitCollider.enabled = true;
            _currentHP = _maxHP;
            _down = false;
        }
    }
}
