using NUnit.Framework;
using UnityEngine;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [269차 진화 — 구 263차 쉘 스파클 핀 승계] 은신 클로ak 파티클 전면 철수 회귀 테스트.
    /// 근거: [269차] 사용자 지시 "은신 시 초록색 파티클 전부 제거" — 프리팹 인스턴스 경로와
    /// 절차 폴백 셰이머 경로 양쪽 생성이 철수됐다(디스크 프리팹 에셋은 비수정 — 런타임 경로만 변경).
    /// 263차 "몸 주변 쉘 스파클 후보정" 계약은 "파티클 부재" 계약으로 승계된다.
    /// 핀: ①Attach 후 루트 하위 파티클 시스템 0개 ②재안착 홀더/SFX 루프 유지 ③재부착 멱등(단일 루트+미재생).
    /// </summary>
    public class StealthCloakRetune263Tests
    {
        [Test]
        public void Attach_BuildsParticleFreeRoot_WithReanchorAndSfx()
        {
            var player = new GameObject("TestPlayer263");
            try
            {
                StealthCloakFX.Attach(player);   // 실패해도 격리(WarnOnce) — 예외 시 아래 Null 판정으로 드러남

                var root = player.transform.Find("StealthCloakFX_Root");
                Assert.That(root, Is.Not.Null, "[269차] 클로ak 루트 미생성 — Attach 실패(콘솔 경고 교차판정)");

                Assert.That(root.GetComponentsInChildren<ParticleSystem>(true), Has.Length.EqualTo(0),
                    "[269차] 파티클 시스템 0개 계약 — 프리팹/절차 어느 경로로도 재생성 금지(초록 파티클 철수)");

                var reanchorType = typeof(StealthCloakFX).GetNestedType("CloakReanchor",
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(reanchorType, Is.Not.Null, "[269차] 재안착 홀더 타입 존재(60s 재안착 계약 유지)");
                Assert.That(root.GetComponent(reanchorType), Is.Not.Null,
                    "[269차] 루트에 재안착 홀더 부착 — 은신 유지 중 자가 수명 갱신 계약 유지");

                if (Resources.Load<AudioClip>("FX/Cloak/StealthCloakLoop") != null)
                    Assert.That(root.GetComponent<AudioSource>(), Is.Not.Null,
                        "[269차] SFX 루프 유지 — 루프 wav 존재 환경에서 오디오 소스 부착");
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void Attach_IsIdempotent_SingleRootAndStillParticleFree()
        {
            var player = new GameObject("TestPlayer263b");
            try
            {
                StealthCloakFX.Attach(player);
                StealthCloakFX.Attach(player);   // 토글 반복/60s 재안착 — 중복 인스턴스 정리 계약

                var roots = player.GetComponentsInChildren<Transform>(true);
                int rootCount = 0;
                foreach (var t in roots)
                    if (t.name == "StealthCloakFX_Root") rootCount++;
                Assert.That(rootCount, Is.EqualTo(1), "[269차] 단일 인스턴스 유지 — 재부착 시 이중 루트 금지");

                foreach (var t in roots)
                {
                    if (t.name != "StealthCloakFX_Root") continue;
                    Assert.That(t.GetComponentsInChildren<ParticleSystem>(true), Has.Length.EqualTo(0),
                        "[269차] 재부착 후에도 파티클 부재 계약 유지(미재생 판정)");
                }
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }
    }
}
