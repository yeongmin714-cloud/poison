using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ProjectName.EditorTools
{
    /// <summary>
    /// DoubleL RPG팩(Assets/DoubleL/Demo/Anim) Humanoid 클립 + 믹사모 FBX 클립으로 4개 Animator Controller를 생성한다.
    /// 플레이어: 로코모션=유저 제공 FBX(MixamoUser, Heat 동일 리그→표준 본명 리네임, 2026-09-08 시험 부착), 전투=팩 OneHand(검 부착 전제).
    /// 병사: 검 든 유닛이므로 팩 OneHand 유지(Death, Roll, 활 Attack 등 팩에 없는 애니만 믹사모 유지).
    /// Tools > Anim > Build Mixamo Controllers
    /// 출력: Assets/Resources/Animation/Controllers/*.controller (런타임 Resources.Load 가능)
    /// 파라미터 계약: Speed(float) / 트리거 Attack, AttackCombo, Hit, Death (+Player_AC: Roll, Jump)
    /// </summary>
    public static class MixamoControllerBuilder
    {
        const string MixamoDir = "Assets/Animations/Mixamo";
        const string UserAnimDir = "Assets/Animations/MixamoUser"; // 유저 제공 로코모션 FBX(표준 Humanoid 본명 리네임 완료)
        const string MeshyUserDir = "Assets/Animations/MeshyUser"; // T-D3+: Meshy biped 60클립(표준 본명 리네임+클립 전용)
        const string PackDir = "Assets/DoubleL/Demo/Anim"; // DoubleL RPG팩 .anim 폴더 (전부 Humanoid 리그라 자동 리타겟)
        const string OutDir = "Assets/Resources/Animation/Controllers";

        [MenuItem("Tools/Anim/Build Mixamo Controllers")]
        public static void BuildAll()
        {
            System.IO.Directory.CreateDirectory(OutDir);
            ConfigureMixamoClipLoop();   // 믹사모 클립 Loop Time 활성(비루프 클립은 1회 재생 후 마지막 프레임 동결)
            ConfigureUserAnimImports();  // 유저 제공 로코모션 FBX(MixamoUser) Humanoid 임포트 + Loop Time 보정
            ConfigureMeshyImports();     // T-D3+: Meshy 60클립 Humanoid 임포트 + Loop Time(규칙 기반)
            BuildPlayer();
            BuildSoldier("SoldierShield", new[]
            {
                ("Idle", "pack:OneHand_Up_Idle"),
                ("Move", "pack:OneHand_Up_Run_B"),
                ("Attack", "pack:OneHand_Up_Attack_1"),
                ("Hit", "pack:Hit_F_1"),
                ("Death", "Sword And Shield Death.fbx"), // 팩에 Death 없음 → 믹사모 유지
            }, player: false);
            BuildSoldier("SoldierGreatSword", new[]
            {
                ("Idle", "pack:OneHand_Up_Idle"),   // 대검 전용 클립 없음 → 한손검 계열 통일
                ("Move", "pack:OneHand_Up_Run_B"),
                ("Attack", "pack:OneHand_Up_Attack_1"),
                ("Hit", "pack:Hit_F_1"),
                ("Death", "Two Handed Sword Death.fbx"), // 팩에 Death 없음 → 믹사모 유지
            }, player: false);
            BuildSoldier("SoldierArcher", new[]
            {
                ("Idle", "pack:OneHand_Up_Idle"),   // 활 전용 .anim 부재 → 사람형 Idle은 OneHand 계열
                ("Move", "pack:OneHand_Up_Walk_B"),
                ("Attack", "Standing Draw Arrow.fbx"), // 활 Attack은 .anim 부재 → 믹사모 유지
                ("Hit", "pack:Hit_F_1"),
                ("Death", "Standing Death Backward 01.fbx"), // 팩에 Death 없음 → 믹사모 유지
            }, player: false);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MixamoControllers] 4개 컨트롤러 생성 완료 → " + OutDir);
        }

        static AnimationClip Clip(string fileName)
        {
            // "pack:<이름>" → DoubleL RPG팩 .anim 클립 (guid 지도와 동일 에셋)
            if (fileName.StartsWith("pack:"))
            {
                var packPath = $"{PackDir}/{fileName.Substring(5)}.anim";
                var pc = AssetDatabase.LoadAssetAtPath<AnimationClip>(packPath);
                if (pc == null)
                    Debug.LogWarning($"[MixamoControllers] 클립 없음: {packPath}");
                return pc;
            }
            // "user:<파일>" → 유저 제공 FBX(MixamoUser) 내장 클립(표준 본명 리네임 완료) — 기존 믹사모 분기와 동일 패턴
            if (fileName.StartsWith("user:"))
            {
                var upath = $"{UserAnimDir}/{fileName.Substring(5)}";
                var uclips = AssetDatabase.LoadAllAssetsAtPath(upath);
                foreach (var a in uclips)
                    if (a is AnimationClip uc && !uc.name.StartsWith("__"))
                        return uc;
                Debug.LogWarning($"[MixamoControllers] 클립 없음: {upath}");
                return null;
            }
            // "meshy:<파일>" → Meshy 유저 FBX(MeshyUser, biped→표준 본명 리네임, 클립 전용)
            if (fileName.StartsWith("meshy:"))
            {
                var mpath = $"{MeshyUserDir}/{fileName.Substring(6)}";
                var mclips = AssetDatabase.LoadAllAssetsAtPath(mpath);
                foreach (var a in mclips)
                    if (a is AnimationClip mc && !mc.name.StartsWith("__"))
                        return mc;
                Debug.LogWarning($"[MixamoControllers] 클립 없음: {mpath}");
                return null;
            }
            // "bow:<파일>" → 플레이어 제공 활 FBX(Assets/플레이어 애니메이션) — Take 001 우선(BowRigFix195.FindTake 동일 규칙)
            if (fileName.StartsWith("bow:"))
            {
                var bpath = $"Assets/플레이어 애니메이션/{fileName.Substring(4)}";
                var bclips = AssetDatabase.LoadAllAssetsAtPath(bpath);
                AnimationClip bfirst = null;
                foreach (var a in bclips)
                {
                    if (a is AnimationClip bc && !bc.name.StartsWith("__"))
                    {
                        if (bc.name == "Take 001") return bc;
                        if (bfirst == null) bfirst = bc;
                    }
                }
                if (bfirst == null)
                    Debug.LogWarning($"[MixamoControllers] 클립 없음: {bpath}");
                return bfirst;
            }
            var path = $"{MixamoDir}/{fileName}";
            var clips = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var a in clips)
                if (a is AnimationClip c && !c.name.StartsWith("__"))
                    return c;
            Debug.LogWarning($"[MixamoControllers] 클립 없음: {path}");
            return null;
        }

        static void BuildPlayer()
        {
            var ac = Create("Player", new[]
            {
                ("Speed", AnimatorControllerParameterType.Float),
                ("Attack", AnimatorControllerParameterType.Trigger),
                ("AttackCombo", AnimatorControllerParameterType.Trigger),
                ("AttackCombo2", AnimatorControllerParameterType.Trigger),
                ("AttackCombo3", AnimatorControllerParameterType.Trigger),
                ("Roll", AnimatorControllerParameterType.Trigger),
                ("Jump", AnimatorControllerParameterType.Trigger),
                ("Hit", AnimatorControllerParameterType.Trigger),
                ("Death", AnimatorControllerParameterType.Trigger),
                ("Harvest", AnimatorControllerParameterType.Trigger),
                ("HitLight", AnimatorControllerParameterType.Trigger),
                ("Stun", AnimatorControllerParameterType.Trigger),
                ("Knockdown", AnimatorControllerParameterType.Trigger),
                ("MoveX", AnimatorControllerParameterType.Float),
                ("MoveY", AnimatorControllerParameterType.Float),
                ("JumpBack", AnimatorControllerParameterType.Trigger),
                ("IsCombat", AnimatorControllerParameterType.Bool),
                ("RunToWalk", AnimatorControllerParameterType.Trigger),
                ("HarvestObject", AnimatorControllerParameterType.Trigger),
                ("HarvestPickUp", AnimatorControllerParameterType.Trigger),
                ("OpenDoor", AnimatorControllerParameterType.Trigger),
                ("Talk", AnimatorControllerParameterType.Trigger),
                ("Talk2", AnimatorControllerParameterType.Trigger),
                ("Victory", AnimatorControllerParameterType.Trigger),
                ("IsCrouch", AnimatorControllerParameterType.Bool),
                ("IsSwimming", AnimatorControllerParameterType.Bool),
                ("SitDown", AnimatorControllerParameterType.Trigger),
                ("SitUp", AnimatorControllerParameterType.Trigger),
                ("Toss", AnimatorControllerParameterType.Trigger),
                ("Drink", AnimatorControllerParameterType.Trigger),
                ("AttackThrust", AnimatorControllerParameterType.Trigger),
                ("AttackBase", AnimatorControllerParameterType.Trigger),
                ("ChargedAttack", AnimatorControllerParameterType.Trigger),
                ("Parry", AnimatorControllerParameterType.Trigger),
                ("Ladder", AnimatorControllerParameterType.Trigger),
                ("ClimbStairs", AnimatorControllerParameterType.Trigger),
                ("WallDown", AnimatorControllerParameterType.Trigger),
                ("Throw", AnimatorControllerParameterType.Trigger),
                ("Carry", AnimatorControllerParameterType.Trigger),
                ("Cast", AnimatorControllerParameterType.Trigger),
                ("IsBow", AnimatorControllerParameterType.Bool),
                ("IsSpear", AnimatorControllerParameterType.Bool),
                ("IsThrowing", AnimatorControllerParameterType.Bool),
                ("BowEnter", AnimatorControllerParameterType.Trigger),
                ("SpearEnter", AnimatorControllerParameterType.Trigger),
                ("ThrowEnter", AnimatorControllerParameterType.Trigger),
                ("ArcheryShot", AnimatorControllerParameterType.Trigger),
                ("DrawShoot", AnimatorControllerParameterType.Trigger),
                ("ThrowPitch", AnimatorControllerParameterType.Trigger),
            });
            var sm = ac.layers[0].stateMachine;
            // 로코모션=유저 제공 FBX(MixamoUser, Heat 동일 리그→표준 본명 리네임, 2026-09-08 시험 부착), 전투=팩 OneHand(검 부착 전제)
            var idle = AddState(sm, "Idle", Clip("meshy:Idle_02.fbx"), true); // T-D3+: 로코 4종 전량 Meshy(구 믹사모 로코는 MixamoUser에 보존)
            var walk = AddState(sm, "Walk", Clip("meshy:Walking.fbx"));
            var run = AddState(sm, "Run", Clip("meshy:Running.fbx"));
            // Run 클립 재생속도 = Speed×0.28 — 믹사모 Running 자연 페이스 ~3.5m/s이므로 5m/s서 1.4배속(발 미끄러짐 방지). walk/idle은 미바인딩
            run.speedParameter = "Speed";
            run.speedParameterActive = true; // 미활성화 시 Speed 파라미터 바인딩 무시(고정 0.28배속) → 반드시 활성
            run.speed = 0.28f;
            var roll = AddState(sm, "Roll", Clip("meshy:Roll_Dodge.fbx")); // T-D3+: Meshy 전투 클립(기존 믹사모/팩 클립은 병사가 계속 사용)
            var attack = AddState(sm, "Attack", Clip("meshy:Right_Hand_Sword_Slash.fbx"));
            var combo = AddState(sm, "AttackCombo", Clip("meshy:Double_Combo_Attack.fbx"));
            var combo2 = AddState(sm, "AttackCombo2", Clip("meshy:Triple_Combo_Attack.fbx")); // 콤보 3단
            var combo3 = AddState(sm, "AttackCombo3", Clip("meshy:Weapon_Combo_2.fbx")); // 콤보 4단
            var jump = AddState(sm, "Jump", Clip("meshy:Regular_Jump.fbx")); // 신규 다운로드 Regular_Jump로 교체
            var hit = AddState(sm, "Hit", Clip("meshy:Hit_Reaction.fbx"));
            var death = AddState(sm, "Death", Clip("meshy:Dead.fbx"));
            // T-D3+: 신규 등록 상태(클립 준비 완료) — 발화는 각 시스템에서 SetTrigger(채집 UI/경직 판정) 연결 필요
            var harvest = AddState(sm, "Harvest", Clip("meshy:Pull_Radish.fbx"));
            var hitLight = AddState(sm, "HitLight", Clip("meshy:Slap_Reaction.fbx"));
            var stun = AddState(sm, "Stun", Clip("meshy:Electrocution_Reaction.fbx"));
            var knockdown = AddState(sm, "Knockdown", Clip("meshy:Shot_in_the_Back_and_Fall.fbx")); // 다운(Knockdown) — 대 데미지 발화

            // T-D3 이동 파라미터 확장: 후진/선회/점프변형 클립 9종 (MoveX/MoveY 기반)
            var walkBack = AddState(sm, "WalkBack", Clip("meshy:Walk_Backward.fbx"));
            var jumpBack = AddState(sm, "JumpBack", Clip("meshy:Back_Jump.fbx"));
            var walkTurnL = AddState(sm, "WalkTurnL", Clip("meshy:Walk_Turn_Left.fbx"));
            var walkTurnR = AddState(sm, "WalkTurnR", Clip("meshy:Walk_Turn_Right.fbx"));
            var runTurnL = AddState(sm, "RunTurnL", Clip("meshy:Run_Turn_Left.fbx"));
            var runTurnR = AddState(sm, "RunTurnR", Clip("meshy:Run_Turn_Right.fbx"));
            var runSharpR = AddState(sm, "RunSharpTurnR", Clip("meshy:Run_Sharp_Turn_Right.fbx"));
            var idleTurnL = AddState(sm, "IdleTurnL", Clip("meshy:Idle_Turn_Left.fbx"));
            var idleTurnR = AddState(sm, "IdleTurnR", Clip("meshy:Idle_Turn_Right.fbx"));

            // T-D3 전투 모드 변형 4종 + Run→Walk 전환 연출
            var walkBackSword = AddState(sm, "WalkBackSword", Clip("meshy:Walk_Backward_with_Sword.fbx"));
            var runFightL = AddState(sm, "RunFightL", Clip("meshy:ForwardLeft_Run_Fight.fbx"));
            var runFightR = AddState(sm, "RunFightR", Clip("meshy:ForwardRight_Run_Fight.fbx"));
            var walkTurnLWeapon = AddState(sm, "WalkTurnLWeapon", Clip("meshy:Walk_Turn_Left_with_Weapon.fbx"));
            var runToWalk = AddState(sm, "RunToWalk", Clip("meshy:Run_to_Walk_Transition.fbx"));

            // Phase A/B/C: 상호작용·연출 상태
            var harvestObject = AddState(sm, "HarvestObject", Clip("meshy:Collect_Object.fbx"));
            var harvestPickUp = AddState(sm, "HarvestPickUp", Clip("meshy:Male_Bend_Over_Pick_Up.fbx"));
            var openDoor = AddState(sm, "OpenDoor", Clip("meshy:open_door_3.fbx"));
            var talkA = AddState(sm, "TalkA", Clip("meshy:Talk_Passionately.fbx"));
            var talkB = AddState(sm, "TalkB", Clip("meshy:Talk_with_Hands_Open.fbx"));
            var victory = AddState(sm, "Victory", Clip("meshy:victory.fbx"));

            // Phase K: 사방 후퇴 주행
            var backLeftRun = AddState(sm, "BackLeftRun", Clip("meshy:BackLeft_run.fbx"));
            var backRightRun = AddState(sm, "BackRightRun", Clip("meshy:BackRight_Run.fbx"));

            // Phase D/E/F/G/H/I/L: 시스템 연동 상태 일괄 등록
            var sitDown = AddState(sm, "SitDown", Clip("meshy:Stand_to_Sit_Transition_M.fbx"));
            // P215: SitHold → 베이크 루프 .asset(BakeSitHold215 원샷 산출, AnimationClip 내장 — meshy: 분기가 .asset도 로드) — Sit_Lie_Bed 근사 폴백 대체
            var sitHold = AddState(sm, "SitHold", Clip("meshy:SitHoldLoop215.asset"));
            var sitUp = AddState(sm, "SitUp", Clip("meshy:Sit_to_Stand_Transition_M.fbx"));
            var toss = AddState(sm, "Toss", Clip("meshy:Toss_and_Turn.fbx"));
            var drink = AddState(sm, "Drink", Clip("meshy:Stand_and_Drink.fbx"));
            var crouchF = AddState(sm, "CrouchF", Clip("meshy:Cautious_Crouch_Walk_Forward.fbx"));
            var crouchB = AddState(sm, "CrouchB", Clip("meshy:Cautious_Crouch_Walk_Backward.fbx"));
            var crouchL = AddState(sm, "CrouchL", Clip("meshy:Cautious_Crouch_Walk_Left.fbx"));
            var crouchR = AddState(sm, "CrouchR", Clip("meshy:Cautious_Crouch_Walk_Right_inplace.fbx"));
            var sneaky = AddState(sm, "Sneaky", Clip("meshy:Sneaky_Walk.fbx"));
            var swimF = AddState(sm, "SwimF", Clip("meshy:Swim_Forward.fbx"));
            var swimI = AddState(sm, "SwimI", Clip("meshy:Swim_Idle.fbx"));
            var attackThrust = AddState(sm, "AttackThrust", Clip("meshy:Thrust_Slash.fbx"));
            attackThrust.speed = 4f; // P215: 오프너 3.77s→~0.94s(WeaponCombo/AttackCombo3=4와 정합) — 재빌드 시 m_Speed 회귀 방지(컨트롤러 YAML과 동기)
            var attackBase = AddState(sm, "AttackBase", Clip("meshy:Attack.fbx"));
            var charged = AddState(sm, "Charged", Clip("meshy:Charged_Upward_Slash.fbx"));
            var parry = AddState(sm, "Parry", Clip("meshy:Sword_Parry_Backward_1.fbx"));
            var ladderClimb = AddState(sm, "LadderClimb", Clip("meshy:Ladder_Climb_Finish.fbx"));
            var climbStairs = AddState(sm, "ClimbStairs", Clip("meshy:Climb_Stairs.fbx"));
            var wallDown = AddState(sm, "WallDown", Clip("meshy:climbing_down_wall.fbx"));
            var throwObj = AddState(sm, "ThrowObj", Clip("meshy:Crouch_Pull_and_Throw.fbx"));
            var carry = AddState(sm, "Carry", Clip("meshy:Carry_Heavy_Object_Walk.fbx"));
            var cast = AddState(sm, "Cast", Clip("meshy:mage_soell_cast_4.fbx"));

            // Phase J/I: 활/창/투척 (모드 진입=트리거, 이탈=모드 bool 해제)
            var bowAimedF = AddState(sm, "BowAimedF", Clip("meshy:Walk_Forward_with_Bow_Aimed.fbx"));
            var bowBack1 = AddState(sm, "BowBack1", Clip("meshy:Walk_Backward_with_Bow_1.fbx"));
            var bowBackAimed = AddState(sm, "BowBackAimed", Clip("meshy:Walk_Backward_with_Bow_Aimed.fbx"));
            var archeryShot = AddState(sm, "ArcheryShot", Clip("meshy:Archery_Shot.fbx"));
            // P206: 영어 클립(Draw_and_Shoot_from_Back_1) → 플레이어 활쏘기.fbx(Take 001) — Player_AC 컨트롤러 YAML 교체와 동기화(재빌드 시 회귀 방지)
            var drawShoot = AddState(sm, "DrawShoot", Clip("bow:플레이어 활쏘기.fbx"));
            var spearWalk = AddState(sm, "SpearWalk", Clip("meshy:Spear_Walk.fbx"));
            var throwPrep = AddState(sm, "ThrowPrep", Clip("meshy:Crouch_Pull_and_Throw.fbx"));
            var throwPitch = AddState(sm, "ThrowPitch", Clip("meshy:baseball_pitching.fbx"));
            var grenadeBack = AddState(sm, "GrenadeBack", Clip("meshy:Walk_Backward_with_Grenade.fbx"));

            // 기어: 웅크림 후진 클립을 Crawl_Backward로 스왑(후진 웅크림=기어가기)
            crouchB.motion = Clip("meshy:Crawl_Backward.fbx");

            // Phase D: 착석 플로우(앉기 전환→유지→일어나기, 침대 뒤척임)
            AnyState(sm, sitDown, "SitDown");
            ExitTo(sm, sitDown, sitHold);
            AnyState(sm, sitUp, "SitUp");
            ExitTo(sm, sitUp, idle);
            AnyState(sm, toss, "Toss");
            ExitTo(sm, toss, sitHold);
            AnyState(sm, drink, "Drink");
            ExitTo(sm, drink, idle);

            // Phase E: 웅크림 — 진입(IsCrouch+이동), 방향 스왑, 해제
            T2(sm, walk, crouchF, ("IsCrouch", AnimatorConditionMode.If, 0f), ("Speed", AnimatorConditionMode.Greater, 0.55f));
            T(sm, crouchF, crouchB, "MoveY", AnimatorConditionMode.Less, -0.3f);
            T(sm, crouchB, crouchF, "MoveY", AnimatorConditionMode.Greater, -0.15f);
            T(sm, crouchF, crouchL, "MoveX", AnimatorConditionMode.Less, -0.5f);
            T(sm, crouchL, crouchF, "MoveX", AnimatorConditionMode.Greater, -0.2f);
            T(sm, crouchF, crouchR, "MoveX", AnimatorConditionMode.Greater, 0.5f);
            T(sm, crouchR, crouchF, "MoveX", AnimatorConditionMode.Less, 0.2f);
            T2(sm, crouchF, idle, ("IsCrouch", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, crouchB, idle, ("IsCrouch", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, crouchL, idle, ("IsCrouch", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, crouchR, idle, ("IsCrouch", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, crouchB, walk, ("IsCrouch", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Greater, 0.55f));
            T2(sm, crouchL, walk, ("IsCrouch", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Greater, 0.55f));
            T2(sm, crouchR, walk, ("IsCrouch", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Greater, 0.55f));

            // Phase H: 수영 — 진입 트리거, 정지/이동 스왑, 해제
            AnyState(sm, swimI, "SwimEnter");
            T(sm, swimI, swimF, "Speed", AnimatorConditionMode.Greater, 0.5f);
            T(sm, swimF, swimI, "Speed", AnimatorConditionMode.Less, 0.5f);
            T2(sm, swimF, idle, ("IsSwimming", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Greater, 0.3f));
            T2(sm, swimI, idle, ("IsSwimming", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Greater, 0.3f));

            // Phase G: 공격 변형(찌르기/기본), 차지, 패리
            AnyState(sm, attackThrust, "AttackThrust");
            ExitTo(sm, attackThrust, idle);
            AnyState(sm, attackBase, "AttackBase");
            ExitTo(sm, attackBase, idle);
            AnyState(sm, charged, "ChargedAttack");
            ExitTo(sm, charged, idle);
            AnyState(sm, parry, "Parry");
            ExitTo(sm, parry, idle);

            // Phase F/I/L: 기동·투척·운반·마법 (발화는 각 시스템/오브젝트에서)
            AnyState(sm, ladderClimb, "Ladder");
            ExitTo(sm, ladderClimb, idle);
            AnyState(sm, climbStairs, "ClimbStairs");
            ExitTo(sm, climbStairs, idle);
            AnyState(sm, wallDown, "WallDown");
            ExitTo(sm, wallDown, idle);
            AnyState(sm, throwObj, "Throw");
            ExitTo(sm, throwObj, idle);
            AnyState(sm, carry, "Carry");
            ExitTo(sm, carry, idle);
            AnyState(sm, cast, "Cast");
            ExitTo(sm, cast, idle);

            // Phase J: 활 — 진입(드라이버가 BowEnter 발화), 이동 스왑, 발사/장전, 해제
            AnyState(sm, bowAimedF, "BowEnter");
            T2(sm, bowAimedF, bowBackAimed, ("IsBow", AnimatorConditionMode.If, 0f), ("MoveY", AnimatorConditionMode.Less, -0.3f));
            T2(sm, bowAimedF, bowBack1, ("IsBow", AnimatorConditionMode.If, 0f), ("MoveY", AnimatorConditionMode.Less, -0.3f));
            T2(sm, bowBackAimed, bowAimedF, ("IsBow", AnimatorConditionMode.If, 0f), ("MoveY", AnimatorConditionMode.Greater, -0.15f));
            T2(sm, bowBack1, bowAimedF, ("IsBow", AnimatorConditionMode.If, 0f), ("MoveY", AnimatorConditionMode.Greater, -0.15f));
            T2(sm, bowAimedF, idle, ("IsBow", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, bowBackAimed, idle, ("IsBow", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, bowBack1, idle, ("IsBow", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, bowAimedF, walk, ("IsBow", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Greater, 0.55f));
            AnyState(sm, archeryShot, "ArcheryShot");
            ExitTo(sm, archeryShot, bowAimedF);
            AnyState(sm, drawShoot, "DrawShoot");
            ExitTo(sm, drawShoot, bowAimedF);

            // Phase J: 창 — 진입/유지/해제
            AnyState(sm, spearWalk, "SpearEnter");
            T2(sm, spearWalk, idle, ("IsSpear", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));

            // Phase I: 투척 — 진입, 던지기 2종(드라이버 랜덤), 후진 스왑, 해제
            AnyState(sm, grenadeBack, "ThrowEnter");
            AnyState(sm, throwPrep, "Throw");
            ExitTo(sm, throwPrep, grenadeBack);
            AnyState(sm, throwPitch, "ThrowPitch");
            ExitTo(sm, throwPitch, grenadeBack);
            T2(sm, grenadeBack, idle, ("IsThrowing", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Less, 0.35f));
            T2(sm, grenadeBack, walk, ("IsThrowing", AnimatorConditionMode.IfNot, 0f), ("Speed", AnimatorConditionMode.Greater, 0.55f));

            // 이동: Idle ↔ Walk ↔ Run (Speed 기반) — 히스테리시스: Idle→Walk는 0.55, Walk→Idle은 0.35로 분리
            // (지형/경사로 속도가 0 근처로 순간 떨어질 때 Idle로 떨어졌다 복귀하는 "끊김+멈춤" 방지)
            T(sm, idle, walk, "Speed", AnimatorConditionMode.Greater, 0.55f);
            T(sm, walk, idle, "Speed", AnimatorConditionMode.Less, 0.35f);
            // Walk→Run 임계 4.5 — 플레이어 일반 이동속도 5.0이므로 5.5였으면 Run 진입 불가(2026-09-05 DD판정). Run→Walk 2.0과 히스테리시스 유지
            T(sm, walk, run, "Speed", AnimatorConditionMode.Greater, 4.5f);
            // Run→Walk 임계 2.0 — 일반 이동 5.0의 경사 딥(3.5~4.8)이 임계(기존 4.0)와 겹쳐 진동 — 실제 정지(2.0 이하)만 Walk 복귀
            T(sm, run, walk, "Speed", AnimatorConditionMode.Less, 2f);

            // T-D3 이동 확장: 후진(WalkBack) — 일반 모드(IsCombat=false) 전용
            T2(sm, walk, walkBack, ("IsCombat", AnimatorConditionMode.IfNot, 0f), ("MoveY", AnimatorConditionMode.Less, -0.3f));
            T2(sm, run, walkBack, ("IsCombat", AnimatorConditionMode.IfNot, 0f), ("MoveY", AnimatorConditionMode.Less, -0.3f));
            T(sm, walkBack, walk, "MoveY", AnimatorConditionMode.Greater, -0.15f);
            T(sm, walkBack, idle, "Speed", AnimatorConditionMode.Less, 0.35f);

            // 선회(WalkTurn/RunTurn) — 일반 모드
            T2(sm, walk, walkTurnL, ("IsCombat", AnimatorConditionMode.IfNot, 0f), ("MoveX", AnimatorConditionMode.Less, -0.6f));
            T2(sm, walk, walkTurnR, ("IsCombat", AnimatorConditionMode.IfNot, 0f), ("MoveX", AnimatorConditionMode.Greater, 0.6f));
            T(sm, walkTurnL, walk, "MoveX", AnimatorConditionMode.Greater, -0.15f);
            T(sm, walkTurnR, walk, "MoveX", AnimatorConditionMode.Less, 0.15f);
            T2(sm, run, runTurnL, ("IsCombat", AnimatorConditionMode.IfNot, 0f), ("MoveX", AnimatorConditionMode.Less, -0.6f));
            T2(sm, run, runTurnR, ("IsCombat", AnimatorConditionMode.IfNot, 0f), ("MoveX", AnimatorConditionMode.Greater, 0.6f));
            T(sm, runTurnL, run, "MoveX", AnimatorConditionMode.Greater, -0.15f);
            T(sm, runTurnR, run, "MoveX", AnimatorConditionMode.Less, 0.15f);
            T2(sm, run, runSharpR, ("IsCombat", AnimatorConditionMode.IfNot, 0f), ("MoveX", AnimatorConditionMode.Greater, 0.9f));
            T(sm, runSharpR, run, "MoveX", AnimatorConditionMode.Less, 0.3f);

            // 정지 선회(IdleTurn) — 정지 + 측면 입력
            T(sm, idle, idleTurnL, "MoveX", AnimatorConditionMode.Less, -0.6f);
            T(sm, idle, idleTurnR, "MoveX", AnimatorConditionMode.Greater, 0.6f);
            T(sm, idleTurnL, idle, "MoveX", AnimatorConditionMode.Greater, -0.2f);
            T(sm, idleTurnR, idle, "MoveX", AnimatorConditionMode.Less, 0.2f);

            // T-D3 전투 모드(IsCombat=true): 검 든 이동 변형
            T2(sm, walk, walkBackSword, ("IsCombat", AnimatorConditionMode.If, 0f), ("MoveY", AnimatorConditionMode.Less, -0.3f));
            T(sm, walkBackSword, walk, "MoveY", AnimatorConditionMode.Greater, -0.15f);
            T2(sm, run, runFightL, ("IsCombat", AnimatorConditionMode.If, 0f), ("MoveX", AnimatorConditionMode.Less, -0.45f));
            T2(sm, run, runFightR, ("IsCombat", AnimatorConditionMode.If, 0f), ("MoveX", AnimatorConditionMode.Greater, 0.45f));
            T(sm, runFightL, run, "MoveX", AnimatorConditionMode.Greater, -0.15f);
            T(sm, runFightR, run, "MoveX", AnimatorConditionMode.Less, 0.15f);
            T2(sm, walk, walkTurnLWeapon, ("IsCombat", AnimatorConditionMode.If, 0f), ("MoveX", AnimatorConditionMode.Less, -0.6f));
            T(sm, walkTurnLWeapon, walk, "MoveX", AnimatorConditionMode.Greater, -0.15f);

            // Run→Walk 전환 연출 — 2.0 임계 하향 통과 트리거(드라이버에서 발화)
            AnyState(sm, runToWalk, "RunToWalk");
            ExitTo(sm, runToWalk, walk);

            // Phase A/B/C: 상호작용·연출 트리거
            AnyState(sm, harvestObject, "HarvestObject");
            ExitTo(sm, harvestObject, idle);
            AnyState(sm, harvestPickUp, "HarvestPickUp");
            ExitTo(sm, harvestPickUp, idle);
            AnyState(sm, openDoor, "OpenDoor");
            ExitTo(sm, openDoor, idle);
            AnyState(sm, talkA, "Talk");
            ExitTo(sm, talkA, idle);
            AnyState(sm, talkB, "Talk2");
            ExitTo(sm, talkB, idle);
            AnyState(sm, victory, "Victory");
            ExitTo(sm, victory, idle);

            // Phase K: 사방 후퇴 주행 — 후진+측면 동시 입력
            T2(sm, walk, backLeftRun, ("MoveY", AnimatorConditionMode.Less, -0.3f), ("MoveX", AnimatorConditionMode.Less, -0.45f));
            T2(sm, run, backLeftRun, ("MoveY", AnimatorConditionMode.Less, -0.3f), ("MoveX", AnimatorConditionMode.Less, -0.45f));
            T(sm, backLeftRun, walk, "MoveX", AnimatorConditionMode.Greater, -0.15f);
            T2(sm, walk, backRightRun, ("MoveY", AnimatorConditionMode.Less, -0.3f), ("MoveX", AnimatorConditionMode.Greater, 0.45f));
            T2(sm, run, backRightRun, ("MoveY", AnimatorConditionMode.Less, -0.3f), ("MoveX", AnimatorConditionMode.Greater, 0.45f));
            T(sm, backRightRun, walk, "MoveX", AnimatorConditionMode.Less, 0.15f);

            // 트리거 상태: Any State → 상태 (canTransitionToSelf=false) → Idle 복귀(exit time)
            AnyState(sm, roll, "Roll");
            ExitTo(sm, roll, idle);
            AnyState(sm, jump, "Jump");
            AnyState(sm, jumpBack, "JumpBack");
            ExitTo(sm, jumpBack, idle);
            ExitTo(sm, jump, idle);
            AnyState(sm, hit, "Hit");
            ExitTo(sm, hit, idle);
            AnyState(sm, attack, "Attack");
            ExitTo(sm, attack, idle);
            AnyState(sm, combo, "AttackCombo");
            ExitTo(sm, combo, idle);
            AnyState(sm, combo2, "AttackCombo2");
            ExitTo(sm, combo2, idle);
            AnyState(sm, combo3, "AttackCombo3");
            ExitTo(sm, combo3, idle);
            AnyState(sm, death, "Death"); // 사망은 유지 (복귀 없음)
            AnyState(sm, harvest, "Harvest");
            ExitTo(sm, harvest, idle);
            AnyState(sm, hitLight, "HitLight");
            ExitTo(sm, hitLight, idle);
            AnyState(sm, stun, "Stun");
            ExitTo(sm, stun, idle);
            AnyState(sm, knockdown, "Knockdown");
            ExitTo(sm, knockdown, idle);

            AssetDatabase.SaveAssets();
            Debug.Log("[MixamoControllers] Player_AC 생성 완료");
        }

        static void BuildSoldier(string name, (string slot, string file)[] slots, bool player)
        {
            var ac = Create(name, new[]
            {
                ("Speed", AnimatorControllerParameterType.Float),
                ("Attack", AnimatorControllerParameterType.Trigger),
                ("Hit", AnimatorControllerParameterType.Trigger),
                ("Death", AnimatorControllerParameterType.Trigger),
            });
            var sm = ac.layers[0].stateMachine;
            var idle = AddState(sm, "Idle", Clip(SlotFile(slots, "Idle")), true);
            var move = AddState(sm, "Move", Clip(SlotFile(slots, "Move")));
            var attack = AddState(sm, "Attack", Clip(SlotFile(slots, "Attack")));
            var hit = AddState(sm, "Hit", Clip(SlotFile(slots, "Hit")));
            var death = AddState(sm, "Death", Clip(SlotFile(slots, "Death")));

            T(sm, idle, move, "Speed", AnimatorConditionMode.Greater, 0.5f);
            T(sm, move, idle, "Speed", AnimatorConditionMode.Less, 0.1f);
            AnyState(sm, attack, "Attack");
            ExitTo(sm, attack, idle);
            AnyState(sm, hit, "Hit");
            ExitTo(sm, hit, idle);
            AnyState(sm, death, "Death");

            AssetDatabase.SaveAssets();
            Debug.Log($"[MixamoControllers] {name}_AC 생성 완료");
        }

        static string SlotFile((string slot, string file)[] slots, string slotName)
        {
            foreach (var (slot, file) in slots)
                if (slot == slotName) return file;
            return slots[0].file;
        }

        /// <summary>
        /// 믹사모 FBX 클립의 Loop Time을 활성화한다.
        /// Mixamo FBX 임포트 기본값은 loopTime=false → Idle/Walk/Run이 1회 재생 후
        /// 마지막 프레임에 동결(56 포즈 증상). Roll/Death는 1회성 모션이므로 제외.
        /// </summary>
        static void ConfigureMixamoClipLoop()
        {
            string[] loopClips =
            {
                "Idle.fbx", "Walking.fbx", "Running.fbx", "Standing Jump.fbx",
            };
            int changed = 0;
            foreach (var f in loopClips)
            {
                string p = $"{MixamoDir}/{f}";
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null)
                {
                    Debug.LogWarning($"[MixamoControllers] 임포터 없음: {p}");
                    continue;
                }
                var clips = imp.clipAnimations;
                if (clips == null || clips.Length == 0)
                {
                    Debug.LogWarning($"[MixamoControllers] 클립 없음: {p}");
                    continue;
                }
                bool dirty = false;
                foreach (var c in clips)
                {
                    if (!c.loopTime) { c.loopTime = true; dirty = true; }
                }
                if (dirty)
                {
                    imp.clipAnimations = clips;
                    imp.SaveAndReimport();
                    changed++;
                }
            }
            Debug.Log($"[MixamoControllers] 믹사모 클립 Loop Time 설정: {changed}개 FBX 재임포트");
        }

        /// <summary>
        /// 유저 제공 로코모션 FBX(Heat 동일 리그→표준 본명 리네임 완료, 2026-09-08)의 임포트를 보정한다.
        /// 1) animationType이 Humanoid가 아니면 Humanoid로 강제 — 표준 본명(Hips/Spine/Head/LeftUpperLeg...)이므로 자동매핑 성공.
        /// 2) clipAnimations loopTime: idle/walk/run/back_run/back_walk/jump=true, 좌우 방향전환=false(1회성 모션).
        /// ConfigureMixamoClipLoop와 동일 구현 패턴.
        /// </summary>
        /// <summary>
        /// T-D3+: Meshy 유저 FBX(MeshyUser, 60클립) 전량 Humanoid 임포트 + Loop Time 규칙 적용.
        /// loop=true: 파일명에 walk/run_/running/swim/crawl/carry/sneaky/spear/idle_turn 포함(순환 동작).
        /// loop=false: transition/toss/pitching 및 1회성 동작(공격/피격/사망/구르기/상호작용).
        /// 빈 clipAnimations → defaultClipAnimations 폴백(ConfigureUserAnimImports와 동일 패턴).
        /// </summary>
        static void ConfigureMeshyImports()
        {
            string[] loopKeys = { "walk", "run_", "running", "swim", "crawl", "carry", "sneaky", "spear", "idle_turn", "idle" };
            string[] noLoopKeys = { "transition", "toss", "pitching" };
            int changed = 0, scanned = 0;
            foreach (var fp in System.IO.Directory.GetFiles(MeshyUserDir, "*.fbx"))
            {
                string p = fp.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) { Debug.LogWarning($"[MixamoControllers] 임포터 없음: {p}"); continue; }
                scanned++;
                bool dirty = false;
                if (imp.animationType != ModelImporterAnimationType.Human)
                {
                    imp.animationType = ModelImporterAnimationType.Human;
                    dirty = true;
                }
                var clips = imp.clipAnimations;
                if (clips == null || clips.Length == 0)
                    clips = imp.defaultClipAnimations;   // 테이크 자동 생성 정의 폴백
                if (clips == null || clips.Length == 0) { Debug.LogWarning($"[MixamoControllers] 클립 없음: {p}"); continue; }
                string low = System.IO.Path.GetFileName(p).ToLowerInvariant();
                bool loop = false;
                foreach (var k in loopKeys) if (low.Contains(k)) { loop = true; break; }
                foreach (var k in noLoopKeys) if (low.Contains(k)) { loop = false; break; }
                foreach (var c in clips)
                    if (c.loopTime != loop) { c.loopTime = loop; dirty = true; }
                if (dirty) { imp.clipAnimations = clips; imp.SaveAndReimport(); changed++; }
            }
            Debug.Log($"[MixamoControllers] Meshy 임포트 보정: {scanned}개 검사, {changed}개 재임포트");
        }

        static void ConfigureUserAnimImports()
        {
            (string fbx, bool loop)[] userClips =
            {
                ("idle.fbx", true),
                ("walk.fbx", true),
                ("run.fbx", true),
                ("back_run.fbx", true),
                ("back_walk.fbx", true),
                ("jump.fbx", true),
                ("left_change_direction.fbx", false),
                ("right_change_direction.fbx", false),
            };
            int changed = 0;
            foreach (var (fbx, loop) in userClips)
            {
                string p = $"{UserAnimDir}/{fbx}";
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null)
                {
                    Debug.LogWarning($"[MixamoControllers] 임포터 없음: {p}");
                    continue;
                }
                bool dirty = false;
                // 주의: Unity 6000.4에서는 ModelImporterAnimationType.Humanoid가 Human으로 리네임됨(같은 의미)
                if (imp.animationType != ModelImporterAnimationType.Human)
                {
                    imp.animationType = ModelImporterAnimationType.Human;
                    dirty = true;
                }
                var clips = imp.clipAnimations;
                if (clips == null || clips.Length == 0)
                    clips = imp.defaultClipAnimations;   // 테이크 자동 생성 정의로 폴백(서브에셋 클립은 존재함 — 09-08 진단)
                if (clips == null || clips.Length == 0)
                {
                    Debug.LogWarning($"[MixamoControllers] 클립 없음: {p}");
                    continue;
                }
                foreach (var c in clips)
                {
                    if (c.loopTime != loop) { c.loopTime = loop; dirty = true; }
                }
                if (dirty)
                {
                    imp.clipAnimations = clips;
                    imp.SaveAndReimport();
                    changed++;
                }
            }
            Debug.Log($"[MixamoControllers] 유저 FBX(MixamoUser) 임포트 보정: {changed}개 재임포트");
        }

        static AnimatorController Create(string name, (string, AnimatorControllerParameterType)[] pars)
        {
            var path = $"{OutDir}/{name}_AC.controller";
            // ★ 덮어쓰기 보장: CreateAnimatorControllerAtPath는 기존 에셋이 있으면 덮어쓰지 않고
            //   "Player_AC_AC" 같은 중복을 새로 만들어 버린다(09-03/09-07/09-08 사고).
            // 09-08 배치모드 Player_AC_AC 중복 재발 수리: 파일삭제+Refresh 단독 불충분 → 잔존 검증 루프 + 최종 경로 검증 로깅
            //   배치모드 R1에서 파일 삭제+Refresh 후에도 에셋DB가 구 에셋을 잔존 판정해 중복 생성됨
            //   → 삭제 후 LoadMainAssetAtPath로 잔존 검증, 잔존 시 AssetDatabase.DeleteAsset로 강제 제거(최대 3회).
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                if (System.IO.File.Exists(path))
                    System.IO.File.Delete(path);
                if (System.IO.File.Exists(path + ".meta"))
                    System.IO.File.Delete(path + ".meta");
                AssetDatabase.Refresh();
                var stale = AssetDatabase.LoadMainAssetAtPath(path);
                if (stale == null)
                    break;
                Debug.LogWarning($"[MixamoControllers] 기존 에셋 잔존(시도 {attempt}) → AssetDatabase.DeleteAsset: {path}");
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.Refresh();
            }
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            AssetDatabase.ImportAsset(path);
            // ★ 생성 직후 경로 검증: 중복 생성(Player_AC_AC 등)이 발생하면 즉시 로그로 확정
            var finalPath = AssetDatabase.GetAssetPath(ac);
            if (finalPath != path)
                Debug.LogError($"[MixamoControllers] 컨트롤러 경로 불일치! expected={path} actual={finalPath} (중복 생성)");
            else
                Debug.Log($"[MixamoControllers] 컨트롤러 생성 경로 확인: {finalPath}");
            foreach (var (p, t) in pars)
                ac.AddParameter(p, t);
            return ac;
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, bool isDefault = false)
        {
            var st = sm.AddState(name);
            st.motion = motion;
            st.writeDefaultValues = true;
            if (isDefault) sm.defaultState = st;
            return st;
        }

        static void T(AnimatorStateMachine sm, AnimatorState from, AnimatorState to,
            string param, AnimatorConditionMode mode, float threshold)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0.12f; // 로코모션 전환 블렌드 0.12s — Idle↔Walk↔Run 클립 전환 끊김 완화(즉발 0.05는 애니 팝 유발)
            t.AddCondition(mode, threshold, param);
        }

        /// <summary>T-D3: 조건 2개(AND) 전이 — 전투 모드 게이트(IsCombat)용.</summary>
        static void T2(AnimatorStateMachine sm, AnimatorState from, AnimatorState to,
            (string param, AnimatorConditionMode mode, float threshold) c1,
            (string param, AnimatorConditionMode mode, float threshold) c2)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0.12f;
            t.AddCondition(c1.mode, c1.threshold, c1.param);
            t.AddCondition(c2.mode, c2.threshold, c2.param);
        }

        static void AnyState(AnimatorStateMachine sm, AnimatorState to, string trigger)
        {
            var t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = 0.1f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0, trigger);
        }

        static void ExitTo(AnimatorStateMachine sm, AnimatorState from, AnimatorState to)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 0.92f;
            t.duration = 0.12f;
        }
    }
}
