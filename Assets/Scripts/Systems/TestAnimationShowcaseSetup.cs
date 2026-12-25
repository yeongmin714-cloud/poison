// Test_11_AnimationShowcase (2026-09-22 수리): 몬스터 6종(외형군 대표 1마리) / 병사 3모델 / NPC 1명 애니메이션 쇼케이스 셋업.
// [2026-09-22 수리 배경] 22종 전량 스폰 시 ①렉(NeuralsModels 정책 파일 부재 상태에서 몬스터마다
//   "Unity Sentis initialized" ×22 + NeuralModelDatabase 12종 경고 ×22 + HybridAnimationController 부착)
//   ②전 종 동결(GLB 동물 리그가 익명 뼈 bone_0..N — ProceduralBoneMap 이름 매칭 3뼈뿐 → 4족 다리 IK
//   대상 미매핑) ③분류 불일치(2족/특수형도 isHuman=false → 4족 분기 + 특수형 이중 부착 충돌).
// [수리 내용] ①수량: 외형 유형군(작은털4족/파충류/조류/점액정령/거대인간형/신화) 대표 1마리씩 6종,
//   병사 3명 유지, NPC 1명(영주) ②렉: ModelAnimatorAssigner.SuppressNeuralBoot로 Sentis/Neural/Hybrid
//   부트 차단(메인 씬 불변 — static 기본 false) ③분류: Force 계열 API로 3-way 강제 정합(이중 부착 제거)
//   ④보증: ShowcaseMonitor(본 무변화 감지 → 폴백 호흡 애니) + Time.timeScale=1 방어.
// 기존 패턴 재사용 (파일 직접 수정 없음 — 로직만 복사):
//  - 지형/라이트/카메라/스카이박스: TestAllInOneSetup.SetupGround/SetupLight/SetupCamera/SetupSkybox 패턴
//  - 몬스터 생성: MonsterSpawner.CreateMonster(470~546행) + CreatePrimitiveMonster(674~710행)
//    + IsBiped(599~623행) + GetSpecialCreatureType(625~639행) + GetMonsterModelPath(641~669행) 로직 재현
//    (MonsterSpawner 컴포넌트 자체는 부착하지 않음 — SpawningPaused 이슈 회피, 생성 로직만 재현)
//  - 병사 생성: TestTerritoryCombatSetup.CreateGuard(805~991행) 패턴 — 루트+FBX 바디+SoldierShield_AC+HumanoidClipDriver
//  - NPC 생성: TerritoryNPCSpawner.SpawnNPC/TryAttachSoldierHumanoidBody(93~250행) 패턴 — GLB + 병사 FBX 골격 교체
//  - 몬스터 이동: AnimalAI 대신 ShowcaseWanderDriver 부착 — Player 없이 leash 배회+애니 피드(2026-09-20)
//  - 접지: SurfaceY(수식) 대신 요청대로 Physics.Raycast로 지면 y 계산
#pragma warning disable 0414, 618 // 0414: 미사용 필드 / 618: ProceduralAnimationController 계열 [Obsolete] 참조(ShowcaseWanderDriver 동일)
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using ProjectName.Core;
using ProjectName.Core.Data;
using ProjectName.Systems.Animation.Procedural;
using ProjectName.Systems.Animation.Procedural.Bones;

namespace ProjectName.Systems
{
    /// <summary>
    /// Test_11_AnimationShowcase 씬 전용 셋업.
    /// 런타임 Awake에서 지형/라이트/카메라 생성 후:
    ///  1) VARCO 통일 존(Z=-25/-35, 9+9=18 — [625차] 두 존 통일): DefIdToSpawnModelPath 17종
    ///     (ShowcaseClipDriver — 결정론 사이클 idle→walk→run→attack→hit→roar) + 슬라임 1종
    ///     (클립 미보유 — ProceduralDefIdToSpawnModelPath VARCO_Cute_Green_Slime + 절차 모듈, 원행 말미 col8).
    ///     구 절차 존(Z=-15·6종 구형 모델)은 폐지 — 최신 애니 단일 통일(사용자 지시 2026-12-25).
    ///  2) 병사 존(Z=0): 병사 FBX 3종(lv1-20 / lv20-40 / lv40-50) 각 1명 (간격 3m)
    ///  3) NPC 존(Z=15): NPC GLB 1명(영주) — 중앙
    /// 각 유닛 머리 위에 TextMesh 이름 라벨을 부착해 구분한다.
    /// </summary>
    public class TestAnimationShowcaseSetup : MonoBehaviour
    {
        [Header("Verbose")]
        [SerializeField] private bool _verbose = true;

        [Header("Temporary Monster Close-up (Test_11 only)")]
        [SerializeField, Range(1f, 3f)] private float _inspectScale = 1.7f;
        [SerializeField] private bool _inspectCloseupOnStart = true;
        private readonly List<Transform> _showcaseMonsters = new List<Transform>();
        private readonly List<Vector3> _monsterOriginalScales = new List<Vector3>();
        private bool _inspectCloseupActive;
        private ShowcaseCameraZoom _showcaseCameraZoom;

        [Header("Runtime Diagnostics (Test_11 only, 2026-09-23)")]
        [Tooltip("최종 본 매핑/컨트롤러 상태 요약을 기동 2프레임 후 1회 출력 + 1초 후 본 델타 검증.")]
        [SerializeField] private bool _boneDiagnostics = true;
        private readonly List<DiagMonster> _diagMonsters = new List<DiagMonster>();

        // [Phase B 2026-09-23] 몬스터 관측 사이클 구간 — 정지→이동 고정 주기(결정론, Test_11 전용).
        // 로그 판정 기준: 기동 직후 wanderFeed=0(정지창) → 이동창에서 >0 → 정지 전환 후 0 복귀.
        private const float CycleIdleSeconds = 2.5f;  // 정지 구간(고정)
        private const float CycleMoveSeconds = 3.0f;  // 이동 구간(고정)
        private const float CycleStaggerStep = 0.55f; // 마리별 출발 스태거 — i * 0.55s (첫 정지창에 가산)

        [Header("Layout (X spacing / Z rows)")]
        [SerializeField] private float _monsterSpacing = 3.4f; // 통일 존 간격 — 씬 직렬화값 2.2 사용 중(622차 실측)
        [SerializeField] private float _guardSpacing = 3f;
        [SerializeField] private float _guardRowZ = 0f;
        [SerializeField] private float _npcSpacing = 2.4f;
        [SerializeField] private float _npcRowZ = 15f;

        // ── [622차→625차 통일] VARCO 통일 존 (Z=-25/-35, 9+9=18) — 클립 17종 + 슬라임(원행 말미 col8). ──
        private const float ClipRowZNear = -25f;
        private const float ClipRowZFar = -35f;
        private const int ClipRowCapacity = 9;      // 9+8=17 — DefIdToSpawnModelPath 17종([623차] griffin 추가) 대응.
                                                    // [624차] 구 8+8(16슬롯) 시 17번째(wolf)가 원행 col0(미노타우로스)와
                                                    //   동일 좌표(-7.70,-0.50,-35.00) 겹침(probe622 실측) — 용량 9 확장.
        private const float ClipStaggerStep = 0.6f; // 마리별 스태거(클립 존 스펙값 — 절차 존 CycleStaggerStep 0.55과 독립)
        private const float ClipIdleSeconds = 2.5f; // ShowcaseClipDriver 사이클 기본값(스펙 고정)
        private const float ClipWalkSeconds = 4.0f;
        private const float ClipRunSeconds = 3.0f;

        [Header("Guard Pose Tuning (2026-09-22)")]
        [Tooltip("lv40-50 큰 병사의 어깨 말림 보정(도). 음수=어깨 아래로. 인스펙터에서 조정 가능.")]
        [SerializeField] private float _bigGuardShoulderPitch = -6f;

        [Header("Debug (2026-09-22)")]
        [Tooltip("머리 위 이름 라벨 표시 — 영상 촬영 시 화면 가림 방지 위해 기본 끔.")]
        [SerializeField] private bool _showLabels = false;

        // ---- [625차 통일] 절차 존 6종 폐지 — 클립 미보유 특수형 슬라임만 유지(최신 형태=VARCO 원본+절차 모듈) ----
        private static readonly string[] MonsterIds = { "slime" };

        // ---- NPC 1명 (2026-09-22 축소 — 대표 영주) ----
        private static readonly string[] NpcKeys = { "lord" };
        private static readonly string[] NpcNames = { "영주" };
        // RuntimeModelLoader alias 실제키(소문자) — CopyMaterialsFromGlb GLB 재질 이식용
        private static readonly string[] NpcGlbKeys = { "npc_lord_rigged" };

        private void Awake()
        {
            Debug.Log("[TestAnimShowcase] 🚀 애니메이션 쇼케이스 셋업 시작...");

            // [2026-09-22 뉴럴 애니 제거] Neural/Sentis 경로 자체가 퇴역 — 별도 부트 차단 불필요.
            SetupGround();
            SetupLight();
            SetupSkybox();
            SetupCamera();

            // [625차 통일] 존 빌드 순서 계약: 클립 17종 먼저 → 슬라임(원행 말미 col8) 후속.
            SpawnClipMonsterShowcase();
            SpawnMonsterShowcase();
            SpawnGuardShowcase();
            SpawnNpcShowcase();

            // 관찰 씬 동결 방어 — 타 시스템(ESC 메뉴 등)의 Time.timeScale=0 잔존을 초기화.
            Time.timeScale = 1f;

            _showcaseCameraZoom = Camera.main != null ? Camera.main.GetComponent<ShowcaseCameraZoom>() : null;
            // [2026-09-23 레이스 수리] 클로즈업 적용을 Start로 지연 — ShowcaseCameraZoom.Start가
            // _targetDistance를 재유도하며 Awake 시점의 검줌 요청을 덮어썼다(QA 확인 라이프사이클 순서).
            // 카메라 줌 컴포넌트는 초기화 전 요청을 보관했다가 자체 Start에서 적용하므로
            // 여기서는 SetMonsterCloseup을 호출하지 않는다(중복 명시 SetInspectionZoom 제거).
            Debug.Log("[TestAnimShowcase] ✅ VARCO 통일 존 18종(클립 17+슬라임 절차 1) / 병사 3모델 / NPC 1명 쇼케이스 설정 완료! [625차]");
            Debug.Log($"[TestAnimShowcase] 몬스터 확대관찰={(_inspectCloseupOnStart ? "ON(Start 적용)" : "OFF")} — F8: 몬스터 배율 전환, PageUp/PageDown: 카메라 줌, Q/E·←/→: 카메라 좌우 회전");

            // [2026-09-23] 런타임 진단 — 최종 매핑/컨트롤러 안정화(2프레임) 후 1회 요약 + 1초 후 본 델타 검증.
            // 프레임마다 반복하지 않는다(노이즈 최소화, Test_11 전용).
            if (_boneDiagnostics)
                StartCoroutine(BoneDiagnosticsRoutine());
        }

        private void Start()
        {
            // [레이스 수리] Awake의 클로즈업 요청을 Start에서 1회 적용 — 카메라 줌 초기화 이후 안전.
            // ShowcaseCameraZoom이 아직 Start 전이면(두 Start 순서는 비결정) 줌 컴포넌트가
            // 요청을 보관했다가 자체 Start 마지막에 기준 거리 확정 후 적용한다.
            if (_inspectCloseupOnStart && !_inspectCloseupActive)
                SetMonsterCloseup(true);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
            {
                bool enabled = !_inspectCloseupActive;
                SetMonsterCloseup(enabled); // 내부에서 _showcaseCameraZoom.SetInspectionZoom 1회 호출(중복 제거)
            }
        }

        private void SetMonsterCloseup(bool enabled)
        {
            _inspectCloseupActive = enabled;
            for (int i = 0; i < _showcaseMonsters.Count; i++)
            {
                Transform monster = _showcaseMonsters[i];
                if (monster == null) continue;
                Vector3 baseScale = _monsterOriginalScales[i];
                monster.localScale = enabled ? baseScale * Mathf.Max(1f, _inspectScale) : baseScale;
            }

            if (_showcaseCameraZoom != null)
                _showcaseCameraZoom.SetInspectionZoom(enabled);

            string modeLabel = _inspectCloseupActive ? "ON" : "OFF";
            string sizeLabel = _inspectCloseupActive ? $"scale×{_inspectScale:F1}" : "원래 크기 복원";
            Debug.Log($"[TestAnimShowcase] 🔎 몬스터 확대관찰 {modeLabel} — {sizeLabel} (F8)");
        }

        private void Log(string msg)
        {
            if (_verbose) Debug.Log(msg);
        }

        // ================================================================
        // 지형 / 라이트 / 스카이박스 / 카메라 (TestAllInOneSetup 패턴)
        // ================================================================

        private void SetupGround()
        {
            if (GameObject.Find("Ground") != null) return;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0, -0.5f, 0);
            ground.transform.localScale = Vector3.one * 100f; // 100x100

            var renderer = ground.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = new Color(0.2f, 0.5f, 0.2f, 1f); // 초록
                mat.SetFloat("_Smoothness", 0f);
                renderer.material = mat;
            }
            Log("[TestAnimShowcase] ✅ Ground 생성 (100x100, 초록)");
        }

        private void SetupLight()
        {
            if (GameObject.Find("Sun Light") == null)
            {
                var lightGO = new GameObject("Sun Light");
                var light = lightGO.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(1f, 0.95f, 0.8f);
                light.intensity = 1.2f;
                light.shadowStrength = 1f;
                light.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            }
            Log("[TestAnimShowcase] ✅ Sun Light 생성 (Directional)");
        }

        private void SetupSkybox()
        {
            if (RenderSettings.skybox == null)
            {
                var skyboxMat = new Material(Shader.Find("Skybox/Procedural"));
                if (skyboxMat != null && skyboxMat.shader != null)
                {
                    skyboxMat.name = "TestSkybox_AnimShowcase";
                    skyboxMat.SetColor("_SkyTint", new Color(0.4f, 0.6f, 0.9f));
                    skyboxMat.SetColor("_GroundColor", new Color(0.5f, 0.5f, 0.5f));
                    skyboxMat.SetFloat("_Exposure", 1.0f);
                    skyboxMat.SetFloat("_AtmosphereThickness", 0.8f);
                    skyboxMat.SetFloat("_SunSize", 0.04f);
                    RenderSettings.skybox = skyboxMat;
                }
            }
            Log("[TestAnimShowcase] ✅ Procedural Skybox 설정");
        }

        /// <summary>고정 탑다운 카메라 — TopDownCameraController 대신 고정 시야(3개 존 한눈에 파악).</summary>
        private void SetupCamera()
        {
            GameObject camGO = GameObject.FindGameObjectWithTag("MainCamera");
            if (camGO == null)
            {
                camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
            }

            Camera cam = camGO.GetComponent<Camera>();
            if (cam == null) cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;

            // 고정 탑다운: (0,28,-20)에서 60° 하향 — 2026-09-22 "캐릭터들 근처로" 요청으로 근접(기존 0,45,-30)
            camGO.transform.position = new Vector3(0f, 28f, -20f);
            camGO.transform.rotation = Quaternion.Euler(60f, 0f, 0f);

            // 줌 (2026-09-22) — 자세 유지 돌리 줌(ShowcaseCameraZoom): 휠 2경로+PageUp/Down+우클릭 드래그
            if (camGO.GetComponent<ShowcaseCameraZoom>() == null)
                camGO.AddComponent<ShowcaseCameraZoom>();

            if (camGO.GetComponent<AudioListener>() == null)
                camGO.AddComponent<AudioListener>();

            Log("[TestAnimShowcase] ✅ 탑다운 카메라 설정 (0,28,-20 / 60°, 근접) + 줌 (4~45m: 휠/PageUp·Down/우클릭 드래그)");
        }

        // ================================================================
        // 공용 유틸: 지면 y (요청대로 SurfaceY 대신 raycast)
        // ================================================================

        private static float GroundY(float x, float z)
        {
            Ray ray = new Ray(new Vector3(x, 60f, z), Vector3.down);
            if (Physics.Raycast(ray, out RaycastHit hit, 200f))
                return hit.point.y;

            // 같은 Awake 프레임 내 생성 콜라이더는 물리 쿼리에 미반영 가능 — Ground 평면 origin(y) 폴백
            GameObject ground = GameObject.Find("Ground");
            if (ground != null) return ground.transform.position.y;
            return 0f;
        }

        /// <summary>모델 bounds 최저점을 targetY로 정렬 (TestTerritoryCombatSetup.GroundModelToY 999~1009행 패턴).</summary>
        private static void GroundModelToY(GameObject model, float targetY)
        {
            if (model == null) return;
            var rends = model.GetComponentsInChildren<Renderer>();
            if (rends == null || rends.Length == 0)
            {
                model.transform.position = new Vector3(model.transform.position.x, targetY, model.transform.position.z);
                return;
            }
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
                b.Encapsulate(rends[i].bounds);
            float bottom = b.min.y;
            model.transform.position += Vector3.up * (targetY - bottom);
        }

        /// <summary>유닛 머리 위 이름 라벨 (TextMesh legacy — TownBuilder 라벨 패턴 + bounds 상단 정렬).</summary>
        private static void AttachLabel(GameObject target, string text, Color color)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;

            var label = new GameObject(target.name + "_Label");
            label.transform.SetParent(target.transform, false);

            float topY = 2.2f;
            var rends = target.GetComponentsInChildren<Renderer>();
            if (rends != null && rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                    b.Encapsulate(rends[i].bounds);
                topY = b.max.y + 0.6f;
            }
            label.transform.position = new Vector3(
                target.transform.position.x, topY, target.transform.position.z);

            var tm = label.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 48;
            tm.characterSize = 0.2f;
            tm.color = color;
        }

        // ================================================================
        // 1-A) 슬라임 전용 스폰 ([625차 통일] — 클립 미보유 특수형 1종) — 통일 존 원행 말미 col8.
        //      ⚠ CreateShowcaseMonster(절차 빌더)를 클립 보유 종에 재사용 금지(모델=VARCO·애니=절차 불일치).
        // ================================================================

        private void SpawnMonsterShowcase()
        {
            int count = MonsterIds.Length;   // [625차] 1종(slime) — 구 절차 존 6종 폐지
            // [625차 통일] 배치 = 통일 존 원행(Z=-35) 말미 col8 — 클립 17종(근행 9+원행 8)과 9+9 대칭.
            // 간격/기준X는 SpawnClipMonsterShowcase와 동일 상수(ClipRowCapacity 기준) 사용.
            float startX = -(ClipRowCapacity - 1) * _monsterSpacing * 0.5f;

            for (int i = 0; i < count; i++)
            {
                MonsterDef def = MonsterDatabase.Get(MonsterIds[i]);
                if (def == null)
                {
                    Debug.LogWarning($"[TestAnimShowcase] ⚠️ MonsterDef '{MonsterIds[i]}' 없음 — 스킵");
                    continue;
                }

                float x = startX + (ClipRowCapacity - 1) * _monsterSpacing;
                Vector3 pos = new Vector3(x, 0f, ClipRowZFar);
                pos.y = GroundY(x, ClipRowZFar);

                GameObject go = CreateShowcaseMonster(def, pos);
                if (go == null) continue;

                // [Phase B 2026-09-23] 몬스터 전용 결정론적 관측 사이클 — 정지(2.5s)→이동(3.0s) 무한 반복.
                // 마리별 스태거(i * 0.55s)를 첫 정지창에 가산해 wanderFeed=0 창 확보 후 순차 출발.
                // 병사/NPC의 ShowcaseWanderDriver는 이 API를 호출하지 않아 기존 랜덤 배회 그대로 유지.
                var monsterWander = go.GetComponent<ShowcaseWanderDriver>();
                if (monsterWander != null)
                    monsterWander.ConfigureInspectionCycle(CycleIdleSeconds, CycleMoveSeconds, i * CycleStaggerStep);

                _showcaseMonsters.Add(go.transform);
                _monsterOriginalScales.Add(go.transform.localScale);
                // [2026-09-23 진단] CreateShowcaseMonster와 동일 판정식으로 계열 라벨 기록(진단 요약용).
                _diagMonsters.Add(new DiagMonster
                {
                    go = go,
                    id = def.id,
                    displayName = def.displayName,
                    family = def.isQuadruped ? "Quadruped"
                           : IsBiped(def.id) ? "Biped"
                           : "Special:" + GetSpecialCreatureType(def.id)
                });

                if (_showLabels)
                    AttachLabel(go, $"몬스터: {def.displayName} / {def.id}", Color.white);
                Log($"[TestAnimShowcase] 🐾 몬스터 {i + 1}/{count}: {def.displayName} ({def.id}) at {pos}");
            }
        }

        private GameObject CreateShowcaseMonster(MonsterDef def, Vector3 position)
        {
            if (def == null) return null;

            GameObject go = null;

            // ① 모델 프리팹 로드 (MonsterSpawner.CreateMonster 486~508행)
            string modelPath = GetMonsterModelPath(def.id);
            if (!string.IsNullOrEmpty(modelPath))
            {
                var modelPrefab = Resources.Load<GameObject>("Models/UserProvided/" + modelPath);
                if (modelPrefab != null)
                    go = Instantiate(modelPrefab, position, Quaternion.identity, transform);
            }

            // 프리미티브 폴백 (CreatePrimitiveMonster 674~710행 — 티어별 Sphere/Capsule/Cube)
            if (go == null)
                go = CreatePrimitiveShowcaseMonster(def, position);

            go.name = "Monster_" + def.id;
            go.tag = "Monster";

            // ② ModelAnimatorAssigner — 3-way 분류 강제 정합(2026-09-22 수리).
            //    자동감지는 익명 리그 isHuman=false → 전원 4족 분기라 2족/특수형과 충돌했다.
            //    Force 계열(RemoveAll+Setup 재실행)로 몬스터 계열당 정확히 하나의 애니 패밀리를 보장한다.
            var assigner = go.GetComponent<ProjectName.Systems.Animation.ModelAnimatorAssigner>();
            if (assigner == null)
                assigner = go.AddComponent<ProjectName.Systems.Animation.ModelAnimatorAssigner>();

            ShowcaseMonitor.MonitorFamily family;
            if (def.isQuadruped)
            {
                assigner.ForceQuadruped(true);   // QuadrupedProceduralLocomotion(+Animation) — 다리 IK 보행
                family = ShowcaseMonitor.MonitorFamily.Quadruped;
            }
            else if (IsBiped(def.id))
            {
                assigner.ForceBiped(true);       // ProceduralAnimationController — 2족 보행(IVelocityProvider 경로)
                family = ShowcaseMonitor.MonitorFamily.Biped;
            }
            else
            {
                var specialType = GetSpecialCreatureType(def.id);
                assigner.ForceSpecialCreature(specialType);
                // ForceSpecialCreature는 RemoveAll 후 신규 부착이라 creatureType를 부착 후 재지정해야 한다.
                var specialCtrl = assigner.SpecialCreatureController;
                if (specialCtrl != null) specialCtrl.creatureType = specialType;
                family = ShowcaseMonitor.MonitorFamily.Special;
            }

            // ③ ShowcaseWanderDriver + SetMonsterId — Player/AnimalAI 없이 자율 배회(걷기/대기 애니 독립 재생).
            //    AnimalAI는 Player 부재 시 Update에서 Idle+속도 0으로 되돌려 전 종 얼어붙는다
            //    (AnimalAI.cs 503~514행). 애니 피드는 드라이버가 ModelAnimatorAssigner가 부착한
            //    컨트롤러(4족 QuadrupedProceduralAnimation / 2족 ProceduralAnimationController)에 수행한다.
            var wander = go.GetComponent<ShowcaseWanderDriver>();
            if (wander == null) wander = go.AddComponent<ShowcaseWanderDriver>();
            wander.SetMonsterId(def.id);

            // ④ ShowcaseMonitor — 본 매핑 성패와 무관하게 움직임을 보증(무변화 감지 → 폴백 호흡).
            //    [P-ANIM6] 관측 본을 추정(SMR bones)이 아닌 실제 구동 본으로 — ProceduralBoneMap 매핑
            //    결과에서 다리 체인 루트(L_Hip/R_Hip/L_HindHip/R_HindHip)와 척추(Spine0)를 추출해 전달.
            //    매핑 0개면 null 전달 → 모니터가 기존 SMR 추정 경로로 폴백한다.
            var monitor = go.GetComponent<ShowcaseMonitor>();
            if (monitor == null) monitor = go.AddComponent<ShowcaseMonitor>();
            monitor.Setup($"{def.displayName} ({def.id})", family, ExtractWatchBones(go));

            // ⑤ 접지 확정 — 물리 경합 제거(2026-09-22 접지 수리).
            //    ModelAnimatorAssigner가 루트에 비키네마틱 Rigidbody를 자동 부착해, 지면 정렬 후에도
            //    중력+콜라이더 잔류 높이가 bounds 정렬을 이기고 뜨거나 파묻히는 문제(사용자 보고).
            //    쇼케이스는 충돌/레이캐스트 요구가 없으므로: 루트 rb 키네마틱 고정(중력 off) + 자식 콜라이더 전부 제거
            //    → ShowcaseWanderDriver의 kinematic 경로(transform.position, y=_groundY 고정)가 정확히 접지 유지.
            var rootRb = go.GetComponent<Rigidbody>();
            if (rootRb != null)
            {
                rootRb.isKinematic = true;
                rootRb.useGravity = false;
            }
            var modelColliders = go.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < modelColliders.Length; c++)
                if (modelColliders[c] != null) Destroy(modelColliders[c]);

            // 접지 — 모델 bounds 최저점을 raycast 지면에 정렬
            GroundModelToY(go, position.y);

            return go;
        }

        // ================================================================
        // 1) VARCO 통일 존 (Z=-25/-35, 9+9=18 — [625차]) — 게임 스폰 경로(클립) 쇼케이스 재현.
        //      [625차 두 존 통일(사용자 지시)] 구 절차 존(Z=-15·6종 구형 모델) 폐지 — 클립 17종+
        //      슬라임(절차·원행 말미 col8) 단일 통일 존. 슬라임 스폰=직후 SpawnMonsterShowcase(슬라임 전용화).
        // ================================================================

        /// <summary>
        /// [622차] VARCO 클립 존 구성 — MonsterClipAnimator.DefIdToSpawnModelPath(17종 고정 계약,
        /// [623차] griffin 추가·표 수정 금지) 전 순회 스폰. 행 배치 결정론화를 위해 키를 ordinal 정렬해
        /// 상위 9종 → Z=-25(근행), 나머지 8종 → Z=-35(원행)에 배치한다(간격=_monsterSpacing 동일).
        /// 스폰 조건: MonsterDatabase 등록분(Get(id) non-null) + 컨트롤러 힌트/GLB 보유분만 —
        /// 부재 종은 경고 1행 후 스킵하고, 전 종 스킵 시 존 자체를 생략한다(스펙 §2 ⑦).
        /// </summary>
        private void SpawnClipMonsterShowcase()
        {
            var ids = new List<string>(ProjectName.Systems.Animation.MonsterClipAnimator.DefIdToSpawnModelPath.Keys);
            ids.Sort(System.StringComparer.Ordinal); // Dictionary 순회 순서 의존 제거 — 행 배치 결정론 고정

            int spawned = 0;
            int skipped = 0;
            float startX = -(ClipRowCapacity - 1) * _monsterSpacing * 0.5f;

            for (int i = 0; i < ids.Count; i++)
            {
                string defId = ids[i];
                MonsterDef def = MonsterDatabase.Get(defId);
                if (def == null)
                {
                    // 등록분(Get(id) 실패) 스킵 — def 미배치분은 여기서 자동 제외된다(스펙 §2).
                    Debug.LogWarning($"[TestAnimShowcase] ⚠️ 클립 존 '{defId}' MonsterDef 미등록 — 스킵");
                    skipped++;
                    continue;
                }

                // 2줄 배치 — 정렬 순서 상위 ClipRowCapacity종 → 근행(Z=-25), 나머지 → 원행(Z=-35).
                // (표 17종 → 9+8 — [624차] 구 8+8 시 17번째(wolf)가 원행 col0과 동일 좌표 겹침 수리)
                int row = Mathf.Min(i / ClipRowCapacity, 1);
                int col = i % ClipRowCapacity;
                float z = row == 0 ? ClipRowZNear : ClipRowZFar;
                float x = startX + col * _monsterSpacing;
                Vector3 pos = new Vector3(x, 0f, z);
                pos.y = GroundY(x, z);

                GameObject go = CreateShowcaseClipMonster(def, pos, i * ClipStaggerStep);
                if (go == null)
                {
                    skipped++;
                    continue;
                }
                spawned++;
                Log($"[TestAnimShowcase] 🎬 클립 존 {spawned}번째: {def.displayName} ({def.id}) at {pos} — 스태거 {i * ClipStaggerStep:0.0}s");
                // [625차 통일] F8 확대관찰 대상 = 통일 존 전체(클립 종 포함).
                _showcaseMonsters.Add(go.transform);
                _monsterOriginalScales.Add(go.transform.localScale);
            }

            if (spawned == 0)
            {
                // 전 종 스킵 시도 존 자체 생략(스펙 §2 ⑦).
                Debug.LogWarning($"[TestAnimShowcase] ⚠️ VARCO 클립 존 스폰 0종 — 존 생략 (스킵 {skipped}종)");
                return;
            }
            Debug.Log($"[TestAnimShowcase] ✅ VARCO 클립 존 구성 완료: {spawned}종 스폰 / 스킵 {skipped}종 (Z={ClipRowZNear}/{ClipRowZFar}, 9+8, 간격 {_monsterSpacing:0.0}m)");
        }

        /// <summary>
        /// [622차] 클립 존 스폰 1종 — 게임 스폰 경로(MonsterSpawner.CreateMonster 470~549행)의 쇼케이스 재현.
        /// ① DefIdToSpawnModelPath → Resources("Models/UserProvided/{path}") GLB 로드(부재 시 null 반환 → 호출부 스킵)
        /// ② ModelAnimatorAssigner AddComponent + ApplyControllerHint(hint) — TryGetControllerHint 성공분만
        ///    (AddComponent Awake가 스폰명 매칭 실패로 절차 경로를 붙인 뒤 Hint 수령 → 클립 경로 재정렬 — 게임 경로 동일)
        /// ③ AnimalAI 미부착 — Player 부재 시 AI가 Idle+속도 0으로 얼어붙고(AnimalAI.cs 503~514행)
        ///    Speed 피드를 0으로 덮어써 walk/run 검증이 불가하므로, Speed 소유권을 ShowcaseClipDriver가 가진다.
        /// ④ ShowcaseMonitor 미부착 — 폴백 호흡이 클립 재생을 가리지 않게 한다(관측 대상=컨트롤러 자체 재생).
        /// ⑤ 접지 블록(절차 존 ⑤ 동일): 루트 rb kinematic+중력 off, 자식 콜라이더 제거, GroundModelToY.
        /// ⑥ 라벨 "{displayName} · VARCO클립" — 씬 라벨 정책(_showLabels)과 동일 게이트.
        /// ⑦ 컨트롤러 부재 종은 스킵+경고 1행 — 클립 존에 절차 애니 폴백이 섞이지 않게 한다.
        /// </summary>
        private GameObject CreateShowcaseClipMonster(MonsterDef def, Vector3 position, float staggerSeconds)
        {
            if (def == null) return null;

            if (!ProjectName.Systems.Animation.MonsterClipAnimator.DefIdToSpawnModelPath.TryGetValue(def.id, out string modelPath))
            {
                Debug.LogWarning($"[TestAnimShowcase] ⚠️ 클립 존 '{def.id}' 스폰 매핑 부재 — 스킵");
                return null;
            }

            // ⑦ 선검증 — 힌트 도출 실패/컨트롤러 부재 종은 절차 폴백 대신 스킵(클립 존 순수성 유지).
            if (!ProjectName.Systems.Animation.MonsterClipAnimator.TryGetControllerHint(def.id, out string hint))
            {
                Debug.LogWarning($"[TestAnimShowcase] ⚠️ 클립 존 '{def.id}' 컨트롤러 힌트 도출 실패 — 스킵");
                return null;
            }
            if (ProjectName.Systems.Animation.MonsterClipAnimator.ResolveController(hint) == null)
            {
                Debug.LogWarning($"[TestAnimShowcase] ⚠️ 클립 존 '{def.id}' 컨트롤러 {hint}_AC 미로드 — 스킵");
                return null;
            }

            // ① GLB 로드 — 게임 스폰 경로와 동일 리소스 키(Resources/Models/UserProvided/{VARCO_*}).
            var modelPrefab = Resources.Load<GameObject>("Models/UserProvided/" + modelPath);
            if (modelPrefab == null)
            {
                Debug.LogWarning($"[TestAnimShowcase] ⚠️ 클립 존 '{def.id}' GLB 미로드: Models/UserProvided/{modelPath} — 스킵");
                return null;
            }

            GameObject go = Instantiate(modelPrefab, position, Quaternion.identity, transform);
            go.name = "Monster_" + def.id;
            go.tag = "Monster";

            // ② 게임 스폰 경로 재현 — Assigner Awake(절차 부착) 후 Hint 수령 → RemoveAll+클립 재설정.
            var assigner = go.GetComponent<ProjectName.Systems.Animation.ModelAnimatorAssigner>();
            if (assigner == null)
                assigner = go.AddComponent<ProjectName.Systems.Animation.ModelAnimatorAssigner>();
            assigner.ApplyControllerHint(hint);

            // ③④ 클립 존 전용 드라이버만 부착 — AnimalAI/ShowcaseMonitor/ShowcaseWanderDriver 미부착.
            //    스태거는 마리별 순차 개시용(i * 0.6s) — Configure(스펙 API)로 전달.
            var driver = go.AddComponent<ShowcaseClipDriver>();
            driver.SetMonsterId(def.id);
            driver.Configure(ClipIdleSeconds, ClipWalkSeconds, ClipRunSeconds, staggerSeconds);

            // ⑤ 접지 블록 — 절차 존 CreateShowcaseMonster ⑤와 동일(물리 경합 제거 → 드라이버 transform 이동이 정확히 접지 유지).
            var rootRb = go.GetComponent<Rigidbody>();
            if (rootRb != null)
            {
                rootRb.isKinematic = true;
                rootRb.useGravity = false;
            }
            var modelColliders = go.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < modelColliders.Length; c++)
                if (modelColliders[c] != null) Destroy(modelColliders[c]);

            // 접지 — 모델 bounds 최저점을 raycast 지면에 정렬
            GroundModelToY(go, position.y);

            // ⑥ 라벨 — 절차 존(흰색)과 시각 구분(하늘색).
            if (_showLabels)
                AttachLabel(go, $"{def.displayName} · VARCO클립", new Color(0.55f, 0.85f, 1f));

            return go;
        }

        /// <summary>
        /// [P-ANIM6] ShowcaseMonitor 관측 본 추출 — ProceduralBoneMap 매핑 결과에서 실제 구동 본
        /// (다리 체인 루트 L_Hip/R_Hip/L_HindHip/R_HindHip + 척추 Spine0)만 골라 Transform 배열로.
        /// [P-ANIM7] 날개(어깨) 본 L_Shoulder/R_Shoulder 추가 — Phase4 라운드의 griffin/manticore
        /// 날개 펄럭 판별용(매핑 시에만 포함되고, 미매핑이면 자동 제외된다).
        /// 매핑 0개면 null — 모니터가 기존 SMR 추정 경로로 폴백한다.
        /// </summary>
        private static Transform[] ExtractWatchBones(GameObject go)
        {
            var boneMap = go.GetComponent<ProceduralBoneMap>();
            if (boneMap == null) return null;

            var roles = new[]
            {
                BoneRole.L_Hip, BoneRole.R_Hip, BoneRole.L_HindHip, BoneRole.R_HindHip, BoneRole.Spine0,
                BoneRole.L_Shoulder, BoneRole.R_Shoulder // [P-ANIM7] 날개(어깨) 본 — 플랩 구동 관측
            };

            List<Transform> bones = null;
            foreach (var role in roles)
            {
                if (!boneMap.Has(role)) continue;
                var bone = boneMap.Get(role);
                if (bone == null) continue;
                if (bones == null) bones = new List<Transform>();
                if (!bones.Contains(bone)) bones.Add(bone);
            }

            return bones != null && bones.Count > 0 ? bones.ToArray() : null;
        }

        private GameObject CreatePrimitiveShowcaseMonster(MonsterDef def, Vector3 position)
        {
            PrimitiveType primitive = def.tier switch
            {
                MonsterTier.Beginner => PrimitiveType.Sphere,
                MonsterTier.Intermediate => PrimitiveType.Capsule,
                MonsterTier.Advanced => PrimitiveType.Cube,
                _ => PrimitiveType.Sphere
            };

            GameObject go = GameObject.CreatePrimitive(primitive);
            go.transform.position = position;
            go.transform.SetParent(transform);

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard")
                    ?? Shader.Find("Diffuse");
                r.material = new Material(shader);
                r.material.color = def.gizmoColor;
            }

            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.isKinematic = true;

            return go;
        }

        /// <summary>2족(사람형) 판정 — MonsterSpawner.IsBiped 599~623행 복사.</summary>
        private static bool IsBiped(string monsterId)
        {
            string[] quadrupedIds = { "wolf", "boar", "deer", "fox", "bear", "slime", "golem", "fire_lizard",
                "salamander", "swamp_croc", "snake", "hedgehog", "griffin", "manticore" };
            string[] specialIds = { "spider", "clam", "spirit", "forest_spirit", "deep_clam", "ice_spider", "bat", "crow", "poison_snake" };

            if (System.Array.Exists(quadrupedIds, id => id == monsterId)) return false;
            if (System.Array.Exists(specialIds, id => id == monsterId)) return false;

            var def = MonsterDatabase.Get(monsterId);
            if (def != null && !def.isQuadruped && !System.Array.Exists(specialIds, id => id == monsterId)) return true;

            return false;
        }

        /// <summary>특수형 크리처 타입 — MonsterSpawner.GetSpecialCreatureType 625~639행 복사.</summary>
        private static ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType GetSpecialCreatureType(string monsterId)
        {
            return monsterId switch
            {
                "spider" or "ice_spider" => ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType.Spider,
                "bat" or "crow" or "poison_snake" => ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType.Spider,
                "clam" or "deep_clam" => ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType.Clam,
                "slime" => ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType.Slime,
                "forest_spirit" => ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType.Spirit,
                "giant_clam" or "deep_clam" => ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType.LargeMonster,
                _ => ProjectName.Systems.Animation.Procedural.SpecialCreatureAnimator.CreatureType.Spider
            };
        }

        /// <summary>
        /// 모델 경로 맵 — MonsterSpawner.GetMonsterModelPath 동기화([625차] 조회 순서 일치:
        /// 클립 표 17종 → 절차 표 6종 → 레거시 *_Rigged 폴백. 기존 복사본은 표 2종 조회 누락 stale —
        /// 구 절차 존이 구형 *_Rigged로 스폰되던 근원).
        /// </summary>
        private static string GetMonsterModelPath(string monsterId)
        {
            if (!string.IsNullOrEmpty(monsterId)
                && ProjectName.Systems.Animation.MonsterClipAnimator.DefIdToSpawnModelPath.TryGetValue(monsterId, out var varcoPath))
                return varcoPath;
            if (!string.IsNullOrEmpty(monsterId)
                && ProjectName.Systems.Animation.MonsterClipAnimator.TryGetProceduralSpawnModelPath(monsterId, out var varcoProcPath))
                return varcoProcPath;
            return monsterId switch
            {
                "rabbit" => "Rabbit_Rigged",
                "wolf" => "Wolf_Rigged",
                "boar" => "Boar_Rigged",
                "deer" => "Deer_Rigged",
                "poison_snake" => "Snake_Rigged",
                "bat" => "Bat_Rigged",
                "giant_rat" => "Big_Mouse_Rigged",
                "crow" => "Crow_Rigged",
                "slime" => "Slime_Rigged",
                "stone_golem" => "Golem_Rigged",
                "fire_lizard" => "Fire_Lizard_Rigged",
                "electric_porcupine" => "Electric_Spine_Hedgehog_Rigged",
                "swamp_croc" => "Swamp_Alligator_Rigged",
                "forest_spirit" => "Wooden Forest Spirit",
                "wild_troll" => "Wild_Troll_Rigged",
                "ogre" => "Swamp_Ogre_Rigged",
                "banshee" => "Banshee_Rigged",
                "griffin" => "Griffon_Rigged",
                "minotaur" => "Minotaur_Rigged",
                "manticore" => "Manticore_Rigged",
                "salamander" => "Salamander_Rigged",
                "shadow_assassin" => "Shadow_Assassin_Rigged",
                _ => ""
            };
        }

        // ================================================================
        // 2) 병사 존 (Z=0, 3모델 각 1명) — TestTerritoryCombatSetup.CreateGuard 805~991행 재현
        // ================================================================

        private void SpawnGuardShowcase()
        {
            // 레벨별 3종: lv1-20 / lv20-40 / lv40-50, 라벨 색으로 구분
            SpawnShowcaseGuard("Guard_Lv1-20", 1, new Vector3(-_guardSpacing, 0f, _guardRowZ), new Color(0.4f, 0.9f, 1f));
            SpawnShowcaseGuard("Guard_Lv20-40", 25, new Vector3(0f, 0f, _guardRowZ), new Color(1f, 0.75f, 0.2f));
            SpawnShowcaseGuard("Guard_Lv40-50", 45, new Vector3(_guardSpacing, 0f, _guardRowZ), new Color(1f, 0.35f, 0.25f));
        }

        private GameObject SpawnShowcaseGuard(string goName, int level, Vector3 pos, Color labelColor)
        {
            string guardName = $"병사 Lv{level}";
            // 접지 — SurfaceY(수식) 대신 raycast 지면 y
            pos.y = GroundY(pos.x, pos.z);

            GameObject guardGO = new GameObject(goName);
            guardGO.transform.position = pos;
            guardGO.tag = "Guard";

            var guard = guardGO.AddComponent<GuardPlaceholder>();
            guard.SetGuardInfo(guardName, level, NationType.East);
            guard.SetRecruited(false);

            // Raycast 히트용 Collider (루트 기준 위쪽 +0.9 볼륨)
            if (guardGO.GetComponent<Collider>() == null)
            {
                var col = guardGO.AddComponent<BoxCollider>();
                col.size = new Vector3(0.6f, 1.8f, 0.6f);
                col.center = new Vector3(0f, 0.9f, 0f);
            }
            if (guardGO.GetComponent<Rigidbody>() == null)
            {
                var rb = guardGO.AddComponent<Rigidbody>();
                rb.useGravity = false;   // 중력 off — 접지 안정화
                rb.isKinematic = true;   // kinematic 고정
                rb.mass = 1f;
            }
            if (guardGO.GetComponent<HitReaction>() == null)
                guardGO.AddComponent<HitReaction>();

            // 헤드 UI (이름+Lv+HP바 — 병사 표준 구성)
            if (guardGO.GetComponent<GuardHeadUI>() == null)
                guardGO.AddComponent<GuardHeadUI>();

            // 캡슐 플레이스홀더 (FBX/GLB 부착 성공 시 제거)
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = goName + "_Visual";
            visual.transform.SetParent(guardGO.transform, false);
            visual.transform.localPosition = new Vector3(0f, 1f, 0f);
            visual.transform.localScale = new Vector3(0.5f, 1f, 0.5f);
            var visRenderer = visual.GetComponent<MeshRenderer>();
            if (visRenderer != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = labelColor;
                visRenderer.material = mat;
            }
            var visCol = visual.GetComponent<Collider>();
            if (visCol != null) DestroyImmediate(visCol);

            // ① FBX 우선 (레벨별 모델) — 애니 보장 경로
            string fbxKey = level >= 40
                ? "Models/UserProvided/fbx/soldier_lv40-50_rigged"
                : level >= 20 ? "Models/UserProvided/fbx/soldier_lv20-40_rigged"
                : "Models/UserProvided/fbx/soldier_lv1-20_rigged";
            string matGlbKey = level >= 40
                ? "Models/UserProvided/Soldier_Lv40-50_Rigged"
                : level >= 20 ? "Models/UserProvided/Soldier_Lv20-40_Rigged"
                : "Models/UserProvided/Soldier_Lv1-20_Rigged";

            var fbxPrefab = Resources.Load<GameObject>(fbxKey);
            GameObject attachedBody = null;

            if (fbxPrefab != null)
            {
                var soldier = Instantiate(fbxPrefab, guardGO.transform);
                soldier.name = goName + "_Body";
                soldier.transform.localPosition = Vector3.zero;
                soldier.transform.localRotation = Quaternion.identity;
                float soldierScale = TerritoryBuilder.NormalizeSoldierHeightFactor(soldier, TerritoryBuilder.SoldierTargetHeight);
                soldierScale *= GuardManager.GetSoldierSizeMultiplier(level);
                soldier.transform.localScale = Vector3.one * soldierScale;

                // 접지 — FBX bounds 최저점을 지면에
                GroundModelToY(soldier, pos.y);

                // 캡슐 시각 제거 + FBX 자식 콜라이더 제거(루트 BoxCollider만 유지) — 원본 패턴 DestroyImmediate
                DestroyImmediate(visual);
                var childColliders = soldier.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < childColliders.Length; i++)
                    DestroyImmediate(childColliders[i]);

                // Animator + SoldierShield_AC
                var anim = soldier.GetComponent<Animator>();
                if (anim == null) anim = soldier.gameObject.AddComponent<Animator>();
                var ctrl = Resources.Load<RuntimeAnimatorController>("Animation/Controllers/SoldierShield_AC");
                if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var driver = guardGO.AddComponent<HumanoidClipDriver>();
                driver.mode = HumanoidClipDriver.DriveMode.Soldier;
                HumanoidClipDriver.CopyMaterialsFromGlb(soldier, matGlbKey);

                Log($"[TestAnimShowcase] ✅ 병사 FBX 부착: {goName} ← {fbxKey}");
                attachedBody = soldier;
            }
            else
            {
                // ② FBX 실패 폴백 → GLB (렌더 보장)
                string glbName = level >= 40 ? "Soldier_Lv40-50_Rigged"
                              : level >= 20 ? "Soldier_Lv20-40_Rigged"
                              : "Soldier_Lv1-20_Rigged";
                var glbPrefab = Resources.Load<GameObject>("Models/UserProvided/" + glbName);
                if (glbPrefab != null)
                {
                    var soldier = Instantiate(glbPrefab, guardGO.transform);
                    soldier.name = goName + "_Body";
                    soldier.transform.localPosition = Vector3.zero;
                    soldier.transform.localRotation = Quaternion.identity;
                    float soldierScaleGlb = TerritoryBuilder.NormalizeSoldierHeightFactor(soldier, TerritoryBuilder.SoldierTargetHeight);
                    soldierScaleGlb *= GuardManager.GetSoldierSizeMultiplier(level);
                    soldier.transform.localScale = Vector3.one * soldierScaleGlb;

                    GroundModelToY(soldier, pos.y);

                    DestroyImmediate(visual);
                    var childColliders = soldier.GetComponentsInChildren<Collider>(true);
                    for (int i = 0; i < childColliders.Length; i++)
                        DestroyImmediate(childColliders[i]);

                    var anim = soldier.GetComponent<Animator>();
                    if (anim == null) anim = soldier.gameObject.AddComponent<Animator>();
                    var ctrl = Resources.Load<RuntimeAnimatorController>("Animation/Controllers/SoldierShield_AC");
                    if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                    var driver = guardGO.AddComponent<HumanoidClipDriver>();
                    driver.mode = HumanoidClipDriver.DriveMode.Soldier;

                    Debug.LogWarning($"[TestAnimShowcase] ⚠️ 병사 GLB 폴백 부착: {goName} ← {glbName}");
                    attachedBody = soldier;
                }
            }

            if (attachedBody == null)
                Debug.LogWarning($"[TestAnimShowcase] ⚠️ 병사 GLB/FBX 모두 미로드 — 캡슐 유지: {goName}");

            // [2026-09-22] FBX 임포트 자세 자동 교정 — 영상 실측(테스트 41): lv40-50 FBX가 180° 뒤집힌 채
            // 스폰(머리뼈.y < 발뼈.y). FBX 파일별 임포트 방향이 상이한 케이스를 스폰 시 자동 판별·교정한다.
            if (attachedBody != null)
            {
                Transform headBone = null, footBone = null;
                foreach (var t in attachedBody.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (headBone == null && (n.Contains("Head") || n.Contains("head"))) headBone = t;
                    if (footBone == null && (n.Contains("Foot") || n.Contains("foot") || n.Contains("Toe"))) footBone = t;
                    if (headBone != null && footBone != null) break;
                }
                if (headBone != null && footBone != null && headBone.position.y < footBone.position.y)
                {
                    attachedBody.transform.localRotation = Quaternion.Euler(180f, 0f, 0f) * attachedBody.transform.localRotation;
                    GroundModelToY(attachedBody, pos.y);
                    Debug.LogWarning($"[TestAnimShowcase] ⚠️ {goName} FBX가 뒤집힌 자세(head.y < foot.y) — 180° 자동 교정 적용");
                }
            }

            // [2026-09-22] 큰 병사(lv40-50) 어깨 말림 보정 — 어깨 본(Shoulder)에 피치 오프셋 적용.
            // 인스펙터 _bigGuardShoulderPitch로 방향/강도 조정(0=무효).
            if (level >= 40 && attachedBody != null && Mathf.Abs(_bigGuardShoulderPitch) > 0.01f)
            {
                int adjusted = 0;
                foreach (var t in attachedBody.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.Contains("Shoulder"))
                    {
                        t.localRotation = Quaternion.Euler(_bigGuardShoulderPitch, 0f, 0f) * t.localRotation;
                        adjusted++;
                    }
                }
                if (adjusted > 0)
                    Log($"[TestAnimShowcase] 어깨 보정 적용: {goName} Shoulder×{adjusted} pitch={_bigGuardShoulderPitch}°");
            }

            // [2026-09-22] 병사 배회 — HumanoidClipDriver(Soldier 모드)가 위치 델타로 Speed를 계산하므로
            // 이동시키기만 하면 걷기/대기 클립이 자동 전환된다(플레이어와 동일 클립 경로).
            var guardWander = guardGO.GetComponent<ShowcaseWanderDriver>();
            if (guardWander == null) guardWander = guardGO.AddComponent<ShowcaseWanderDriver>();
            guardWander.SetClipDriven(true);

            // 가시성 관측자 — 휴머노이드 클립 경로는 폴백 미적용(관측+경고만)
            var monitor = guardGO.GetComponent<ShowcaseMonitor>();
            if (monitor == null) monitor = guardGO.AddComponent<ShowcaseMonitor>();
            monitor.Setup(guardName, ShowcaseMonitor.MonitorFamily.HumanoidClip);

            if (_showLabels)
                AttachLabel(guardGO, $"병사 Lv{level}", labelColor);
            return guardGO;
        }

        // ================================================================
        // 3) NPC 존 (Z=15, 1명 — 영주) — TerritoryNPCSpawner.SpawnNPC 93~250행 재현
        // ================================================================

        private void SpawnNpcShowcase()
        {
            int count = NpcKeys.Length;
            float startX = -(count - 1) * _npcSpacing * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float x = startX + i * _npcSpacing;
                Vector3 pos = new Vector3(x, 0f, _npcRowZ);
                pos.y = GroundY(x, _npcRowZ);

                GameObject npcGO = CreateShowcaseNpc(NpcKeys[i], NpcGlbKeys[i], NpcNames[i], pos);
                if (npcGO == null) continue;

                if (_showLabels)
                    AttachLabel(npcGO, $"NPC: {NpcNames[i]}", Color.white);
                Log($"[TestAnimShowcase] 🧍 NPC {i + 1}/{count}: {NpcNames[i]} ({NpcKeys[i]}) at {pos}");
            }
        }

        private GameObject CreateShowcaseNpc(string aliasKey, string glbKey, string npcName, Vector3 position)
        {
            GameObject npcGO = new GameObject("NPC_" + aliasKey);
            npcGO.transform.position = position;

            // GLB 모델 로드 (RuntimeModelLoader alias — 소문자 키)
            if (RuntimeModelLoader.TryGetModel(aliasKey, out var npcModel) && npcModel != null)
            {
                bool fbxOk = false;
                try
                {
                    fbxOk = TryAttachSoldierHumanoidBody(npcGO, npcName, glbKey);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[TestAnimShowcase] ⚠️ NPC '{npcName}' FBX 교체 예외 — GLB 폴백: {ex.Message}");
                    fbxOk = false;
                }

                if (fbxOk)
                {
                    // FBX 골격 교체 성공 — 접지만 보정
                    GroundModelToY(npcGO, position.y);
                    AttachShowcaseNpcMonitor(npcGO, npcName);
                    return npcGO;
                }

                // 기존 GLB 경로 폴백 — ForceBiped 프로시저럴 (TerritoryNPCSpawner 139~146행)
                var instance = Instantiate(npcModel, npcGO.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                var assigner = instance.AddComponent<ProjectName.Systems.Animation.ModelAnimatorAssigner>();
                assigner.ForceBiped(true);
                GroundModelToY(npcGO, position.y);
                AttachShowcaseNpcMonitor(npcGO, npcName);
                return npcGO;
            }

            // GLB 미로드 — 프리미티브 폴백 (TerritoryNPCSpawner 149~170행 단순화)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(npcGO.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            var bodyRend = body.GetComponent<MeshRenderer>();
            if (bodyRend != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = new Color(0.85f, 0.75f, 0.6f);
                bodyRend.material = mat;
            }
            var bodyCol = body.GetComponent<Collider>();
            if (bodyCol != null) Destroy(bodyCol);

            Debug.LogWarning($"[TestAnimShowcase] ⚠️ NPC GLB 미로드 — 프리미티브 폴백: {npcName} ({aliasKey})");
            AttachShowcaseNpcMonitor(npcGO, npcName);
            return npcGO;
        }

        /// <summary>NPC 가시성 관측자 + 배회 부착 — HumanoidClip 계열(폴백 미적용, 관측+경고만).</summary>
        private static void AttachShowcaseNpcMonitor(GameObject npcGO, string npcName)
        {
            // [2026-09-22] NPC 배회 — 병사와 동일: 이동 → HumanoidClipDriver Speed → 걷기/대기 클립.
            var wander = npcGO.GetComponent<ShowcaseWanderDriver>();
            if (wander == null) wander = npcGO.AddComponent<ShowcaseWanderDriver>();
            wander.SetClipDriven(true);

            var monitor = npcGO.GetComponent<ShowcaseMonitor>();
            if (monitor == null) monitor = npcGO.AddComponent<ShowcaseMonitor>();
            monitor.Setup($"NPC: {npcName}", ShowcaseMonitor.MonitorFamily.HumanoidClip);
        }

        /// <summary>
        /// NPC 본체를 병사 Humanoid FBX 골격으로 교체 — TerritoryNPCSpawner.TryAttachSoldierHumanoidBody 195~250행 패턴 복사.
        /// FBX(soldier_lv1-20) + SoldierShield_AC + HumanoidClipDriver(Soldier) + NPC GLB 재질 이식.
        /// 성공 true / 실패 null 반환(호출부 GLB 폴백).
        /// </summary>
        private static bool TryAttachSoldierHumanoidBody(GameObject npcGO, string npcName, string glbAliasKey)
        {
            var fbxPrefab = Resources.Load<GameObject>("Models/UserProvided/fbx/soldier_lv1-20_rigged");
            if (fbxPrefab == null)
            {
                Debug.LogWarning("[TestAnimShowcase] 병사 Humanoid FBX 미로드 — GLB 폴백 대상");
                return false;
            }

            var fbxBody = Instantiate(fbxPrefab, npcGO.transform);
            fbxBody.name = npcName + "_Body";
            fbxBody.transform.localPosition = Vector3.zero;
            fbxBody.transform.localRotation = Quaternion.identity;
            fbxBody.transform.localScale = Vector3.one;

            // FBX 하위 Collider 전부 제거
            var cols = fbxBody.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) DestroyImmediate(cols[i]);
            }

            // Animator + SoldierShield_AC
            var anim = fbxBody.GetComponent<Animator>();
            if (anim == null) anim = fbxBody.AddComponent<Animator>();
            var ctrl = Resources.Load<RuntimeAnimatorController>("Animation/Controllers/SoldierShield_AC");
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // 병사 모드 드라이버 (NPC 루트에 부착 — 걷기/대기)
            var driver = npcGO.AddComponent<HumanoidClipDriver>();
            driver.mode = HumanoidClipDriver.DriveMode.Soldier;

            // NPC GLB 재질 이식(외형 유지) — [2026-09-22] UV 미스매치 시 귀족색 틴트 폴백(깨진 메시 방지)
            HumanoidClipDriver.CopyMaterialsFromGlb(fbxBody, "Models/UserProvided/" + glbAliasKey, new Color(0.70f, 0.62f, 0.86f, 1f));

            LogStatic($"[TestAnimShowcase] ✅ NPC Humanoid FBX 부착: {npcName} (SoldierShield_AC+드라이버, 재질={glbAliasKey})");
            return true;
        }

        // ================================================================
        // 4) 런타임 진단 로그 (Test_11 전용, 2026-09-23)
        //    Force*/재초기화·ShowcaseWanderDriver.Start 지연 연결이 모두 안정된 뒤
        //    최종 ProceduralBoneMap/컨트롤러 상태를 1회 요약 + 1초 후 본 델타 검증.
        // ================================================================

        /// <summary>진단 대상 몬스터 기록 — SpawnMonsterShowcase에서 채운다.</summary>
        private sealed class DiagMonster
        {
            public GameObject go;
            public string id;
            public string displayName;
            public string family;
        }

        /// <summary>진단 대상 본 롤 — 좌/우 앞다리·뒷다리 체인 + 어깨(날개) + 척추/머리.</summary>
        private static readonly BoneRole[] DiagRoles =
        {
            BoneRole.L_Hip, BoneRole.L_Knee, BoneRole.L_Ankle, BoneRole.L_Foot,
            BoneRole.R_Hip, BoneRole.R_Knee, BoneRole.R_Ankle, BoneRole.R_Foot,
            BoneRole.L_HindHip, BoneRole.L_HindKnee, BoneRole.L_HindAnkle, BoneRole.L_HindFoot,
            BoneRole.R_HindHip, BoneRole.R_HindKnee, BoneRole.R_HindAnkle, BoneRole.R_HindFoot,
            BoneRole.L_Shoulder, BoneRole.R_Shoulder,
            BoneRole.Spine0, BoneRole.Head,
        };

        /// <summary>기동 2프레임 대기 → 몬스터별 최종 매핑/드라이버 요약 1회 → 1초 후 본 델타 1회 검증.</summary>
        private System.Collections.IEnumerator BoneDiagnosticsRoutine()
        {
            yield return null; // Force 계열 재부착(ModelAnimatorAssigner.SetupAnimationSystem) 완료 프레임
            yield return null; // ShowcaseWanderDriver.Start → 컨트롤러 지연 연결/보행 프로필 프레임

            DiagMonster[] monsters = _diagMonsters.ToArray();
            List<Transform>[] bonesBefore = new List<Transform>[monsters.Length];
            Quaternion[][] rotBefore = new Quaternion[monsters.Length][];
            Vector3[][] lposBefore = new Vector3[monsters.Length][];

            for (int i = 0; i < monsters.Length; i++)
            {
                if (monsters[i].go == null) continue;
                LogMonsterDiagnostics(i, monsters[i]);
                bonesBefore[i] = CollectDiagBones(monsters[i].go, out rotBefore[i], out lposBefore[i]);
            }

            yield return new WaitForSeconds(1f);

            // 본델타 검증 — 대표 본이 실제로 구동되는지 1회 비교(경계: 1초 내 idle이면 무변화 가능)
            // [2026-09-23] world position → localRotation(+localPosition) 델타로 변경:
            // ShowcaseWanderDriver가 루트를 이동시키면 자식 본 world position이 함께 이동해
            // 무애니메이션(false positive)이 발생하므로, 매핑 롤 기준 localRotation 델타를 우선 판정.
            // 일부 gait(보행)는 본을 주로 회전시키므로 localRotation이 더 민감하고 정확함.
            for (int i = 0; i < monsters.Length; i++)
            {
                if (monsters[i].go == null || bonesBefore[i] == null) continue;
                List<Transform> bones = bonesBefore[i];
                int moved = 0; float maxDelta = 0f; string maxBone = "-";
                for (int b = 0; b < bones.Count; b++)
                {
                    if (bones[b] == null) continue;
                    float dRot = Quaternion.Angle(rotBefore[i][b], bones[b].localRotation);
                    float dPos = Vector3.Distance(lposBefore[i][b], bones[b].localPosition);
                    float d = Mathf.Max(dRot, dPos);
                    if (d > 0.001f) moved++;
                    if (d > maxDelta) { maxDelta = d; maxBone = bones[b].name; }
                }
                if (moved > 0)
                    Debug.Log($"[ShowcaseDiag] Δ1s {monsters[i].id}: 매핑 롤 애니메이션 변화 확인 — {moved}/{bones.Count} 본 변화(회전 기준), maxRotΔ={maxDelta:F1}° ({maxBone})");
                else
                    Debug.LogWarning($"[ShowcaseDiag] Δ1s {monsters[i].id}: ⚠️ 매핑 롤 애니메이션 무변화({bones.Count}개, localRotation 기준) — idle 상태이거나 드라이버/매핑 확인 필요");
            }
        }

        /// <summary>몬스터 1마리 최종 상태 요약 — 계열/isHuman/드라이버/보행 + 롤→본 매핑과 계층·위치·회전.</summary>
        private static void LogMonsterDiagnostics(int index, DiagMonster m)
        {
            GameObject go = m.go;
            var boneMap = go.GetComponent<ProceduralBoneMap>();
            var animator = go.GetComponentInChildren<Animator>();
            var wander = go.GetComponent<ShowcaseWanderDriver>();
            var quad = go.GetComponent<QuadrupedProceduralAnimation>();
            var biped = go.GetComponent<ProceduralAnimationController>();
            var special = go.GetComponent<SpecialCreatureAnimator>();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[ShowcaseDiag] #{index + 1} {m.displayName} ({m.id}) family={m.family}" +
                          $" isHuman={(animator != null ? animator.isHuman.ToString() : "Animator없음")}" +
                          $" map={(boneMap != null ? boneMap.AllBones.Count : 0)}bones");

            // 활성 구동 드라이버/컨트롤러 + 보행 상태(속도/접지/gait)
            if (quad != null)
            {
                var loco = quad.LocomotionModule;
                string gait = loco != null ? loco.CurrentGait.ToString() : "-";
                sb.AppendLine($"  driver=QuadrupedProceduralAnimation speed={quad.CurrentSpeed:F2}m/s grounded={quad.IsGrounded} gait={gait}" +
                              $" wanderFeed={(wander != null ? wander.CurrentSpeed : 0f):F2}m/s");
            }
            if (biped != null)
            {
                string state = biped.StateMachine != null ? biped.StateMachine.CurrentState.ToString() : "-";
                sb.AppendLine($"  driver=ProceduralAnimationController speed={biped.CurrentSpeed:F2}m/s grounded={biped.IsGrounded} state={state}" +
                              $" wanderFeed={(wander != null ? wander.CurrentSpeed : 0f):F2}m/s");
            }
            if (special != null)
                sb.AppendLine($"  driver=SpecialCreatureAnimator(self) creatureType={special.creatureType}");
            if (quad == null && biped == null && special == null)
                sb.AppendLine("  driver=없음(프리미티브 폴백 또는 미부착)");

            // 최종 롤→본 매핑 + 계층(부모)/월드·로컬 위치/회전 — 실구동 본 기준
            List<string> unmapped = null;
            if (boneMap == null)
            {
                sb.AppendLine("  ProceduralBoneMap 없음");
            }
            else
            {
                for (int r = 0; r < DiagRoles.Length; r++)
                {
                    BoneRole role = DiagRoles[r];
                    Transform bone = boneMap.Get(role);
                    if (bone == null)
                    {
                        if (unmapped == null) unmapped = new List<string>();
                        unmapped.Add(role.ToString());
                        continue;
                    }
                    sb.AppendLine($"  {role} → {bone.name} (parent={(bone.parent != null ? bone.parent.name : "null")})" +
                                  $" W{bone.position:F1} LP{bone.localPosition:F2}" +
                                  $" WR{bone.rotation.eulerAngles:F0}° LR{bone.localRotation.eulerAngles:F0}°");
                }
                if (unmapped != null)
                    sb.AppendLine($"  unmapped: {string.Join(",", unmapped)}");
            }

            Debug.Log(sb.ToString());
        }

        /// <summary>진단 대상 본 수집 — DiagRoles 순서 고정(델타 비교 인덱스 정합) + localRotation/localPosition 시작 스냅샷.</summary>
        private static List<Transform> CollectDiagBones(GameObject go, out Quaternion[] rotations, out Vector3[] localPositions)
        {
            rotations = null;
            localPositions = null;
            var boneMap = go.GetComponent<ProceduralBoneMap>();
            if (boneMap == null) return null;

            List<Transform> bones = new List<Transform>();
            for (int r = 0; r < DiagRoles.Length; r++)
            {
                Transform bone = boneMap.Get(DiagRoles[r]);
                if (bone != null) bones.Add(bone);
            }
            if (bones.Count == 0) return null;

            rotations = new Quaternion[bones.Count];
            localPositions = new Vector3[bones.Count];
            for (int i = 0; i < bones.Count; i++)
            {
                rotations[i] = bones[i].localRotation;
                localPositions[i] = bones[i].localPosition;
            }
            return bones;
        }

        private static void LogStatic(string msg)
        {
            Debug.Log(msg);
        }
    }
}
