using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [무번호 86-P3] 말 전투(발길질) 계약 — IsMounted 정적 게이트 + 쿨다운/사거리 결정론 +
    /// Rear 발화와 로코모션 복귀(Rear 상태 출구 전이 없음 보정).
    /// [252차] 계약 진화 — 사용자 지시: 탑승 중 좌클릭=공격, 발길질=달리기 정지 엣지.
    ///   AttackSystem/PlayerCombat 승마 중 억제 게이트는 제거됐고, 발길질은 HorseMountSystem
    ///   TickRunStopKick(정지 엣지)이 자체 발화한다(구 억제 핀은 부재 핀으로 역전).
    /// </summary>
    public class MountKickTests
    {
        static string Read(string p) => System.IO.File.ReadAllText(p);

        [Test]
        public void IsMounted_StaticGate_Exists()
        {
            var prop = typeof(HorseMountSystem).GetProperty("IsMounted",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(prop, Is.Not.Null, "[86-P3] IsMounted 정적 게이트 존재");
            Assert.That(prop.CanRead, Is.True, "[86-P3] IsMounted 읽기 가능");
            Assert.That(prop.GetSetMethod(nonPublic: false), Is.Null,
                "[86-P3] public 세터 부재(Mount/Dismount 전용 — private set)");
        }

        [Test]
        public void KickContract_DeterministicConstants_AndRearRecovery()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Contain("[무번호 86-P3]"), "[86-P3] 마커 주석");
            Assert.That(src, Does.Contain("TriggerKick"), "[86-P3] 발길질 진입점");
            Assert.That(src, Does.Contain("OverlapSphere"), "[86-P3] 전방 타격 판정");
            Assert.That(src, Does.Contain("Play(\"Rear\")"), "[86-P3] 앞발 들고 서기 발화");
            Assert.That(src, Does.Contain("CrossFade(\"Idle\""), "[86-P3] Rear 홀드 복귀(출구 전이 없음 보정)");
            Assert.That(src, Does.Contain("TakeDamage("), "[86-P3] IDamageable 피해 적용");
            Assert.That(src, Does.Contain("KickCooldown = 1.0f"), "[86-P3] 쿨다운 결정론 상수");
            Assert.That(src, Does.Contain("KickRadius = 3f"), "[86-P3] 사거리 결정론 상수");
        }

        // [252차] 계약 진화 — 사용자 지시: 탑승 중 좌클릭=공격, 발길질=달리기 정지 엣지.
        //   구 승마 중 억제 게이트([무번호 86-P3])는 제거됐으며, 재유입을 부재 핀으로 고정한다.
        [Test]
        public void AttackSystem_MountedAttackUngated_ContractEvolved()
        {
            string src = Read("Assets/Scripts/Systems/AttackSystem.cs");
            Assert.That(src, Does.Not.Contain("mount kick gate"), "[252차 P-C] 제거된 승마 중 검격 억제 게이트 재유입 금지");
            Assert.That(src, Does.Contain("[252차 P-C]"), "[252차 P-C] 게이트 해제 계약 마커");
            Assert.That(src, Does.Contain("TickRunStopKick"), "[252차 P-C] 발길질 소유 — HorseMountSystem 정지 엣지 참조");
        }

        [Test]
        public void PlayerCombat_MountedLeftClickAttack_ContractEvolved()
        {
            string src = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            Assert.That(src, Does.Not.Contain("mount kick gate"), "[252차 P-C] 제거된 승마 중 좌클릭 발길질 소비 게이트 재유입 금지");
            Assert.That(src, Does.Contain("[252차 P-C]"), "[252차 P-C] 좌클릭 공격 통과 계약 마커");
            Assert.That(src, Does.Contain("TickRunStopKick"), "[252차 P-C] 발길질 소유 — HorseMountSystem 정지 엣지 참조");
        }
    }
}
