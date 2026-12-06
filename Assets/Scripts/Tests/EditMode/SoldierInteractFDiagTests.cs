using System.IO;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [253차 P-C] F키 병사 상호작용 진단 선심 계약테스트 — 진단 로그 3분기 + 게이트 소스핀.
    /// 배경: 사용자 마지막 Play에서 F키 로그 0건·SoldierInteract 로그 0건(병사 발견 경로 로그 자체가 없었음).
    /// 진단 로그 태그 "[253차][F키]" 3분기(진입/병사 발견/미발견 폴백 종단)와 감사된 게이트 값을 소스핀으로 잠금.
    /// </summary>
    public class SoldierInteractFDiagTests
    {
        private const string PmPath = "Assets/Scripts/Systems/PlayerMovement.cs";
        private const string UtkPath = "Assets/Scripts/UI/Toolkit/SoldierInteractUTK.cs";

        [Test]
        public void FKey_DiagLogs_ThreeBranches_Pinned()
        {
            string src = File.ReadAllText(PmPath);
            Assert.That(src, Does.Contain("\"[253차][F키] pressed — 근처병사=\""),
                "① F키 진입 선심 로그 — pressed + 근처병사 판정 수 + hits 규모.");
            Assert.That(src, Does.Contain("\"[253차][F키] 병사 발견 — \""),
                "② 병사 발견 경로 선심 로그(기존 부재 분기) — name/dist 동반.");
            Assert.That(src, Does.Contain("\"[253차][F키] 대상 미발견 — 폴백 종료"),
                "③ 미발견 폴백 종단 선심 로그 — 병사/영주/아레나/마을NPC/주민 0건 종료 시 1행.");
            Assert.That(src, Does.Contain("guardHits"),
                "근처병사 판정 수 카운트 — 진입 로그의 N 값 공급원.");
        }

        [Test]
        public void FKey_Gates_AuditedValues_Pinned()
        {
            string src = File.ReadAllText(PmPath);
            Assert.That(src, Does.Contain("private float _interactionRadius = 2.5f;"),
                "게이트 감사 — 상호작용 반경 2.5(직렬화 기본값, 값 감사 결과 결함 없음).");
            Assert.That(src, Does.Contain("[SerializeField] private LayerMask _interactableLayers = -1;"),
                "게이트 감사 — 레이어 Everything(-1), 병사 레이어 배제 결함 없음.");
            Assert.That(src, Does.Contain("if (kb == null) return;"),
                "게이트 감사 — kb null 가드(CurrentKeyboard 매 프레임 재판정).");
            Assert.That(src, Does.Contain(
                "Physics.OverlapSphere(transform.position, _interactionRadius, _interactableLayers)"),
                "게이트 감사 — OverlapSphere(radius, layers) 게이트 원문.");
            Assert.That(src, Does.Contain("guard.IsAlive"),
                "게이트 감사 — GuardPlaceholder.IsAlive(사망 병사 제외, GuardPlaceholder.IsAlive => !_isDead).");
            Assert.That(src, Does.Contain("kb.fKey.wasPressedThisFrame"),
                "F키 계약 — wasPressedThisFrame(홀드 아님). F 홀드 충돌 핸들러(GuardSquadHotbar/HotbarUIUTK)는 스킵-가드 패턴으로 F를 소비하지 않음.");
        }

        [Test]
        public void SoldierInteractUTK_OpenFailPath_DiagPinned()
        {
            string src = File.ReadAllText(UtkPath);
            Assert.That(src, Does.Contain("if (guard == null) return;"),
                "OpenForGuard null 가드(감사 통과).");
            Assert.That(src, Does.Contain("if (IsOpen)"),
                "재개방 게이트 — 개방 중 대상 교체+ShowMenu 복귀 경로 존재(감사 통과).");
            Assert.That(src, Does.Contain("\"[253차][F키] SoldierInteractUTK 개방 실패"),
                "[253차 P-C] 개방 실패 경로 수리 — UIRoot null 시 무음 미부착 대신 1행 경고(Show 부착 브랜치).");
        }
    }
}
