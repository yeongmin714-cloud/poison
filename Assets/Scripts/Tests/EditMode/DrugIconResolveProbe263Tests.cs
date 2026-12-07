using NUnit.Framework;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Systems;
using ProjectName.UI;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [263차 PROBE] 약물 GLB 아이콘 해석 체인 실측 — "레시피 약병 = 대체 기본 이미지" 사용자 실측의
    /// 근원 분리용 진단(수리 아님). 3레이어를 순서대로 핀한다:
    ///   ① Resources.Load 프리팹 실존 — drug_01~10 + 대조(potion_sedative, meat_rabbit)
    ///   ② RuntimeModelLoader.HasModel — 지연 로드 경로 통과 여부
    ///   ③ GblItemIconRenderer.ResolveModelKey — 아이콘 체인 관례1(id 그대로) 도달 여부
    /// 참고: GblItemIconRenderer.GetOrCreateIcon은 Play 전용 가드(!Application.isPlaying → null)라
    /// 에디터 배치에서는 ④ 단계(동기 베이크) 미실측 — Play 실측 별도.
    /// </summary>
    public class DrugIconResolveProbe263Tests
    {
        [TestCase("drug_01")]
        [TestCase("drug_02")]
        [TestCase("drug_03")]
        [TestCase("drug_04")]
        [TestCase("drug_05")]
        [TestCase("drug_06")]
        [TestCase("drug_07")]
        [TestCase("drug_08")]
        [TestCase("drug_09")]
        [TestCase("drug_10")]
        [TestCase("potion_sedative")]   // 대조 — 정상 표출 실측 아이템
        [TestCase("meat_rabbit")]       // 대조 — 관례1 실측 아이템
        public void Probe_ResourcesLoad_PrefabExists(string key)
        {
            var prefab = Resources.Load<GameObject>("Models/UserProvided/" + key);
            Assert.That(prefab, Is.Not.Null,
                $"[263-PROBE] Resources.Load 실패: Models/UserProvided/{key} — 임포트 프리팹 부재(임포트 실패 의심)");

            var rends = prefab.GetComponentsInChildren<Renderer>(true);
            Assert.That(rends.Length, Is.GreaterThan(0),
                $"[263-PROBE] 프리팹 렌더러 0개: {key} — 임포트 부분 실패(메시 소실) 의심");
        }

        [TestCase("drug_01")]
        [TestCase("drug_05")]
        [TestCase("drug_10")]
        public void Probe_HasModel_True(string key)
        {
            bool ok = RuntimeModelLoader.HasModel(key);
            Assert.That(ok, Is.True,
                $"[263-PROBE] RuntimeModelLoader.HasModel({key}) = false — 지연 로드 경로 실패(①Resources.Load 결과와 교차판정)");
        }

        [Test]
        public void Probe_ResolveModelKey_DrugItem_UsesConvention1()
        {
            var item = new PlayerInventory.ItemData { id = "drug_05", displayName = "5단계" };
            string key = GblItemIconRenderer.ResolveModelKey(item);
            Assert.That(key, Is.EqualTo("drug_05"),
                "[263-PROBE] ResolveModelKey(drug_05) 관례1 미도달 — 명시맵/관례 후보 판정 실측 교차핀");
        }

        [Test]
        public void Probe_CreateDrugItem_IdFormat()
        {
            // DrugEffectSystem.CreateDrugItem(stage)의 id 포맷 핀 — 레시피 행(ResultId)과 동일 체계 확인
            for (int stage = 1; stage <= 10; stage++)
            {
                var item = DrugEffectSystem.CreateDrugItem(stage);
                Assert.That(item.id, Is.EqualTo($"drug_{stage:D2}"),
                    $"[263-PROBE] CreateDrugItem({stage}).id 불일치");
            }
        }
    }
}
