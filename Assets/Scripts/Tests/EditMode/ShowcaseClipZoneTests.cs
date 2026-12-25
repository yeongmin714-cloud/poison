using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Systems.Animation;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [622차 — Test_11 VARCO 클립 존] 클립 존 스폰 계약 테스트(스펙 docs/622_SHOWCASE_CLIP_ZONE_SPEC.md §4).
    ///
    /// TestAnimationShowcaseSetup.SpawnClipMonsterShowcase는 MonsterClipAnimator.DefIdToSpawnModelPath
    /// (17종 계약 — [623차] griffin 추가, 표 수정 금지 유지)를 전 순회해 다음 조건을 만족하는 종만 존에 스폰한다:
    ///  - TryGetControllerHint 성공분 → Resources GLB(Resources/Models/UserProvided/{path}) 존재 요구
    ///  - MonsterDatabase 등록분(Get(id) non-null)만 스폰 — 미등록분은 자동 제외
    /// 본 테스트는 그 스폰 계약을 EditMode에서 고정한다: 전 순회 GLB 어서션 + 등록분 목록화.
    /// 존의 런타임 동작(스폰/드라이버 라이프사이클)은 Test_11 Play 배치프로브([ShowcaseClip] 로그)로 판정한다.
    /// </summary>
    public class ShowcaseClipZoneTests
    {
        [Test]
        public void ShowcaseClipZone622_SpawnContract()
        {
            // (0) 존 레이아웃 전제 — 17종 계약([623차] griffin 추가, 8+9 2줄 배치의 근거). 표 수정 금지(테스트 핀).
            Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath, Is.Not.Empty,
                "DefIdToSpawnModelPath가 비면 클립 존 자체가 성립하지 않는다.");
            Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath.Count, Is.EqualTo(17),
                "DefIdToSpawnModelPath는 17종 계약 — 클립 존 8+9 2줄 배치의 근거([623차] griffin 추가).");

            // MonsterDatabase 등록분 목록화 버퍼 — 등록분(id→def non-null)만 존에 스폰된다.
            var registered = new List<string>();

            foreach (var kvp in MonsterClipAnimator.DefIdToSpawnModelPath)
            {
                // (1) Hint 도출 — 클립 존은 TryGetControllerHint 성공분만 Resources GLB를 요구한다.
                if (!MonsterClipAnimator.TryGetControllerHint(kvp.Key, out var hint))
                    continue; // 힌트 미반환 계약 종(절차 유지) — 존 스폰 대상 아님

                // (2) Resources GLB 존재 — 스폰 경로(Resources.Load("Models/UserProvided/{path}")) 계약.
                //     스폰 재현이 이 키로 로드하므로, 미로드 종은 존에서 스킵+경고된다(런타임 동작과 정합).
                var glb = Resources.Load<GameObject>($"Models/UserProvided/{kvp.Value}");
                Assert.That(glb, Is.Not.Null,
                    $"[{kvp.Key}] 클립 존 스폰 GLB 미로드: Models/UserProvided/{kvp.Value}");

                // (3) MonsterDatabase 등록분 목록화 — Get(id) non-null분만 스폰 로스터에 오른다.
                if (MonsterDatabase.Get(kvp.Key) != null)
                    registered.Add(kvp.Key);
            }

            // (4) 등록분 로스터 계약 — 비어 있으면 존이 전 종 스킵으로 생략된다(스펙 §2 ⑦ 전제 붕괴).
            Assert.That(registered, Is.Not.Empty,
                "클립 존 스폰 가능 종(MonsterDatabase 등록 ∩ Hint 성공)이 비어 있으면 존 자체가 생략된다.");

            // (5) 등록분 전 종은 실제로 스폰 시도된다 — GLB·컨트롤러가 모두 갖춰져야 한다(존 스폰 로스터 실측).
            //     컨트롤러 부재 종은 존에서 절차 폴백 대신 스킵되므로, "스포 예정 = 자산 완비"를 여기서 고정한다.
            foreach (var id in registered)
            {
                Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath.ContainsKey(id), Is.True,
                    $"[{id}] 등록분이 매핑표 외부 — 전 순회 대상 누락.");
                Assert.That(MonsterClipAnimator.TryGetControllerHint(id, out var hint), Is.True,
                    $"[{id}] 스폰 예정 종인데 Hint 도출 실패.");
                Assert.That(MonsterClipAnimator.ResolveController(hint), Is.Not.Null,
                    $"[{id}] 스폰 예정 종 컨트롤러 {hint}_AC 부재 — 클립 존에서 스킵된다.");
            }

            // (6) 스폰 로스터 1행 목록화 — QA 리포트/배치프로브([ShowcaseClip] 로그 종수) 대조용 관측 출력.
            var roster = string.Join(", ", registered.OrderBy(id => id, System.StringComparer.Ordinal));
            Debug.Log($"[ShowcaseClipZone] 클립 존 스폰 예정 {registered.Count}종: {roster}");
        }

        [Test]
        public void Showcase625_UnifiedZone_ModelPathSync_Pin()
        {
            var src = System.IO.File.ReadAllText("Assets/Scripts/Systems/TestAnimationShowcaseSetup.cs");
            Assert.That(src, Does.Contain("MonsterClipAnimator.DefIdToSpawnModelPath.TryGetValue(monsterId, out var varcoPath)"),
                "[625차] 쇼케이스 모델 해석 = 실제 스포너 동기화(클립 표 우선 조회).");
            Assert.That(src, Does.Contain("MonsterClipAnimator.TryGetProceduralSpawnModelPath(monsterId, out var varcoProcPath)"),
                "[625차] 절차 표 조회(슬라임=VARCO_Cute_Green_Slime) — 레거시 *_Rigged는 폴백 전용.");
        }
    }
}
