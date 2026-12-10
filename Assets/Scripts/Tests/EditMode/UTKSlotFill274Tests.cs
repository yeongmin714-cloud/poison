using System.IO;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [274차 A] 아이콘 = 셀 꽉참 수리 소스 핀 — UTKSlot 단일 소스(UTKControls.cs) 계약.
    /// 근원: TestOutput/probe274_result.txt — ①레이어 근원=아이콘 텍스처 컨텐츠 bbox가 텍스처의 53~78%
    /// (ScaleToFit이 여백 포함 축소 렌더) ②레이어 부수=count 라벨 플로우로 iconHost 세로 축소(81.6셀→81×65.3).
    ///  ① iconHost 절대 오버레이 핀 — Position.Absolute + 4면 인셋 4(224차 인벤 합의 인셋)
    ///  ② 크롭 헬퍼 핀 — 알파&gt;8 bbox 1회 계산 + instanceID 캐시 + 공유 원본 불변 소유 복사본
    ///  ③ 계약 주석 핀 — [274차] 셀 꽉참 · 원장 아이콘 래퍼 면제 기록
    /// 참고(무손상 확인 2026-12-09): HotbarIconFillTests는 HotbarUIUTK.cs만 단정(본 수리 미접촉),
    /// ClickFxGridGate255Tests는 "public class UTKSlot : VisualElement" 선언 핀(본 수리 선언 불변),
    /// CraftBenchStorageCellFigma242Tests 미호출 flexGrow 1 핀(생성자 flexGrow 유지로 충족),
    /// IconFill255Tests는 opt-in 호출 후 margin/크기 핀(ApplyFigmaSlotGeometry relative 복원으로 충족).
    /// 실제 렌더 검증은 Play/QA 영역 — EditMode는 소스 계약만(기존 관행 준수).
    /// </summary>
    public class UTKSlotFill274Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/UTKControls.cs";

        [Test]
        public void IconHost_IsAbsoluteOverlay_Inset4_AllSides()
        {
            string src = File.ReadAllText(SrcPath);
            Assert.That(src, Does.Contain("_iconHost.style.position = Position.Absolute;"),
                "[274차 A] iconHost 절대 오버레이 — count 라벨 플로우와 무관하게 셀 전면 커버(레이어② 수리).");
            Assert.That(src, Does.Contain("_iconHost.style.left = 4f;"),
                "[274차 A] 인셋 좌 4(224차 인벤 합의 인셋).");
            Assert.That(src, Does.Contain("_iconHost.style.top = 4f;"),
                "[274차 A] 인셋 상 4.");
            Assert.That(src, Does.Contain("_iconHost.style.right = 4f;"),
                "[274차 A] 인셋 우 4 — 4면 인셋으로 셀 크기 무관 꽉 참.");
            Assert.That(src, Does.Contain("_iconHost.style.bottom = 4f;"),
                "[274차 A] 인셋 하 4.");
        }

        [Test]
        public void AlphaBBoxCropHelper_Exists_WithInstanceIDCache()
        {
            string src = File.ReadAllText(SrcPath);
            Assert.That(src, Does.Contain("private static Texture2D GetCroppedByAlphaBBox(Texture2D source)"),
                "[274차 A] 알파-bbox 크롭 헬퍼 존재(레이어① 근원 수리 — 컨텐츠만 담은 복사본).");
            Assert.That(src, Does.Contain("private static readonly Dictionary<int, Texture2D> _croppedCache"),
                "[274차 A] 크롭본 캐시 = static Dictionary by instanceID(1회 계산 — 단일 스레드 UI 경로).");
            Assert.That(src, Does.Contain("private static StyleBackground ToFillBackground(Texture2D tex)"),
                "[274차 A] 크롭본 우선 배경 헬퍼 — 크롭 불가 시 UTKTextureSafe 폴백 경로.");
            Assert.That(src, Does.Contain("_iconHost.style.backgroundImage = ToFillBackground(tex);"),
                "[274차 A] SetIcon 경유 크롭 배경 적용.");
            Assert.That(src, Does.Contain("public void SetGhostIcon(Texture2D tex)"),
                "[274차 A] 고스트 프리뷰 진입점 불변(동일 크롭 적용 대상).");
            Assert.That(src, Does.Contain("hideFlags = HideFlags.HideAndDontSave"),
                "[274차 A] 크롭본 = 소유 복사본(HideAndDontSave) — 공유 원본 텍스처 불변(U8 수리 선례 계약).");
            Assert.That(src, Does.Contain("AlphaBBoxThreshold = 8f / 255f"),
                "[274차 A] 알파 임계 8(0..255) — 프로브 계약값 핀.");
        }

        [Test]
        public void Contract274_CommentPin_FullFillAndOriginalWrapperExempt()
        {
            string src = File.ReadAllText(SrcPath);
            Assert.That(src, Does.Contain("아이콘 = 셀 꽉참 계약"),
                "[274차] 셀 꽉참 계약 주석 존재(사용자 승인 2026-12-09).");
            Assert.That(src, Does.Contain("원장 아이콘 래퍼 면제"),
                "[274차] 원장 아이콘 래퍼(38.4/81.6·33.6/76.8·loot 38.4) 면제 — 정합 대조에서 아이콘 래퍼 크기 제외 기록.");
        }
    }
}
