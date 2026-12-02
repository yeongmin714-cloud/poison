using System.Collections.Generic;
using NUnit.Framework;
using ProjectName.Systems;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [237차 P1a] 조준 카메라 가드 진단 강화 계약 — PlayerMovement.EvaluateAimCamera(신설 평가기)의
    /// 기각 사유 토큰 6분기와 DescribeAimCameraFailure(사유 → 진단 서술) 변환을 EditMode 순수 검증한다.
    /// 배경: 활 발사 경고가 '어떤 조건'에서 기각됐는지 미출력이라 원인이 미확정(직전 Play 세션 발사 취소
    /// 32회·성공 0 — 동일 세션 [FollowProbe]상 카메라는 플레이어를 정상 추적, 오타진 의심). 판정 로직
    /// 자체는 무변경(IsPlausibleAimCamera는 평가기 Item1 위임 — 시그니처·결과 보존)이며, 사유 진단만 신설.
    /// 오브젝트는 순수 구성(씬 의존 0) — cleanup은 에디터 편집모드 기준 DestroyImmediate 분기(위생 규칙).
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class AimCameraFailureReasonTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            // 에디터 편집모드는 DestroyImmediate — 플레이모드/런타임 대비 Destroy 분기 유지(테스트 위생 규칙).
            bool immediate = Application.isEditor && !Application.isPlaying;
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] == null) continue;   // 이미 파괴된 케이스 — Unity null 연산자로 판정
                if (immediate) Object.DestroyImmediate(_created[i]);
                else Object.Destroy(_created[i]);
            }
            _created.Clear();
        }

        private Camera MakeCamera(string name, Vector3 position, bool enabled = true, bool activeInHierarchy = true)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.SetActive(activeInHierarchy);
            Camera cam = go.AddComponent<Camera>();
            cam.enabled = enabled;
            _created.Add(go);
            return cam;
        }

        private Transform MakePlayer(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            _created.Add(go);
            return go.transform;
        }

        // ── ① null 분기 — 파괴/부재(fake-null 포함) ──

        [Test]
        public void D1_NullCamera_ReasonIsNull()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Transform player = MakePlayer("237_D1_Player", new Vector3(0f, 1f, 0f));

            var (plausible, reason) = PlayerMovement.EvaluateAimCamera(null, player);
            Assert.That(plausible, Is.False, "[237차 P1a] 부재 카메라는 불합격 — 기존 판정 무변경.");
            Assert.That(reason, Is.EqualTo("null"), "[237차 P1a] 기각 사유 토큰 — null 분기.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(reason), Is.EqualTo("파괴/부재(null)"),
                "[237차 P1a] 사유 서술 — null 토큰은 파괴/부재로 판독된다.");
        }

        // ── ② component-disabled 분기 — 활성 GameObject에서 컴포넌트 enabled=false ──

        [Test]
        public void D2_ComponentDisabledCamera_ReasonIsComponentDisabled()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Transform player = MakePlayer("237_D2_Player", new Vector3(0f, 1f, 0f));
            Camera cam = MakeCamera("237_D2_Cam", new Vector3(0f, 1.4f, 5f), enabled: false);

            var (plausible, reason) = PlayerMovement.EvaluateAimCamera(cam, player);
            Assert.That(plausible, Is.False, "[237차 P1a] 컴포넌트 비활성화 후보는 불합격 — 기존 판정 무변경.");
            Assert.That(reason, Is.EqualTo("component-disabled"), "[237차 P1a] 기각 사유 토큰 — 컴포넌트 비활성화 분기.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(reason), Is.EqualTo("컴포넌트 비활성화(enabled=false)"),
                "[237차 P1a] 사유 서술 — 컴포넌트 비활성화로 판독된다.");
        }

        // ── ③ hierarchy-inactive 분기 — 컴포넌트는 활성, GameObject 비활성 ──

        [Test]
        public void D3_HierarchyInactiveCamera_ReasonIsHierarchyInactive()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Transform player = MakePlayer("237_D3_Player", new Vector3(0f, 1f, 0f));
            Camera cam = MakeCamera("237_D3_Cam", new Vector3(0f, 1.4f, 5f), activeInHierarchy: false);

            var (plausible, reason) = PlayerMovement.EvaluateAimCamera(cam, player);
            Assert.That(plausible, Is.False, "[237차 P1a] 계층 비활성화 후보는 불합격 — 기존 판정 무변경.");
            Assert.That(reason, Is.EqualTo("hierarchy-inactive"), "[237차 P1a] 기각 사유 토큰 — 계층 비활성화 분기.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(reason), Is.EqualTo("계층 비활성화(activeInHierarchy=false)"),
                "[237차 P1a] 사유 서술 — 계층 비활성화로 판독된다.");
        }

        // ── ④ origin-embedded 분기 — 월드 원점 매몰(11-28 실측 camPos=(0,0,0) 재발 차단선) ──

        [Test]
        public void D4_OriginEmbeddedCamera_ReasonIsOriginEmbedded()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Transform player = MakePlayer("237_D4_Player", new Vector3(0f, 1f, 8f));
            Camera cam = MakeCamera("237_D4_Cam", Vector3.zero);

            var (plausible, reason) = PlayerMovement.EvaluateAimCamera(cam, player);
            Assert.That(plausible, Is.False, "[237차 P1a] 원점 매몰 카메라는 불합격 — 기존 판정 무변경.");
            Assert.That(reason, Is.EqualTo("origin-embedded"), "[237차 P1a] 기각 사유 토큰 — 원점 매몰 분기.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(reason), Is.EqualTo("월드 원점 매몰(반경 0.5m)"),
                "[237차 P1a] 사유 서술 — 원점 매몰로 판독된다.");
        }

        // ── ⑤ distance 초과 분기 — 플레이어에서 100m(허용 60m 초과) 원거리 ──

        [Test]
        public void D5_DistantCamera_ReasonReportsDistanceOverLimit()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Transform player = MakePlayer("237_D5_Player", new Vector3(0f, 1f, 0f));
            Camera cam = MakeCamera("237_D5_Cam", new Vector3(100f, 1f, 0f));

            var (plausible, reason) = PlayerMovement.EvaluateAimCamera(cam, player);
            Assert.That(plausible, Is.False, "[237차 P1a] 허용 거리(60m) 초과 카메라는 불합격 — 기존 판정 무변경.");
            Assert.That(reason, Is.EqualTo("distance=100.0m>60m"),
                "[237차 P1a] 기각 사유 토큰 — 거리 분기는 실측 거리와 상한을 함께 보고한다.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(reason), Is.EqualTo("허용 거리 초과(distance=100.0m>60m)"),
                "[237차 P1a] 사유 서술 — 동적 거리 토큰은 접두사 분류로 서술된다.");
        }

        // ── ⑥ plausible 분기 — 근거리 정상 카메라는 합격 ──

        [Test]
        public void D6_NearCamera_ReasonIsPlausible()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Transform player = MakePlayer("237_D6_Player", new Vector3(0f, 1f, 0f));
            Camera cam = MakeCamera("237_D6_Cam", new Vector3(0f, 1.4f, 5f));

            var (plausible, reason) = PlayerMovement.EvaluateAimCamera(cam, player);
            Assert.That(plausible, Is.True, "[237차 P1a] 근거리(5m) 활성 카메라는 합격 — 기존 판정 무변경.");
            Assert.That(reason, Is.EqualTo("plausible"), "[237차 P1a] 합격 토큰.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(reason), Is.EqualTo("합격(plausible)"),
                "[237차 P1a] 사유 서술 — 합격 토큰도 서술된다(경고 경로 외 진단 소비 대비).");
        }

        // ── ⑦ 회귀핀 — IsPlausibleAimCamera 동작 무변경(가능한 순수 구성) ──

        [Test]
        public void D7_IsPlausibleAimCamera_BehaviorUnchanged_RegressionPin()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Transform player = MakePlayer("237_D7_Player", new Vector3(0f, 1f, 0f));
            Camera near = MakeCamera("237_D7_NearCam", new Vector3(0f, 1.4f, 5f));
            Camera farCam = MakeCamera("237_D7_FarCam", new Vector3(200f, 1f, 0f));

            Assert.That(PlayerMovement.IsPlausibleAimCamera(near, player), Is.True,
                "[237차 P1a] 근거리 활성 카메라 true — 위임 전환 후 기존 판정 보존.");
            Assert.That(PlayerMovement.IsPlausibleAimCamera(farCam, player), Is.False,
                "[237차 P1a] 원거리(200m) 카메라 false — 위임 전환 후 기존 판정 보존.");
            Assert.That(PlayerMovement.IsPlausibleAimCamera(near, null), Is.False,
                "[237차 P1a] 플레이어 부재 false — 위임 전환 후 기존 판정 보존.");
        }

        // ── ⑧ 방어 분기 — 미지/빈 사유 토큰은 원문 전달(미래 분기 내성) ──

        [Test]
        public void D8_UnknownOrEmptyReason_Passthrough()
        {
            Assert.That(PlayerMovement.DescribeAimCameraFailure("future-branch"),
                Is.EqualTo("future-branch"), "[237차 P1a] 미지 토큰은 원문 전달 — 서술 누락 없음.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(null), Is.EqualTo("사유 없음"),
                "[237차 P1a] null 사유는 안전 서술 — NRE 없음.");
            Assert.That(PlayerMovement.DescribeAimCameraFailure(""), Is.EqualTo("사유 없음"),
                "[237차 P1a] 빈 사유는 안전 서술 — NRE 없음.");
        }
    }
}
