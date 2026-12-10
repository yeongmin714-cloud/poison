using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using ProjectName.Core;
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
        static readonly string[] BoneNRetargetMonsters = { "Baby_Manticore", "Swamp_Alligator", "Fantasy_Rabbit" };

        readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
                if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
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
                Assert.That(sm.defaultState, Is.EqualTo(idle), $"[{monster}] 디폴트 상태는 Idle이어야 한다");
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

            // TriggerDeath — 1단계 컨트롤러에 Death 파라미터 없음 → 가드 no-op(기록 변화 없음)
            clipAnim.TriggerDeath();
            Assert.That(clipAnim.LastTriggerRequested, Is.EqualTo("Attack"),
                "Death 파라미터 부재 → SetTrigger 가드 no-op(경고 스팸 방지 계약).");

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

            // (2) def.id → modelPath 매핑 단일 소스 — 16종 고정(기존 13종 + bone_N geometric 리타깃 3종)
            //     + MonsterDatabase 실존 + 컨트롤러 정체 일치.
            Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath.Count, Is.EqualTo(16),
                "클립 보유 def 매핑은 16종 고정(기존 13종 + bone_N 리타깃 manticore/swamp_croc/rabbit).");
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

            // (3) 클립 미보유 종은 매핑 제외 — 구형 경로·절차 애니 보호 계약.
            Assert.That(MonsterClipAnimator.DefIdToSpawnModelPath.ContainsKey("griffin"), Is.False,
                "griffin은 클립 미보유 — 구형 경로 유지.");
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
                var rt = map.targets.First(t => t.monster == monster);
                var glb = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VARCOMonsterModels_Raw/{monster}.glb");
                Assert.That(glb, Is.Not.Null, $"[{monster}] 대상 GLB 로드 실패.");
                var modelPaths = CollectTransformPaths(glb);
                Assert.That(modelPaths.Contains("bone_0"), $"[{monster}] bone_N 루트 경로 미발견(GLB 임포트 구조 변경 의심).");

                foreach (var clipKey in new[] { rt.walk_clip, rt.run_clip })
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                        $"Assets/Resources/Animation/MonsterClips/{monster}_{clipKey}.asset");
                    Assert.That(clip, Is.Not.Null, $"[{monster}] 리타깃 클립 부재: MonsterClips/{monster}_{clipKey}.asset");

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
                Assert.That(Mathf.Abs(idle.speed) < 0.0001f, $"[{monster}] Idle speed=0(빈 pose 대용) 계약.");
                Assert.That(sm.states.Select(s => s.state).Any(s => s.name == "Attack"), Is.False,
                    $"[{monster}] 4족 bone_N은 Attack 상태를 두지 않는다(1단계 스펙).");
                var walkAsset = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                    $"Assets/Resources/Animation/MonsterClips/{monster}_{rt.walk_clip}.asset");
                Assert.That(idle.motion, Is.EqualTo(walkAsset), $"[{monster}] Idle 모션=리타깃 walk 클립.");
                Assert.That(walk.motion, Is.EqualTo(walkAsset), $"[{monster}] Walk 모션=리타깃 walk 클립.");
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
    }
}
