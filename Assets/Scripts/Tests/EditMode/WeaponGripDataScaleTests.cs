using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [224S 후속] DATA 그립 경로 스케일 정규화 — WeaponEquipManager 소스 계약 잠금 테스트.
    /// 결함(Play 224S 실측): ComputeWeaponDataGrip 성공 시 ApplyBoundsGripAlignment가 조기 반환해
    ///   구 bounds 경로의 TargetLen 스케일 보정에 도달하지 못했다 → 검 비주얼이 원본 GLB 최장축 ×
    ///   바디 전파 배율 그대로 목표 밴드 밖 크기로 렌더(그립 위치 로그 자체는 정상).
    /// 수리: ComputeWeaponDataGrip 내부에 NormalizeDataWeaponScale 신설 — 활 블록과 동일 순서 규약
    ///   (회전 보정 → 그립 재스냅 → 스케일 보정 → 손 원점 재스냅), TargetLen 허용 밴드 밖에서만 균등 보정.
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 실행하지 않음).
    /// </summary>
    public class WeaponGripDataScaleTests
    {
        private static string ReadWeapon() => System.IO.File.ReadAllText("Assets/Scripts/Systems/WeaponEquipManager.cs");

        private const string CallSite = "NormalizeDataWeaponScale(weapon, pose.TargetLen)";

        // ===== T1: DATA 경로 스케일 정규화 호출 존재 =====

        [Test]
        public void Source_DataPathScaleNormalizationCallExists()
        {
            Assert.That(ReadWeapon(), Does.Contain(CallSite),
                "[224S 후속] DATA 그립 경로(ComputeWeaponDataGrip)에서 TargetLen 스케일 정규화가 호출되어야 한다 — 조기 반환으로 인한 보정 누락 재발 금지.");
        }

        // ===== T2: 호출 위치 = ComputeWeaponDataGrip 본문 내부 =====

        [Test]
        public void Source_CallSitsInsideComputeWeaponDataGrip()
        {
            string src = ReadWeapon();
            int fnIdx = src.IndexOf("static bool ComputeWeaponDataGrip(");
            int callIdx = src.IndexOf(CallSite);
            int helperIdx = src.IndexOf("static bool NormalizeDataWeaponScale(");
            Assert.That(callIdx, Is.GreaterThan(fnIdx).And.LessThan(helperIdx),
                "[224S 후속] 스케일 정규화 호출은 ComputeWeaponDataGrip 본문 내부(활 전용 정규화 블록 이후, 헬퍼 선언부 이전)에 있어야 한다 — DATA 경로 적용 근거.");
        }

        // ===== T3: 스케일 적용 후 손 원점 재스냅 유지(그립점 재용 규약) =====

        [Test]
        public void Source_ResnapAfterScale()
        {
            string src = ReadWeapon();
            int callIdx = src.IndexOf(CallSite);
            Assert.That(callIdx, Is.GreaterThanOrEqualTo(0), "[224S 후속] 스케일 정규화 호출 존재 전제.");
            int resnapIdx = src.IndexOf("weapon.transform.localPosition -= handBone.InverseTransformPoint(gripWorld);", callIdx);
            Assert.That(resnapIdx, Is.GreaterThan(callIdx),
                "[224S 후속] 스케일 적용 뒤 그립점 재스냅(그립=손 원점 유지)이 스윙 팁 산출 전에 이어져야 한다 — 활 블록 규약 준용.");
        }

        // ===== T4: 밴드 계약 — 허용 밴드 밖에서만 TargetLen 균등 보정(창 현측 불변) =====

        [Test]
        public void Source_BandContractOnTargetLen()
        {
            string src = ReadWeapon();
            Assert.That(src, Does.Contain("worldLen >= targetLen * GripScaleMinRatio && worldLen <= targetLen * GripScaleMaxRatio"),
                "[224S 후속] 정규화는 구 bounds 경로와 동일 허용 밴드 밖에서만 발동해야 한다 — 밴드 내 원본 스케일 존중(창 현측 불변).");
            Assert.That(src, Does.Contain("float k = targetLen / worldLen;"),
                "[224S 후속] 보정 배율 = 목표 길이 / 실측 월드 최장축 — TargetLen 기반 균등 스케일.");
            Assert.That(src, Does.Contain("GetComponentsInChildren<MeshRenderer>()"),
                "[224S 후속] 실측 기준은 무기 렌더러 union world AABB — 정점 최다 단일 메시가 아니라 시각 진실(다중 노드 스케일 혼합 GLB, 224차 Play 실측: 대표 메시 1.56m vs union 2.16m).");
        }

        // ===== T5: 활 전용 정규화 경로 무변경(회귀 금지) =====

        [Test]
        public void Source_BowPathUntouched()
        {
            string src = ReadWeapon();
            string bowCall = "NormalizePlayerBowScale(weapon, handBone, best);";
            Assert.That(src, Does.Contain("if (pose.PoseType == WeaponType.Bow)"),
                "[224S 후속] 활 분기 원형 유지 — 활은 기존 정규화 경로(신장 비율 기반)를 유지한다.");
            Assert.That(src, Does.Contain(bowCall),
                "[224S 후속] 활 전용 정규화 호출 원형 유지 — 신규 밴드 정규화는 비-활에만 적용.");
            int bowIdx = src.IndexOf(bowCall);
            int callIdx = src.IndexOf(CallSite);
            Assert.That(callIdx, Is.GreaterThan(bowIdx),
                "[224S 후속] 신규 정규화는 활 블록 이후 else-if로 배치 — 활 경로 우선순위 변경 금지.");
        }

        // ===== T6: 수리 마커 =====

        [Test]
        public void Source_Marker()
        {
            Assert.That(ReadWeapon(), Does.Contain("[224S 후속]"),
                "[224S 후속] 수리 마커 존재 — DATA 스케일 정규화 수리 흔적 추적 가능.");
        }
    }
}
