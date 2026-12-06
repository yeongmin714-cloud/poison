using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [254차] UTK 창 배타성 계약테스트 — 스펙: docs/254_ROUND_SPEC.md 5번.
    ///   ①기본 배타(null) ②동일 그룹 공존 ③타 그룹 교체 ④persistent 면책 ⑤Register 배타 블록 소스핀.
    /// fake 스텁은 UTKWindowBase 파생 최소 클래스(Show 오버라이드 없음 — 실제 Show→Register→배타→Close/Unregister
    /// 경로를 전부 통과). EditMode에서 UTKWindowManager.Ensure()는 GameObject 기반으로 동작하며,
    /// DontDestroyOnLoad 등 편집모드 무해 경고 로그가 실패로 오판되지 않도록 LogAssert.ignoreFailingMessages를
    /// SetUp/TearDown에서 전환한다(사유: Ensure 내부 DontDestroyOnLoad는 EditMode에서 경고만 남기는 런타임 전용 API).
    /// static 상태(_openStack/AnyWindowOpen/_updater)는 TearDown의 finally에서 복원.
    /// </summary>
    public class UTKWindowExclusivity254Tests
    {
        private sealed class StubWindow : UTKWindowBase
        {
            private readonly string _group;

            public StubWindow(string title, string group) : base(title, new Vector2Int(8, 8))
            {
                name = title;
                _group = group;
            }

            // [254차 P-4 후속] 베이스(ProjectName.UI 어셈블리)의 CoGroup은 protected internal 가상 속성이며,
            // ProjectName.UI가 본 테스트 어셈블리에 InternalsVisibleTo를 부여하므로(NPCDialoguePanelUTK.cs:7)
            // internal 부분이 보이는 friend 어셈블리에서는 오버라이드도 protected internal로 선언해야 한다
            // (C# 오버라이드 접근성 규칙 — protected 단독 선언 시 CS0507, QA 실측: TestOutput/compile254.log).
            protected internal override string CoGroup => _group;
        }

        private static readonly FieldInfo UpdaterField =
            typeof(UTKWindowManager).GetField("_updater", BindingFlags.NonPublic | BindingFlags.Static);
        private bool _prevIgnoreFailingMessages;

        [SetUp]
        public void SetUp()
        {
            _prevIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                // 스택 복원 — Close() 경유 Unregister(AnyWindowOpen 갱신 포함).
                var open = new List<UTKWindowBase>(UTKWindowManager.OpenWindows);
                foreach (var w in open)
                    w.Close();
                Assert.That(UTKWindowManager.OpenCount, Is.Zero, "테스트 후 스택 잔존 금지");
            }
            finally
            {
                // Ensure()가 만든 Updater GameObject 정리 + static 참조 해제(다음 테스트 오염 방지).
                if (UpdaterField != null)
                {
                    var updater = UpdaterField.GetValue(null) as Component;
                    UpdaterField.SetValue(null, null);
                    if (updater != null)
                        Object.DestroyImmediate(updater.gameObject);
                }
                LogAssert.ignoreFailingMessages = _prevIgnoreFailingMessages;
            }
        }

        [Test]
        public void DefaultExclusivity_NewWindowClosesExistingUnGroupedWindows()
        {
            var a = new StubWindow("A", null);
            var b = new StubWindow("B", null);

            a.Show();
            Assert.That(a.IsOpen, Is.True, "선개방 A 유지");
            Assert.That(UTKWindowManager.OpenCount, Is.EqualTo(1));

            b.Show();
            Assert.That(b.IsOpen, Is.True);
            Assert.That(a.IsOpen, Is.False, "①기본 배타 — B 개방 시 A 자동 닫힘");
            Assert.That(UTKWindowManager.OpenCount, Is.EqualTo(1));
            Assert.That(UTKWindowManager.TopWindow, Is.SameAs(b));
        }

        [Test]
        public void SameCoGroup_WindowsCoexist_InventoryPair()
        {
            var a = new StubWindow("InvA", "inventory");
            var b = new StubWindow("InvB", "inventory");

            a.Show();
            b.Show();

            Assert.That(a.IsOpen, Is.True, "②동일 그룹 공존 — A 유지");
            Assert.That(b.IsOpen, Is.True);
            Assert.That(UTKWindowManager.OpenCount, Is.EqualTo(2));
            Assert.That(UTKWindowManager.TopWindow, Is.SameAs(b));
        }

        [Test]
        public void CrossGroup_DefaultWindowReplacesGroupedWindow()
        {
            var a = new StubWindow("InvA", "inventory");
            var c = new StubWindow("C", null);

            a.Show();
            c.Show();

            Assert.That(a.IsOpen, Is.False, "③타 그룹 교체 — 그룹 창 A는 기본(null) 창 C에 닫힘");
            Assert.That(c.IsOpen, Is.True);
            Assert.That(UTKWindowManager.OpenCount, Is.EqualTo(1));
            Assert.That(UTKWindowManager.TopWindow, Is.SameAs(c));
        }

        [Test]
        public void PersistentWindow_IsExemptBothAsTriggerAndAsTarget()
        {
            var d = new StubWindow("D", null);
            var p = new StubWindow("HUD", "persistent");
            var e = new StubWindow("E", null);

            // persistent 개방 = 트리거 면책 — 기존 일반 창을 닫지 않음.
            d.Show();
            p.Show();
            Assert.That(d.IsOpen, Is.True, "persistent 개방은 기존 창을 닫지 않음(트리거 면책)");
            Assert.That(p.IsOpen, Is.True);

            // 타 창 개방 시 persistent는 대상 면책으로 유지, 일반 창 D만 배타로 닫힘.
            e.Show();
            Assert.That(p.IsOpen, Is.True, "④persistent 면책 — 이후 타 창 개방에도 유지");
            Assert.That(e.IsOpen, Is.True);
            Assert.That(d.IsOpen, Is.False, "일반 창 D는 배타로 닫힘(persistent만 면책)");
            Assert.That(UTKWindowManager.OpenCount, Is.EqualTo(2));
            Assert.That(UTKWindowManager.TopWindow, Is.SameAs(e));
        }

        [Test]
        public void RegisterExclusivityBlock_SourcePins_254Markers()
        {
            var managerSrc = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/UTKWindowManager.cs");
            Assert.That(managerSrc, Does.Contain("[254차]"), "⑤소스핀 — Register 배타 블록 마커");
            Assert.That(managerSrc, Does.Contain("ApplyCoGroupExclusivity(window);"), "Register 진입부(스택 추가 전) 배타 호출");
            Assert.That(managerSrc, Does.Contain("[254차][WinExcl]"), "닫힘 로그 1행");

            var baseSrc = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/UTKWindowBase.cs");
            Assert.That(baseSrc, Does.Contain("protected internal virtual string CoGroup"), "CoGroup 가상 속성 신설");
        }
    }
}
