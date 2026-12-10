using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// P4 은신 클로ak VFX — [269차 C] 파티클 전면 철수 후의 SFX/재안착 홀더.
    ///
    /// 사용자 지시(269차): "은신 시 플레이어 주변 초록색 파티클 → 전부 제거".
    /// 프리팹 인스턴스 경로와 절차 폴백 셰이머 경로 양쪽 생성이 철수됐다. 디스크 에셋
    /// (Resources/FX/Cloak/StealthCloak.prefab)은 비수정(asset-only 계약 — 런타임 경로만 변경).
    /// 263차 쉘 스파클 후보정 계약은 파티클 부재 계약으로 승계(StealthCloakRetune263Tests 진화).
    ///
    /// 동작:
    /// - Attach(player): 파티클 없는 빈 루트(RootName)를 플레이어 자식으로 구성(위치 원점).
    /// - Detach(player): 클로ak 오브젝트 제거.
    /// - SFX: 은신 진입 시 루프 SFX 1개 유지(Vefects 원본 wav는 Resources 밖이라
    ///   Resources/FX/Cloak/StealthCloakLoop.wav 복사본 사용. 로드 불가 시 SFX 스킵 — 주석 대안).
    /// - 60s 재안착(CloakReanchor) 유지 — 은신 유지 중 자가 수명 갱신(SFX 지속 담당).
    /// - 모든 실패는 격리(1회 경고)되며 은신 코어 로직에 영향 없음.
    /// </summary>
    public static class StealthCloakFX
    {
        const string LoopSfxPath = "FX/Cloak/StealthCloakLoop";
        const string RootName = "StealthCloakFX_Root";
        const float ReanchorSeconds = 60f;

        // [269차 C] 263차 쉘 스파클 후보정 상수·경로군은 파티클 철수로 무용화 — 일괄 제거.
        //   후보정 대상(프리팹 파편)과 폴백(절차 셰이머) 생성부가 모두 없어졌으므로 튜닝값 소유자 부재.

        static bool _warnedOnce;

        /// <summary>플레이어에게 은신 클로ak VFX를 부착합니다. 실패해도 게임 로직에 영향 없음.</summary>
        public static void Attach(GameObject player)
        {
            try
            {
                AttachInternal(player);
            }
            catch (System.Exception e)
            {
                WarnOnce($"[StealthCloakFX] 클로ak VFX 부착 실패 (은신 자체에는 영향 없음): {e.Message}");
            }
        }

        /// <summary>플레이어의 은신 클로ak VFX를 제거합니다.</summary>
        public static void Detach(GameObject player)
        {
            try
            {
                if (player == null || player.transform == null) return;
                var t = player.transform;
                for (int i = t.childCount - 1; i >= 0; i--)
                {
                    var child = t.GetChild(i);
                    if (child != null && child.name == RootName)
                        if (Application.isPlaying) Object.Destroy(child.gameObject);
                        else Object.DestroyImmediate(child.gameObject);   // [269차] EditMode 멱등 판정 경로 — 재부착 단일 루트 계약
                }
            }
            catch (System.Exception e)
            {
                WarnOnce($"[StealthCloakFX] 클로ak VFX 해제 실패 (무시 가능): {e.Message}");
            }
        }

        static void AttachInternal(GameObject player)
        {
            if (player == null) return;

            // 중복 부착 정리 (토글 반복/재안착 대비) — 항상 단일 인스턴스 유지
            Detach(player);

            // [269차 C] 파티클 생성 경로 전부 철수 — 프리팹 인스턴스 미생성, 절차 폴백 셰이머 제거.
            //   루트는 SFX 루프 + 재안착 홀더 전용 오브젝트(시각 요소 없음 — 은신 표시는 HUD가 담당).
            GameObject fx = new GameObject(RootName);
            fx.transform.SetParent(player.transform, false);
            fx.transform.localPosition = Vector3.zero;
            fx.transform.localRotation = Quaternion.identity;
            fx.transform.localScale = Vector3.one;

            // 자가 수명 60s + 은신 유지 중이면 재안착
            var re = fx.AddComponent<CloakReanchor>();
            re.owner = player.transform;

            // SFX: 은신 진입 루프 1개
            AttachLoopSfx(fx);
        }

        // === SFX ===

        static void AttachLoopSfx(GameObject fx)
        {
            // Vefects/Invisible VFX URP/SFX 원본 wav는 Resources 밖이라 Resources.Load 불가
            // → Resources/FX/Cloak/StealthCloakLoop.wav (SFX_Vefects_Invisible_VFX_Invisibility_Cloak_Loop_1 복사본) 사용.
            // 로드 불가 시 SFX 스킵 (은신 연출 자체는 유지).
            AudioClip clip = Resources.Load<AudioClip>(LoopSfxPath);
            if (clip == null) return; // SFX 스킵 — Resources에 루프 wav 없음

            var src = fx.GetComponent<AudioSource>();
            if (src == null) src = fx.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0.6f; // 반 3D — 플레이어 근처에서 은신 붕붕 소리
            src.volume = 0.7f;
            src.Play();
        }

        // [269차 C] 절차 폴백(청백/골드 셰이머 파티클 링) 생성부는 초록 파티클 전면 철수 지시로 제거 —
        //   생성 경로 잔존 시 폴백이 다시 파티클을 만들므로 경로 자체를 남기지 않는다.

        // === 자가 수명 60s + 재안착 ===

        static void WarnOnce(string msg)
        {
            if (_warnedOnce) return;
            _warnedOnce = true;
            Debug.LogWarning(msg);
        }

        sealed class CloakReanchor : MonoBehaviour
        {
            public Transform owner;
            float _remaining = ReanchorSeconds;

            void Update()
            {
                _remaining -= Time.deltaTime;
                if (_remaining > 0f) return;

                bool stillStealthed = StealthSystem.Instance != null && StealthSystem.Instance.IsStealthed;
                if (stillStealthed && owner != null)
                {
                    _remaining = ReanchorSeconds;
                    StealthCloakFX.Attach(owner.gameObject); // 재안착 (기존 오브젝트 교체)
                    return;
                }
                Destroy(gameObject);
            }
        }
    }
}