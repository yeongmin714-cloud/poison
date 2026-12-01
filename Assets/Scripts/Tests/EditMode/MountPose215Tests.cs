using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [215차 P-M2] 승마 자세 드라이버 게이트 계약테스트 — HumanoidClipDriver의 IsMountedPose 소비 게이트.
    /// ① 게이트 마커/소비 핀 ② SetMounted의 SitDown/SitUp 트리거 핀 유지 ③ 해제 경로 무차단 구조 핀
    /// (IsMountedPose 반전이 SetTrigger보다 선행 + 게이트가 SetMounted 본문에 부재).
    /// EditMode 규약: 런타임 인스턴스화 없이 순수 소스 문자열/정규식 단정만 수행. Unity 실행 불요.
    /// </summary>
    public class MountPose215Tests
    {
        const string DriverSrc = "Assets/Scripts/Systems/HumanoidClipDriver.cs";

        static string Read(string p) => File.ReadAllText(p);

        /// <summary>[215차 P-M2] ① IsMountedPose 소비 게이트 마커 + 단일 판정 라인 핀.</summary>
        [Test]
        public void Driver_Contains_IsMountedPose_GateMarker_And_Consumer()
        {
            string src = Read(DriverSrc);
            Assert.That(src, Does.Contain("[215차 P-M2]"), "[P-M2] 게이트 마커 주석 존재");
            Assert.That(src, Does.Contain("IsMountedPose"), "[P-M2] IsMountedPose 프로퍼티 존재");
            // 소비 핀 — UpdatePlayer 로코모션 흐름에서 플래그를 실제로 읽는 단일 판정 라인.
            Assert.That(src, Does.Contain("bool mountedLocomotionGate = IsMountedPose;"),
                "[P-M2] IsMountedPose 소비 게이트(단일 판정) 존재 — 세팅-only 결함 수리 증명");
        }

        /// <summary>[215차 P-M2] ② SetMounted의 SitDown/SitUp 트리거 핀 유지 — 무번호 86-P2 파이프라인 재용 불변.</summary>
        [Test]
        public void SetMounted_SitDown_SitUp_TriggerPins_Maintained()
        {
            string src = Read(DriverSrc);
            Assert.That(src, Does.Contain("_anim.SetTrigger(mounted ? \"SitDown\" : \"SitUp\");"),
                "[P-M2] SetMounted 삼항 트리거 핀(진입=SitDown / 해제=SitUp) 원형 유지");
            Assert.That(src, Does.Contain("public void SetMounted(bool mounted)"),
                "[P-M2] SetMounted API 시그니처 유지");
        }

        /// <summary>
        /// [215차 P-M2] ③ 해제 경로 무차단 구조 핀 — SetMounted 본문에서
        /// "IsMountedPose = mounted;" 반전이 SetTrigger보다 선행하고, 게이트 변수가 본문에 부재.
        /// SetMounted(false)는 반전 먼저 → 해당 프레임 게이트 OFF → SitUp 트리거 무차단 통과.
        /// </summary>
        [Test]
        public void ReleasePath_NotGated_FlagFlipPrecedesTrigger()
        {
            string src = Read(DriverSrc);
            var m = Regex.Match(src,
                @"public void SetMounted\(bool mounted\)\s*\{(?<body>[\s\S]*?)\r?\n        \}");
            Assert.That(m.Success, Is.True, "[P-M2] SetMounted 메서드 본문 추출 가능(구조 핀 대상)");
            string body = m.Groups["body"].Value;

            int iFlag = body.IndexOf("IsMountedPose = mounted;", StringComparison.Ordinal);
            int iTrig = body.IndexOf("_anim.SetTrigger(mounted ?", StringComparison.Ordinal);
            Assert.That(iFlag, Is.GreaterThanOrEqualTo(0), "[P-M2] 본문 내 플래그 반전 라인 존재");
            Assert.That(iTrig, Is.GreaterThanOrEqualTo(0), "[P-M2] 본문 내 SetTrigger 라인 존재");
            Assert.That(iFlag < iTrig, Is.True,
                "[P-M2] 반전 선행 계약 — IsMountedPose 반전이 SetTrigger보다 앞서 해제 경로(SitUp) 게이트 통과 보장");
            Assert.That(body, Does.Not.Contain("mountedLocomotionGate"),
                "[P-M2] 게이트 변수는 SetMounted 본문(트리거 경로)에 부재 — 해제/진입 트리거 무차단");
        }

        /// <summary>
        /// [215차 P-M2] 게이트 스킵 범위 핀 — Idle/이동/착지 계열 6지점이 게이트를 통과해 스킵됨:
        /// Speed 고정·MoveX/MoveY·IsCrouch/IsSwimming·IsStealthed·Roll/Jump·RunToWalk.
        /// (실측 근거: SitHold 진출 전이 전무 → SitHold 이탈은 전부 AnyState 전이)
        /// </summary>
        [Test]
        public void Gate_Skips_Locomotion_Family_Sites()
        {
            string src = Read(DriverSrc);
            // Speed 0 고정(공격 홀드 패턴 준용) — Idle/Walk/Run 조건 전이 불발.
            Assert.That(src, Does.Contain(
                "_anim.SetFloat(\"Speed\", mountedLocomotionGate ? 0f : (inAttackHold ? 0f : _smoothedSpeed));"),
                "[P-M2] 승마 중 Speed 0 고정 핀");
            // 구르기(AnyState: Roll/RollBack).
            Assert.That(src, Does.Contain("rolling && !_prevRolling && !mountedLocomotionGate"),
                "[P-M2] 승마 중 구르기 트리거 스킵 핀");
            // 점프(AnyState: Jump/JumpBack).
            Assert.That(src, Does.Contain("jumping && !_prevJumping && !mountedLocomotionGate"),
                "[P-M2] 승마 중 점프 트리거 스킵 핀");
            // RunToWalk(AnyState — SitHold 이탈 직결).
            Assert.That(src, Does.Contain("Time.time >= _attackHoldUntil && !mountedLocomotionGate"),
                "[P-M2] 승마 중 RunToWalk 트리거 스킵 핀");
            // MoveX/MoveY·IsCrouch/IsSwimming·IsStealthed 스킵 분기 총량(최소 3분기 이상).
            int skipBranches = Regex.Matches(src, "!mountedLocomotionGate").Count;
            Assert.That(skipBranches, Is.GreaterThanOrEqualTo(6),
                "[P-M2] 게이트 스킵 분기 총량 — Speed/Move/Bool 3분기 + Roll/Jump/RunToWalk 조건");
        }

        /// <summary>
        /// [215차 P-M2] 게이트 범위 제외 핀 — 공격/피격 계열은 게이트 변수와 무결(기존 동작 보존).
        /// HitLight(피격)·ArcheryShot(공격) 라인이 게이트 조건을 참조하지 않음을 라인 단위로 단정.
        /// </summary>
        [Test]
        public void Gate_DoesNotTouch_Attack_And_HitReactions()
        {
            string src = Read(DriverSrc);
            bool hitLineFound = false, archeryLineFound = false;
            foreach (var raw in src.Split('\n'))
            {
                string line = raw.TrimStart();
                if (line.Contains("SetTrigger(\"HitLight\")"))
                {
                    hitLineFound = true;
                    Assert.That(line.Contains("mountedLocomotionGate"), Is.False,
                        "[P-M2] 피격(HitLight) 트리거는 게이트 밖 — 라인 단위 무결");
                }
                if (line.Contains("SetTrigger(\"ArcheryShot\")"))
                {
                    archeryLineFound = true;
                    Assert.That(line.Contains("mountedLocomotionGate"), Is.False,
                        "[P-M2] 공격(ArcheryShot) 트리거는 게이트 밖 — 라인 단위 무결");
                }
            }
            Assert.That(hitLineFound, Is.True, "[P-M2] 피격 경로(SetTrigger HitLight) 보존");
            Assert.That(archeryLineFound, Is.True, "[P-M2] 공격 경로(SetTrigger ArcheryShot) 보존");
        }
    }
}
