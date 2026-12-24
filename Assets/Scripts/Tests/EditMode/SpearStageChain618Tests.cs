using System.Reflection;
using NUnit.Framework;
using ProjectName.Core;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [618차] 창 5타 콤보 확장 계약 — 클릭 3~5 SpearComboStage3/4/5 스테이지 체인 핀.
    /// 배경: 창은 클릭1(AttackThrust 오프너)+클릭2(WeaponCombo 팔로업) 별계 수학(205차)이며,
    /// 618차는 이 별계를 무수정 보존한 채 클릭 3~5만 전용 스테이지로 확장한다(617 검 세그먼트 선례의 창판).
    /// ① 체인 테이블 Spear=5(VarcoCombat275Tests TestCase와 이중 핀) ② 스테이지 수용 판정기·진입·모니터 존재
    /// ③ 팔로업 종료 홀드(체인 창 1.8s 생존 — 쿨다운 1.5s 리듬의 클릭3 체인 핵심) ④ HitLight 면책 포함.
    /// 파일명==클래스명 계약(249차 testFilter 함정 예방).
    /// </summary>
    public class SpearStageChain618Tests
    {
        private const string DriverPath = "Assets/Scripts/Systems/HumanoidClipDriver.cs";

        private static string DriverSource()
        {
            return System.IO.File.ReadAllText(DriverPath);
        }

        private static int GetMeleeChainClicks(WeaponType weaponType)
        {
            var method = typeof(HumanoidClipDriver).GetMethod("GetMeleeChainClicks", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null, "무기별 체인 조회는 GetMeleeChainClicks 단일 소스.");
            return (int)method.Invoke(null, new object[] { weaponType });
        }

        // ── ① 체인 수용 경로 존재 핀 ──

        [Test]
        public void SpearChainTable_MapsSpearToFive()
        {
            Assert.That(GetMeleeChainClicks(WeaponType.Spear), Is.EqualTo(5),
                "창 체인 수 — [618차] 2→5 확장(사용자 승인). 클릭1~2 별계 + 3~5 스테이지.");
        }

        [Test]
        public void SpearStage_DispatchAcceptanceBranch_Exists()
        {
            var src = DriverSource();
            Assert.That(src, Does.Contain("private static bool ShouldAcceptSpearStageClickAtDispatch(int acceptedClicks, int chainClicks,"),
                "스테이지 클릭 수용 판정기 — 정적 단위테스트 핀 대상 시그니처.");
            Assert.That(src, Does.Contain("AcceptSpearStageClick();"),
                "디스패치 브랜치가 스테이지 수용을 호출하는 경로 존재.");
        }

        [Test]
        public void SpearStage_EntryAndMonitor_Exist()
        {
            var src = DriverSource();
            Assert.That(src, Does.Contain("private void EnterSpearStage(int stage)"),
                "스테이지 진입(전용 스테이트 직행 Play + 트레일 스위칭 시점 발화).");
            Assert.That(src, Does.Contain("private void MonitorSpearStageSequence(AnimatorStateInfo state)"),
                "스테이지 모니터 — 임팩트 해소/큐 해소/홀드·종료.");
            Assert.That(src, Does.Contain("_spearStageHitResolved = true;"),
                "스테이지 스윙 정점 해소 플래그(이중발화 방지 계약).");
        }

        // ── ② 팔로업 종료 홀드 — 클릭3 체인의 핵심 경로(존재 + 도달 조건) 핀 ──

        [Test]
        public void SpearFollowupExit_HoldsForStageChain()
        {
            var src = DriverSource();
            Assert.That(src, Does.Contain("_spearFollowupEnded = true;"),
                "팔로업 클립 종료 시 논리 시퀀스 생존 홀드 마킹 — 1.5s 쿨다운 리듬 체인 전제.");
            Assert.That(src, Does.Contain("if (_spearAcceptedClicks >= 2 && !IsSpearSequenceExpired(true, _spearOpenerAcceptedTime, Time.time, SpearFollowupClickWindow))"),
                "홀드 진입 조건 — 체인 창(1.8s) 내에서만 시퀀스 생존(만료분은 기존 종료 경로 유지).");
        }

        // ── ③ 스테이지 상수·이름 단일 소스 ──

        [Test]
        public void SpearStageStateNames_MatchControllerWiring()
        {
            Assert.That(HumanoidClipDriver.SpearStageStateNames, Is.EqualTo(
                new[] { "SpearComboStage3", "SpearComboStage4", "SpearComboStage5" }),
                "Player_AC SpearComboStage618Wiring 배선 스테이트명과 1:1 — 오탈자 시 Play 미진입.");
            Assert.That(HumanoidClipDriver.GetSpearStageImpactNormT(3), Is.EqualTo(HumanoidClipDriver.SpearStageImpactNormT),
                "스테이지 임팩트 절단 창 로컬 NT(정점 ±0.7s 규격 → 0.52) — 3~5 통일.");
            Assert.That(HumanoidClipDriver.GetSpearStageImpactNormT(9), Is.EqualTo(0.50f),
                "미정의 스테이지 폴백 0.50 — LegacySwingImpactTable 폴백 패턴 준수.");
        }

        // ── ④ HitLight 면책 — 스테이지 재생 중 피격 애니가 콤보를 깨지 않음 ──

        [Test]
        public void SpearStageStates_AreExemptFromHitLightInterruption()
        {
            var src = DriverSource();
            Assert.That(src, Does.Contain("state.IsName(\"SpearComboStage3\") || state.IsName(\"SpearComboStage4\") || state.IsName(\"SpearComboStage5\")"),
                "IsMeleeAttackAnimatorState 면책 목록 포함 — WeaponComboStage3/4/5([617차]) 동일 계약.");
        }
    }
}
