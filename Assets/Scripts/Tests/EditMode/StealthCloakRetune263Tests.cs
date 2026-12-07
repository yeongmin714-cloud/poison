using NUnit.Framework;
using UnityEngine;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [263차] 은신 클로ak 파편 커버 수리 회귀 테스트 — StealthCloakFX.Attach가 프리팹 파티클을
    /// "피벗점(몸통) 커버"에서 "몸 주변 쉘 스파클"로 후보정하는지 실측.
    /// 배경: 프리팹 원본(Shape radius 0.0001·rate 22/s·size 0.28) 파편이 불투명(M_VFX_Invisible_02
    /// 셰이더 프래그먼트 알파=1 하드코딩, 배경색=하늘 렌더) 쿼드로 플레이어 몸통(피벗=캡슐 중심)을
    /// 덮어 "플레이어가 하늘색 블롭 + 본체 표시 불가" 사용자 실측 → RetunePrefabParticles 수리.
    /// 프리팹 부재 환경(폴백 경로)에서는 Skip — 폴백은 자체 튜닝(청백 셰이머, 알파 그라디언트 유효).
    /// </summary>
    public class StealthCloakRetune263Tests
    {
        [Test]
        public void Attach_RetunesPrefabParticles_ToShellSparkle()
        {
            if (Resources.Load<GameObject>("FX/Cloak/StealthCloak") == null)
                Assert.Ignore("[263차] StealthCloak 프리팹 부재 — 폴백 경로(자체 튜닝)라 이 테스트 범위 외");

            var player = new GameObject("TestPlayer263");
            try
            {
                StealthCloakFX.Attach(player);   // 실패해도 격리(WarnOnce) — 예외 시 아래 Null 판정으로 드러남

                var root = player.transform.Find("StealthCloakFX_Root");
                Assert.That(root, Is.Not.Null, "[263차] 클로ak 루트 미생성 — Attach 실패(콘솔 경고 교차판정)");

                var ps = root.GetComponentInChildren<ParticleSystem>(true);
                Assert.That(ps, Is.Not.Null, "[263차] 파티클 시스템 미존재 — 프리팹 임포트 부분 실패 의심");

                var shape = ps.shape;
                Assert.That(shape.radius, Is.GreaterThan(0.3f),
                    $"[263차] 스폰 쉘 반경 실측 {shape.radius} — 피벗점(0.0001) 몸통 커버 잔존(수리 미적용)");
                Assert.That(shape.radiusSpeed.constant, Is.EqualTo(0f),
                    "[263차] 쉘 성장 정지(radiusSpeed=0) 미적용 — 프리팹 원본 0.45 성장 잔존(테스트 결함 수리: MinMaxCurve 직접 비교 → .constant 비교)");

                var sol = ps.sizeOverLifetime;
                Assert.That(sol.enabled, Is.True,
                    "[263차] 크기 페이드 미적용 — 셰이더 알파 하드코딩(1) 대체 경로 상실(파편이 페이드 없이 팝)");
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }
    }
}
