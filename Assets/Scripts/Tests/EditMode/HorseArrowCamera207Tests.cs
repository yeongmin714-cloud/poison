using System.Reflection;
using NUnit.Framework;
using ProjectName.Systems;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [207차 P1] 카메라 단일화 계약 — 조준(활)의 단일 진실원을 실렌더(팔로우) 카메라로 고정.
    /// 배경(P0 프로브 실측): 원점 매몰 별개 "Main Camera"가 Camera.main을 탈취해 조준이 원점 고정
    /// ([BowAim] 88건 — BowAimAlignmentTests가 소비한 실측 로그).
    /// 핀 대상은 디스크 실측 시그니처 기준(이름 다르면 구현 쪽에 맞춤 원칙):
    /// PlayerMovement.SyncFollowBindingsToRendered / IsPlausibleAimCamera / AimCameraPlausibleDistance(60m),
    /// PlayerCombat.ResolveBowAimCamera 양분기 가드 + _bowAimCameraGuardWarned 1회 경고.
    /// 소스 계약(HorseSpawnSceneGate195Tests 관행 — src 문자열 잠금 + 순수 함수 직접 호출):
    ///  ① SyncFollowBindingsToRendered 수렴/멱등/null 가드(직접 호출 — 유령 카메라 → 실렌더 카메라)
    ///  ② ApplyFollowCamera 내 배선 소스핀(호출 정확히 1회 + _camera 갱신 + 불변식 유지)
    ///  ③ IsPlausibleAimCamera 가드(원거리 200m false / 근거리 true / 파괴·비활성·비활성화·null false)
    ///  ④ ResolveBowAimCamera 양분기(팔로우 1순위 + Camera.main 폴백) 가드 소스핀 + 1회 경고
    ///  ⑤ [BowAim] 발사 로그 camPos 소스핀(재발 시 즉시 판별용)
    /// [214차 P2] 추가 A계열:
    ///  ⑥ A3b — IsPlausibleAimCamera 원점 매몰 기각(sqrMagnitude<0.25f) 케이스(11-28 로그 camPos=(0,0,0) 재발 차단)
    ///  ⑦ A6 — PlayerMovement 원점 신규 생성 분기 소멸 핀 + RegisterFollowCamera 신설/SetupCamera 배선 핀
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class HorseArrowCamera207Tests
    {
        private GameObject _camGoA;
        private GameObject _camGoB;
        private GameObject _playerGo;
        private Camera _savedFollowCamera;

        [SetUp]
        public void SetUp()
        {
            // [75차 도메인 위생] 정적 FollowCamera 보존 — TearDown에서 복원(다른 EditMode 케이스 오염 금지)
            _savedFollowCamera = PlayerMovement.FollowCamera;
        }

        [TearDown]
        public void TearDown()
        {
            if (_camGoA != null) Object.DestroyImmediate(_camGoA);
            if (_camGoB != null) Object.DestroyImmediate(_camGoB);
            if (_playerGo != null) Object.DestroyImmediate(_playerGo);
            typeof(PlayerMovement)
                .GetProperty("FollowCamera", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                ?.SetValue(null, _savedFollowCamera);
        }

        private static string Src(string relativePath)
        {
            return System.IO.File.ReadAllText(relativePath);
        }

        [Test]
        public void A1_SyncFollowBindingsToRendered_Converges_Idempotent_NullGuard()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            _camGoA = new GameObject("207_GhostCamera");
            _camGoB = new GameObject("207_RenderedCamera");
            Camera ghost = _camGoA.AddComponent<Camera>();
            Camera rendered = _camGoB.AddComponent<Camera>();
            ghost.transform.position = Vector3.zero;
            rendered.transform.position = new Vector3(0f, 1.4f, 30f);

            bool changed = PlayerMovement.SyncFollowBindingsToRendered(rendered, ghost, out Camera synced);
            Assert.That(changed, Is.True,
                "[207차 P1] 유령 바인딩(ghost) 상태에서 실렌더 카메라로 수렴해야 한다(변경 발생=true).");
            Assert.That(synced, Is.SameAs(rendered),
                "[207차 P1] out syncedCamera는 실렌더 카메라 인스턴스여야 한다.");
            Assert.That(PlayerMovement.FollowCamera, Is.SameAs(rendered),
                "[207차 P1] 정적 FollowCamera(조준 단일 진실원)도 실렌더 카메라로 갱신되어야 한다.");

            bool changedAgain = PlayerMovement.SyncFollowBindingsToRendered(rendered, rendered, out Camera syncedAgain);
            Assert.That(changedAgain, Is.False,
                "[207차 P1] 동일 바인딩 재호출은 false(멱등 — 매 프레임 재할당 금지 계약).");
            Assert.That(syncedAgain, Is.SameAs(rendered),
                "[207차 P1] 멱등 재호출 시에도 out 값은 실렌더 카메라 유지.");

            bool changedNull = PlayerMovement.SyncFollowBindingsToRendered(null, rendered, out Camera syncedNull);
            Assert.That(changedNull, Is.False,
                "[207차 P1] renderedCamera==null — 변경 없음(false), 기존 바인딩 유지.");
            Assert.That(syncedNull, Is.SameAs(rendered),
                "[207차 P1] null 입력 시 out은 기존 바인딩(currentBound) 유지.");
            Assert.That(PlayerMovement.FollowCamera, Is.SameAs(rendered),
                "[207차 P1] null 입력이 정적 FollowCamera를 파손(null화)하지 않아야 한다.");
        }

        [Test]
        public void A2_ApplyFollowCamera_Wires_SyncFollowBindings_Once()
        {
            string src = Src("Assets/Scripts/Systems/PlayerMovement.cs");
            const string callLine =
                "SyncFollowBindingsToRendered(_cameraTransform.GetComponent<Camera>(), _camera, out Camera syncedCamera)";
            int count = 0;
            int idx = 0;
            while ((idx = src.IndexOf(callLine, idx, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += 1;
            }
            Assert.That(count, Is.EqualTo(1),
                "[207차 P1] ApplyFollowCamera 내 배선 호출은 정확히 1회 — 중복 배선/누락 금지.");
            Assert.That(src, Does.Contain("_camera = syncedCamera;"),
                "[207차 P1] 배선 결과를 _camera 필드에 반영해야 한다(호출부 갱신 계약).");
            Assert.That(src, Does.Contain("public const float AimCameraPlausibleDistance = 60f;"),
                "[207차 P1] 조준 카메라 거리 상수 정의 핀(60m — 디스크 실측 시그니처, 값 변경은 이 테스트 갱신으로 승인 기록).");
            Assert.That(src, Does.Contain("if (_camera != null && !ReferenceEquals(FollowCamera, _camera))"),
                "[207차 P1] FollowCamera=_camera 불변식 매 프레임 유지 배선(자가 치유 바인딩 3단).");
        }

        [Test]
        public void A3_IsPlausibleAimCamera_Guard_Matrix()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.That(PlayerMovement.AimCameraPlausibleDistance, Is.EqualTo(60f),
                "[207차 P1] 조준 카메라 허용 거리 = 60m(오빗 상한 30m의 2배 — 계약 상수).");

            _playerGo = new GameObject("207_Player");
            Transform player = _playerGo.transform;

            _camGoA = new GameObject("207_NearCamera");
            Camera near = _camGoA.AddComponent<Camera>();
            near.transform.position = new Vector3(0f, 1.4f, 5f);
            Assert.That(PlayerMovement.IsPlausibleAimCamera(near, player), Is.True,
                "[207차 P1] 근거리(5m) 활성 카메라는 유효 — true.");

            _camGoB = new GameObject("207_FarCamera");
            Camera far = _camGoB.AddComponent<Camera>();
            far.transform.position = new Vector3(200f, 0f, 0f);
            Assert.That(PlayerMovement.IsPlausibleAimCamera(far, player), Is.False,
                "[207차 P1] 플레이어에서 200m 원거리 카메라는 상한(60m) 초과 — 잔존/원점 매몰로 판정해 false.");

            Assert.That(PlayerMovement.IsPlausibleAimCamera(null, player), Is.False,
                "[207차 P1] 파괴/부재 카메라(fake-null 포함)는 false — NRE 없이 기각.");
            Assert.That(PlayerMovement.IsPlausibleAimCamera(near, null), Is.False,
                "[207차 P1] player Transform 부재도 false — 판정부 전제(플레이어 위치 필요).");

            near.enabled = false;
            Assert.That(PlayerMovement.IsPlausibleAimCamera(near, player), Is.False,
                "[207차 P1] 컴포넌트 비활성화(enabled=false) 후보는 false — 가드 조건 ②.");
            near.enabled = true;

            _camGoA.SetActive(false);
            Assert.That(PlayerMovement.IsPlausibleAimCamera(near, player), Is.False,
                "[207차 P1] 계층 비활성화(activeInHierarchy=false) 후보는 false — 가드 조건 ③.");
            _camGoA.SetActive(true);

            Assert.That(PlayerMovement.IsPlausibleAimCamera(near, player), Is.True,
                "[207차 P1] 가드 조건 해제 후 재판정 — true(상태 전이 오염 없음 확인).");
        }

        [Test]
        public void A3b_IsPlausibleAimCamera_RejectsOriginEntombedCamera()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            _playerGo = new GameObject("214_Player");
            Transform player = _playerGo.transform;
            player.position = new Vector3(0f, 1f, 8f);   // 11-28 실측 — 플레이어가 원점 근처(~8m)여도 기각되어야 한다

            _camGoA = new GameObject("214_OriginCamera");
            Camera originCam = _camGoA.AddComponent<Camera>();
            originCam.transform.position = Vector3.zero;   // [BowAim] camPos=(0,0,0)·camId=-2552 실측 재현
            Assert.That(PlayerMovement.IsPlausibleAimCamera(originCam, player), Is.False,
                "[214차 P2] 원점 매몰 카메라(camPos=(0,0,0))는 활성·근거리(실측 ~8m)라도 기각 — " +
                "60m 거리 규칙만으로는 무력화되던 방어선 보강(위치 sqrMagnitude<0.25f).");

            // 원점 밖(0.5m 초과) 근거리 카메라는 기각 항 통과 — 60m 규칙과 병존(과잉 차단 금지).
            _camGoB = new GameObject("214_OffOriginCamera");
            Camera offOrigin = _camGoB.AddComponent<Camera>();
            offOrigin.transform.position = new Vector3(0f, 0.6f, 0.8f);   // sqrMagnitude = 1.0 > 0.25
            Assert.That(PlayerMovement.IsPlausibleAimCamera(offOrigin, player), Is.True,
                "[214차 P2] 원점 기각 항은 원점 반경 0.5m 초과 카메라를 건드리지 않는다 — 기존 가드 매트릭스 무손상.");
        }

        [Test]
        public void A4_ResolveBowAimCamera_BothBranches_Guarded()
        {
            string src = Src("Assets/Scripts/Systems/PlayerCombat.cs");
            Assert.That(src, Does.Contain("PlayerMovement.IsPlausibleAimCamera(followCamera, transform)"),
                "[207차 P1] 1순위 팔로우(실렌더) 카메라 분기에 가드 배선.");
            Assert.That(src, Does.Contain("!PlayerMovement.IsPlausibleAimCamera(currentMainCamera, transform)"),
                "[207차 P1] Camera.main 폴백 분기에 가드 배선(불합격 시 null — 기존 발사 취소 경로 소비).");
            Assert.That(src, Does.Contain("_bowAimCameraGuardWarned"),
                "[207차 P1] 두 후보 모두 불합격 시 경고 1회(스팸 방지) 배선.");
            Assert.That(src, Does.Contain("발사를 취소합니다(이후 재발 미출력)"),
                "[207차 P1] 폴백 메시지 핀 — null 반환(발사 취소) 경로가 경고와 결합됨을 고정.");
        }

        [Test]
        public void A5_BowAimFireLog_Includes_CamPos()
        {
            string src = Src("Assets/Scripts/Systems/PlayerCombat.cs");
            Assert.That(src, Does.Contain("camPos={aimCamera.transform.position}"),
                "[207차 P1] [BowAim] 발사 로그에 camPos(카메라 원점 좌표) 포함 — 재발 시 즉시 판별용.");
        }

        [Test]
        public void A6_OriginCameraCreationBranch_Removed_And_SetupWiresRegisterFollowCamera()
        {
            string movement = Src("Assets/Scripts/Systems/PlayerMovement.cs");
            Assert.That(movement, Does.Not.Contain("카메라를 생성합니다"),
                "[214차 P2] '씬에 카메라가 없습니다! 카메라를 생성합니다' 원점 신규 생성 분기 소멸 — " +
                "원점 매몰 카메라가 FollowCamera로 봉인되던 근원 제거(11-28 로그 camPos=(0,0,0)·camId=-2552).");
            Assert.That(movement, Does.Not.Contain("Created default Main Camera"),
                "[214차 P2] 원점 신규 생성 성공 로그 소멸 — 생성 자체가 없어야 한다(미발견 시 null 유지 계약).");
            Assert.That(movement, Does.Not.Contain("new GameObject(\"Main Camera\")"),
                "[214차 P2] PlayerMovement 내 카메라 생성 코드 완전 소멸 — 셋업 부트가 만든 실렌더 카메라만 사용.");
            Assert.That(movement, Does.Contain("public static void RegisterFollowCamera(Camera cam)"),
                "[214차 P2] 셋업 주도 조기 등록 API 신설 핀 — 타이밍과 무관한 단일 진실원 조기 확정.");
            Assert.That(movement, Does.Contain("씬에 카메라가 없습니다"),
                "[214차 P2] 미발견 시 스로틀 로그 유지 핀 — 조용한 실패(진단 불가)가 아니라 대기+재시도를 기록.");

            string setup = Src("Assets/Scripts/Systems/TestTerritoryCombatSetup.cs");
            Assert.That(setup, Does.Contain("PlayerMovement.RegisterFollowCamera(cam);"),
                "[214차 P2] TestTerritoryCombatSetup.SetupCamera가 카메라 생성/채택 확정 직후 등록 API를 호출해야 한다.");
        }
    }

    /// <summary>
    /// [214차 P4 → 217차 P2 전환] 말 포즈 계약 — 원 리그 클립의 회전 채널이 GLB 골격과 불호환(구동 본 세계회전은
    /// 원 리그와 일치하지만 GLB 바인드와는 최대 169도 차이 — 서로 다른 골격)으로 애니메이터 부착을 철수했던 것을,
    /// 대상 리그 전용 보정 클립(Retarget217) 베이크 완료에 따라 애니메이터 부착 + 컨트롤러 할당으로 복원한다.
    /// 절차 컴포넌트(미세 idle/보행 합성)는 부착 철수 — 실애니와 동일 본 경합 방지(클래스는 폴백으로 유지).
    /// 207차 루트 고정 컴포넌트는 철수 상태 유지.
    /// </summary>
    public class HorseBindPose214Tests
    {
        private static BindingFlags All
        {
            get { return BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance; }
        }

        [Test]
        public void H1_SpawnHorse_AnimatorRestored_RealClips()
        {
            string src = System.IO.File.ReadAllText("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Contain("GetComponentInChildren<Animator>()"),
                "[217차 P2] 애니메이터 재부착 복원 — 프리팹 내장 애니메이터 재사용, 부재 시 신설.");
            Assert.That(src, Does.Contain("runtimeAnimatorController"),
                "[217차 P2] 컨트롤러 할당 복원 — 품종별 컨트롤러가 보정 클립 4상태를 구동(실애니 계약).");
            Assert.That(src, Does.Contain("AnimatorCullingMode.AlwaysAnimate"),
                "[217차 P2] 컬링 모드 상시 갱신 — 화면 밖에서도 보행 포즈 갱신 유지.");
            Assert.That(src, Does.Not.Contain("HorseRootPoseLock"),
                "[214차 P4] 207차 루트 고정 컴포넌트 철수 — 잔여 왜곡(다리 뒤집힘)의 원인 제거.");
            Assert.That(src, Does.Not.Contain("AddComponent<HorseAmbientIdle>()"),
                "[217차 P2] 절차 미세 idle 부착 철수 — 실애니와 동일 본 경합 방지(타입 자체는 폴백 유지).");
            Assert.That(src, Does.Not.Contain("AddComponent<HorseGaitSynth>"),
                "[217차 P2] 절차 보행 부착 철수 — 실애니와 동일 본 경합 방지(타입 자체는 폴백 유지).");
            Assert.That(src, Does.Contain("AmbientSway"),
                "[214차 P4] 순수 sway 판정 함수 핀 — 폴백 코드 유지(EditMode 직접 검증 가능 구조).");
        }

        [Test]
        public void H2_AmbientSway_PureFunction()
        {
            System.Type idleType = null;
            foreach (var nested in typeof(HorseMountSystem).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (nested.Name == "HorseAmbientIdle") { idleType = nested; break; }
            }
            Assert.That(idleType, Is.Not.Null, "[214차 P4] HorseAmbientIdle private 중첩 타입 존재.");
            Assert.That(idleType.IsSubclassOf(typeof(MonoBehaviour)), Is.True,
                "[214차 P4] HorseAmbientIdle은 MonoBehaviour — AddComponent 부착 계약 전제.");
            Assert.That(idleType.GetMethod("CaptureBindPose", All), Is.Not.Null,
                "[214차 P4] CaptureBindPose 멤버 존재 — 바인드 로컬회전 캡처 계약.");
            var sway = idleType.GetMethod("AmbientSway",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(sway, Is.Not.Null,
                "[214차 P4] AmbientSway 순수 판정 함수 존재 — 클립 구동 없는 sway 합성.");

            Quaternion bind = Quaternion.Euler(10f, 20f, 30f);
            Quaternion atZero = (Quaternion)sway.Invoke(null, new object[] { bind, 0f, 2.5f, 0.35f });
            Assert.That(atZero, Is.EqualTo(bind),
                "[214차 P4] 위상 0 — sway는 항등(바인드 자세 불변).");

            Quaternion swayed = (Quaternion)sway.Invoke(null, new object[] { bind, 0.25f, 2.5f, 0.35f });
            float angle = Quaternion.Angle(bind, swayed);
            Assert.That(angle, Is.GreaterThan(0f).And.LessThanOrEqualTo(3f),
                "[214차 P4] sway 각도는 (0, 3]도 — 미세 진동 범위(파괴적 변형 금지, 진폭 상한 2.5도).");
        }

        [Test]
        public void H3_MountLocomotion_AnimNullGuard()
        {
            string loco = System.IO.File.ReadAllText("Assets/Scripts/Systems/MountLocomotion.cs");
            Assert.That(loco, Does.Contain("if (anim != null)"),
                "[214차 P4] MountLocomotion 애니 참조 null 가드 — anim=null 전달 시 무영향 계약.");
            string src = System.IO.File.ReadAllText("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Contain("_kickRecoverHorse.anim != null"),
                "[214차 P4] 발길질 복귀 애니 참조 null 가드 유지 — anim=null 시 NRE 금지.");
        }
    }

    /// <summary>
    /// [207차 P4-2] 폭탄 호 플루언트 자원 해제 계약 — BombThrower.OnDestroy(누출 금지).
    /// TelegraphArcIndicator.OnDestroy 선례와 동일한 런타임 자원 해제 패턴 고정.
    /// </summary>
    public class BombThrowerOnDestroy207Tests
    {
        [Test]
        public void B1_OnDestroy_Releases_DashMaterial_And_Texture()
        {
            string src = System.IO.File.ReadAllText("Assets/Scripts/Systems/BombThrower.cs");
            Assert.That(src, Does.Contain("private void OnDestroy()"),
                "[207차 P4-2] OnDestroy 정의 존재 — 런타임 자원 해제 계약.");

            int count = 0;
            int idx = 0;
            while ((idx = src.IndexOf("private void OnDestroy()", idx, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += 1;
            }
            Assert.That(count, Is.EqualTo(1),
                "[207차 P4-2] OnDestroy 정의는 정확히 1회 — 중복 정의 금지.");

            Assert.That(src, Does.Contain("if (_dashMat != null) Destroy(_dashMat);"),
                "[207차 P4-2] 대시 머티리얼 인스턴스(_dashMat) 해제 — 누출 금지.");
            Assert.That(src, Does.Contain("if (_dashTex != null) Destroy(_dashTex);"),
                "[207차 P4-2] 코드 생성 대시 텍스처(_dashTex) 해제 — 누출 금지.");
        }
    }
}
