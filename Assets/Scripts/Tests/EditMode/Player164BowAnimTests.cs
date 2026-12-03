using System.Collections.Generic;
using UnityEngine;   // [164차 수리] AnimationClip — CS0246 누락 using
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [164차 Phase B] 활 애니 3단계 + 네온 가시화 계약 테스트 — 앵커 주입형 즉시 구현.
    /// 진실 출처: 164차 Phase B 재위임 지시서(부모 실측 앵커 — 재조사 금지).
    ///  · B1 계약 1 — BowIdle 첫 프레임 홀드 대기: 모션 소스 = '플레이어 활쏘기.fbx' 단일 클립(guid 772a9018...)
    ///    + m_Speed 0(활쏘기 애니 첫 부분이 대기가 된다는 사용자 설계). DrawShoot/ArcheryShot 상태는 동일 클립 유지.
    ///    에셋계약 선례: Player156PickaxeAnimTests(AssetDatabase 직접 로드 + GetAssetPath 역조회).
    ///  · B1 계약 2 — TriggerBowShot 진화: SetTrigger → Play("ArcheryShot", 0, BowReleaseNormalizedOffset=0.7)
    ///    (릴리즈 시 클립 후반 발사 구간부터 즉시 재생). TriggerBowDraw(SetTrigger "DrawShoot")는 무변경 계약.
    ///    소스계약 선례: Player156PickaxeAnimTests 계약 3(File.ReadAllText + 지역 슬라이스).
    ///  · B2 계약 3 — 트레일 가시성 상수 갱신: TrailTimeMin 0.15f→0.6f / TrailTimeMax 0.35f→0.9f
    ///    (폭·나머지 상수 유지). FxQualityH1G3H3G1Tests 동일 핀 병행 갱신.
    ///    [240차 핀 갱신] 네온 화살 증강(사용자 요구 — 더 길고 선명한 네온 볼트): TrailTimeMin 0.6→0.85 /
    ///    TrailTimeMax 0.9→1.25 / TrailStartWidth 0.15→0.19 / TrailGlowAlphaMin 0.45→0.6 +
    ///    신규 승수 TrailColorIntensity 1.25(트레일 머티리얼 틴트 증광)·HeadGlowBoostMultiplier 1.3
    ///    (헤드 스케일·밝기). EndWidth 0.006f·2키 색 계약(흰→옅은청)·티어 팔레트 무손상.
    ///  · B2 계약 4 — 헤드 네온 배선: EnsureHeadGlow(Awake/Spawn 호출) + ApplyHeadGlowColor(티어 재색)
    ///    + HeadGlowFallbackColor(투명 폴백 시안).
    /// </summary>
    public class Player164BowAnimTests
    {
        private const string ControllerPath = "Assets/Resources/Animation/Controllers/Player_AC.controller";
        private const string BowShotFbxPath = "Assets/플레이어 애니메이션/플레이어 활쏘기.fbx";
        private const string DriverPath = "Assets/Scripts/Systems/HumanoidClipDriver.cs";
        private const string ArrowPath = "Assets/Scripts/Systems/ArrowProjectile.cs";
        /// <summary>[164차 B1] 단일 클립 guid — 플레이어 활쏘기.fbx 내장 클립(부모 실측 앵커).</summary>
        private const string BowClipGuid = "772a9018cdb8e5d4b97f98af822798d6";

        private static string Read(string p) => System.IO.File.ReadAllText(p);

        /// <summary>레이어 전체(서브 스테이트머신 포함) 상태 나열 — BowIdle 등 모든 계열 상태 조회 공용.</summary>
        private static IEnumerable<AnimatorState> AllStates(AnimatorController controller)
        {
            foreach (var layer in controller.layers)
            {
                if (layer.stateMachine == null) continue;
                var stack = new Stack<AnimatorStateMachine>();
                stack.Push(layer.stateMachine);
                while (stack.Count > 0)
                {
                    var cur = stack.Pop();
                    foreach (var st in cur.states)
                        if (st.state != null) yield return st.state;
                    foreach (var child in cur.stateMachines)
                        if (child.stateMachine != null) stack.Push(child.stateMachine);
                }
            }
        }

        // ── B1 계약 1: BowIdle 첫 프레임 홀드 대기(에셋계약) ──
        [Test]
        public void BowIdle_FirstFrameHold_AssetContract_164()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.That(controller, Is.Not.Null, $"[164차 B1] {ControllerPath} 로드 실패.");

            var bowIdle = AllStates(controller).FirstOrDefault(s => s != null && s.name == "BowIdle");
            Assert.That(bowIdle, Is.Not.Null, "[164차 B1] 'BowIdle' State 부재.");

            // m_Speed 0 핀 — 첫 프레임 정지 유지 = 활 든 대기 자세(활쏘기 애니 첫 부분이 대기).
            Assert.That(bowIdle.speed, Is.EqualTo(0f),
                "[164차 B1] BowIdle m_Speed 0 — 첫 프레임 홀드 대기여야 한다.");

            // 모션 소스 단언 — 상태 모션 클립의 소유 에셋 = 플레이어 활쏘기.fbx 단일 클립.
            var motion = bowIdle.motion as AnimationClip;
            Assert.That(motion, Is.Not.Null, "[164차 B1] BowIdle 모션(AnimationClip) 부재 — guid 772a9018 주입 확인.");
            Assert.That(AssetDatabase.GetAssetPath(motion), Is.EqualTo(BowShotFbxPath),
                "[164차 B1] BowIdle 모션 소스 = 플레이어 활쏘기.fbx 단일 클립이어야 한다.");

            // DrawShoot/ArcheryShot 유지 핀 — 같은 단일 클립 연결(3단계 소비 설계 전제).
            foreach (var stateName in new[] { "DrawShoot", "ArcheryShot" })
            {
                var st = AllStates(controller).FirstOrDefault(s => s != null && s.name == stateName);
                Assert.That(st, Is.Not.Null, $"[164차 B1] '{stateName}' State 부재(선행 계약).");
                var m2 = st.motion as AnimationClip;
                Assert.That(m2, Is.Not.Null, $"[164차 B1] '{stateName}' 모션 부재.");
                Assert.That(AssetDatabase.GetAssetPath(m2), Is.EqualTo(BowShotFbxPath),
                    $"[164차 B1] '{stateName}' 모션 소스 유지 — 플레이어 활쏘기.fbx여야 한다.");
            }

            // YAML 레벨 guid 핀 — 단일 클립 guid가 최소 3곳(BowIdle/DrawShoot/ArcheryShot) 연결.
            string yaml = Read(ControllerPath);
            int guidCount = Regex.Matches(yaml, Regex.Escape(BowClipGuid)).Count;
            Assert.That(guidCount, Is.GreaterThanOrEqualTo(3),
                "[164차 B1] 활쏘기 클립 guid 연결 3곳(BowIdle+DrawShoot+ArcheryShot) 미달 — BowIdle 주입 누락 의심.");
        }

        // ── B1 계약 2: TriggerBowShot Play 오프셋 진화(소스계약) ──
        [Test]
        public void BowReleasePlay_SourceContract_164()
        {
            string src = Read(DriverPath);

            // Play 오프셋 상수 핀 — 릴리즈 정규화 시각 0.7(클립 후반 발사 구간 진입점).
            Assert.That(src, Does.Contain("private const float BowReleaseNormalizedOffset = 0.7f;"),
                "[164차 B1] BowReleaseNormalizedOffset=0.7f 상수 부재.");

            // TriggerBowShot 본문 슬라이스 — SetTrigger → Play(오프셋) 진화 판정(계약 진화).
            int begin = src.IndexOf("public void TriggerBowShot()");
            Assert.That(begin, Is.GreaterThan(0), "[164차 B1] TriggerBowShot 존재.");
            int next = src.IndexOf("public void TriggerBowDraw()", begin);
            Assert.That(next, Is.GreaterThan(begin), "[164차 B1] TriggerBowDraw 존재(슬라이스 경계).");
            string body = src.Substring(begin, next - begin);

            Assert.That(body, Does.Contain("_anim.Play(\"ArcheryShot\", 0, BowReleaseNormalizedOffset)"),
                "[164차 B1] TriggerBowShot이 Play(오프셋) 진화 미적용 — SetTrigger 잔존.");
            Assert.That(body, Does.Not.Contain("_anim.SetTrigger(\"ArcheryShot\")"),
                "[164차 B1] TriggerBowShot에 SetTrigger(\"ArcheryShot\") 잔존 — Play(오프셋) 진화 계약 위반.");

            // _attackHoldUntil 유지 핀 — 발사 중 Speed 0 홀드 로직 보존.
            Assert.That(body, Does.Contain("_attackHoldUntil = Time.time + 0.6f"),
                "[164차 B1] 발사 중 Speed 0 홀드(_attackHoldUntil) 로직 유지 계약 위반.");

            // TriggerBowDraw 무변경 핀 — 드로(홀드 당김)는 클립 0부터 재생(SetTrigger 유지).
            int dBegin = next;
            int dNext = src.IndexOf("public void TriggerParry()", dBegin);
            string drawBody = dNext > dBegin ? src.Substring(dBegin, dNext - dBegin) : src.Substring(dBegin);
            Assert.That(drawBody, Does.Contain("_anim.SetTrigger(\"DrawShoot\")"),
                "[164차 B1] TriggerBowDraw SetTrigger(\"DrawShoot\") 무변경 계약 위반(코드 무변경).");
        }

        // ── B2 계약 3: 트레일 가시성 상수 갱신(소스계약) ──
        [Test]
        public void TrailVisibility_Constants_SourceContract_164()
        {
            string src = Read(ArrowPath);

            // [240차 핀 갱신] 네온 화살 증강(사용자 요구) — 164차 B2 값(0.6/0.9)에서 0.85/1.25로 2차 증강.
            Assert.That(src, Does.Contain("public const float TrailTimeMin = 0.85f;"),
                "[164차 B2→240차 증강] TrailTimeMin 0.6f→0.85f 갱신 미적용(잔상 궤적 길이 ↑ — 네온 화살 증강).");
            Assert.That(src, Does.Contain("public const float TrailTimeMax = 1.25f;"),
                "[164차 B2→240차 증강] TrailTimeMax 0.9f→1.25f 갱신 미적용.");
            // 유지 핀 → 240차 증강 갱신 — 시작 폭만 0.15f→0.19f(헤드 두께감), 테이퍼 폭은 유지.
            Assert.That(src, Does.Contain("public const float TrailStartWidth = 0.19f;"),
                "[164차 B2→240차 증강] TrailStartWidth 0.15f→0.19f 갱신 미적용.");
            Assert.That(src, Does.Contain("public const float TrailEndWidth = 0.006f;"),
                "[164차 B2→240차 증강] TrailEndWidth 0.006f 유지 계약 위반(테이퍼 계약 — 증강 대상 아님).");
            // [240차 증강 신규 핀] 저속 네온 유지 알파 + 밝기/헤드 승수 상수 — 증강 값 고정.
            Assert.That(src, Does.Contain("public const float TrailGlowAlphaMin = 0.6f;"),
                "[240차 증강] TrailGlowAlphaMin 0.45f→0.6f 갱신 미적용(저속에서도 네온 유지).");
            Assert.That(src, Does.Contain("public const float TrailColorIntensity = 1.25f;"),
                "[240차 증강] TrailColorIntensity(트레일 머티리얼 틴트 밝기 승수 1.25배) 부재.");
            Assert.That(src, Does.Contain("public const float HeadGlowBoostMultiplier = 1.3f;"),
                "[240차 증강] HeadGlowBoostMultiplier(헤드 스케일·밝기 승수 1.3배) 부재.");
            // 스폰 시점 트레일 수명 적용 경로 — TrailTimeMin 상수 경유 유지.
            Assert.That(src, Does.Contain("_trail.time = TrailTimeMin;"),
                "[164차 B2] EnsureTrailRenderer 스폰 수명(TrailTimeMin 상수 경유) 유지 계약 위반.");
        }

        // ── B2 계약 4: 헤드 네온 배선(소스계약) ──
        [Test]
        public void HeadGlowWiring_SourceContract_164()
        {
            string src = Read(ArrowPath);

            // 헤드 발광 신설 메서드 + 필드.
            Assert.That(src, Does.Contain("private void EnsureHeadGlow()"),
                "[164차 B2] EnsureHeadGlow(헤드 발광 신설) 부재.");
            Assert.That(src, Does.Contain("private void ApplyHeadGlowColor()"),
                "[164차 B2] ApplyHeadGlowColor(헤드 재색) 부재.");
            Assert.That(src, Does.Contain("private MeshRenderer _head;"),
                "[164차 B2] 헤드 렌더러 필드(_head) 부재.");

            // 배선 핀 — Awake/Spawn에서 EnsureTrailRenderer 직후 호출.
            int awakeIdx = src.IndexOf("private void Awake()");
            Assert.That(awakeIdx, Is.GreaterThan(0), "[164차 B2] Awake 존재.");
            Assert.That(src.IndexOf("EnsureHeadGlow();", awakeIdx), Is.LessThan(src.IndexOf("private void EnsureTrailRenderer()", awakeIdx)),
                "[164차 B2] Awake 경유 EnsureHeadGlow 배선 부재.");
            Assert.That(src, Does.Contain("arrow.EnsureHeadGlow();"),
                "[164차 B2] Spawn 경유 EnsureHeadGlow 배선 부재(TrailColor 주입 후 완성).");

            // 티어 재색 훅 — SetArrowData → ApplyArrowVisuals에서 헤드 재색.
            int visualsIdx = src.IndexOf("private void ApplyArrowVisuals()");
            Assert.That(visualsIdx, Is.GreaterThan(0), "[164차 B2] ApplyArrowVisuals 존재.");
            Assert.That(src.IndexOf("ApplyHeadGlowColor();", visualsIdx), Is.GreaterThan(visualsIdx),
                "[164차 B2] ApplyArrowVisuals에서 헤드 재색 훅 부재(티어 주입 시 헤드 색 미반영).");

            // 폴백 핀 — TrailColor 미지정(투명) 시 기본 시안.
            Assert.That(src, Does.Contain("public static readonly Color HeadGlowFallbackColor = new Color(0.2f, 0.95f, 1f);"),
                "[164차 B2] HeadGlowFallbackColor(기본 시안 폴백) 부재.");

            // tmat 선례 정합 — 헤드 머티리얼도 애더티브 발광 체계(트레일과 동일 블렌드).
            Assert.That(src, Does.Contain("var hmat = new Material(headShader != null ? headShader : Shader.Find(\"Sprites/Default\"));"),
                "[164차 B2] 헤드 머티리얼이 tmat 선례(URP 파티클 언릿→Sprites/Default 폴백) 체계 이탈.");
            Assert.That(src, Does.Contain("if (hmat.HasProperty(\"_Blend\")) hmat.SetFloat(\"_Blend\", 2f);"),
                "[164차 B2] 헤드 머티리얼 애더티브 블렌드(발광) 미적용.");
        }
    }
}
