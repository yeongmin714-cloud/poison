using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [아이콘 꽉 채움 수리] 핫바 아이콘 호스트 명시 배치 계약테스트 — 실제 렌더는 Play 영역, EditMode는 소스계약만.
    /// 근원: 224차 인벤 수리(InventoryWindowUTK.ApplyDarkSlotBase — 셀 꽉 채움 아이콘 호스트, 인셋 4px + 크기−8)와
    /// 동일 취급을 핫바(HotbarUIUTK)에도 적용. [244차] 근원 인벤은 Figma 정합(아이콘 38.4²@21.6)으로 계약 진화 —
    /// 핫바 4px 꽉 채움은 본 창 고유 계약으로 유지(본 테스트는 HotbarUIUTK만 단정, 인벤 미접촉). UTKSlot.SetIcon/ScaleToFit은 iconHost 크기를 재설정하지 않으므로
    /// 호스트 명시 크기가 곧 아이콘 렌더 상한 — 기본 100%와 등가여도 후속 CSS/구조 변경 잠금 목적으로 블록 유지.
    ///  ① 인셋 상수 존재 — const float iconInset = 4f
    ///  ② 크기식 존재 — SlotSize - iconInset * 2f (width/height 모두)
    ///  ③ iconHost 명시 배치 존재 — slot.IconHost 접근 + Absolute + left/top 인셋
    /// </summary>
    public class HotbarIconFillTests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/HotbarUIUTK.cs";

        [Test]
        public void HotbarIconHost_UsesExplicitFillInset4()
        {
            string src = System.IO.File.ReadAllText(SrcPath);
            Assert.That(src, Does.Contain("const float iconInset = 4f;"),
                "아이콘 인셋 상수 존재 — 224차 인벤 패턴과 동일 수치(4px).");
        }

        [Test]
        public void HotbarIconHost_SizeFormula_IsSlotSizeMinus8()
        {
            string src = System.IO.File.ReadAllText(SrcPath);
            Assert.That(src, Does.Contain("iconHost.style.width = SlotSize - iconInset * 2f;"),
                "아이콘 호스트 폭 = SlotSize−8 — 슬롯 꽉 채움(인셋 4px 양쪽).");
            Assert.That(src, Does.Contain("iconHost.style.height = SlotSize - iconInset * 2f;"),
                "아이콘 호스트 높이 = SlotSize−8 — 슬롯 꽉 채움(인셋 4px 양쪽).");
        }

        [Test]
        public void HotbarIconHost_ExplicitPlacementViaIconHostAccessor()
        {
            string src = System.IO.File.ReadAllText(SrcPath);
            Assert.That(src, Does.Contain("var iconHost = slot.IconHost;"),
                "UTKSlot.IconHost 접근자로 아이콘 호스트 획득 — 인벤 224차와 동일 경로.");
            Assert.That(src, Does.Contain("iconHost.style.position = Position.Absolute;"),
                "아이콘 호스트 절대 배치 — flexGrow 유연 배치 의존 제거(잠금).");
            Assert.That(src, Does.Contain("iconHost.style.left = iconInset;"),
                "아이콘 호스트 좌측 인셋.");
            Assert.That(src, Does.Contain("iconHost.style.top = iconInset;"),
                "아이콘 호스트 상단 인셋.");
        }
    }
}
