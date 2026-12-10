using NUnit.Framework;
using UnityEngine;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [266차 PROBE] 패링 쇼크웨이브 에셋 로드 체인 실측 — 사용자 보고 "패링시 쇼크웨이브 에셋이 붙어야 하는데
    /// 여전히 수정안됨"의 진단용(수리 아님). 264차c 스왑은 배선 완료·소스핀 녹색이나 Play 도달성·가시성은 미증명.
    /// 266차 정찰 확정: Resources.Load·파티클·렌더러 구성은 정상이고, 첫 렌더러의 {fileID: 0} 슬롯은
    /// 작동 중인 원본 Teal_1s(발자국 경로)와 동일한 팩 자체 구조 — 전슬롯 non-null 단정은 과단정으로 정정.
    /// 본 프로브는 ①Resources.Load 프리팹 실존 ②파티클/렌더러 구성 ③비-null 머티리얼 1개 이상(렌더 가능)
    /// ④스폰 API 정적 접근을 핀한다. 스폰·가시성 최종 판정은 Play 프로브(Probe266FXVisual)가 담당.
    /// </summary>
    public class ShockwaveParryLoad266ProbeTests
    {
        [TestCase("FX/Shockwaves/VFX_Shockwave_06_Teal_Big_1s")]
        [TestCase("FX/Shockwaves/VFX_Shockwave_06_Teal_Small_1s")]
        public void Probe_ParryShockwavePrefab_LoadAndStructure(string path)
        {
            var prefab = Resources.Load<GameObject>(path);
            Assert.That(prefab, Is.Not.Null,
                $"[266-PROBE] Resources.Load 실패: {path} — 로드 체인 끊김(경로/meta/임포트 의심)");

            var systems = prefab.GetComponentsInChildren<ParticleSystem>(true);
            Assert.That(systems.Length, Is.GreaterThan(0),
                $"[266-PROBE] 파티클 0개: {path} — 임포트 부분 실패(메시/모듈 소실) 의심");

            var renderers = prefab.GetComponentsInChildren<ParticleSystemRenderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0),
                $"[266-PROBE] 렌더러 0개: {path} — 렌더 체인 부재 의심");

            // [266차 정정] 전슬롯 non-null 단정 금지 — 작동 원본(Teal_1s)도 첫 렌더러 {fileID: 0} 슬롯 보유(팩 구조).
            //   렌더 가능성 판정 = 비-null 머티리얼 1개 이상(작동 원본과 동일 기준).
            int nonNull = 0;
            foreach (var r in renderers)
                foreach (var m in r.sharedMaterials)
                    if (m != null) nonNull++;
            Assert.That(nonNull, Is.GreaterThanOrEqualTo(1),
                $"[266-PROBE] 비-null 머티리얼 0개: {path} — 렌더 불가(전 슬롯 null — 재질 guid 상실)");

            // 작동 원본과 동일 머티리얼 참조(266차 정찰: 3종 모두 guid 7285a4ae... 단일 참조) — 체인 동일성 핀.
            bool hasSharedGuid = false;
            foreach (var r in renderers)
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name.Contains("M_VFX_Shockwave")) hasSharedGuid = true;
            Assert.That(hasSharedGuid, Is.True,
                $"[266-PROBE] 팩 공용 머티리얼(M_VFX_Shockwave_*) 미참조: {path} — 작동 원본 체인과 불일치 의심");
        }

        [Test]
        public void Probe_TrySpawnParryShockwave_StaticApi_Reachable()
        {
            // 정적 API 접근성 — 컴파일 계약(호출부 배선은 ShockwaveWhiteTint264Tests 핀4가 소유).
            // [273차 핀 진화] 3인자 회전 오버로드 추가로 GetMethod(name)가 다중 후보 → AmbiguousMatchException 회피:
            //   GetMethods 스캔으로 이름 도달성만 검증(기존 '정적 접근 가능' 계약 승계).
            bool found = false;
            foreach (var m in typeof(ShockwaveRingFX).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                if (m.Name == "TrySpawnParryShockwave") { found = true; break; }
            }
            Assert.That(found, Is.True,
                "[266-PROBE] TrySpawnParryShockwave 리플렉션 미도달 — public static 서명 상실 의심([273차] 오버로드 포함 스캔)");
        }
    }
}
