using NUnit.Framework;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [237차 P4] 폭탄 데미지 진단+클램프 / 조준 VFX 고급화 / 손 본 부착 / 투척 배선 계약 —
    /// 소스 문자열 어서션(BombDamageConsume193Tests · BombThrowerOnDestroy207Tests 관례).
    ///  ① P4a 폭발 데미지 — 거리 = 콜라이더 최근접점 기준 + 감쇠 클램프(하한 0·상한 bombDamage) + 폭발 진단 로그 1행
    ///  ② P4c 조준 VFX 고급화 — 코어+글로우 2겹(코어 폭 ~2.2배·additive·런타임 Material) + 예상 착지점 마커
    ///     (32 세그먼트 원형 루프·연한 빨강·얇은 폭·사인 펄스) + 표시 게이트 동기 + OnDestroy 정리
    ///  ③ P4d 손 본 부착 — RightHand 본 1순위 앵커(Animator 직접 경로) + 폴백 체인 성패 로그 + 오프셋 상수
    ///  ④ P4e 투척 배선 — Player_AC 컨트롤러 Throw 트리거·ThrowObj 상태·전이 YAML 판독 핀(수정 없음 — 판정 근거 고정)
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class BombAimVfx237Tests
    {
        private const string BombPath = "Assets/Scripts/Systems/Bomb.cs";
        private const string ThrowerPath = "Assets/Scripts/Systems/BombThrower.cs";
        private const string ArmPath = "Assets/Scripts/Systems/BombArmController.cs";
        private const string ControllerPath = "Assets/Resources/Animation/Controllers/Player_AC.controller";

        private static string S(string path) => System.IO.File.ReadAllText(path);

        // ── ① P4a 폭발 데미지 진단+클램프 ──
        [Test]
        public void P4a_Bomb_ClosestPoint_Distance_And_Clamp()
        {
            string src = S(BombPath);
            Assert.That(src, Does.Contain("Vector3.Distance(transform.position, hit.ClosestPoint(transform.position))"),
                "[237차 P4a] 거리 = 콜라이더 최근접점 기준 — 히트박스 원점 기준 감쇠 폐지(반경 밖 음수 데미지 근원 수리).");
            Assert.That(src, Does.Contain("Mathf.Clamp(bombDamage * (1f - distance / explosionRadius), 0f, bombDamage)"),
                "[237차 P4a] 감쇠 결과 클램프(하한 0 · 상한 bombDamage) — 스탯 기반 공식([193차]) 래퍼 유지.");
            Assert.That(src, Does.Not.Contain("10f * (1f - distance"),
                "[193차] 하드코딩 잔존 금지 승계 — 클램프 추가로도 파손 없음.");
        }

        [Test]
        public void P4a_Bomb_Explosion_Diagnostic_Log_OncePerExplosion()
        {
            string src = S(BombPath);
            Assert.That(src, Does.Contain("[Bomb] 폭발 진단"),
                "[237차 P4a] 폭발 진단 로그 마커 — 폭발당 1행(위치/히트 수/대상별 name·거리·최종 데미지).");
            Assert.That(src, Does.Contain("Debug.Log(diag.ToString());"),
                "[237차 P4a] 진단 1행 출력 배선 — 히트 0건일 때도 출력(진단 공백 방지).");
            Assert.That(src, Does.Contain("폭발 진단 — pos={transform.position}, 히트수={hits.Length}"),
                "[237차 P4a] 진단 1행 내용 — 위치/히트 수 포함(재발 진단 시간 단축).");
        }

        // ── ② P4c 조준 VFX 고급화(BombThrower) ──
        [Test]
        public void P4c_Thrower_GlowLine_Core2Layer_RuntimeMaterial()
        {
            string src = S(ThrowerPath);
            Assert.That(src, Does.Contain("BombAimGlow"),
                "[237차 P4c] 글로우 호스트 GameObject — 신규 자식 LineRenderer 2겹 구성.");
            Assert.That(src, Does.Contain("GlowWidthMultiplier = 2.2f"),
                "[237차 P4c] 글로우 폭 = 코어의 ~2.2배.");
            Assert.That(src, Does.Contain("CreateAdditiveGlowMaterial"),
                "[237차 P4c] 글로우/마커 additive 머티리얼 팩토리 — 런타임 new Material만(에셋 파일 생성 금지).");
            Assert.That(src, Does.Contain("var mat = new Material(shader);"),
                "[237차 P4c] 런타임 머티리얼 인스턴스 — Shader.Find 폴백(URP Particles/Unlit → Sprites/Default).");
            Assert.That(src, Does.Contain("_glowLr.SetPosition(i, _lr.GetPosition(i));"),
                "[237차 P4c] 글로우 = 코어와 동일 포인트 배열 공유(매 프레임 동기 갱신 — 기존 갱신 경로에 추가).");
        }

        [Test]
        public void P4c_Thrower_LandingMarker_LightRed_Pulse()
        {
            string src = S(ThrowerPath);
            Assert.That(src, Does.Contain("BombAimLandingMarker"),
                "[237차 P4c] 예상 착지점 마커 호스트 — 궤적 시뮬레이션 착지점 원형 루프.");
            Assert.That(src, Does.Contain("LandingMarkerSegments = 32"),
                "[237차 P4c] 마커 원형 루프 32 세그먼트.");
            Assert.That(src, Does.Contain("LandingMarkerRadius = 3f"),
                "[237차 P4c] 마커 반경 = Bomb.explosionRadius 기본값 3f 기반 상수(신규 필드 — 코드 기본값 통용).");
            Assert.That(src, Does.Contain("LandingMarkerColor = new Color(1f, 0.38f, 0.32f, 0.55f)"),
                "[237차 P4c] 마커 색 = 연한 빨강(193차 폭발 범위=빨간색 사용자 결정 준용 — 착지 텔레그래프와 톤 구분·더 얇게).");
            Assert.That(src, Does.Contain("LandingMarkerWidth = 0.02f"),
                "[237차 P4c] 마커 얇은 폭 0.02m — 착지 텔레그래프(빨간 원)와 톤 구분.");
            Assert.That(src, Does.Contain("Mathf.Sin(Time.unscaledTime * LandingMarkerPulseHz * 2f * Mathf.PI)"),
                "[237차 P4c] 사인 펄스 — 스케일(반지름)/알파 동조.");
        }

        [Test]
        public void P4c_Thrower_ShowGate_And_OnDestroy_Cleanup_Intact()
        {
            string src = S(ThrowerPath);
            Assert.That(src, Does.Contain("if (_glowLr != null) _glowLr.enabled = false;"),
                "[237차 P4c] 표시 게이트 동기 — 비활성 시 글로우/마커도 함께 숨김.");
            Assert.That(src, Does.Contain("if (_markerLr != null) _markerLr.enabled = false;"),
                "[237차 P4c] 표시 게이트 동기 — 마커 숨김.");
            Assert.That(src, Does.Contain("if (_glowMat != null) Destroy(_glowMat);"),
                "[237차 P4c] OnDestroy 글로우 머티리얼 해제 — 누출 0 계약(207차 선례 준용).");
            Assert.That(src, Does.Contain("if (_markerMat != null) Destroy(_markerMat);"),
                "[237차 P4c] OnDestroy 마커 머티리얼 해제 — 누출 0 계약.");
            // [207차] 기존 정리 경로 무손상 — 대시 머티리얼/텍스처 해제 2행 그대로
            Assert.That(src, Does.Contain("if (_dashMat != null) Destroy(_dashMat);"),
                "[207차 P4-2] OnDestroy 대시 머티리얼 해제 무손상(BombThrowerOnDestroy207Tests 계약 승계).");
            Assert.That(src, Does.Contain("if (_dashTex != null) Destroy(_dashTex);"),
                "[207차 P4-2] OnDestroy 대시 텍스처 해제 무손상(BombThrowerOnDestroy207Tests 계약 승계).");
        }

        // ── ③ P4d 손 본 부착(BombArmController) ──
        [Test]
        public void P4d_Arm_RightHand_Bone_Anchor_FirstPriority()
        {
            string src = S(ArmPath);
            Assert.That(src, Does.Contain("anim.GetBoneTransform(HumanBodyBones.RightHand)"),
                "[237차 P4d] RightHand 본 1순위 앵커 — Animator 직접 경로(WeaponEquipManager.GetBoneTransform 타파일 소관 미호출).");
            Assert.That(src, Does.Contain("GetComponentInParent<Animator>()"),
                "[237차 P4d] Player_AC Animator 취득 — 루트 우선(자식 폴백 병기 — 드라이버 조회 선례).");
            Assert.That(src, Does.Contain("public const float HandBoneOffsetX = 0.03f;"),
                "[237차 P4d] 손바닥 근방 소형 오프셋 상수(public const — Play 튜닝 대기).");
            Assert.That(src, Does.Contain("NormalizeBombVisualScale(_handVisual, bombScale)"),
                "[214차] GLB 최대축 정규화 무손상 — 본 부착 경로에도 동일 적용.");
        }

        [Test]
        public void P4d_Arm_FallbackChain_Logs_NoSilent()
        {
            string src = S(ArmPath);
            Assert.That(src, Does.Contain("손 폭탄 앵커 = RightHand 본"),
                "[237차 P4d] 본 부착 성공 로그 1행(무음 폴백 폐지 규약).");
            Assert.That(src, Does.Contain("RightHand 본 미발견"),
                "[237차 P4d] 본 미발견 로그 1행 — 폴백 강등 명시.");
            Assert.That(src, Does.Contain("정적 마운트("),
                "[237차 P4d] WeaponMount 폴백 성공 로그 1행.");
            Assert.That(src, Does.Contain("자기 자신(transform) 최종 폴백"),
                "[237차 P4d] 최종 폴백 로그 1행 — 기존 동작 유지 명시.");
            int shared = System.Text.RegularExpressions.Regex.Matches(src, "boneAnchored").Count;
            Assert.That(shared, Is.GreaterThanOrEqualTo(4),
                "[237차 P4d] 본 부착 오프셋 분기 — CreateHandVisual/CreateHandSphereFallback 양쪽 공유(선언+판정 2소 이상×2 경로).");
        }

        // ── ④ P4e 투척 배선 판정(무수정 — 판독 핀) ──
        [Test]
        public void P4e_Controller_ThrowTrigger_ThrowObjState_Transition_Wired()
        {
            string src = S(ControllerPath);

            // ① 트리거 파라미터 — m_Type 9 = Trigger
            Assert.That(src, Does.Contain("  - m_Name: Throw\n    m_Type: 9"),
                "[P4e 판정 ①] Throw 트리거 파라미터 존재(m_Type 9) — HumanoidClipDriver.SetTrigger(\"Throw\")와 대응.");

            // ② 상태 블록 — 1102 블록 경계 split(비탐욕 regex 상태 블록 넘어잡기 함정 회피)
            string stateBlock = FindBlock(src, "--- !u!1102 &", "m_Name: ThrowObj");
            Assert.That(stateBlock, Is.Not.Empty, "[P4e 판정 ②] ThrowObj 상태 블록 존재(1102).");
            Assert.That(stateBlock, Does.Contain("m_Motion: {fileID: "),
                "[P4e 판정 ②] ThrowObj 상태에 모션 클립 할당 존재.");

            // ③ 해당 상태로의 transition — 상태 블록 own fileID 추출 → DstState 일치 1101 블록
            string stateId = ExtractBlockId(stateBlock);
            Assert.That(stateId, Is.Not.Empty, "[P4e 판정 ③] ThrowObj 상태 own fileID 판독.");
            string transBlock = FindTransition(src, stateId, "m_ConditionEvent: Throw");
            Assert.That(transBlock, Is.Not.Empty,
                "[P4e 판정 ③] Throw 조건 → ThrowObj 상태 전이 존재(1101) — SetTrigger(\"Throw\") 배선 완결.");
        }

        /// <summary>1102/1101 블록 스코프 판독 — "--- !u!1102 &" 경계 split 후 m_Name 일치 블록 반환(미발견 빈 문자열).</summary>
        private static string FindBlock(string src, string blockHeader, string nameLine)
        {
            var parts = src.Split(new[] { blockHeader }, System.StringSplitOptions.None);
            foreach (var p in parts)
            {
                if (p.Contains(nameLine)) return p;
            }
            return string.Empty;
        }

        /// <summary>블록 헤더 own fileID 추출 — split 후 블록 선두의 id 토큰(음수 포함)을 그대로 판독.</summary>
        private static string ExtractBlockId(string block)
        {
            int i = 0;
            while (i < block.Length && (char.IsDigit(block[i]) || block[i] == '-')) i++;
            return i > 0 ? block.Substring(0, i) : string.Empty;
        }

        /// <summary>DstState가 대상 상태 fileID이고 조건 이벤트를 포함하는 1101 전이 블록 탐색.</summary>
        private static string FindTransition(string src, string dstStateId, string conditionEvent)
        {
            var parts = src.Split(new[] { "--- !u!1101 &" }, System.StringSplitOptions.None);
            foreach (var p in parts)
            {
                if (p.Contains($"m_DstState: {{fileID: {dstStateId}}}") && p.Contains(conditionEvent))
                    return p;
            }
            return string.Empty;
        }
    }
}
