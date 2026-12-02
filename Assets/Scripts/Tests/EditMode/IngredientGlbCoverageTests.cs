using NUnit.Framework;
using ProjectName.Core;
using ProjectName.Core.Data;
using ProjectName.Systems;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [165차] 음식 재료 GLB 배선 수리 — 계약 테스트.
    ///
    /// 배선 3그룹(부모 조사 확정):
    ///  - A그룹 몬스터 재료 23종(monster_meat_&lt;SanitizeId(한글명)&gt;) → 버킷 GLB
    ///    meat_bucket_{regular|reptile|poultry|slime|flesh|mystic}.glb (UserProvided — 베이크 산출물).
    ///  - B그룹 수렴 고기 meat_&lt;monsterId&gt;(AnimalAI.SetAutoDrops 기본 드랍) → 버킷/단품 GLB 전수.
    ///  - C그룹 GLB 실측 존재 12종(id 그대로 파일명) → 패스스루.
    ///
    /// 계약 원칙:
    ///  - 위조 경로 금지 — 매핑된 GLB 파일은 File.Exists 문자열 기반 실측([144차 P9-ACQ]/[175차] 선례).
    ///  - 원본 데이터 정합 — A그룹 id 집합은 RecipeCatalog.MonsterGroups에서 산출되는 id와 전수 일치
    ///    (테스트 내 Sanitize 재현 — RecipeCatalog 무수정 계약 존중).
    ///  - 전수 커버 — MonsterDatabase 22종 키 전부가 meat_&lt;id&gt; 매핑을 가진다(신규 몬스터 추가 시
    ///    본 테스트가 실패해 매핑표 확장을 강제).
    ///  - 기존 계약 무손상 — 약초 40종/약초 색/목재·무기/미상 null 계약 스팟 검증.
    /// </summary>
    public class IngredientGlbCoverageTests
    {
        static string UserDir => System.IO.Path.Combine(Application.dataPath, "Resources", "Models", "UserProvided");

        /// <summary>RecipeCatalog.SanitizeId 재현(비공개 — 무수정 계약) — 공백→_, 문자/숫자/_ 외 제거.</summary>
        static string Sanitize(string ko)
        {
            var sb = new System.Text.StringBuilder(ko.Length);
            foreach (char ch in ko.Trim())
            {
                if (ch == ' ') sb.Append('_');
                else if (char.IsLetterOrDigit(ch) || ch == '_') sb.Append(ch);
            }
            return sb.ToString();
        }

        static bool UserGlbExists(string fileNameNoExt)
        {
            return System.IO.File.Exists(System.IO.Path.Combine(UserDir, fileNameNoExt + ".glb"));
        }

        // ================================================================
        //  A그룹 — 몬스터 재료 23종 → 버킷 GLB
        // ================================================================

        [Test]
        public void MonsterMeatBuckets_23Ids_MatchRecipeCatalog_AndFilesExist()
        {
            var map = AcquisitionItemVisualResolver.MonsterMeatBucketById;
            Assert.That(map, Has.Length.EqualTo(23), "[165] 몬스터 재료 매핑 전수(23종).");

            // (1) 원본 데이터 정합 — RecipeCatalog.MonsterGroups 산출 id와 순서까지 일치.
            int idx = 0;
            foreach (var g in RecipeCatalog.MonsterGroups)
                foreach (var n in g.names)
                {
                    Assert.That(map[idx].id, Is.EqualTo("monster_meat_" + Sanitize(n)),
                        $"[165] 매핑 키 = MonsterGroups 산출 id({idx}): {g.categoryKo}/{n}");
                    idx++;
                }
            Assert.That(idx, Is.EqualTo(23), "[165] MonsterGroups 총 23종.");

            // (2) 매핑 키 유니크 — 사전 계약(id 중복 금지).
            var keys = new System.Collections.Generic.HashSet<string>();
            foreach (var e in map) Assert.That(keys.Add(e.id), Is.True, "[165] id 유니크: " + e.id);

            foreach (var e in map)
            {
                Assert.That(e.bucket, Does.StartWith("meat_bucket_"), "[165] 버킷 파일명 계약: " + e.id);
                Assert.That(UserGlbExists(e.bucket), Is.True,
                    "[165] 버킷 GLB UserProvided 실측 존재: " + e.bucket);
            }
        }

        [Test]
        public void MonsterMeatBuckets_ResolverPaths_Deterministic()
        {
            foreach (var e in AcquisitionItemVisualResolver.MonsterMeatBucketById)
            {
                var item = new PlayerInventory.ItemData { id = e.id, displayName = e.id };
                Assert.That(AcquisitionItemVisualResolver.ResolveEditorAssetPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedEditorDir + "/" + e.bucket + ".glb"),
                    "[165] 에디터 경로 결정론: " + e.id);
                Assert.That(AcquisitionItemVisualResolver.ResolveResourcesPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedResourcesDir + "/" + e.bucket),
                    "[165] Resources 폴백 키 결정론: " + e.id);
            }
        }

        [Test]
        public void MonsterMeatBuckets_BucketAssignment_FollowsCategoryGroups()
        {
            // 카테고리 승계 잠금 — MonsterGroups 6그룹 → 버킷 6종 대응(순서 고정 계약).
            string[] expectedBuckets =
            {
                "meat_bucket_regular", "meat_bucket_reptile", "meat_bucket_poultry",
                "meat_bucket_slime", "meat_bucket_flesh", "meat_bucket_mystic",
            };
            var map = AcquisitionItemVisualResolver.MonsterMeatBucketById;
            int idx = 0;
            for (int gi = 0; gi < RecipeCatalog.MonsterGroups.Length; gi++)
            {
                string bucket = expectedBuckets[gi];
                foreach (var n in RecipeCatalog.MonsterGroups[gi].names)
                {
                    Assert.That(map[idx].bucket, Is.EqualTo(bucket),
                        $"[165] {n}({RecipeCatalog.MonsterGroups[gi].categoryKo}) → {bucket}");
                    idx++;
                }
            }
        }

        // ================================================================
        //  B그룹 — 수렴 고기 meat_<monsterId> 전수
        // ================================================================

        [Test]
        public void MeatByMonster_Exhaustive_FilesExist()
        {
            // (1) MonsterDatabase 22종 전수 — 전 키가 매핑(단품 3종 + 버킷 19종)된다.
            //     신규 몬스터 추가 시 본 단정이 실패 → MeatBucketByMonsterId 확장 강제.
            var dbKeys = new System.Collections.Generic.List<string>();
            foreach (var kv in MonsterDatabase.All) dbKeys.Add(kv.Key);
            Assert.That(dbKeys.Count, Is.EqualTo(22), "[165] MonsterDatabase 전종 수(전수 매핑 계약 기준).");

            foreach (var monsterId in dbKeys)
            {
                string meatId = "meat_" + monsterId;
                string file = AcquisitionItemVisualResolver.ResolveIngredientGlbFile(meatId);
                Assert.That(file, Is.Not.Null, "[165] 수렴 고기 매핑 누락 금지: " + meatId);
                Assert.That(UserGlbExists(file), Is.True,
                    "[165] 수렴 고기 GLB 실측 존재: " + meatId + " → " + file);
            }

            // (2) 단품 1:1 3종 — AnimalAI 특수 케이스는 버킷이 아니라 기존 단품 GLB.
            Assert.That(AcquisitionItemVisualResolver.ResolveIngredientGlbFile("meat_rabbit"),
                Is.EqualTo("meat_rabbit"), "[165] meat_rabbit 단품 1:1.");
            Assert.That(AcquisitionItemVisualResolver.ResolveIngredientGlbFile("meat_wolf"),
                Is.EqualTo("meat_wolf"), "[165] meat_wolf 단품 1:1.");
            Assert.That(AcquisitionItemVisualResolver.ResolveIngredientGlbFile("meat_boar"),
                Is.EqualTo("meat_boar"), "[165] meat_boar 단품 1:1.");

            // (3) 기존 유저 GLB 존재분 — raw/grilled/horse 연출 연결.
            foreach (string id in new[] { "meat_raw", "meat_grilled", "meat_horse" })
            {
                Assert.That(AcquisitionItemVisualResolver.ResolveIngredientGlbFile(id), Is.EqualTo(id),
                    "[165] 기존 단품 고기 1:1: " + id);
                Assert.That(UserGlbExists(id), Is.True, "[165] 기존 단품 GLB 실측 존재: " + id);
            }

            // (4) 위조 경로 금지 — 미등록 monsterId는 null 유지.
            Assert.That(AcquisitionItemVisualResolver.ResolveIngredientGlbFile("meat_totally_unknown_monster"),
                Is.Null, "[165] 미등록 monsterId 매핑 null(위조 경로 금지).");
            Assert.That(AcquisitionItemVisualResolver.ResolveIngredientGlbFile("meat_"),
                Is.Null, "[165] 빈 monsterId(null 유지 — 접두 단독).");
        }

        [Test]
        public void MeatByMonster_ResolverPaths_Deterministic()
        {
            foreach (var e in AcquisitionItemVisualResolver.MeatBucketByMonsterId)
            {
                var item = new PlayerInventory.ItemData { id = "meat_" + e.monsterId, displayName = e.monsterId };
                Assert.That(AcquisitionItemVisualResolver.ResolveEditorAssetPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedEditorDir + "/" + e.bucket + ".glb"),
                    "[165] 에디터 경로 결정론: meat_" + e.monsterId);
                Assert.That(AcquisitionItemVisualResolver.ResolveResourcesPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedResourcesDir + "/" + e.bucket),
                    "[165] Resources 폴백 키 결정론: meat_" + e.monsterId);
            }
            foreach (string id in AcquisitionItemVisualResolver.DirectMeatGlbIds)
            {
                var item = new PlayerInventory.ItemData { id = id, displayName = id };
                Assert.That(AcquisitionItemVisualResolver.ResolveEditorAssetPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedEditorDir + "/" + id + ".glb"),
                    "[165] 단품 에디터 경로: " + id);
                Assert.That(AcquisitionItemVisualResolver.ResolveResourcesPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedResourcesDir + "/" + id),
                    "[165] 단품 Resources 키: " + id);
            }
        }

        // ================================================================
        //  C그룹 — 패스스루 12종(id 그대로 파일명)
        // ================================================================

        [Test]
        public void GroupC_Passthrough_FilesExist_AndPathsDeterministic()
        {
            var ids = AcquisitionItemVisualResolver.IngredientPassthroughGlbIds;
            // 부모 조사 헤더 표기 "16종" 대비 나열 목록 실측 12종 — 집합 크기 잠금(확장 시 갱신).
            Assert.That(ids, Has.Length.EqualTo(12), "[165] C그룹 패스스루 전수(실측 12종).");

            foreach (var id in ids)
            {
                Assert.That(UserGlbExists(id), Is.True, "[165] C그룹 GLB UserProvided 실측 존재: " + id);
                var item = new PlayerInventory.ItemData { id = id, displayName = id };
                Assert.That(AcquisitionItemVisualResolver.ResolveEditorAssetPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedEditorDir + "/" + id + ".glb"),
                    "[165] C그룹 에디터 경로(id 그대로): " + id);
                Assert.That(AcquisitionItemVisualResolver.ResolveResourcesPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedResourcesDir + "/" + id),
                    "[165] C그룹 Resources 키(id 그대로): " + id);
            }
        }

        // ================================================================
        //  아이콘 체인 — GblItemIconRenderer.ResolveModelKey + 실로드 가능
        // ================================================================

        [Test]
        public void IconChain_BucketAndDirectMeat_ResolveModelKey_Loadable()
        {
            foreach (var e in AcquisitionItemVisualResolver.MonsterMeatBucketById)
            {
                var item = new PlayerInventory.ItemData { id = e.id, displayName = e.id };
                string key = ProjectName.UI.GblItemIconRenderer.ResolveModelKey(item);
                Assert.That(key, Is.EqualTo(e.bucket), "[165] 아이콘 명시 맵(한글 id 영구 폴백 탈출): " + e.id);
                Assert.That(RuntimeModelLoader.HasModel(key), Is.True,
                    "[165] 아이콘 모델키 실로드 가능: " + e.id + " → " + key);
            }

            foreach (var e in AcquisitionItemVisualResolver.MeatBucketByMonsterId)
            {
                var item = new PlayerInventory.ItemData { id = "meat_" + e.monsterId, displayName = e.monsterId };
                string key = ProjectName.UI.GblItemIconRenderer.ResolveModelKey(item);
                Assert.That(key, Is.EqualTo(e.bucket), "[165] 아이콘 명시 맵: meat_" + e.monsterId);
                Assert.That(RuntimeModelLoader.HasModel(key), Is.True,
                    "[165] 아이콘 모델키 실로드 가능: meat_" + e.monsterId + " → " + key);
            }

            foreach (string id in AcquisitionItemVisualResolver.DirectMeatGlbIds)
            {
                var item = new PlayerInventory.ItemData { id = id, displayName = id };
                string key = ProjectName.UI.GblItemIconRenderer.ResolveModelKey(item);
                Assert.That(key, Is.EqualTo(id), "[165] 아이콘 단품 1:1: " + id);
                Assert.That(RuntimeModelLoader.HasModel(key), Is.True,
                    "[165] 아이콘 단품 실로드 가능: " + id);
            }
        }

        [Test]
        public void IconChain_GroupC_Passthrough_IdAsIs()
        {
            foreach (var id in AcquisitionItemVisualResolver.IngredientPassthroughGlbIds)
            {
                var item = new PlayerInventory.ItemData { id = id, displayName = id };
                string key = ProjectName.UI.GblItemIconRenderer.ResolveModelKey(item);
                Assert.That(key, Is.EqualTo(id), "[165] C그룹 관례 후보 1(id 그대로): " + id);
                Assert.That(RuntimeModelLoader.HasModel(key), Is.True,
                    "[165] C그룹 아이콘 실로드 가능: " + id);
            }
        }

        // ================================================================
        //  기존 계약 무손상(비회귀 스팟)
        // ================================================================

        [Test]
        public void ExistingContracts_Unharmed()
        {
            // (1) 약초 40종 — [163] id 소문자 직결 규칙 무손상 + 신규 재료 분기와 무충돌.
            var herbs = HerbDatabase.AllHerbs;
            Assert.That(herbs.Count, Is.EqualTo(40), "[163] 약초 전종 수.");
            foreach (var herb in herbs)
            {
                var item = new PlayerInventory.ItemData { id = herb.id, displayName = herb.displayName };
                Assert.That(AcquisitionItemVisualResolver.IsHerbItemId(herb.id), Is.True,
                    "[163] 판정기 무손상: " + herb.id);
                Assert.That(AcquisitionItemVisualResolver.ResolveResourcesPath(item),
                    Is.EqualTo(AcquisitionItemVisualResolver.UserProvidedResourcesDir + "/" + herb.id.ToLowerInvariant()),
                    "[163] 약초 규칙 무손상: " + herb.id);
            }

            // (2) 약초 색 id — 기존 herb_* 매핑 경로 무손상.
            foreach (var colorId in AcquisitionItemVisualResolver.HerbGlbIds)
            {
                var item = new PlayerInventory.ItemData { id = colorId };
                Assert.That(AcquisitionItemVisualResolver.ResolveResourcesPath(item),
                    Does.StartWith(AcquisitionItemVisualResolver.UserProvidedResourcesDir + "/herb_"),
                    "[130차] 색 id 기존 경로 무손상: " + colorId);
            }

            // (3) 확정 스팟 — 목재/무기/음식 토큰/미상 null.
            var wood = new PlayerInventory.ItemData { id = "mat_wood" };
            Assert.That(AcquisitionItemVisualResolver.ResolveEditorAssetPath(wood),
                Is.EqualTo("Assets/Resources/Models/UserProvided/stake.glb"), "[130차] 목재 스테이크 폴백 무손상.");
            var sword = new PlayerInventory.ItemData { id = "weapon_sword_wood" };
            Assert.That(AcquisitionItemVisualResolver.ResolveEditorAssetPath(sword),
                Is.EqualTo("Assets/Resources/Models/UserProvided/wood_sword.glb"), "[130차] 무기 매핑 무손상.");
            Assert.That(AcquisitionItemVisualResolver.ResolveFoodGlbFile("fish_soup_stew"),
                Is.EqualTo("soup"), "[130차] 음식 토큰 스캔 무손상(재료 분기 비대상 id).");
            var unknown = new PlayerInventory.ItemData { id = "totally_unknown_item" };
            Assert.That(AcquisitionItemVisualResolver.ResolveEditorAssetPath(unknown), Is.Null,
                "[130차] 미상 id null 계약 무손상.");
            Assert.That(AcquisitionItemVisualResolver.ResolveIngredientGlbFile("totally_unknown_item"),
                Is.Null, "[165] 재료 판정기 — 미상 id null.");

            // (4) [172] 왕실 요리 — dish 버킷 경로와 무충돌(재료 분기가 dish를 선점하지 않음).
            var dish = new PlayerInventory.ItemData { id = "dish_001" };
            string dishPath = AcquisitionItemVisualResolver.ResolveEditorAssetPath(dish);
            Assert.That(dishPath, Does.EndWith(".glb").And.StartsWith(
                AcquisitionItemVisualResolver.UserProvidedEditorDir), "[172] dish 경로 계약 무손상: " + dishPath);
        }
    }
}
