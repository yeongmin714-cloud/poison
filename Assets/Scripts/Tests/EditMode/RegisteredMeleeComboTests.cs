using System.Reflection;
using NUnit.Framework;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    public class RegisteredMeleeComboTests
    {
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

        [TestCase(1, 0.5f)]
        [TestCase(2, 1f)]
        [TestCase(3, 1f)]   // [168-P1] 상한 클램프 — 3클릭은 2클릭 경계로 수렴
        public void AcceptedSwordClickCount_AdvancesBoundaryInTheSameWeaponComboClip(int clicks, float expectedLimit)
        {
            var method = typeof(HumanoidClipDriver).GetMethod("GetMeleeComboPlaybackLimit", PrivateStatic);
            Assert.That(method, Is.Not.Null);
            Assert.That((float)method.Invoke(null, new object[] { clicks }), Is.EqualTo(expectedLimit).Within(0.0001f));
        }

        [Test]
        public void PlayerController_MapsSingleWeaponComboStateToWeaponComboClip()
        {
            var controllerPath = System.IO.Path.Combine(UnityEngine.Application.dataPath,
                "Resources/Animation/Controllers/Player_AC.controller");
            string controller = System.IO.File.ReadAllText(controllerPath);
            var state = System.Text.RegularExpressions.Regex.Match(controller,
                @"(?s)m_Name: WeaponCombo\r?\n  m_Speed: 4(?:\.0)?.*?m_Motion: \{fileID: [^,]+, guid: ([0-9a-f]{32})");
            Assert.That(state.Success, Is.True, "The single WeaponCombo Animator state must bind an authored clip.");
            // [617차] 의도보존 주석 — 이 계약은 검 5타 세그먼트화로 '정당 진화'했다: 클릭 1~2는 여전히 원본
            // Weapon_Combo_2 클립(cf0d6240…)을 공유 분절로 재생하므로 guid 단언 자체는 무수정이며, 클릭 3~5만
            // VARCO 신규 3클립 전용 스테이트(WeaponComboStage3/4/5)로 분리된다. 테스트 바디 재작성 금지 계약
            // (스펙 §2) 준수 — expected 문자열만 갱신한다.
            Assert.That(state.Groups[1].Value, Is.EqualTo("cf0d62405fd723f4094948a660129696"),
                "Clicks 1-2 keep the legacy Weapon_Combo_2 clip; clicks 3-5 play dedicated VARCO stage clips [617차].");
        }

        [Test]
        public void PlayerController_AttackThrustOpenerRunsAtQuadSpeed()
        {
            var controllerPath = System.IO.Path.Combine(UnityEngine.Application.dataPath,
                "Resources/Animation/Controllers/Player_AC.controller");
            string controller = System.IO.File.ReadAllText(controllerPath);
            var state = System.Text.RegularExpressions.Regex.Match(controller,
                @"(?s)m_Name: AttackThrust\r?\n  m_Speed: 4(?:\.0)?");
            Assert.That(state.Success, Is.True,
                "[215-P-S1] AttackThrust 오프너 m_Speed=4(3.77s→~0.94s) — WeaponCombo/AttackCombo3=4와 정합, 팔로업 윈도우 1.8s 내 더블클릭 리듬 보장.");
        }

        [Test]
        public void WeaponComboStrikeMarkers_AreOneShotAndInsideEachAuthorizedClipSegment()
        {
            var marker = typeof(HumanoidClipDriver).GetMethod("GetMeleeComboStrikeNormalizedTime", PrivateStatic);
            var resolve = typeof(HumanoidClipDriver).GetMethod("TryResolveMeleeComboHit", PrivateStatic);
            Assert.That(marker, Is.Not.Null);
            Assert.That(resolve, Is.Not.Null);
            var resolved = new bool[2];
            float first = (float)marker.Invoke(null, new object[] { 1 });
            float second = (float)marker.Invoke(null, new object[] { 2 });
            Assert.That(first, Is.GreaterThan(0f).And.LessThan(0.5f));
            Assert.That(second, Is.GreaterThan(0.5f).And.LessThan(1f));   // [168-P1] 2세그먼트 스트라이크(1.32/2=0.66)
            Assert.That(resolve.Invoke(null, new object[] { 1, first - 0.001f, resolved }), Is.EqualTo(false));
            Assert.That(resolve.Invoke(null, new object[] { 1, first, resolved }), Is.EqualTo(true));
            Assert.That(resolve.Invoke(null, new object[] { 1, 0.99f, resolved }), Is.EqualTo(false));
        }

        [Test]
        public void BufferedRegisteredStages_AreBoundedToTwoClicks()
        {
            var capacity = typeof(HumanoidClipDriver).GetMethod("HasComboFollowupCapacity", PrivateStatic);
            Assert.That(capacity, Is.Not.Null);
            Assert.That(capacity.Invoke(null, new object[] { 1, 0 }), Is.EqualTo(true));
            Assert.That(capacity.Invoke(null, new object[] { 1, 1 }), Is.EqualTo(false),
                "AcceptedClicks already includes the buffered second click; the combo is full at two. [168-P1]");
            Assert.That(capacity.Invoke(null, new object[] { 2, 0 }), Is.EqualTo(false));
            Assert.That(capacity.Invoke(null, new object[] { 1, 2 }), Is.EqualTo(false));
            Assert.That(capacity.Invoke(null, new object[] { 3, 0 }), Is.EqualTo(false));
        }
    }
}
