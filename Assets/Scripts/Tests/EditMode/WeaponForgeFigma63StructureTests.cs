using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [구조 괴리 수리 핀] WeaponForgeUTK — Figma 63:5 진실치 대조표(weaponforge-63.md, 2026-12-03 실측) G1-G5 수리.
    /// G1 필터 탭 4개(63:27-34) · G2 스토리지 헤더 문구(63:183/184) · G3 Detail/Storage 닫기 버튼(63:118/185) ·
    /// G4 패널 코너 데칼 4코너×3패널(63:7-18/102-113/169-180) · G5 비활성 탭 라벨 굵기 700(63:30/32/34).
    /// CBB 무변경 핀 — 공용 벤치 골격(AlchemyBenchUTK/CookingBenchUTK 상속) 렌더 무변경 보증.
    /// </summary>
    public class WeaponForgeFigma63StructureTests
    {
        private static WeaponForgeUTK ConstructBench()
        {
            var instanceField = typeof(WeaponForgeUTK).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
            var host = (WeaponForgeUTK)instanceField.GetValue(null);
            if (host == null)
            {
                var ctor = typeof(WeaponForgeUTK).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
                host = (WeaponForgeUTK)ctor.Invoke(null);
                instanceField.SetValue(null, host);
            }
            return host;
        }

        private static void InvokePrivate(object instance, string methodName)
        {
            var method = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName + " 존재");
            method.Invoke(instance, null);
        }

        [Test]
        public void G1_FilterBar_HasFourTabsWithExactLabels()
        {
            var host = ConstructBench();
            InvokePrivate(host, "OnWindowOpen");     // 베이스 RebuildFilters + v1 동기화
            InvokePrivate(host, "RefreshV1Dynamic");
            var bar = host.CraftPanelRoot.Q<VisualElement>("craft-bench-recipe-filters");
            Assert.That(bar, Is.Not.Null);
            var tabs = bar.Query<Button>().ToList();
            Assert.That(tabs.Count, Is.EqualTo(4), "G1 — Figma 63:27-34 탭 4개(구값 1탭 \"전체\"만 생성).");
            string[] expected = { "전체", "무기", "장비", "도구" };   // 63:27/29/31/33
            for (int i = 0; i < expected.Length; i++)
                Assert.That(tabs[i].text, Is.EqualTo(expected[i]), "G1 탭 라벨[" + i + "] — 63:" + (27 + i * 2) + ".");
            int activeCount = 0;
            foreach (var tab in tabs)
                if (tab.enabledSelf == false) activeCount++;   // 기반 활성 표현 = SetEnabled(false)
            Assert.That(activeCount, Is.EqualTo(1), "활성 탭 1개(전체, 63:27).");
        }

        [Test]
        public void G5_AllTabs_IncludingInactive_AreBold()
        {
            var host = ConstructBench();
            InvokePrivate(host, "OnWindowOpen");
            InvokePrivate(host, "RefreshV1Dynamic");
            var bar = host.CraftPanelRoot.Q<VisualElement>("craft-bench-recipe-filters");
            foreach (var tab in bar.Query<Button>().ToList())
            {
                // G5 — 63:30/32/34 비활성 라벨도 700(구값 Normal, 진실치 대조표 G5 기록).
                Assert.That(tab.style.unityFontStyleAndWeight.value, Is.EqualTo(FontStyle.Bold),
                    "탭 라벨 '" + tab.text + "' — 활성/비활성 전부 fw700.");
                Assert.That(tab.style.fontSize.value.value, Is.EqualTo(15.6f).Within(0.001f), "63:28 라벨 15.6.");
            }
        }

        [Test]
        public void G2_StorageHeader_UsesFigmaPhrases()
        {
            var host = ConstructBench();
            var header = host.StoragePanelRoot.Q<VisualElement>("craft-bench-storage-header");
            Assert.That(header, Is.Not.Null);
            var labels = header.Query<Label>().ToList();
            Assert.That(labels[0].text, Is.EqualTo("재료 가방"),
                "G2 제목 63:183(구값 CBB:95 \"재료 보관함\" — CBB 무수정, WF override).");
            Assert.That(labels.Exists(label => label.text == "INGREDIENTS"), Is.True,
                "G2 부제 63:184(구값 CBB:177 \"INVENTORY\" — WF v1 레이어 문구 교체).");
            Assert.That(labels.Exists(label => label.text == "INVENTORY"), Is.False,
                "구값 \"INVENTORY\" 잔존 금지.");
        }

        [Test]
        public void G3_DetailAndStorageHeaders_HaveCloseButtons()
        {
            var host = ConstructBench();
            var detailClose = host.DetailPanelRoot.Q<Button>("wf-detail-close-button");
            Assert.That(detailClose, Is.Not.Null, "G3 — 63:118 CloseBtn(구값: 미생성, 진실치 대조표 G3 기록).");
            Assert.That(detailClose.text, Is.EqualTo("✕"), "Craft 63:23 동일 글리프.");
            Assert.That(detailClose.style.width.value.value, Is.EqualTo(31.2f).Within(0.001f), "W7 스킨 31.2².");
            Assert.That(detailClose.style.backgroundColor.value.a, Is.EqualTo(0.059f).Within(0.002f), "fill #FFFFFF@0.059.");
            var storageClose = host.StoragePanelRoot.Q<Button>("wf-storage-close-button");
            Assert.That(storageClose, Is.Not.Null, "G3 — 63:185 CloseBtn.");
            Assert.That(storageClose.style.borderTopLeftRadius.value.value, Is.EqualTo(7.2f).Within(0.001f), "r7.2.");
        }

        [Test]
        public void G4_AllThreePanels_HaveFourCornerDecals()
        {
            var host = ConstructBench();
            foreach (var panel in new[] { host.CraftPanelRoot, host.DetailPanelRoot, host.StoragePanelRoot })
            {
                Assert.That(panel, Is.Not.Null);
                Assert.That(panel.Q("DecalTL"), Is.Not.Null, "G4 — 63:7-18 등 DecalTL(구값: 데칼 0).");
                Assert.That(panel.Q("DecalTR"), Is.Not.Null, "G4 DecalTR.");
                Assert.That(panel.Q("DecalBL"), Is.Not.Null, "G4 DecalBL.");
                Assert.That(panel.Q("DecalBR"), Is.Not.Null, "G4 DecalBR.");
                var tl = panel.Q("DecalTL");
                Assert.That(tl.style.width.value.value, Is.EqualTo(14.4f).Within(0.001f), "데칼 14.4².");
                Assert.That(tl.style.height.value.value, Is.EqualTo(14.4f).Within(0.001f), "데칼 14.4².");
                Assert.That(tl.style.borderTopWidth.value, Is.EqualTo(1.8f).Within(0.001f), "L자 2면 보더 굵기 1.8.");
                Assert.That(tl.style.borderLeftWidth.value, Is.EqualTo(1.8f).Within(0.001f), "L자 2면 보더 굵기 1.8.");
            }
        }

        [Test]
        public void CraftBenchBase_Unchanged_SharedContractPin()
        {
            // CBB 무변경 핀 — 공용 골격(AlchemyBenchUTK/CookingBenchUTK 상속) 구값 유지로 렌더 무변경 보증.
            // WF 수리는 전부 파생 override/v1 레이어로만 수행.
            string source = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs");
            Assert.That(source, Does.Contain("\"재료 보관함\""), "CBB:95 구값 제목 유지 — 파생(WF)에서만 override.");
            Assert.That(source, Does.Contain("\"INVENTORY\""), "CBB:177 구값 부제 유지 — WF v1 레이어에서 교체.");
            Assert.That(source, Does.Contain("new[] { \"전체\" }"), "CBB:104 기본 필터 1탭 유지 — WF에서 override.");
            Assert.That(source, Does.Not.Contain("AddCornerDecals"), "G4 데칼은 CBB가 아닌 WF v1 레이어 소관.");
        }
    }
}
