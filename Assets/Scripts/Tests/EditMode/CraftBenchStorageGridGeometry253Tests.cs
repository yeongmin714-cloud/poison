using System.IO;
using NUnit.Framework;
using UnityEngine;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [253차 P-B] 크래프트벤치 보유재료(저장고) 그리드 기하 정합 계약테스트.
    /// StorageGridBounds(1296,223.8,456,537.6) Figma 기하 vs 셀 배치 수식의 수치 정합 잠금 —
    /// 첫 셀 원점 / 진행(스트라이드) / 우하단 경계 / 오버플로우 0(253차 스펙 §B: 수치 정합이 유일한 판정 기준).
    /// 수리 내역: StorageCellCount 25→30(6행×5열 — bounds 높이 537.6 == 6행 총합), 말행 marginBottom 절단.
    /// </summary>
    public class CraftBenchStorageGridGeometry253Tests
    {
        private const string BasePath = "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs";

        [Test]
        public void StorageGrid_Constants_FigmaTruth_Pinned()
        {
            // 상수는 Figma 값 우선(253차 위임 규약) — 셀 크기/갭/bounds 불변, 셀수만 수리.
            Assert.That(CraftBenchBaseUTK.StorageGridBounds,
                Is.EqualTo(new Rect(1296f, 223.8f, 456f, 537.6f)), "StorageGridBounds Figma 진실원(1296,223.8,456,537.6).");
            Assert.That(CraftBenchBaseUTK.StorageCellSize, Is.EqualTo(81.6f).Within(0.001f), "셀 81.6.");
            Assert.That(CraftBenchBaseUTK.StorageCellGap, Is.EqualTo(9.6f).Within(0.001f), "갭 9.6.");
            Assert.That(CraftBenchBaseUTK.StorageColumnCount, Is.EqualTo(5), "5열.");
            Assert.That(CraftBenchBaseUTK.StorageCellCount, Is.EqualTo(30),
                "[253차 P-B] 30셀(6행×5열) — bounds 높이 537.6 == 6행 총합(웨어하우스 GetStorageGridContentHeight(30)==537.6 동일 기하).");
        }

        [Test]
        public void StorageGrid_Geometry_OriginProgressionBoundary_Consistent()
        {
            int cols = CraftBenchBaseUTK.StorageColumnCount;
            int count = CraftBenchBaseUTK.StorageCellCount;
            int rows = count / cols;
            float cell = CraftBenchBaseUTK.StorageCellSize;
            float gap = CraftBenchBaseUTK.StorageCellGap;
            float stride = cell + gap;
            Rect bounds = CraftBenchBaseUTK.StorageGridBounds;

            Assert.That(count % cols, Is.EqualTo(0), "셀수는 열수로 정확히 나뉜다(잔행 0).");
            Assert.That(rows, Is.EqualTo(6), "[253차 P-B] 6행.");

            // 첫 셀 원점 — 그리드 region 원점(패널 로컬) == StorageGridBounds - StoragePanelBounds 원점.
            var panelLocalOrigin = new Vector2(
                bounds.x - CraftBenchBaseUTK.StoragePanelBounds.x,
                bounds.y - CraftBenchBaseUTK.StoragePanelBounds.y);
            Assert.That(panelLocalOrigin, Is.EqualTo(new Vector2(24f, 139.8f)),
                "그리드 패널 로컬 원점 (24,139.8) — 첫 셀은 그리드 원점(선행 마진 0)에서 시작.");

            // 진행 — 셀0 → 말열 x (cols-1)×stride, 말행 y (rows-1)×stride.
            Assert.That((cols - 1) * stride, Is.EqualTo(364.8f).Within(0.001f), "말열 x 진행 4×91.2.");
            Assert.That((rows - 1) * stride, Is.EqualTo(456f).Within(0.001f), "[253차 P-B] 말행 y 진행 5×91.2(6행).");

            // 우하단 경계 — 총합(셀+갭, 말행/말열 갭 절단)이 bounds 내, 세로는 정확히 채움(오버플로우 0).
            float contentW = cols * cell + (cols - 1) * gap;
            float contentH = rows * cell + (rows - 1) * gap;
            Assert.That(contentW, Is.EqualTo(446.4f).Within(0.001f), "가로 총합 446.4 ≤ 456.");
            Assert.That(contentH, Is.EqualTo(537.6f).Within(0.001f),
                "[253차 P-B] 세로 총합 537.6 == bounds.height(말행 갭 절단 전제).");
            Assert.That(contentW, Is.LessThanOrEqualTo(bounds.width + 0.001f), "가로 오버플로우 0.");
            Assert.That(contentH, Is.LessThanOrEqualTo(bounds.height + 0.001f), "세로 오버플로우 0.");
            Assert.That(bounds.x + contentW, Is.EqualTo(1742.4f).Within(0.001f),
                "말열 우단 절대 x(캔버스) — bounds 우단 1752 이내.");
            Assert.That(bounds.y + contentH, Is.EqualTo(761.4f).Within(0.001f),
                "[253차 P-B] 말행 하단 절대 y == bounds 하단 761.4 — 우하단 경계 정합.");
        }

        [Test]
        public void StorageGrid_PlacementFormula_SourcePins_253()
        {
            string src = File.ReadAllText(BasePath);
            Assert.That(src, Does.Contain("public const int StorageCellCount = 30;"), "[253차 P-B] 30셀 상수.");
            Assert.That(src, Does.Contain(
                "cell.style.marginRight = i % StorageColumnCount == StorageColumnCount - 1 ? 0f : StorageCellGap"),
                "말열 marginRight 절단 불변([144차] 마진식).");
            Assert.That(src, Does.Contain(
                "cell.style.marginBottom = i >= StorageCellCount - StorageColumnCount ? 0f : StorageCellGap"),
                "[253차 P-B] 말행 marginBottom 절단(세로 총합 == bounds.height).");
            Assert.That(src, Does.Contain("cell.style.width = StorageCellSize;"), "셀 폭 원문 불변.");
            Assert.That(src, Does.Contain("cell.style.height = StorageCellSize;"), "셀 높이 원문 불변.");
            Assert.That(src, Does.Contain(
                "CreateRegion(\"craft-bench-storage-grid\", new Rect(24f, 139.8f, 456f, 537.6f))"),
                "그리드 region == StorageGridBounds 패널 로컬(원점 정합).");
            Assert.That(src, Does.Contain("position = Position.Absolute"),
                "region 절대 배치 — 부모 오프셋 이중부여 구조 없음.");
        }
    }
}
