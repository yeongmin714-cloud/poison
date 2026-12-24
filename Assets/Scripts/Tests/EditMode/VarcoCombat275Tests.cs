using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProjectName.Core;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [275차 Phase B-5] VARCO 전투 확장 신규 테스트 — 기존 테스트 무수정 원칙 하에 신규 추가만.
    /// ①5타 체인(클릭 5회 수용·6회 거부) ②무기별 체인 테이블(Fist=3/Sword=5/Spear=2/Bow=0/폴백=3)
    /// ③점프공격 게이트(공중·쿨다운·비막기) ④Block bool 파라미터+상태 존재(컨트롤러 YAML 독석 —
    /// HumanoidClipDriverComboTests.WeaponComboPlaybackSpeedAndFollowupWindow 선례)
    /// ⑤Dodge 방향→상태명 매핑(드라이버 단일 소스).
    /// 무플립 핀: 기존 2클릭 계약(무파라미터 오버로드=레거시 2, 플레이백 한도 0.5/1.0) 동시 검증.
    /// </summary>
    public class VarcoCombat275Tests
    {
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
        private const string ControllerPath = "Assets/Resources/Animation/Controllers/Player_AC.controller";

        // ── ① 5타 체인 — maxClicks=5 신규 경로 수용, 6회 거부 ──

        [Test]
        public void FiveClickChain_AcceptsFiveFollowupsAndRejectsSixth()
        {
            var combo = new MeleeComboStateMachine(5);
            combo.Start(5f);
            Assert.That(combo.AcceptedClicks, Is.EqualTo(1), "오프너 클릭은 Start에서 1로 시드.");

            for (int i = 1; i <= 4; i++)
            {
                float now = 5f + 0.1f * i;
                Assert.That(combo.TryAcceptFollowup(now, 0.85f), Is.True,
                    $"윈도우 내 클릭 {i + 1}은 수용(5타 체인 — 275차 B3).");
            }
            Assert.That(combo.AcceptedClicks, Is.EqualTo(5));

            Assert.That(combo.TryAcceptFollowup(5.5f, 0.85f), Is.False,
                "6번째 클릭은 전역 상한(MaxMeleeComboClicks=5) 초과로 거부.");
            Assert.That(combo.AcceptedClicks, Is.EqualTo(5), "거부 후 수용 수 불변.");
        }

        [Test]
        public void FiveClickChain_ExitsOnlyAfterFullClipWhenAllClicksAccepted()
        {
            var combo = new MeleeComboStateMachine(5);
            combo.Start(5f);
            for (int i = 1; i <= 4; i++) combo.TryAcceptFollowup(5f + 0.1f * i, 0.85f);

            Assert.That(combo.Evaluate(5.5f, 0.79f, 0.85f),
                Is.EqualTo(MeleeComboStateMachine.Decision.Playing),
                "전체 수용 중 클립 종료(normT 1.0) 전엔 재생 유지.");
            Assert.That(combo.Evaluate(5.6f, 1f, 0.85f),
                Is.EqualTo(MeleeComboStateMachine.Decision.Exit),
                "클릭 5회 전체 수용 시 클립 끝(normT 1.0)에서 종료 판정.");
        }

        [Test]
        public void DriverMaxMeleeComboClicks_IsFiveWhileParameterlessOverloadStaysLegacyTwo()
        {
            var maxClicks = typeof(HumanoidClipDriver).GetField("MaxMeleeComboClicks", PrivateStatic);
            Assert.That(maxClicks, Is.Not.Null);
            Assert.That(maxClicks.GetRawConstantValue(), Is.EqualTo(5),
                "드라이버 전역 수용 상한은 5(275차 B3).");

            Assert.That(new MeleeComboStateMachine().MaxClicks, Is.EqualTo(2),
                "무파라미터 오버로드는 레거시 2클릭 계약 유지(기존 핀 테스트 무플립 설계).");

            var legacyClipClicks = typeof(HumanoidClipDriver).GetField("LegacyMeleeComboClipClicks", PrivateStatic);
            Assert.That(legacyClipClicks, Is.Not.Null);
            Assert.That(legacyClipClicks.GetRawConstantValue(), Is.EqualTo(2),
                "클립 분절 수학(플레이백 한도)은 레거시 2 고정 — 핀 테스트 0.5/1.0 한도 무플립.");
        }

        // ── ② 무기별 체인 테이블 — Fist=3/Sword=5/Spear=5(618차 사용자 승인 창 5타 확장)/Bow=0, 폴백=3 ──

        [TestCase(WeaponType.Fist, 3)]
        [TestCase(WeaponType.Sword, 5)]
        [TestCase(WeaponType.Spear, 5)]   // [618차] 2→5 진화 — 창 클릭3~5 SpearComboStage3/4/5 스테이지 신설(사용자 승인)
        [TestCase(WeaponType.Bow, 0)]
        public void WeaponMeleeChainTable_MapsEachWeaponChain(WeaponType weaponType, int expectedChain)
        {
            Assert.That(GetMeleeChainClicks(weaponType), Is.EqualTo(expectedChain),
                $"{weaponType} 체인 수 — WeaponMeleeChainTable 단일 소스(275차 B3).");
        }

        [Test]
        public void WeaponMeleeChainTable_FallsBackToThreeForUnregisteredWeapon()
        {
            Assert.That(GetMeleeChainClicks((WeaponType)999), Is.EqualTo(3),
                "미등록 무기 폴백 3(기존 3타 관측 계약 유지).");
        }

        // ── ③ 점프공격 게이트 — 공중 + 쿨다운 통과 + 비막기 ──

        [TestCase(false, true, false, false)]
        [TestCase(true, false, false, false)]
        [TestCase(true, true, true, false)]
        [TestCase(true, true, false, true)]
        public void JumpAttackGate_RequiresAirborneCooldownReadyAndNotBlocking(
            bool airborne, bool cooldownReady, bool blockHoldActive, bool expected)
        {
            var gate = typeof(PlayerCombat).GetMethod("ShouldFireJumpAttack", PrivateStatic);
            Assert.That(gate, Is.Not.Null, "점프공격 게이트는 순수 판정 함수로 단일 소스.");
            Assert.That((bool)gate.Invoke(null, new object[] { airborne, cooldownReady, blockHoldActive }),
                Is.EqualTo(expected),
                "게이트 = 공중 && 쿨다운 통과 && 비막기(275차 B4 — 즉시 발화형 정책의 진입 조건).");
        }

        [Test]
        public void JumpAttackAndBlockConstants_MatchSpecMultipliers()
        {
            var jumpMult = typeof(PlayerCombat).GetField("JumpAttackDamageMultiplier", PrivateStatic);
            Assert.That(jumpMult, Is.Not.Null);
            Assert.That(jumpMult.GetRawConstantValue(), Is.EqualTo(1.5f),
                "점프공격 배율 1.5× — PERFECT 반격 배율 선례 동형 훅.");

            var blockReduction = typeof(PlayerCombat).GetField("BlockDamageReduction", PrivateStatic);
            Assert.That(blockReduction, Is.Not.Null);
            Assert.That(blockReduction.GetRawConstantValue(), Is.EqualTo(0.5f),
                "홀드 막기 감산 0.5(50% 절감 — 패링 대비 지속형 완화 기본값).");
        }

        // ── ④/⑤ 컨트롤러 YAML 독석 — Block bool 파라미터 + 신규 상태 8종 존재 ──

        [Test]
        public void PlayerAcController_DefinesBlockBoolParameterAndState()
        {
            string text = ReadControllerText();

            // bool 파라미터 — Player_AC 파라미터 YAML 규약(m_Type: 4 = Bool, IsCombat/IsCrouch 선례 실측)
            Assert.That(Regex.IsMatch(text, @"(?m)^  - m_Name: Block\r?\n    m_Type: 4$"),
                Is.True, "Player_AC는 Block bool 파라미터를 보유해야 한다(Idle↔Block 조건 전이 — 275 배치 B2).");

            // 상태 — WeaponCombo 선례 정규식과 동일 형태(상태 m_Name 다음 줄 m_Speed)
            Assert.That(Regex.IsMatch(text, @"(?m)^  m_Name: Block\r?\n  m_Speed: [0-9.]+$"),
                Is.True, "Player_AC는 Block 상태를 보유해야 한다(275 배치 — sword_guard03 배선).");
        }

        [Test]
        public void PlayerAcController_DefinesAllEightNewStates()
        {
            string text = ReadControllerText();
            foreach (var stateName in new[] { "AttackCombo4", "AttackCombo5", "JumpAttack", "Block",
                                              "DodgeF", "DodgeB", "DodgeL", "DodgeR" })
            {
                Assert.That(Regex.IsMatch(text, @"(?m)^  m_Name: " + stateName + @"\r?\n  m_Speed: [0-9.]+$"),
                    Is.True, $"Player_AC는 {stateName} 상태를 보유해야 한다(275 배치 상태 8종).");
            }
        }

        [Test]
        public void PlayerAcController_DefinesDodgeTriggerParameters()
        {
            string text = ReadControllerText();
            foreach (var triggerName in new[] { "DodgeF", "DodgeB", "DodgeL", "DodgeR" })
            {
                Assert.That(Regex.IsMatch(text, @"(?m)^  - m_Name: " + triggerName + @"\r?\n    m_Type: 9$"),
                    Is.True, $"Player_AC는 {triggerName} 트리거 파라미터를 보유해야 한다(m_Type 9 = Trigger — 드라이버 파라미터 유무 게이트용).");
            }
        }

        // ── ⑤ Dodge 방향 → 상태명 매핑(드라이버 단일 소스) ──

        [TestCase(0, "DodgeF")]
        [TestCase(1, "DodgeB")]
        [TestCase(2, "DodgeL")]
        [TestCase(3, "DodgeR")]
        public void DodgeStateName_MapsRollKindAlignedDirectionToState(int dir, string expectedState)
        {
            Assert.That(GetDodgeStateName(dir), Is.EqualTo(expectedState),
                "방향 정수 계약은 RollKind(Forward/Back/Left/Right)와 1:1 정렬(275차 B4).");
            Assert.That(Regex.IsMatch(ReadControllerText(), @"(?m)^  m_Name: " + expectedState + @"\r?\n  m_Speed: [0-9.]+$"),
                Is.True, $"매핑된 상태 {expectedState}는 컨트롤러에 실재해야 한다(275 배치).");
        }

        [Test]
        public void DodgeStateName_ReturnsEmptyForUndefinedDirection()
        {
            Assert.That(GetDodgeStateName(99), Is.Empty, "미정의 방향은 발화 없음(무해 계약).");
        }

        // ── 헬퍼 ──

        private static int GetMeleeChainClicks(WeaponType weaponType)
        {
            var method = typeof(HumanoidClipDriver).GetMethod("GetMeleeChainClicks", PrivateStatic);
            Assert.That(method, Is.Not.Null, "무기별 체인 조회는 GetMeleeChainClicks 단일 소스.");
            return (int)method.Invoke(null, new object[] { weaponType });
        }

        private static string GetDodgeStateName(int dir)
        {
            var method = typeof(HumanoidClipDriver).GetMethod("GetDodgeStateName", PrivateStatic);
            Assert.That(method, Is.Not.Null, "회피 방향 매핑은 GetDodgeStateName 단일 소스.");
            return (string)method.Invoke(null, new object[] { dir });
        }

        private static string ReadControllerText()
        {
            return System.IO.File.ReadAllText(
                System.IO.Path.Combine(UnityEngine.Application.dataPath,
                    "Resources/Animation/Controllers/Player_AC.controller".Replace("Assets/", "")));
        }
    }
}
