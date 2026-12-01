using NUnit.Framework;
using UnityEngine;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [221차] 창고 방 설계도 정합 계약 — 빌더 레거시 저장고 소품 세트 폐지 + 창고 UI 앵커의
    /// 패스 물류 책상(Storage_Desk) 승계 + 선반 위 물품/남벽 자루 더미 신설을 소스·런타임 양면으로 고정.
    /// ⚠ 음수 어서션은 자기 파일 주석 오염 회로 주의 — 대상 소스의 주석 리터럴까지 잡는 이름만 사용(빌더 잔존 카운트 0 계약).
    /// </summary>
    public class InteriorStorageParity221Tests
    {
        private const string PassRelPath = "Assets/Scripts/Systems/InteriorFurnishingPass.cs";
        private const string BuilderRelPath = "Assets/Scripts/Systems/PlayerCastleInteriorBuilder.cs";

        private static string Read(string rel) =>
            System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "..", rel));

        private static int Count(string src, string needle) =>
            src.Split(new[] { needle }, System.StringSplitOptions.None).Length - 1;

        // ── ① 빌더 레거시 저장고 세트 완전 폐지(소스 리터럴 잔존 0) ──

        [Test]
        public void Builder_LegacyStorageProps_RemovedFromSource()
        {
            string src = Read(BuilderRelPath);
            Assert.That(src, Does.Not.Contain("StorageShelf"),
                "[221차] 구 저장고 선반 오브젝트(1·2) 생성/앵커 행 완전 폐지 — 문자열 잔존 0(레이아웃 정의 앵커는 별도 파일).");
            Assert.That(src, Does.Not.Contain("StorageCrate_"),
                "[221차] 구 큐브 상자 더미 5 폐지 — 상자는 패스 Polyfork 소품으로 승계.");
            Assert.That(src, Does.Not.Contain("StorageBarrel"),
                "[221차] 구 통 프리미티브 폐지 — 통은 패스 Polyfork 소품으로 승계.");
            Assert.That(src, Does.Not.Contain("StorageSign"),
                "[221차] 구 저장고 안내판 폐지 — 이름판은 패스 물류 책상 라벨로 승계.");
        }

        [Test]
        public void Builder_KeepsStorageGate_AndMovesNavigationSign()
        {
            string src = Read(BuilderRelPath);
            // [122차 빈 실내 규칙] 훅 무손상 — 저장고 배치 프롬프트 경로 유지.
            Assert.That(src, Does.Contain("InteriorStationPlacer.OnEmptyInteriorBuilt(room, territoryKey)"),
                "[122차] 빈 실내 시설 배치 훅 — [221차]에서 무손상.");
            // 네비게이션 보조 팻말 — 물류 책상 옆으로 이동(삭제 아님).
            Assert.That(src, Does.Contain("SetAnchorPosition(room, \"Sign_Storage\", new Vector2(47f, 11.5f))"),
                "[221차] 저장고 안내 팻말 — 물류 책상 옆(47, 11.5)으로 이동.");
        }

        // ── ② 창고 UI 앵커 — 패스 물류 책상으로 승계 배선 ──

        [Test]
        public void Pass_WiresWarehouseUiOntoLogisticsDesk()
        {
            string pass = Read(PassRelPath);
            string builder = Read(BuilderRelPath);

            // 시그니처 승계 — 빌더가 판정한 영지 키를 패스가 그대로 소비.
            Assert.That(builder, Does.Contain(
                    "InteriorFurnishingPass.ApplyCastle(room, layoutDefinition, nationStyle, territoryKey)"),
                "[221차] 패스 호출에 영지 키 전달.");
            Assert.That(pass, Does.Contain(
                    "public static void ApplyCastle(GameObject room, InteriorLayoutDefinition layout, string nationStyle, string territoryKey)"),
                "[221차] ApplyCastle 영지 키 파라미터 신설.");

            // 리플렉션 부착은 빌더 헬퍼 단일 소스 재사용(Systems→UI 참조 금지 계약 유지).
            Assert.That(pass, Does.Contain("PlayerCastleInteriorBuilder.AttachUiComponent(storageDesk,"),
                "[221차] 물류 책상에 창고 UI 리플렉션 부착(빌더 헬퍼 재사용).");
            Assert.That(pass, Does.Contain("PlayerCastleInteriorBuilder.TerritoryWarehouseTypeName, territoryKey"),
                "[221차] 창고 UI 타입 이름 — 기존 앵커와 동일 상수 소비.");
            Assert.That(pass, Does.Contain("PlayerCastleInteriorBuilder.AddNameplate(storageDesk, \"🎒 창고\")"),
                "[221차] 물류 책상 이름판(🎒 창고).");
            // [122차 빈 실내 규칙] — 시설 미구성실에서는 UI를 붙이지 않는다(배치 프롬프트 게이트 유지).
            Assert.That(pass, Does.Contain("storageDesk != null && PlayerCastleInteriorBuilder.FurnishStations"),
                "[221차] 창고 UI 부착은 시설 구성 게이트(FurnishStations) 준수.");
        }

        // ── ③ 선반 위 물품 + 남벽 자루 더미(설계도 "선반 위 항아리·상자·자루") ──

        [Test]
        public void Pass_ShelfContents_AndWallSackPile_Wired()
        {
            string src = Read(PassRelPath);

            // 북벽 선반 3 × 2 = 6 + 동벽 긴 선반 4 — 보간 템플릿 선언 1건씩.
            Assert.That(Count(src, "$\"Storage_ShelfProp_N{i}_{k}\""), Is.EqualTo(1),
                "[221차] 북벽 선반 위 물품 — 보간 루프 선언 1건(3선반×2=6 인스턴스).");
            Assert.That(Count(src, "$\"Storage_ShelfProp_E{k}\""), Is.EqualTo(1),
                "[221차] 동벽 긴 선반 위 물품 — 보간 루프 선언 1건(4 인스턴스).");
            Assert.That(src, Does.Contain("ShelfTopBoardY(nShelves[i], room.transform)"),
                "[221차] 북벽 선반 상판 Y — 판 bounds 산출(TopY 재사용 헬퍼).");
            Assert.That(src, Does.Contain("ShelfTopBoardY(eastShelf, room.transform)"),
                "[221차] 동벽 선반 상판 Y — 판 bounds 산출.");
            Assert.That(Count(src, "NormalizeMaxAxis(nProp"), Is.EqualTo(1),
                "[221차] 선반 물품 크기 정규화(수평 최대축 0.9~1.05m).");
            Assert.That(src, Does.Contain("clay-storage-pot-626452"),
                "[221차] 선반 위 항아리 — Polyfork 클레이 항아리 배선.");

            // 남벽 자루 더미 3 — 곡물 2+전리품 1(물류 책상 동측 인접).
            Assert.That(Count(src, "Storage_WallSack_"), Is.EqualTo(3),
                "[221차] 남벽 자루 더미 3(선언 리터럴 3건).");
            Assert.That(src, Does.Contain("\"grain-sack-401d96\", \"Storage_WallSack_0\""),
                "[221차] 남벽 자루 더미 — 곡물 자루 1.");
            Assert.That(src, Does.Contain("\"loot-sack-4762f5\", \"Storage_WallSack_2\""),
                "[221차] 남벽 자루 더미 — 전리품 자루 1.");
        }

        // ── 런타임 구조 검사(EditMode 실빌드 — 기존 토폴로지 테스트와 동일 비용) ──

        [Test]
        public void BuiltInterior_StorageDeskReplacesLegacyShelves_WithShelfContents()
        {
            PlayerCastleInteriorBuilder.FurnishStations = true;
            GameObject room = PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("Empire", 0);
            Assert.That(room, Is.Not.Null);
            try
            {
                var shelfProps = room.GetComponentsInChildren<Transform>(true);
                int north = 0, east = 0, sacks = 0;
                foreach (var t in shelfProps)
                {
                    if (t.name.StartsWith("Storage_ShelfProp_N", System.StringComparison.Ordinal)) north++;
                    else if (t.name.StartsWith("Storage_ShelfProp_E", System.StringComparison.Ordinal)) east++;
                    else if (t.name.StartsWith("Storage_WallSack_", System.StringComparison.Ordinal)) sacks++;
                }
                Assert.That(north, Is.EqualTo(6), "[221차] 북벽 선반 위 물품 6(선반당 2).");
                Assert.That(east, Is.EqualTo(4), "[221차] 동벽 긴 선반 위 물품 4.");
                Assert.That(sacks, Is.EqualTo(3), "[221차] 남벽 자루 더미 3.");

                Assert.That(room.transform.Find("QualityFurnish_Storage/Storage_Desk"), Is.Not.Null,
                    "[221차] 창고 UI 승계 앵커 — 물류 책상.");
                Assert.That(room.transform.Find("StorageShelf_1"), Is.Null,
                    "[221차] 구 저장고 선반 오브젝트 부재(패스 단일 소스 승계).");
                Assert.That(room.transform.Find("StorageShelf_2"), Is.Null,
                    "[221차] 구 창고 UI 앵커 오브젝트 부재(물류 책상으로 승계).");
            }
            finally
            {
                Object.DestroyImmediate(room);
                PlayerCastleInteriorBuilder.FurnishStations = false;   // [122차] 기본값 복원
            }
        }
    }
}
