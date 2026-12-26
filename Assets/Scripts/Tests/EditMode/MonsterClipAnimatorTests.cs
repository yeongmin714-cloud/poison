using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Systems;
using ProjectName.Systems.Animation;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [클립 애니 몬스터 1단계 게임배선] MonsterClipAnimator + 14종 몬스터 컨트롤러 계약 테스트.
    ///
    ///  ① 14종 컨트롤러 Resources 로드 + 파라미터(Speed float/Attack trigger)·트랜지션 구성 검증
    ///    (Idle↔Walk 0.05, Walk↔Run 0.5 양방향, 인간형 8종 Walk·Run→Attack 트리거, Attack→Walk exit time)
    ///  ② Speed 정규화 경계값 — 근거: AnimalAI.cs L108 AGGRO_SPEED_MULT=1.2(도주=Walk 상한),
    ///    L603/L690 돌진×1.5(Run), L730 speedMult>1.0→Run 경계, L247 baseSpeed(2~8, 중앙값 4 폴백)
    ///  ③ TriggerAttack SetTrigger 경로 검증 — LastTriggerRequested 상태 노출 계약(가드 통과 시에만 기록)
    ///    + FeedSpeed GetFloat 실측 리드백 + 스폰형 GO명("Monster_{id}_{NNNNN}") 게이트 실패 원복 검증
    /// </summary>
    public class MonsterClipAnimatorTests
    {
        // 컨트롤러 스펙 14종 — MonsterAnimImportBatch.Specs와 동일(이름 단일소스 동기)
        static readonly string[] HumanoidMonsters =
        {
            "Mossy_Stone_Golem", "Wooden_Forest_Spirit", "Wild_Troll", "Swamp_Ogre",
            "Spectral_Banshee", "Armored_Banshee", "Armored_Minotaur", "Shadow_Assassin",
        };
        static readonly string[] QuadrupedMonsters =
        {
            "Baby_Fawn", "Baby_Boar", "Fiery_Baby_Salamander",
            "Baby_Wolf", "Electric_Spine_Hedgehog", "Molten_Fire_Lizard",
        };
        // [bone_N geometric 리타깃 3종] — 매핑표(RETARGET_MAP.json)로 39본 deer/horse 소스 클립을 재바인드한 종
        // [623차] Swamp_Alligator 철수 — 신형 29본 dog 직베이크로 전환(구형 bone_N 리타깃 체계 해소).
        // bone_N 리타깃 계약은 manticore/rabbit 2종만 유지.
        static readonly string[] BoneNRetargetMonsters = { "Baby_Manticore", "Fantasy_Rabbit" };

        // [627차] Idle=walk@speed0 포즈홀더 계약 폐지 — 정식 idle 클립 원장.
        // [628차 갱신] 628 규약 산출물({Model}628_Idle) 기준 — 반환값은 MonsterClips 자산 스템 전체.
        static string IdleClipKeyOf(string monster) => monster switch
        {
            "Baby_Manticore" => "Baby_Manticore628_Idle",
            "Fantasy_Rabbit" => "Fantasy_Rabbit628_Idle",
            _ => throw new System.ArgumentException($"[627차] Idle 키 미정의 종: {monster}")
        };

        readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
                if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            // [Phase E] 피격/포효 훅 테스트가 생성하는 어그로 싱글톤 정리(교차 테스트 오염 방지 — 부재 시 no-op)
            MonsterAggroSystem.ResetInstance();
        }

        GameObject Spawn(string name)
        {
            var go = new GameObject(name);
            go.AddComponent<Animator>();
            _spawned.Add(go);
            return go;
        }

        static AnimatorController LoadCtrl(string monster)
        {
            return Resources.Load<AnimatorController>($"Animation/Controllers/{monster}_AC");
        }

        static AnimatorStateTransition FindTransition(AnimatorState from, string toStateName)
        {
            if (from == null) return null;
            return from.transitions.FirstOrDefault(t => t.destinationState != null && t.destinationState.name == toStateName);
        }

        static bool HasCondition(AnimatorStateTransition t, AnimatorConditionMode mode, float threshold, string field)
        {
            if (t == null) return false;
            return t.conditions.Any(c => c.mode == mode && Mathf.Abs(c.threshold - threshold) < 0.0001f && c.parameter == field);
        }

        // ── ① 14종 컨트롤러 로드 + 파라미터/트랜지션 구성 ──

        [Test]
        public void All14MonsterControllers_ResourcesLoadable_WithWiring()
        {
            var all = HumanoidMonsters.Concat(QuadrupedMonsters).ToList();
            Assert.That(all.Count, Is.EqualTo(14), "컨트롤러 스펙 14종 고정.");

            foreach (var monster in all)
            {
                var path = $"Assets/Resources/Animation/Controllers/{monster}_AC.controller";
                Assert.That(File.Exists(path), $"[{monster}] 컨트롤러 파일 부재: {path}");

                var ac = LoadCtrl(monster);
                Assert.That(ac, Is.Not.Null, $"[{monster}] Resources 로드 실패: Animation/Controllers/{monster}_AC");

                // 파라미터 — Speed(float)·Attack(trigger) 전종 보유 [1단계 게임배선]
                var speed = ac.parameters.FirstOrDefault(p => p.name == "Speed");
                Assert.That(speed != null && speed.type == AnimatorControllerParameterType.Float,
                    $"[{monster}] Speed(float) 파라미터 부재");
                var attack = ac.parameters.FirstOrDefault(p => p.name == "Attack");
                Assert.That(attack != null && attack.type == AnimatorControllerParameterType.Trigger,
                    $"[{monster}] Attack(trigger) 파라미터 부재");

                var sm = ac.layers[0].stateMachine;
                var idle = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Run");
                Assert.That(idle != null && walk != null && run != null, $"[{monster}] Idle/Walk/Run 상태 부재");
                // [Phase E 갱신 — 614 위임서 §3] 인간형 7종은 default state가 SpawnRise로 교체됨(스폰 즉시 기상 1회 재생).
                // 기존 "디폴트=Idle" 단정은 Phase E 상태 추가로 §0 "무코드 활성"된 계약 — 확장 대상만 SpawnRise로 판정 변경.
                var expectedDefault = PhaseEHumanoids.Any(t => t.monster == monster)
                    ? sm.states.Select(s => s.state).First(s => s.name == "SpawnRise")
                    : idle;
                Assert.That(sm.defaultState, Is.EqualTo(expectedDefault),
                    $"[{monster}] 디폴트 상태 계약(Phase E 인간형 7종=SpawnRise, 그 외=Idle)");
                Assert.That(Mathf.Abs(idle.speed) < 0.0001f, $"[{monster}] Idle speed=0(빈 pose 대용) 계약 유실");

                // Idle↔Walk — Speed 0.05 양방향(디폴트 Idle 탈출/복귀 경로)
                Assert.That(HasCondition(FindTransition(idle, "Walk"), AnimatorConditionMode.Greater, 0.05f, "Speed"),
                    $"[{monster}] Idle→Walk(Speed>0.05) 부재");
                Assert.That(HasCondition(FindTransition(walk, "Idle"), AnimatorConditionMode.Less, 0.05f, "Speed"),
                    $"[{monster}] Walk→Idle(Speed<0.05) 부재");

                // Walk↔Run — Speed 임계 0.5 양방향 [1단계 명세]
                var w2r = FindTransition(walk, "Run");
                Assert.That(HasCondition(w2r, AnimatorConditionMode.Greater, 0.5f, "Speed"),
                    $"[{monster}] Walk→Run(Speed>0.5) 부재");
                Assert.That(w2r != null && !w2r.hasExitTime, $"[{monster}] Walk→Run은 즉시 전이(hasExitTime=false)여야 한다");
                var r2w = FindTransition(run, "Walk");
                Assert.That(HasCondition(r2w, AnimatorConditionMode.Less, 0.5f, "Speed"),
                    $"[{monster}] Run→Walk(Speed<0.5) 부재");
                Assert.That(r2w != null && !r2w.hasExitTime, $"[{monster}] Run→Walk은 즉시 전이(hasExitTime=false)여야 한다");

                if (HumanoidMonsters.Contains(monster))
                {
                    // 인간형 8종 — Attack 상태 + Walk·Run→Attack(트리거) + Attack→Walk(클립 끝 exit time)
                    var atk = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Attack");
                    Assert.That(atk, Is.Not.Null, $"[{monster}] Attack 상태 부재(인간형 8종 계약)");
                    var w2a = FindTransition(walk, "Attack");
                    Assert.That(w2a != null && w2a.conditions.Any(c => c.mode == AnimatorConditionMode.If && c.parameter == "Attack"),
                        $"[{monster}] Walk→Attack(Attack 트리거) 부재");
                    var r2a = FindTransition(run, "Attack");
                    Assert.That(r2a != null && r2a.conditions.Any(c => c.mode == AnimatorConditionMode.If && c.parameter == "Attack"),
                        $"[{monster}] Run→Attack(Attack 트리거) 부재");
                    var a2w = FindTransition(atk, "Walk");
                    Assert.That(a2w != null && a2w.hasExitTime && Mathf.Abs(a2w.exitTime - 0.95f) < 0.0001f,
                        $"[{monster}] Attack→Walk(클립 끝 exit time 0.95) 부재");
                }
                else
                {
                    // 4족 6종 — Attack 상태 없음(파라미터만 보유)
                    var atk = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Attack");
                    Assert.That(atk, Is.Null, $"[{monster}] 4족 6종은 Attack 상태를 두지 않는다(1단계 스펙)");
                }
            }
        }

        // ── ② Speed 정규화 경계값 [AnimalAI 실측 상수 근거] ──

        [Test]
        public void NormalizeSpeed_Boundaries_WalkBandUnder05_RunBandTo1()
        {
            const float baseSpeed = 4f;
            const float walkMax = baseSpeed * 1.2f; // 4.8 — AnimalAI 도주(×1.2)=Walk 밴드 상한
            const float runMax = baseSpeed * 1.5f;  // 6.0 — AnimalAI 돌진(×1.5)=Run

            // 정지 → 0
            Assert.That(MonsterClipAnimator.NormalizeSpeed(0f, baseSpeed), Is.EqualTo(0f).Within(1e-5), "정지=0.");

            // 걷기 밴드 [0, base] → [0, 0.4167] — 임계 0.5 미만 유지(Walk 상태 유지)
            float walkCruise = MonsterClipAnimator.NormalizeSpeed(baseSpeed, baseSpeed);
            Assert.That(walkCruise, Is.EqualTo(0.5f * (baseSpeed / walkMax)).Within(1e-5),
                "걷기 순항(baseSpeed)=0.5×(1/1.2).");
            Assert.That(walkCruise, Is.LessThan(0.5f), "걷기 순항은 Walk↔Run 임계 미달이어야 한다.");

            // 도주 상한(baseSpeed×1.2) → 정확히 0.5(임계) — AnimalAI L1828 도주=Walk와 정합
            Assert.That(MonsterClipAnimator.NormalizeSpeed(walkMax, baseSpeed), Is.EqualTo(0.5f).Within(1e-5),
                "Walk 밴드 상한(×1.2)=임계 0.5.");

            // 뛰기 밴드 — 돌진(baseSpeed×1.5, AnimalAI L690 Run) → 1.0
            Assert.That(MonsterClipAnimator.NormalizeSpeed(runMax, baseSpeed), Is.EqualTo(1f).Within(1e-5),
                "Run 밴드 상한(×1.5)=1.0.");
            float runMid = (walkMax + runMax) * 0.5f; // 런 밴드 중간=walkMax와 runMax 사이(=5.4)
            Assert.That(MonsterClipAnimator.NormalizeSpeed(runMid, baseSpeed),
                Is.EqualTo(0.75f).Within(1e-5), "Run 밴드 중간 지점 선형 매핑.");

            // 초과 클램프
            Assert.That(MonsterClipAnimator.NormalizeSpeed(100f, baseSpeed), Is.EqualTo(1f).Within(1e-5), "초과값 클램프=1.");

            // 몬스터별 baseSpeed 극값 — stone_golem(2) / shadow_assassin(8) [MonsterDatabase 실측]
            Assert.That(MonsterClipAnimator.NormalizeSpeed(2f, 2f), Is.EqualTo(0.5f * (2f / 2.4f)).Within(1e-5),
                "golem 걷기 순항.");
            Assert.That(MonsterClipAnimator.NormalizeSpeed(3f, 2f), Is.EqualTo(1f).Within(1e-5), "golem 돌진(×1.5)=1.0.");
            Assert.That(MonsterClipAnimator.NormalizeSpeed(8f, 8f), Is.EqualTo(0.5f * (8f / 9.6f)).Within(1e-5),
                "assassin 걷기 순항.");
            Assert.That(MonsterClipAnimator.NormalizeSpeed(12f, 8f), Is.EqualTo(1f).Within(1e-5), "assassin 돌진(×1.5)=1.0.");

            // baseSpeed 폴백(<=0 → 중앙값 4) — 정의 조회 실패 방어
            Assert.That(MonsterClipAnimator.NormalizeSpeed(3f, 0f), Is.EqualTo(MonsterClipAnimator.NormalizeSpeed(3f, 4f)).Within(1e-5),
                "baseSpeed<=0 폴백(중앙값 4) 적용.");

            // 단조성 — 0~13 구간 비감소
            float prev = -1f;
            for (float s = 0f; s <= 13f; s += 0.25f)
            {
                float v = MonsterClipAnimator.NormalizeSpeed(s, baseSpeed);
                Assert.That(v, Is.GreaterThanOrEqualTo(prev - 1e-6), $"단조성 위반 s={s}.");
                prev = v;
            }
        }

        // ── ②보조 이름 정규화 ──

        [Test]
        public void NormalizeName_CloneSuffixAndSpaces()
        {
            Assert.That(MonsterClipAnimator.NormalizeName("Baby_Fawn(Clone)"), Is.EqualTo("Baby_Fawn"));
            Assert.That(MonsterClipAnimator.NormalizeName("Wooden Forest Spirit (Clone)"), Is.EqualTo("Wooden_Forest_Spirit"));
            Assert.That(MonsterClipAnimator.NormalizeName("  Mossy_Stone_Golem  "), Is.EqualTo("Mossy_Stone_Golem"));
            Assert.That(MonsterClipAnimator.NormalizeName("Monster_stone_golem_12345"), Is.EqualTo("Monster_stone_golem_12345"),
                "스폰형 개명명은 괄호/공백이 없어 그대로 유지(매칭 실패 설계 — 스폰 GLB 골격 불일치 방지).");
            Assert.That(MonsterClipAnimator.NormalizeName(""), Is.Null);
            Assert.That(MonsterClipAnimator.NormalizeName(null), Is.Null);
        }

        // ── ③ 부착 + TriggerAttack SetTrigger 경로 + FeedSpeed 실측 ──

        [Test]
        public void TriggerAttack_WithController_SetsTriggerPath_AndFeedsSpeed()
        {
            var go = Spawn("Mossy_Stone_Golem");
            var clipAnim = go.AddComponent<MonsterClipAnimator>();
            var animator = go.GetComponent<Animator>();

            Assert.That(clipAnim.TryAttachController(), Is.True, "Mossy_Stone_Golem_AC 부착 성공해야 한다.");
            Assert.That(animator.runtimeAnimatorController, Is.Not.Null, "컨트롤러 할당됨.");
            Assert.That(animator.runtimeAnimatorController.name, Is.EqualTo("Mossy_Stone_Golem_AC"));
            Assert.That(animator.parameters.Any(p => p.name == "Speed" && p.type == AnimatorControllerParameterType.Float),
                "할당 컨트롤러에 Speed(float) 파라미터.");

            // FeedSpeed → GetFloat 실측 리드백(AI 부재 → baseSpeed 폴백 4)
            clipAnim.FeedSpeed(4f);
            Assert.That(animator.GetFloat("Speed"),
                Is.EqualTo(MonsterClipAnimator.NormalizeSpeed(4f, 4f)).Within(1e-4),
                "걷기 순항 피드 값 실측 일치.");
            clipAnim.FeedSpeed(6f); // 돌진(×1.5) → 1.0
            Assert.That(animator.GetFloat("Speed"), Is.EqualTo(1f).Within(1e-4), "돌진 속도 피드=1.0.");
            clipAnim.FeedSpeed(0f);
            Assert.That(animator.GetFloat("Speed"), Is.EqualTo(0f).Within(1e-4), "정지 피드=0.");

            // TriggerAttack — SetTrigger 실제 호출 경로(LastTriggerRequested는 가드 통과 시에만 기록)
            Assert.That(clipAnim.LastTriggerRequested, Is.Null, "초기 트리거 요청 없음.");
            clipAnim.TriggerAttack();
            Assert.That(clipAnim.LastTriggerRequested, Is.EqualTo("Attack"), "Attack 트리거 SetTrigger 경로 실행.");

            // TriggerDeath — [Phase E 갱신 — 614 위임서 §0/§3] 컨트롤러에 Death 상태·파라미터가 추가되어
            // "무코드 활성"됨(기존 1단계 계약 "Death 파라미터 부재 → no-op"은 Phase E 상태 추가로 소멸).
            clipAnim.TriggerDeath();
            Assert.That(clipAnim.LastTriggerRequested, Is.EqualTo("Death"),
                "Death 파라미터 존재(Phase E) → SetTrigger 경로 실행(§0 무코드 활성).");

            // 멱등 — 재호출 시 동일 결과
            Assert.That(clipAnim.TryAttachController(), Is.True, "재부착 멱등.");
        }

        [Test]
        public void SpawnStyleName_TryAttachFails_GateReverts_NoTriggerPath()
        {
            // 스폰 경로 실측: CreateMonster가 "Monster_{id}_{NNNNN}"으로 개명 → 컨트롤러 매칭 실패
            var go = Spawn("Monster_stone_golem_12345");
            var clipAnim = go.AddComponent<MonsterClipAnimator>();
            var animator = go.GetComponent<Animator>();

            Assert.That(clipAnim.TryAttachController(), Is.False, "스폰형 이름은 컨트롤러 매칭 실패.");
            Assert.That(animator.runtimeAnimatorController, Is.Null, "매칭 실패 시 컨트롤러 할당 안 함(원복).");

            Assert.DoesNotThrow(() => clipAnim.TriggerAttack(), "컨트롤러 부재 상태 트리거 요청 무해.");
            Assert.DoesNotThrow(() => clipAnim.TriggerDeath(), "컨트롤러 부재 상태 사망 요청 무해.");
            Assert.That(clipAnim.LastTriggerRequested, Is.Null, "SetTrigger 경로 미실행.");
        }

        [Test]
        public void TryAttachTo_AttachesAndIsIdempotent_NonMonsterNameUntouched()
        {
            // 정상 경로 — VARCO GLB 원본명 + (Clone) 접미사
            var go = Spawn("Baby_Fawn(Clone)");
            Assert.That(MonsterClipAnimator.TryAttachTo(go), Is.True, "Baby_Fawn_AC 부착.");
            var comp = go.GetComponent<MonsterClipAnimator>();
            Assert.That(comp, Is.Not.Null);
            var expected = Resources.Load<RuntimeAnimatorController>("Animation/Controllers/Baby_Fawn_AC");
            Assert.That(go.GetComponent<Animator>().runtimeAnimatorController, Is.EqualTo(expected));
            Assert.That(MonsterClipAnimator.TryAttachTo(go), Is.True, "재호출 멱등(이미 부착).");
            Assert.That(go.GetComponents<MonsterClipAnimator>().Length, Is.EqualTo(1), "중복 부착 없음.");

            // 비대상 — 매칭 실패 시 컴포넌트 잔존 없음(절차 경로 오염 방지)
            var untouched = Spawn("SomeRandomObject(Clone)");
            Assert.That(MonsterClipAnimator.TryAttachTo(untouched), Is.False);
            Assert.That(untouched.GetComponent<MonsterClipAnimator>(), Is.Null, "게이트 실패 컴포넌트 자동 제거.");
            Assert.That(untouched.GetComponent<Animator>().runtimeAnimatorController, Is.Null, "컨트롤러 원복.");
        }

        // ── [6.13 스폰 연결] def.id → Resources 모델 등록 + Hint 우선 조회 ──

        [Test]
        public void SpawnModelMapping_All17ClipSpeciesRegistered_16DefIdsMapped()
        {
            // (1) 클립 보유 17종 GLB가 Resources/Models/UserProvided/에 VARCO_ 프리픽스로 등록.
            //     def 16종 + Armored_Banshee는 def 미배치 예비 자산 — 파일 등록까지만 요구.
            foreach (var species in HumanoidMonsters.Concat(QuadrupedMonsters).Concat(BoneNRetargetMonsters))
            {
                var glbPath = $"Assets/Resources/Models/UserProvided/{MonsterClipAnimator.VarcoModelPrefix}{species}.glb";
                Assert.That(File.Exists(glbPath), $"[{species}] Resources GLB 미등록: {glbPath}");
            }

            // (2) def.id → modelPath 매핑 단일 소스 — 17종 고정(기존 13종 + bone_N geometric 리타깃 3종
            //     + [623차] griffin — 신형 리그 dog/cat 이중 직베이크) + MonsterDatabase 실존 + 컨트롤러 정체 일치.
            Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath.Count, Is.EqualTo(17),
                "클립 보유 def 매핑은 17종 고정(기존 13종 + bone_N 리타깃 manticore/swamp_croc/rabbit + [623차] griffin 추가 — 신형 리그 dog/cat 이중).");
            foreach (var kvp in MonsterClipAnimator.DefIdToSpawnModelPath)
            {
                Assert.That(MonsterDatabase.Get(kvp.Key), Is.Not.Null, $"[{kvp.Key}] MonsterDatabase 미등록 def.id.");
                Assert.That(kvp.Value, Does.StartWith(MonsterClipAnimator.VarcoModelPrefix), $"[{kvp.Key}] VARCO_ 프리픽스 누락.");
                Assert.That(File.Exists($"Assets/Resources/Models/UserProvided/{kvp.Value}.glb"),
                    $"[{kvp.Key}] 매핑된 GLB 미등록: {kvp.Value}");

                Assert.That(MonsterClipAnimator.TryGetControllerHint(kvp.Key, out var hint), Is.True,
                    $"[{kvp.Key}] Hint 도출 실패.");
                Assert.That(LoadCtrl(hint), Is.Not.Null, $"[{kvp.Key}] Hint 컨트롤러 {hint}_AC 부재.");
            }

            // (3) [623차 갱신 — 의도 보존] 기존 계약 "클립 미보유 종은 매핑 제외(구형 경로·절차 애니 보호)"는
            //     미등록 종에 그대로 유지된다. griffin은 623차 신형 리그 전환(29본 dog+cat 이중 직베이크)으로
            //     클립을 보유하게 되어 본 표에 등록됨 — 미보유 계약의 정상적 해소(스냅샷 갱신 선례).
            Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath.ContainsKey("griffin"), Is.True,
                "griffin은 623차 신형 리그 전환으로 클립 보유.");
            // [bone_N 리타깃 3종] manticore/swamp_croc/rabbit은 6.13 확장으로 매핑 등록됨 —
            // 본 등록 전환 검증(기존 "미보유" 계약의 해소) + 상세 바인딩 검증은 BoneN_RetargetClips_* 테스트.
            Assert.That(MonsterClipAnimator.TryGetControllerHint("rabbit", out _), Is.True,
                "rabbit은 bone_N 리타깃으로 클립 보유 — Hint 도출 가능.");
            Assert.That(MonsterClipAnimator.TryGetControllerHint(null, out _), Is.False, "null def.id 방어.");
        }

        // ── [bone_N geometric 리타깃 3종] 매핑표 등록 + 리타깃 클립 바인딩 = 대상 GLB 스켈레톤 실측 ──

        // RETARGET_MAP.json 소비용 DTO — MonsterAnimImportBatch의 정의와 동일 스키마(테스트 어셈블리는
        // Assembly-CSharp-Editor를 참조하지 않아 로컬 재정의. 필드명 불변 계약 동일).
        [System.Serializable] class RetargetBindingDto
        {
            public string source;
            public System.Collections.Generic.List<string> targets;
        }
        [System.Serializable] class RetargetTargetDto
        {
            public string monster;
            public string source_fbx_prefix;
            public string walk_clip;
            public string run_clip;
            public int bone_count;
            public System.Collections.Generic.List<RetargetBindingDto> bindings;
        }
        [System.Serializable] class RetargetMapDto
        {
            public System.Collections.Generic.List<RetargetTargetDto> targets;
        }

        static System.Collections.Generic.HashSet<string> CollectTransformPaths(GameObject root)
        {
            var set = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < root.transform.childCount; i++)
            {
                var c = root.transform.GetChild(i);
                WalkPaths(c, c.name, set);
            }
            return set;
        }
        static void WalkPaths(Transform t, string path, System.Collections.Generic.HashSet<string> set)
        {
            set.Add(path);
            for (int i = 0; i < t.childCount; i++)
                WalkPaths(t.GetChild(i), path + "/" + t.GetChild(i).name, set);
        }

        [Test]
        public void BoneN_RetargetClips_BindingsResolve_OnTargetSkeleton_AndMapRegistered()
        {
            // (1) 매핑표 등록 — RETARGET_MAP.json에 3종 등록 + 바인딩 형식/중복 검증
            var mapPath = "Assets/VARCOMonsterAnims_Raw/RETARGET_MAP.json";
            Assert.That(File.Exists(mapPath), $"매핑표 부재: {mapPath}");
            var map = JsonUtility.FromJson<RetargetMapDto>(File.ReadAllText(mapPath));
            Assert.That(map != null && map.targets != null, "매핑표 파싱 실패.");
            foreach (var monster in BoneNRetargetMonsters)
            {
                var rt = map.targets.FirstOrDefault(t => t.monster == monster);
                Assert.That(rt, Is.Not.Null, $"[{monster}] 매핑표 미등록.");
                Assert.That(rt.bindings, Is.Not.Empty, $"[{monster}] 매핑 바인딩 비어 있음.");
                Assert.That(rt.bindings.All(b => !string.IsNullOrEmpty(b.source) && b.targets != null && b.targets.Count > 0),
                    $"[{monster}] 매핑 바인딩 형식 오류(source/targets 공백).");
                Assert.That(rt.bindings.SelectMany(b => b.targets).Distinct().Count(),
                    Is.EqualTo(rt.bindings.Sum(b => b.targets.Count)),
                    $"[{monster}] 동일 대상 본이 서로 다른 소스에 중복 매핑됨.");
            }

            // (2) 리타깃 클립 — 비어 있지 않은 커브 바인딩 경로가 100% 대상 GLB 스켈레톤 실측 경로에 존재
            foreach (var monster in BoneNRetargetMonsters)
            {
                var glb = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VARCOMonsterModels_Raw/{monster}.glb");
                Assert.That(glb, Is.Not.Null, $"[{monster}] 대상 GLB 로드 실패.");
                var modelPaths = CollectTransformPaths(glb);
                Assert.That(modelPaths.Contains("bone_0"), $"[{monster}] bone_N 루트 경로 미발견(GLB 임포트 구조 변경 의심).");

                // [628차 갱신] 바인딩 실측 대상 = 628 규약 산출 클립(현행 배선 — Run628 리타깃 산출물).
                // 구형 horse/deer 키(rt.walk_clip·rt.run_clip)는 RETARGET_MAP.json 원장값으로 참고용만 유지.
                foreach (var clipKey in new[] { "628_Walk", "628_Run" })
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                        $"Assets/Resources/Animation/MonsterClips/{monster}{clipKey}.asset");
                    Assert.That(clip, Is.Not.Null, $"[{monster}] 리타깃 클립 부재: MonsterClips/{monster}{clipKey}.asset");

                    var bindings = AnimationUtility.GetCurveBindings(clip);
                    Assert.That(bindings.Length, Is.GreaterThan(0), $"[{monster}/{clipKey}] 커브 바인딩 없음.");
                    var bad = bindings.Select(b => b.path).Where(p => p != "" && !modelPaths.Contains(p)).Distinct().ToList();
                    Assert.That(bad, Is.Empty,
                        $"[{monster}/{clipKey}] 대상 스켈레톤에 없는 바인딩 경로 {bad.Count}건: {string.Join(", ", bad.Take(5))}");
                    Assert.That(bindings.Any(b => b.path != ""), Is.True, $"[{monster}/{clipKey}] 본 경로 바인딩 전무(루트만 존재).");
                }

                // (3) 컨트롤러 — 4족 계약(Idle/Walk/Run, Attack 상태 없음, Speed/Attack 파라미터, Idle=리타깃 walk)
                var ac = LoadCtrl(monster);
                Assert.That(ac, Is.Not.Null, $"[{monster}] 컨트롤러 부재: {monster}_AC");
                var speed = ac.parameters.FirstOrDefault(p => p.name == "Speed");
                Assert.That(speed != null && speed.type == AnimatorControllerParameterType.Float, $"[{monster}] Speed(float) 부재.");
                var attackParam = ac.parameters.FirstOrDefault(p => p.name == "Attack");
                Assert.That(attackParam != null && attackParam.type == AnimatorControllerParameterType.Trigger, $"[{monster}] Attack(trigger) 부재.");
                var sm = ac.layers[0].stateMachine;
                var idle = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Run");
                Assert.That(idle != null && walk != null && run != null, $"[{monster}] Idle/Walk/Run 상태 부재.");
                Assert.That(sm.defaultState, Is.EqualTo(idle), $"[{monster}] 디폴트 상태는 Idle.");
                Assert.That(Mathf.Abs(idle.speed - 1f) < 0.0001f, $"[{monster}] Idle speed=1(정식 idle 재생) 계약([627차]).");
                Assert.That(sm.states.Select(s => s.state).Any(s => s.name == "Attack"), Is.False,
                    $"[{monster}] 4족 bone_N은 Attack 상태를 두지 않는다(1단계 스펙).");
                // [628차 갱신] Walk/Idle 모션 핀 = 628 규약 산출 클립(컨트롤러 Run628 재배선 동기).
                var walkAsset = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                    $"Assets/Resources/Animation/MonsterClips/{monster}628_Walk.asset");
                var idleAsset = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                    $"Assets/Resources/Animation/MonsterClips/{IdleClipKeyOf(monster)}.asset");
                Assert.That(idleAsset, Is.Not.Null, $"[{monster}] 정식 idle 클립 부재: {IdleClipKeyOf(monster)}");
                Assert.That(idle.motion, Is.EqualTo(idleAsset), $"[{monster}] Idle 모션=정식 idle 클립([627차] 포즈홀더 계약 폐지 — [628차] 628 산출물).");
                Assert.That(walk.motion, Is.EqualTo(walkAsset), $"[{monster}] Walk 모션=628 리타깃 walk 클립.");
            }

            // (4) 스폰 연결 — MonsterSpawner 스위치 실측 def.id 3종 등록 + Hint 도출
            var expected = new (string defId, string model)[]
            {
                ("manticore", "VARCO_Baby_Manticore"),
                ("swamp_croc", "VARCO_Swamp_Alligator"),
                ("rabbit", "VARCO_Fantasy_Rabbit"),
            };
            foreach (var (defId, model) in expected)
            {
                Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath.TryGetValue(defId, out var path), Is.True,
                    $"[{defId}] 스폰 매핑 미등록.");
                Assert.That(path, Is.EqualTo(model), $"[{defId}] 스폰 모델 경로 불일치.");
                Assert.That(MonsterClipAnimator.TryGetControllerHint(defId, out var hint), Is.True, $"[{defId}] Hint 도출 실패.");
                Assert.That(hint, Is.EqualTo(model.Substring(MonsterClipAnimator.VarcoModelPrefix.Length)), $"[{defId}] Hint 값 불일치.");
            }
        }

        [Test]
        public void SpawnStyleName_HintPrioritized_AttachesSpeciesController()
        {
            // 스폰 개명 상태("Monster_{id}_{NNNNN}")에서도 Hint 우선 조회로 정체 컨트롤러 부착(6.13 스폰 연결).
            var go = Spawn("Monster_deer_54321");
            var clipAnim = go.AddComponent<MonsterClipAnimator>();
            var animator = go.GetComponent<Animator>();

            Assert.That(clipAnim.TryAttachController("Baby_Fawn"), Is.True, "Hint 우선 조회 — Baby_Fawn_AC 부착.");
            Assert.That(animator.runtimeAnimatorController, Is.EqualTo(LoadCtrl("Baby_Fawn")), "Hint 정체 컨트롤러 할당.");
            Assert.That(animator.parameters.Any(p => p.name == "Speed" && p.type == AnimatorControllerParameterType.Float),
                "부착 컨트롤러 Speed(float) 게이트 통과.");

            // 무효 Hint → 이름 경로 폴백(스폰명 매칭 실패) — 원복 계약 유지.
            var go2 = Spawn("Monster_deer_99999");
            var clipAnim2 = go2.AddComponent<MonsterClipAnimator>();
            Assert.That(clipAnim2.TryAttachController("NoSuchMonster_XY"), Is.False, "무효 Hint는 이름 경로 폴백 후 실패.");
            Assert.That(go2.GetComponent<Animator>().runtimeAnimatorController, Is.Null, "실패 시 컨트롤러 원복.");

            // TryAttachTo 오버로드 동일 계약 — Hint 파라미터 전달.
            var go3 = Spawn("Monster_wolf_11111");
            Assert.That(MonsterClipAnimator.TryAttachTo(go3, "Baby_Wolf"), Is.True, "TryAttachTo Hint 오버로드 부착.");
            Assert.That(go3.GetComponent<Animator>().runtimeAnimatorController, Is.EqualTo(LoadCtrl("Baby_Wolf")));
        }

        [Test]
        public void ModelAnimatorAssigner_ApplyControllerHint_RebuildsAsClipPath()
        {
            // 스폰 형상 재현: AddComponent(Awake → 스폰명 매칭 실패 → 절차 부착) → Hint 수령 → 클립 경로 재정렬.
            // EditMode 규약(CombatantStatusEffect257Tests 등 63-B 선례): AddComponent-Awake 미호출이므로
            // Awake 본문(SetupAnimationSystem)을 명시 호출해 "Awake 시점" 계약을 동일하게 재현한다.
            var go = Spawn("Monster_banshee_77777");
            var assigner = go.AddComponent<ModelAnimatorAssigner>();
            assigner.SetupAnimationSystem();
            Assert.That(go.GetComponent<MonsterClipAnimator>(), Is.Null, "Awake 시점엔 스폰명 매칭 실패로 클립 미부착.");
            Assert.That(assigner.QuadrupedController != null || assigner.ProceduralController != null,
                "Awake 시점 절차 경로 부착(기존 계약 — Hint 없는 Awake 동작 무변경).");

            assigner.ApplyControllerHint("Spectral_Banshee");

            Assert.That(go.GetComponent<MonsterClipAnimator>(), Is.Not.Null, "Hint 재정렬 후 클립 경로 부착.");
            Assert.That(go.GetComponent<Animator>().runtimeAnimatorController, Is.EqualTo(LoadCtrl("Spectral_Banshee")),
                "Hint 정체 컨트롤러 할당.");
            // Unity fake-null 안전 비교 — RemoveAllAnimationComponents는 DestroyImmediate 후 필드를 null로
            // 초기화하지 않으므로(Is.Null 참조 비교 함정), Unity == null 오버로드로 정리 계약을 검증한다.
            Assert.That(assigner.QuadrupedController == null, Is.True, "절차 4족 컴포넌트 정리 — 클립 경로 단독.");
            Assert.That(assigner.ProceduralController == null, Is.True, "절차 2족 컴포넌트 정리 — 클립 경로 단독.");

            // 빈 Hint — 절차 경로 보존(재정렬 no-op).
            var go2 = Spawn("Monster_wolf_22222");
            var assigner2 = go2.AddComponent<ModelAnimatorAssigner>();
            assigner2.SetupAnimationSystem();   // EditMode 규약 — Awake 미호출, Awake 본문 명시 호출
            Assert.That(go2.GetComponent<MonsterClipAnimator>(), Is.Null, "빈 Hint — 클립 미부착 유지.");
            assigner2.ApplyControllerHint(null);
            Assert.That(go2.GetComponent<MonsterClipAnimator>(), Is.Null, "빈 Hint Apply는 재정렬 no-op.");
            Assert.That(assigner2.QuadrupedController != null || assigner2.ProceduralController != null,
                "빈 Hint — 절차 경로 보존.");
        }

        // ── [Phase E 풍성화 — 614 위임서 §2/§3/§4/§5] 사망·피격·포효·스폰기상 컨트롤러 확장 + 배선 계약 ──

        // §2/§3 매핑 — MonsterAnimImportBatch.PhaseESpecs와 동기(테스트 어셈블리는 Editor 어셈블리 미참조로 로컬 재기술).
        // 컨트롤러명 → 클립 자산 접두(FBX 접두와 동일 — §2 {M} 계약).
        static readonly (string monster, string fbxPrefix)[] PhaseEHumanoids =
        {
            ("Armored_Minotaur", "ArmoredMinotaur627"),   // [627차] 규약 수리 클립(GLB 내장 추출) — 전 인간형 전환
            ("Shadow_Assassin", "Shadow_Assassin627"),
            ("Spectral_Banshee", "Spectral_Banshee627"),
            ("Wooden_Forest_Spirit", "Wooden_Forest_Spirit627"),
            ("Mossy_Stone_Golem", "Mossy_Stone_Golem627"),
            ("Wild_Troll", "Wild_Troll627"),
            ("Swamp_Ogre", "Swamp_Ogre627"),
        };

        static AnimationClip LoadPhaseEClip(string assetName) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/Resources/Animation/MonsterClips/{assetName}.asset");

        static void AssertPhaseETriggerParams(AnimatorController ac, string monster, params string[] triggers)
        {
            foreach (var p in triggers)
                Assert.That(ac.parameters.Any(x => x.name == p && x.type == AnimatorControllerParameterType.Trigger),
                    $"[{monster}] {p}(trigger) 파라미터 부재(Phase E §3)");
        }

        static void AssertNoTriggerParam(AnimatorController ac, string monster, string p)
        {
            Assert.That(ac.parameters.Any(x => x.name == p), Is.False,
                $"[{monster}] {p} 파라미터가 있어선 안 된다(클립 미보유 — Trigger no-op 계약 유지)");
        }

        static AnimatorState AssertPhaseEState(AnimatorStateMachine sm, string name, string clipAsset, string monster)
        {
            var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
            Assert.That(st, Is.Not.Null, $"[{monster}] {name} 상태 부재(Phase E §3)");
            var clip = LoadPhaseEClip(clipAsset);
            Assert.That(clip, Is.Not.Null, $"[{monster}] 클립 자산 부재: MonsterClips/{clipAsset}.asset");
            Assert.That(st.motion, Is.EqualTo(clip), $"[{monster}] {name} 모션=MonsterClips/{clipAsset}.asset 연결");
            return st;
        }

        static void AssertTriggerTransition(AnimatorState from, string toState, string param, string monster)
        {
            var t = from.transitions.FirstOrDefault(x => x.destinationState != null && x.destinationState.name == toState
                && !x.hasExitTime && x.conditions.Any(c => c.mode == AnimatorConditionMode.If && c.parameter == param));
            Assert.That(t, Is.Not.Null, $"[{monster}] {from.name}→{toState}({param} 트리거, 즉시) 전이 부재");
        }

        static void AssertExitToIdle(AnimatorState from, string monster, string label)
        {
            var t = from.transitions.FirstOrDefault(x => x.destinationState != null && x.destinationState.name == "Idle"
                && x.hasExitTime && x.conditions.Length == 0);
            Assert.That(t, Is.Not.Null, $"[{monster}] {label}→Idle(exit time) 복귀 전이 부재");
        }

        static void AssertLoop(AnimatorState state, string clipAsset, bool expected, string monster)
        {
            var clip = LoadPhaseEClip(clipAsset);
            Assert.That(clip, Is.Not.Null, $"[{monster}] 클립 자산 부재: {clipAsset}");
            Assert.That(state.motion, Is.EqualTo(clip), $"[{monster}] {state.name} 모션={clipAsset}");
            Assert.That(clip.isLooping, Is.EqualTo(expected), $"[{monster}] {clipAsset} loop={expected} 계약(§2 — Idle만 루프)");
        }

        [Test]
        public void PhaseE_Humanoid7_Controllers_DeathHitRoarSpawnRise_Wired()
        {
            foreach (var (monster, prefix) in PhaseEHumanoids)
            {
                var ac = LoadCtrl(monster);
                Assert.That(ac, Is.Not.Null, $"[{monster}] 컨트롤러 로드 실패");
                var sm = ac.layers[0].stateMachine;
                var idle = sm.states.Select(s => s.state).First(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).First(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).First(s => s.name == "Run");

                // §3 파라미터 — Death/Hit/Roar 트리거 추가
                AssertPhaseETriggerParams(ac, monster, "Death", "Hit", "Roar");

                // §2/§3 상태 + 모션 + 루프 계약(Idle만 루프, 나머지 1회성)
                var death = AssertPhaseEState(sm, "Death", $"{prefix}_Death", monster);
                var hit = AssertPhaseEState(sm, "Hit", $"{prefix}_Hit", monster);
                var roar = AssertPhaseEState(sm, "Roar", $"{prefix}_Roar", monster);
                var rise = AssertPhaseEState(sm, "SpawnRise", $"{prefix}_SpawnRise", monster);
                AssertLoop(idle, $"{prefix}_Idle", true, monster);
                AssertLoop(death, $"{prefix}_Death", false, monster);
                AssertLoop(hit, $"{prefix}_Hit", false, monster);
                AssertLoop(roar, $"{prefix}_Roar", false, monster);
                AssertLoop(rise, $"{prefix}_SpawnRise", false, monster);

                // Death — 최종 상태(출구 전이 없음)
                Assert.That(death.transitions, Is.Empty, $"[{monster}] Death는 최종 상태 — 출구 전이 금지(§3)");

                // Hit/Roar/Death — Idle/Walk/Run 어디서든 트리거 수신
                foreach (var src in new[] { idle, walk, run })
                {
                    AssertTriggerTransition(src, "Death", "Death", monster);
                    AssertTriggerTransition(src, "Hit", "Hit", monster);
                    AssertTriggerTransition(src, "Roar", "Roar", monster);
                }

                // Hit/Roar/SpawnRise 종료 → Idle 복귀(exit time)
                AssertExitToIdle(hit, monster, "Hit");
                AssertExitToIdle(roar, monster, "Roar");
                AssertExitToIdle(rise, monster, "SpawnRise");

                // SpawnRise — default state(스폰 즉시 1회 재생, 코드 0 계약) + 즉시 탈출 경로
                Assert.That(sm.defaultState, Is.EqualTo(rise), $"[{monster}] 디폴트 상태=SpawnRise(§3)");
                Assert.That(rise.transitions.Any(t => t.destinationState?.name == "Run" && !t.hasExitTime
                        && t.conditions.Any(c => c.mode == AnimatorConditionMode.Greater && c.parameter == "Speed"
                            && Mathf.Abs(c.threshold - 0.5f) < 0.0001f)),
                    $"[{monster}] SpawnRise→Run(Speed>0.5 즉시 탈출) 부재");
                Assert.That(rise.transitions.Any(t => t.destinationState?.name == "Walk" && !t.hasExitTime
                        && t.conditions.Any(c => c.mode == AnimatorConditionMode.Greater && c.parameter == "Speed"
                            && Mathf.Abs(c.threshold - 0.05f) < 0.0001f)),
                    $"[{monster}] SpawnRise→Walk(Speed>0.05 즉시 탈출) 부재");
                Assert.That(rise.transitions.Any(t => t.destinationState?.name == "Attack" && !t.hasExitTime
                        && t.conditions.Any(c => c.mode == AnimatorConditionMode.If && c.parameter == "Attack")),
                    $"[{monster}] SpawnRise→Attack(트리거 즉시 탈출) 부재");
            }
        }

        [Test]
        public void PhaseE_QuadrupedAndIdentity_Controllers_Wired()
        {
            // ── Baby_Boar — [627차 규약 수리 클립] Death/Hit/Roar + Idle. SpawnRise 클립 미보유 → 확장 없음(디폴트 Idle 유지).
            {
                const string m = "Baby_Boar", p = "Baby_Boar627";
                var ac = LoadCtrl(m);
                Assert.That(ac, Is.Not.Null, $"[{m}] 컨트롤러 로드 실패");
                var sm = ac.layers[0].stateMachine;
                AssertPhaseETriggerParams(ac, m, "Death", "Hit", "Roar");
                var death = AssertPhaseEState(sm, "Death", $"{p}_Death", m);
                var hit = AssertPhaseEState(sm, "Hit", $"{p}_Hit", m);
                var roar = AssertPhaseEState(sm, "Roar", $"{p}_Roar", m);
                var idle = sm.states.Select(s => s.state).First(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).First(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).First(s => s.name == "Run");
                AssertLoop(idle, $"{p}_Idle", true, m);
                AssertLoop(death, $"{p}_Death", false, m);
                AssertLoop(hit, $"{p}_Hit", false, m);
                AssertLoop(roar, $"{p}_Roar", false, m);
                Assert.That(sm.defaultState, Is.EqualTo(idle), $"[{m}] 디폴트=Idle 유지(SpawnRise 클립 미보유)");
                Assert.That(sm.states.Select(s => s.state).Any(s => s.name == "SpawnRise"), Is.False,
                    $"[{m}] SpawnRise 클립 미보유 — 상태 미생성 계약");
                Assert.That(death.transitions, Is.Empty, $"[{m}] Death는 최종 상태");
                foreach (var src in new[] { idle, walk, run })
                {
                    AssertTriggerTransition(src, "Death", "Death", m);
                    AssertTriggerTransition(src, "Hit", "Hit", m);
                    AssertTriggerTransition(src, "Roar", "Roar", m);
                }
                AssertExitToIdle(hit, m, "Hit");
                AssertExitToIdle(roar, m, "Roar");
            }

            // ── Baby_Fawn — [627차] deer 규약 수리 클릭 자체 + Death=Baby_Boar627_Death(39본 템플릿 공유 유지·규약 정합). Roar/SpawnRise 없음.
            {
                const string m = "Baby_Fawn";
                var ac = LoadCtrl(m);
                Assert.That(ac, Is.Not.Null, $"[{m}] 컨트롤러 로드 실패");
                var sm = ac.layers[0].stateMachine;
                AssertPhaseETriggerParams(ac, m, "Death", "Hit");
                AssertNoTriggerParam(ac, m, "Roar");
                var death = AssertPhaseEState(sm, "Death", "Baby_Boar627_Death", m);
                var hit = AssertPhaseEState(sm, "Hit", "Baby_Fawn627_Hit", m);
                var idle = sm.states.Select(s => s.state).First(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).First(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).First(s => s.name == "Run");
                AssertLoop(idle, "Baby_Fawn627_Idle", true, m);
                AssertLoop(death, "Baby_Boar627_Death", false, m);
                AssertLoop(hit, "Baby_Fawn627_Hit", false, m);
                Assert.That(sm.defaultState, Is.EqualTo(idle), $"[{m}] 디폴트=Idle 유지");
                Assert.That(death.transitions, Is.Empty, $"[{m}] Death는 최종 상태");
                foreach (var src in new[] { idle, walk, run })
                {
                    AssertTriggerTransition(src, "Death", "Death", m);
                    AssertTriggerTransition(src, "Hit", "Hit", m);
                }
                AssertExitToIdle(hit, m, "Hit");
            }

            // ── Fiery_Baby_Salamander — [627차 규약 수리 클립]: Death/Hit + Idle. Roar/SpawnRise 없음(파라미터도 없음 — no-op 계약).
            {
                const string m = "Fiery_Baby_Salamander", p = "Fiery_Baby_Salamander627";
                var ac = LoadCtrl(m);
                Assert.That(ac, Is.Not.Null, $"[{m}] 컨트롤러 로드 실패");
                var sm = ac.layers[0].stateMachine;
                AssertPhaseETriggerParams(ac, m, "Death", "Hit");
                AssertNoTriggerParam(ac, m, "Roar");
                var death = AssertPhaseEState(sm, "Death", $"{p}_Death", m);
                var hit = AssertPhaseEState(sm, "Hit", $"{p}_Hit", m);
                var idle = sm.states.Select(s => s.state).First(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).First(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).First(s => s.name == "Run");
                AssertLoop(idle, $"{p}_Idle", true, m);
                AssertLoop(death, $"{p}_Death", false, m);
                AssertLoop(hit, $"{p}_Hit", false, m);
                Assert.That(sm.defaultState, Is.EqualTo(idle), $"[{m}] 디폴트=Idle 유지");
                Assert.That(death.transitions, Is.Empty, $"[{m}] Death는 최종 상태");
                foreach (var src in new[] { idle, walk, run })
                {
                    AssertTriggerTransition(src, "Death", "Death", m);
                    AssertTriggerTransition(src, "Hit", "Hit", m);
                }
                AssertExitToIdle(hit, m, "Hit");
            }

            // ── §3 identity 공유 3종(무료) — Salamander 클립 직결(29/29): Death/Hit + Idle 교체
            foreach (var m in new[] { "Baby_Wolf", "Electric_Spine_Hedgehog", "Molten_Fire_Lizard" })
            {
                var ac = LoadCtrl(m);
                Assert.That(ac, Is.Not.Null, $"[{m}] 컨트롤러 로드 실패");
                var sm = ac.layers[0].stateMachine;
                AssertPhaseETriggerParams(ac, m, "Death", "Hit");
                AssertNoTriggerParam(ac, m, "Roar");
                var death = AssertPhaseEState(sm, "Death", "Fiery_Baby_Salamander627_Death", m);
                var hit = AssertPhaseEState(sm, "Hit", "Fiery_Baby_Salamander627_Hit", m);
                var idle = sm.states.Select(s => s.state).First(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).First(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).First(s => s.name == "Run");
                // [629차] Idle=자기소유 629 클립(root-Y 보정본 — Run629 재배선 동기). Death/Hit은 627 차용 유지(비이동 상태).
                var idleClipName = m == "Baby_Wolf" ? "Baby_Wolf629_Idle"
                                 : m == "Electric_Spine_Hedgehog" ? "Electric_Spine_Hedgehog629_Idle"
                                 : "Molten_Fire_Lizard629_Idle";
                AssertLoop(idle, idleClipName, true, m);
                AssertLoop(death, "Fiery_Baby_Salamander627_Death", false, m);
                AssertLoop(hit, "Fiery_Baby_Salamander627_Hit", false, m);
                Assert.That(sm.defaultState, Is.EqualTo(idle), $"[{m}] 디폴트=Idle 유지");
                Assert.That(death.transitions, Is.Empty, $"[{m}] Death는 최종 상태");
                foreach (var src in new[] { idle, walk, run })
                {
                    AssertTriggerTransition(src, "Death", "Death", m);
                    AssertTriggerTransition(src, "Hit", "Hit", m);
                }
                AssertExitToIdle(hit, m, "Hit");
            }
        }

        [Test]
        public void PhaseE_BoneN_RetargetedNewClips_Wired_WhenApplied()
        {
            // §0 — bone_N 종 신규 클립 리타깃 소프트 재적용. 검증은 리타깃 자산 존재 분에 한해 적용(제외 종은 기존 계약 유지).
            // [628차 갱신] Baby_Manticore 산출물 = 628 규약 클립(boar 소스 리타깃 — Run628) 기준 핀.
            // Death/Hit/Roar 상태 연결 + Idle 모션=628_Idle(Run628 재배선 동기). 디폴트는 기존 계약 유지.
            var mapPath = "Assets/VARCOMonsterAnims_Raw/RETARGET_MAP.json";
            Assert.That(File.Exists(mapPath), $"매핑표 부재: {mapPath}");

            var manticoreDeath = LoadPhaseEClip("Baby_Manticore628_Death");
            if (manticoreDeath != null) // 리타깃 적용분 — 상태·트리거·전이 연결 검증
            {
                var ac = LoadCtrl("Baby_Manticore");
                Assert.That(ac, Is.Not.Null, "[Baby_Manticore] 컨트롤러 로드 실패");
                var sm = ac.layers[0].stateMachine;
                AssertPhaseETriggerParams(ac, "Baby_Manticore", "Death", "Hit", "Roar");
                var death = AssertPhaseEState(sm, "Death", "Baby_Manticore628_Death", "Baby_Manticore");
                var hit = AssertPhaseEState(sm, "Hit", "Baby_Manticore628_Hit", "Baby_Manticore");
                var roar = AssertPhaseEState(sm, "Roar", "Baby_Manticore628_Roar", "Baby_Manticore");
                AssertLoop(death, "Baby_Manticore628_Death", false, "Baby_Manticore");
                AssertLoop(hit, "Baby_Manticore628_Hit", false, "Baby_Manticore");
                AssertLoop(roar, "Baby_Manticore628_Roar", false, "Baby_Manticore");
                var idle = sm.states.Select(s => s.state).First(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).First(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).First(s => s.name == "Run");
                Assert.That(sm.defaultState, Is.EqualTo(idle), "[Baby_Manticore] 디폴트=Idle 유지(bone_N 기존 계약)");
                Assert.That(idle.motion, Is.EqualTo(
                        AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Resources/Animation/MonsterClips/Baby_Manticore628_Idle.asset")),
                    "[Baby_Manticore] Idle 모션=정식 idle 클립([627차] 포즈홀더 계약 폐지 — [628차] 628 산출물, Death/Hit/Roar 전이 계약 유지)");
                Assert.That(death.transitions, Is.Empty, "[Baby_Manticore] Death는 최종 상태");
                foreach (var src in new[] { idle, walk, run })
                {
                    AssertTriggerTransition(src, "Death", "Death", "Baby_Manticore");
                    AssertTriggerTransition(src, "Hit", "Hit", "Baby_Manticore");
                    AssertTriggerTransition(src, "Roar", "Roar", "Baby_Manticore");
                }
                AssertExitToIdle(hit, "Baby_Manticore", "Hit");
                AssertExitToIdle(roar, "Baby_Manticore", "Roar");
            }

            // [628차 갱신] Swamp_Alligator Hit=Swamp_Alligator628_Hit(GLB 추출) · Fantasy_Rabbit Hit=Fantasy_Rabbit628_Hit(deer 소스 리타깃 — Run628 재배선 동기).
            // Idle/디폴트 기존 계약 유지.
            foreach (var m in new[] { "Swamp_Alligator", "Fantasy_Rabbit" })
            {
                var hitClip = LoadPhaseEClip($"{m}628_Hit");
                if (hitClip == null) continue; // 리타깃 제외 종 — 기존 walk/run 유지(§0 보고 대상)
                var ac = LoadCtrl(m);
                Assert.That(ac, Is.Not.Null, $"[{m}] 컨트롤러 로드 실패");
                var sm = ac.layers[0].stateMachine;
                AssertPhaseETriggerParams(ac, m, "Hit");
                AssertNoTriggerParam(ac, m, "Roar"); // 4족 세트에는 포효 클립 없음
                var hit = AssertPhaseEState(sm, "Hit", $"{m}628_Hit", m);
                AssertLoop(hit, $"{m}628_Hit", false, m);
                var idle = sm.states.Select(s => s.state).First(s => s.name == "Idle");
                var walk = sm.states.Select(s => s.state).First(s => s.name == "Walk");
                var run = sm.states.Select(s => s.state).First(s => s.name == "Run");
                foreach (var src in new[] { idle, walk, run })
                    AssertTriggerTransition(src, "Hit", "Hit", m);
                AssertExitToIdle(hit, m, "Hit");
            }
        }

        [Test]
        public void PhaseE_TriggerHitRoar_Constants_GuardAndRecording()
        {
            // §5 — HitParam/RoarParam 상수 계약(기존 Speed/Attack/Death와 동일 스타일)
            Assert.That(MonsterClipAnimator.HitParam, Is.EqualTo("Hit"));
            Assert.That(MonsterClipAnimator.RoarParam, Is.EqualTo("Roar"));

            // 컨트롤러 부재 — no-op(무해, 기록 없음)
            var go = Spawn("Monster_stone_golem_00001");
            var comp = go.AddComponent<MonsterClipAnimator>();
            Assert.That(comp.TryAttachController(), Is.False, "스폰형 이름 매칭 실패.");
            Assert.DoesNotThrow(() => comp.TriggerHit(), "컨트롤러 부재 상태 피격 요청 무해.");
            Assert.DoesNotThrow(() => comp.TriggerRoar(), "컨트롤러 부재 상태 포효 요청 무해.");
            Assert.That(comp.LastTriggerRequested, Is.Null, "SetTrigger 경로 미실행.");

            // 컨트롤러 존재 + 파라미터 존재(Phase E 확장분) — 기록 + SetTrigger 경로
            var go2 = Spawn("Mossy_Stone_Golem");
            var comp2 = go2.AddComponent<MonsterClipAnimator>();
            Assert.That(comp2.TryAttachController(), Is.True);
            comp2.TriggerHit();
            Assert.That(comp2.LastTriggerRequested, Is.EqualTo("Hit"), "TriggerHit SetTrigger 경로 실행(§4).");
            comp2.TriggerRoar();
            Assert.That(comp2.LastTriggerRequested, Is.EqualTo("Roar"), "TriggerRoar SetTrigger 경로 실행(§4).");

            // 파라미터 부재 컨트롤러 — Roar no-op(Salamander는 Roar 클립 미보유 → 파라미터 없음 → no-op 계약)
            var go3 = Spawn("Fiery_Baby_Salamander");
            var comp3 = go3.AddComponent<MonsterClipAnimator>();
            Assert.That(comp3.TryAttachController(), Is.True);
            comp3.TriggerRoar();
            Assert.That(comp3.LastTriggerRequested, Is.Null, "Roar 파라미터 부재 컨트롤러 — no-op(기록 없음).");
        }

        [Test]
        public void PhaseE_DamageHook_HitAnimSpamGate_1point5s()
        {
            // §5 — 피격 스팸 방지: 1.5s 내 2회 데미지 → TriggerHit SetTrigger 1회만(public 계약 관찰).
            var go = Spawn("Mossy_Stone_Golem");
            var comp = go.AddComponent<MonsterClipAnimator>();
            Assert.That(comp.TryAttachController(), Is.True, "컨트롤러 부착(Hit 파라미터 보유).");
            var ai = go.AddComponent<AnimalAI>();
            // EditMode 규약 — Start 미호출로 _currentHP=0. 히트 훅 관찰을 위해 HP만 확보(리플렉션 — 기존 선례 계열).
            typeof(AnimalAI).GetField("_currentHP", BindingFlags.NonPublic | BindingFlags.Instance)
                ?.SetValue(ai, 10f);

            Assert.That(ai.CanTriggerHitAnim, Is.True, "초기 게이트 열림(마지막 발화 없음).");
            ai.TakeDamage(1f, Vector3.zero);
            Assert.That(comp.LastTriggerRequested, Is.EqualTo("Hit"), "첫 데미지 → TriggerHit SetTrigger 경로(§4).");
            Assert.That(ai.CanTriggerHitAnim, Is.False, "발화 직후 1.5s 게이트 닫힘(인스턴스 간격 계약 — 정적 금지).");

            ai.TakeDamage(1f, Vector3.zero); // 게이트 닫힘 → 발화 억제
            Assert.That(ai.CanTriggerHitAnim, Is.False,
                "1.5s 내 재피격 — 게이트 유지(2회차 SetTrigger 미발생).");
            Assert.That(comp.LastTriggerRequested, Is.EqualTo("Hit"),
                "마지막 발화는 여전히 1회차(억제된 히트는 기록 갱신 없음).");
        }

        [Test]
        public void PhaseE_AggroAlert_TriggersRoarOnEntry()
        {
            // §4 — MonsterAggroSystem Alert 진입(공격받은 개체 + 주변 합세 개체) → TriggerRoar 1회.
            var attacker = Spawn("AttackerDummy");
            var go1 = Spawn("Mossy_Stone_Golem");
            var comp1 = go1.AddComponent<MonsterClipAnimator>();
            Assert.That(comp1.TryAttachController(), Is.True);
            var ai1 = go1.AddComponent<AnimalAI>();

            var go2 = Spawn("Mossy_Stone_Golem"); // 같은 종(기본 _monsterId=rabbit 동일) — 합세 대상
            var comp2 = go2.AddComponent<MonsterClipAnimator>();
            Assert.That(comp2.TryAttachController(), Is.True);
            var ai2 = go2.AddComponent<AnimalAI>();

            var sys = MonsterAggroSystem.Instance;
            sys.RegisterMonster(ai1);
            sys.RegisterMonster(ai2);

            Assert.DoesNotThrow(() => sys.NotifyAttack(go1, attacker),
                "NotifyAttack 전체 경로(포효 훅 포함) 무해 실행.");

            Assert.That(comp1.LastTriggerRequested, Is.EqualTo("Roar"),
                "공격받은 개체 Alert 진입 → TriggerRoar SetTrigger 경로(§4).");
            Assert.That(comp2.LastTriggerRequested, Is.EqualTo("Roar"),
                "주변 합세 개체 Alert 진입 → TriggerRoar SetTrigger 경로(§4).");
        }

        [Test]
        public void PhaseE615_DeerSourceDeathBorrow_SourcePinned()
        {
            // [615차] 소스계약 — deer 소스(BabyFawn)에 사망 키 부재 → horse 소스(BabyBoar)의 horse_death_front 차용.
            // 스코프 오판 회피(176차 선례): 파일 전체 소스에서 두 키 동시 존재만 어서션(분기 위치·형식 비검증).
            string src = System.IO.File.ReadAllText("Assets/Editor/MonsterAnimImportBatch.cs");
            Assert.That(src.Contains("horse_death_front"), Is.True,
                "[615차] deer 분기 사망 차용 — horse_death_front 소스 부재(차용 계약 붕괴).");
            Assert.That(src.Contains("deer_startled_left"), Is.True,
                "[615차] deer 소스 계약 — deer_startled_left 소스 부재(기존 deer 세트 붕괴 의심).");
        }

        [Test]
        public void PhaseE615_StrikeFx_PlayOnlyGuard_SourcePinned()
        {
            // [615차] 소스계약 — 러지 타격 FX의 EditMode 안전 가드(도달성 핀: 가드 문자열까지 포함).
            string src = System.IO.File.ReadAllText("Assets/Scripts/Systems/Animation/Procedural/SpecialCreatureAnimator.cs");
            Assert.That(src.Contains("if (Application.isPlaying) SpawnStrikeFx()"), Is.True,
                "[615차] StrikeFx Play 전용 가드 소스 부재 — EditMode 시임 오염(126차 함정) 재발 의심.");
        }

        [Test]
        public void GriffinCroc623_ControllerAndClipsWired()
        {
            // [623차→628차 갱신] griffin/swamp_croc 계약 — 컨트롤러 2종 + 배선 클립 존재(Run628 재배선 반영) + Resources GLB.
            foreach (var monster in new[] { "Brown_Griffin", "Swamp_Alligator" })
            {
                var ac = LoadCtrl(monster);
                Assert.That(ac, Is.Not.Null, $"[{monster}] 컨트롤러 로드 실패: Animation/Controllers/{monster}_AC");
                var speed = ac.parameters.FirstOrDefault(p => p.name == "Speed");
                Assert.That(speed != null && speed.type == AnimatorControllerParameterType.Float,
                    $"[{monster}] Speed(float) 파라미터 부재(클립 경로 게이트).");
            }

            // [628차 갱신] 배선 기준 클립 존재 — griffin은 Run만 628 교체(Run628 1슬롯 재배선, 나머지 623 직베이크 유지),
            // swamp_croc은 전 슬롯 628 교체(Run628 5슬롯 재배선 — GLB 추출 클립).
            foreach (var monster in new[] { "Brown_Griffin", "Swamp_Alligator" })
            {
                var clipNames = monster == "Brown_Griffin"
                    ? new[] { "Brown_Griffin_cat_idle_1", "Brown_Griffin_dog_walk", "Brown_Griffin_dog_death_front",
                              "Brown_Griffin_dog_hit_front", "Brown_Griffin628_Run" }
                    : new[] { "Swamp_Alligator628_Idle", "Swamp_Alligator628_Walk", "Swamp_Alligator628_Run",
                              "Swamp_Alligator628_Hit", "Swamp_Alligator628_Death" };
                foreach (var clipName in clipNames)
                {
                    var path = $"Assets/Resources/Animation/MonsterClips/{clipName}.asset";
                    Assert.That(File.Exists(path), $"[623/628차] 배선 클립 부재: {path}");
                }
            }

            Assert.That(File.Exists("Assets/Resources/Models/UserProvided/VARCO_Brown_Griffin.glb"),
                "[623차] Resources GLB 미등록: VARCO_Brown_Griffin.glb");
        }
    }
}
