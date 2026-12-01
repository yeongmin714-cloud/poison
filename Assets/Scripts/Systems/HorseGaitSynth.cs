// ============================================================================
// [216차 P-R2] 절차적 보행 애니 — HorseGaitSynth (신설)
//  · 배경: 214차에서 말 Animator 철수(갈색마 클립↔GLB 골격 불호환 — dRot 169°)로
//    탑승 중 걷기/질주 애니 부재 → 바인드 기준 절차적 토트(trot) 합성으로 대체.
//  · 방식: LateUpdate마다 바인드 localRotation에 회전을 "재합성"(누산 아님 — 멱등).
//    speed≈0이면 swing/fold/bob 진폭이 0으로 수렴 → 자연히 바인드 복귀(214차 정립 유지).
//  · 본 집합: 다리 8본(upper_arm/forearm/thigh/lower_leg ±L/R — W0b 프로브 3품종 공통 실측)
//    + spine.003(바디밥). HorseAmbientIdle(head/tail.002~004)과 본 집합 분리 — 충돌 없음.
//  · 토트 대각 패턴: legA(upper_arm.L + thigh.R)와 legB(upper_arm.R + thigh.L)가
//    부호 ±1(= 위상 π 차이)로 교대 — 대각 쌍 동시 전이.
//  · 축: axisLocal = bone.parent.InverseTransformDirection(horseRoot.right).normalized
//    (월드 말 오른쪽 = 다리 전후 스윙 축) — 매 프레임 재계산해 회전 추종.
//  · 본명 불일치/파괴 본은 조용히 스킵(방어). 튜닝 상수 public const 노출(Play 트림 대기).
//  · 순수 함수 StrideHz/SwingDeg/FoldBobEnvelope는 EditMode 직접 검증용.
//  · 편집만 — Unity 실행 금지(컴파일/Play 판정은 본 파일 범위 외).
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

// [216차 P-R2] EditMode 계약테스트가 internal 순수 함수(StrideHz/SwingDeg)에 접근하기 위한 핀
//   (PlayerStatusEffectSystem/NPCDialogueAdapter 어셈블리 선언 선례).
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("ProjectName.Tests.EditMode")]

namespace ProjectName.Systems
{
    /// <summary>
    /// [216차 P-R2] 절차적 보행 애니 — SpawnHorse가 AddComponent + CaptureBindPose로 배선하고,
    /// MountLocomotion.Tick이 NotifySpeed(speed)로 목표 속도를 알린다. LateUpdate가 바인드 기준으로
    /// 토트 대각 패턴(다리 스윙 + 무릎/굽 접힘 + 바디밥)을 합성한다.
    /// </summary>
    public sealed class HorseGaitSynth : MonoBehaviour
    {
        // ── 튜닝 상수(Play 트림 대기) ──
        public const float StopSpeedEps = 0.01f;      // 정지 판정 임계 — 이하면 주파수/진폭 0
        public const float WalkSpeedRef = 2.2f;       // 걷기 앵커(m/s) — HorseMountSystem.WalkSpeed 정합
        public const float GallopSpeedRef = 7.5f;     // 질주 앵커(m/s) — HorseMountSystem.GallopSpeed 정합
        public const float WalkStrideHz = 1.6f;       // 걷기 보행 주파수(Hz)
        public const float GallopStrideHz = 2.6f;     // 질주 보행 주파수(Hz)
        public const float WalkSwingDeg = 26f;        // 걷기 다리 스윙 진폭(도)
        public const float GallopSwingDeg = 38f;      // 질주 다리 스윙 진폭(도)
        public const float KneeFoldDeg = 35f;         // 무릎/굽 최대 접힘(도)
        public const float BodyBobDeg = 1.5f;         // 바디밥 최대 굴신(도)
        public const float FoldPhaseOffsetRad = 0.5f * Mathf.PI;  // 접힘 위상 선행 — 전방 스윙 구간에서 피크
        internal const float SpeedSmoothRate = 6f;    // 속도 스무딩 비율(1/초) — NotifySpeed 계약 수식
        internal const float NotifyTimeoutSec = 0.5f; // 알림 공백 감지 — 하차 후 잔존 보행 방지

        enum BoneKind { Upper, Lower, Body }

        struct GaitBone
        {
            public Transform bone;
            public Quaternion bind;   // 바인드 localRotation — 매 프레임 기준값(멱등 적용의 기준)
            public BoneKind kind;
            public float sign;        // legA=+1, legB=-1 — 토트 대각 위상차
        }

        readonly List<GaitBone> _bones = new List<GaitBone>();
        float _targetSpeed;      // NotifySpeed가 저장한 목표 속도
        float _smoothSpeed;      // 지수 스무딩된 현재 속도 — 주파수/진폭 산출 원
        float _phase;            // 보행 사이클 위상(rad) — StrideHz(_smoothSpeed)로 적분
        float _lastNotifyTime = -999f;

        /// <summary>바인드 localRotation 캡처 — SpawnHorse가 AddComponent 직후(포즈 무변형 시점) 1회 호출.</summary>
        public void CaptureBindPose()
        {
            _bones.Clear();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                BoneKind kind; float sign;
                if (!ResolveBone(t.name, out kind, out sign)) continue;   // 미등록 본 — 조용히 스킵(방어)
                _bones.Add(new GaitBone { bone = t, bind = t.localRotation, kind = kind, sign = sign });
            }
        }

        /// <summary>토트 배선표 — 다리 8본(대각 쌍 legA/legB) + spine.003(바디밥). 본명은 W0b 실측.</summary>
        static bool ResolveBone(string name, out BoneKind kind, out float sign)
        {
            // legA = upper_arm.L + thigh.R / legB = upper_arm.R + thigh.L (대각 쌍 — 부호로 위상 π 차이 부여)
            switch (name)
            {
                case "upper_arm.L": kind = BoneKind.Upper; sign = +1f; return true;
                case "upper_arm.R": kind = BoneKind.Upper; sign = -1f; return true;
                case "thigh.R":     kind = BoneKind.Upper; sign = +1f; return true;
                case "thigh.L":     kind = BoneKind.Upper; sign = -1f; return true;
                case "forearm.L":   kind = BoneKind.Lower; sign = +1f; return true;
                case "forearm.R":   kind = BoneKind.Lower; sign = -1f; return true;
                case "lower_leg.R": kind = BoneKind.Lower; sign = +1f; return true;
                case "lower_leg.L": kind = BoneKind.Lower; sign = -1f; return true;
                case "spine.003":   kind = BoneKind.Body;  sign = +1f; return true;
                default:            kind = BoneKind.Body;  sign = 0f;  return false;
            }
        }

        /// <summary>[216차 P-R2] MountLocomotion.Tick — speed 계산 후 목표 속도 저장(매 프레임 알림).</summary>
        public void NotifySpeed(float speed)
        {
            _targetSpeed = speed;
            _lastNotifyTime = Time.time;
        }

        void LateUpdate()
        {
            // 알림 공백(하차·Tick 정지) 감지 — 목표속도 0 강제 후 스무딩 수렴 → 정지 시 바인드 복귀(요구 7)
            if (Time.time - _lastNotifyTime > NotifyTimeoutSec) _targetSpeed = 0f;
            // [216차 P-R2] 속도 스무딩 — _smoothSpeed = Mathf.Lerp(_smoothSpeed, 목표속도, Time.deltaTime × 6f)
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, _targetSpeed, Time.deltaTime * SpeedSmoothRate);
            _phase += Time.deltaTime * StrideHz(_smoothSpeed);

            float swingDeg = SwingDeg(_smoothSpeed);
            float envelope = FoldBobEnvelope(_smoothSpeed);   // 접힘/바디밥 진폭 배율(정지 수렴 + 과접힘 방지)
            float bobDeg = Mathf.Sin(_phase * 2f) * BodyBobDeg * envelope;

            for (int i = 0; i < _bones.Count; i++)
            {
                var b = _bones[i];
                if (b.bone == null) continue;   // 파괴된 본 null 가드
                var parent = b.bone.parent;
                // 월드 말 오른쪽(다리 전후 스윙 축)을 각 본 부모 로컬로 환산 — 매 프레임 재계산(회전 추종)
                Vector3 axisLocal = parent != null
                    ? parent.InverseTransformDirection(transform.right).normalized
                    : transform.right.normalized;

                switch (b.kind)
                {
                    case BoneKind.Upper:
                        {
                            // swing = Sin(phase) × SwingDeg(speed) × (legA +1 / legB -1) — 대각 쌍 교대
                            float swing = Mathf.Sin(_phase) * swingDeg * b.sign;
                            b.bone.localRotation = Quaternion.AngleAxis(swing, axisLocal) * b.bind;
                            break;
                        }
                    case BoneKind.Lower:
                        {
                            // 접힘 — legPhase 전방 스윙 구간(FoldPhaseOffsetRad 선행)에서만 양수. 부호 방향은 Play 튜닝 대상.
                            float fold = Mathf.Max(0f, Mathf.Sin(b.sign * (_phase + FoldPhaseOffsetRad))) * KneeFoldDeg * envelope;
                            b.bone.localRotation = b.bind * Quaternion.AngleAxis(fold, axisLocal);
                            break;
                        }
                    case BoneKind.Body:
                        {
                            // 바디밥 — 보행 사이클 2배 주파수(반 스트라이드마다 1회) 굴신
                            b.bone.localRotation = b.bind * Quaternion.AngleAxis(bobDeg, axisLocal);
                            break;
                        }
                }
            }
        }

        /// <summary>순수 함수 — 속도→보행 주파수(Hz). 정지(≤StopSpeedEps)=0, walk→1.6, gallop→2.6 선형보간(역레르프+클램프).</summary>
        internal static float StrideHz(float speed)
        {
            if (speed <= StopSpeedEps) return 0f;
            float t = Mathf.InverseLerp(WalkSpeedRef, GallopSpeedRef, speed);   // 역레르프(자체 클램프 0..1)
            return Mathf.Lerp(WalkStrideHz, GallopStrideHz, t);
        }

        /// <summary>순수 함수 — 속도→다리 스윙 진폭(도). 정지=0 수렴, walk→26°, gallop→38° 보간(정지 인접 램프 포함).</summary>
        internal static float SwingDeg(float speed)
        {
            if (speed <= StopSpeedEps) return 0f;
            float ramp = Mathf.InverseLerp(StopSpeedEps, WalkSpeedRef, speed);  // 정지→걷기 페이드인(속도 비례)
            float t = Mathf.InverseLerp(WalkSpeedRef, GallopSpeedRef, speed);
            return Mathf.Lerp(WalkSwingDeg, GallopSwingDeg, t) * ramp;
        }

        /// <summary>순수 함수 — 접힘/바디밥 진폭 배율. 정지=0 수렴(요구 7) + 걷기 0.5→질주 1.0 셰이프(과접힘 방지).</summary>
        internal static float FoldBobEnvelope(float speed)
        {
            float gate = Mathf.InverseLerp(StopSpeedEps, WalkSpeedRef, speed);      // 정지 수렴 보장
            float ratio = Mathf.InverseLerp(WalkSpeedRef, GallopSpeedRef, speed);   // 속도비(0..1)
            return Mathf.Clamp01(gate) * (0.5f + 0.5f * ratio);
        }
    }
}
