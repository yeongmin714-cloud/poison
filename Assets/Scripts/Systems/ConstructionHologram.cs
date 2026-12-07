using System.Collections.Generic;
using ProjectName.Core.Data;
using ProjectName.Core.Utils;
using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [IMPL-A 104차 F1] 건설 홀로그램 배치 시스템.
    /// Handles the ghost root placement flow:
    /// - BeginPlacement(blueprintId) -> spawns primitive hologram based on recipe.
    /// - LateUpdate: tracks XZ mouse position, snaps Y to Terrain height + 1.
    /// - Left Click: Resolves territory, attempts TryPlace. Success -> Confirmed pulse. Fail -> Toast + Following.
    /// - Esc: Cancels placement.
    /// </summary>
    public class ConstructionHologram : MonoBehaviour
    {
        public static ConstructionHologram Instance { get; private set; }
        // [105차 A] 결함1 — 게이트 = 배치 중(Following)에만. 구 판정(!= Inactive)은 Confirmed(시공 중)까지
        // 활성으로 취급해 시공 45~150초 동안 이동 명령(CommandMarker.Spawn/RTSCommandSystem)이 전면 차단됐다.
        public static bool IsPlacementActive => Instance != null && Instance._mode == PlacementMode.Following;

        /// <summary>Systems→UI 순환참조 회피용 토스트 요청 브리지 — UI(ConstructionWindowUTK)가 구독해 UTKToastService로 라우팅.</summary>
        public static event System.Action<string> ToastRequested;

        private enum PlacementMode
        {
            Inactive,
            Following,
            Confirmed
        }

        private PlacementMode _mode = PlacementMode.Inactive;
        private string _blueprintId;

        // [105차 A 결함2 → 166차 A 목록화] 확정(Confirm) 성공 시점의 설계도/위치/고스트를 건별 기록한다.
        // 구 단일 스칼라 기록은 복수 동시 시공을 지원하지 못했고, 신규 배치 시작(StartPlacementInternal
        // 자식 전수 Destroy)이 시공 중 Confirmed 홀로그램을 파괴하는 근원이었다(166차 진단).
        // StructureCompleted 수신 시 이 목록에서 매칭 건(blueprintId 일치 + pos ε0.5m)의 ghost만 파괴한다.
        private readonly List<ConfirmedRecord> _confirmedRecords = new List<ConfirmedRecord>();

        /// <summary>
        /// [166차 A] Confirmed 보존 루트 — Following 커서 추적 루트(_ghostRoot)와 분리된 컨테이너.
        /// Confirm 성공 시 Following 고스트를 여기로 이동(월드 좌표 유지)해 제자리 고정한다
        /// → LateUpdate 커서 이동 대상 제외 + 신규 배치 시작의 Following 전수 Destroy 범위 밖.
        /// </summary>
        private GameObject _confirmedRoot;

        /// <summary>[166차 A] 확정 홀로그램 건별 기록 — 완료 이벤트 매칭 소비 대상(해당 ghost 파괴).</summary>
        private readonly struct ConfirmedRecord
        {
            public readonly string BlueprintId;
            public readonly Vector3 Pos;
            public readonly GameObject Ghost;

            public ConfirmedRecord(string blueprintId, Vector3 pos, GameObject ghost)
            {
                BlueprintId = blueprintId;
                Pos = pos;
                Ghost = ghost;
            }
        }

        // [105차 A] 결함6 — 시공 중 Esc 무시 로그 1회성 스팸 방지 플래그(배치 시작/취소 시 리셋).
        private bool _escIgnoreLogged;
        // [166차 A] Following(커서 추적) 전용 고스트 루트 — Confirmed 고스트는 보존 루트 소속(분리 계약).
        private GameObject _ghostRoot;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private float _inputCooldown = 0.25f;

        // Colors for hologram tint
        private static readonly Color ValidColor = new Color(0.35f, 0.9f, 1f);
        private static readonly Color InvalidColor = new Color(1f, 0.25f, 0.25f);

        // [259차] 블루프린트별 홀로그램 GLB 원장 — 로우폴리 프리뷰(기본 도형 대체, 사용자 요구).
        // 로드 실패 시 [170차 P1] 실물 형태 패리티 → 프리미티브 자리표시자 순 폴백(기존 계약 유지).
        private static readonly Dictionary<string, string> BlueprintHologramGlbIds = new Dictionary<string, string>
        {
            { "bp_wall", "palisade-wall-621e29" },
            { "bp_gate", "camp-gate-2de13f" },
            { "bp_tower", "signal-beacon-tower-9c0d1a" },
            { "bp_watchtower", "splay-leg-lookout-tower-6fae7e" },
            { "bp_warehouse_ext", "oak-barrel-b65311" },
            { "bp_stable", "open-stable-dbf2d5" },
            { "bp_smithy", "blacksmith-forge-09fa85" },
            { "bp_garden", "pastel-flowering-plant-d16a03" },
            { "bp_traininghall", "straw-training-dummy-64eeb4" },
            { "bp_forge", "upgradeable-assembly-workbench-a18ff3" },
            { "bp_alchemy", "bubbling-tripod-cauldron-124e15" },
            { "bp_cooking", "campfire-cooking-grate-884d56" },
            { "bp_restaurant", "market-stall-94937d" },
            { "bp_barracks", "soldiers-tent-4bd5b9" },
        };

        // [후속] 고스트 초기 스폰 전방 거리(m) — 첫 지면 히트 전 원점 고정 체감 완화용 선배치 거리.
        private const float GhostInitialSpawnForwardDistance = 3f;

        /// <summary>
        /// Initializes the hologram placement mode. Creates a ghost root if it doesn't exist.
        /// </summary>
        public static void BeginPlacement(string blueprintId)
        {
            if (Instance == null)
            {
                var go = new GameObject("ConstructionHologram_Root");
                Instance = go.AddComponent<ConstructionHologram>();
            }

            if (Instance != null)
            {
                Instance.StartPlacementInternal(blueprintId);
            }
        }

        private void StartPlacementInternal(string blueprintId)
        {
            if (string.IsNullOrEmpty(blueprintId) || !BlueprintData.TryGet(blueprintId, out var def)) return;

            _blueprintId = blueprintId;
            _mode = PlacementMode.Following;
            _inputCooldown = 0.25f; // Prevent instant confirm from the triggering UI click
            // [166차 A] 신규 배치 시작은 Confirmed(시공 중) 홀로그램을 파괴하지 않는다 — 구 "이전 확정
            // 기록 무효화" 리셋이 신규 배치 시작과 동시에 시공 중 홀로그램을 소실시켰다(166차 진단 근원).
            // 확정 기록 목록과 Confirmed 보존 루트는 본 경로에서 무손상이며, 각 홀로그램의
            // 소멸 시점은 완료 이벤트 매칭 파괴(OnStructureCompletedForDestroy)만이 결정한다.
            _escIgnoreLogged = false;

            if (_ghostRoot == null)
            {
                _ghostRoot = new GameObject("Hologram_Ghost");
                _ghostRoot.transform.SetParent(transform, false);
            }
            _ghostRoot.SetActive(true);

            // Clear previous ghosts — [166차 A] Following 루트 한정(Confirmed 고스트는 별도 보존 루트
            // 소속이라 이 Destroy 루프가 닿지 않는다).
            foreach (Transform child in _ghostRoot.transform)
            {
                Destroy(child.gameObject);
            }
            _renderers.Clear();

            // Build recipe based on effectId/id (Simulated 5-recipe mapping)
            BuildHologramPrimitives(def);

            foreach (var r in _renderers)
            {
                SetHologramMaterial(r);
            }

            // [105차 A] 결함4 — 고스트 콜라이더 전부 비활성화(Following/Confirmed 공통, 생성 직후 1회면 충분).
            DisableGhostColliders();

            // [후속] 고스트 초기 스폰 — 첫 지면 히트 전 위치를 카메라 전방로 선배치(원점 고정 체감 완화).
            // 커서가 화면 한가운데 있지 않은 동안에도 고스트가 시야 앞 육안 확인 가능. Camera.main 부재 시
            // 기존 원점 유지(무카메라 LateUpdate 추적도 정지 — 원점이 유일한 합리 기본값).
            if (_ghostRoot != null && Camera.main != null)
            {
                Transform camT = Camera.main.transform;
                _ghostRoot.transform.position = camT.position + camT.forward * GhostInitialSpawnForwardDistance;
            }
        }

        private void BuildHologramPrimitives(BlueprintData.BlueprintDef def)
        {
            // [170차 P1] 실물 형태 패리티 — 시각 소스가 있는 설계도는 실물 빌더의 시각 파트를 그대로 공유한다
            // (단일 소스 계약 — 실물 형태 변경이 홀로그램에 자동 반영). 색은 기존 홀로그램 계약(유효/무효 틴트)이 덮는다.
            GameObject shape = null;
            // [259차] 블루프린트별 홀로그램 GLB 원장 우선 — 로드 실패 시 실물 빌더 패리티 → 자리표시자 폴백(기존 계약 유지).
            if (shape == null) shape = TryBuildHologramGlbShape(def);
            if (def.id == RestaurantPropBuilder.RestaurantBlueprintId)
            {
                shape = RestaurantPropBuilder.BuildHologramVisual(def.id, NationType.East);   // 형태는 nation 무관 — 홀로그램 틴트가 덮임
            }
            else if (FacilityPropBuilder.IsFacilityBlueprintId(def.id))
            {
                shape = FacilityPropBuilder.BuildHologramVisual(def.id, NationType.East);
            }

            if (shape != null)
            {
                shape.name = "Hologram_Shape";
                shape.transform.SetParent(_ghostRoot.transform, false);
                foreach (var r in shape.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null) _renderers.Add(r);
                }

                // 부지 표시 — 기존 footprint 바닥판 유지 계약([170차 확인2] 사용자 기본값 확정).
                var baseGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseGo.name = "Hologram_Footprint";
                baseGo.transform.SetParent(_ghostRoot.transform, false);
                baseGo.transform.localScale = new Vector3(def.footprintRadius * 2f, 0.2f, def.footprintRadius * 2f);
                var br = baseGo.GetComponent<Renderer>();
                if (br != null) _renderers.Add(br);

                // [203차] 프로젝션 레이 VFX — shape 성공 경로 전용(폴백 자리표시자 경로 미적용).
                // ghostRoot 하위 소속 → 접지 이동·소멸(StructureCompleted) 자동 추종. 로드 실패 시 조용한 no-op.
                var vfxPrefab = Resources.Load<GameObject>("Holograms/HologramVFX");
                if (vfxPrefab != null)
                {
                    var vfxGo = Object.Instantiate(vfxPrefab, _ghostRoot.transform, false);
                    vfxGo.name = "Hologram_VFX";
                    vfxGo.transform.localPosition = Vector3.zero;
                    vfxGo.transform.localScale = Vector3.one * Mathf.Max(1f, def.footprintRadius / 2.5f);
                }
                return;
            }

            // [170차 P1] 시각 소스 없는 설계도(건설창 미제공 레거시 정의) — 기존 자리표시자 유지(방어 경로 계약).
            var baseGo2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseGo2.name = "Hologram_Footprint";
            baseGo2.transform.SetParent(_ghostRoot.transform, false);
            baseGo2.transform.localScale = new Vector3(def.footprintRadius * 2f, 0.2f, def.footprintRadius * 2f);
            var r2 = baseGo2.GetComponent<Renderer>();
            if (r2 != null) _renderers.Add(r2);

            // Constructing a basic vertical ghost to signify the structure
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "Hologram_Pillar";
            pillar.transform.SetParent(_ghostRoot.transform, false);
            pillar.transform.localPosition = new Vector3(0f, 1f, 0f);
            pillar.transform.localScale = new Vector3(def.footprintRadius * 0.5f, 2f, def.footprintRadius * 0.5f);
            var pr = pillar.GetComponent<Renderer>();
            if (pr != null) _renderers.Add(pr);
        }

        /// <summary>
        /// [259차] 블루프린트별 홀로그램 GLB 프리뷰 — 매핑 원장 우선 경로.
        /// 로드 실패(매핑 부재/리소스 null) 시 null 반환 → 실물 빌더 패리티 → 프리미티브 폴백.
        /// 스케일은 3축 max 기준 균일 정규화(수평축 단독 정규화는 종횡비 곱셈으로 높이 폭증 — 실측 함정 회피),
        /// 정규화 후 renderer bounds min.y를 루트 원점(지면)에 접지.
        /// </summary>
        /// <summary>
        /// [266차] 완성물 GLB 공용 로더 — 홀로그램 원장(블루프린트별 GLB)과 동일 에셋을 실물 완성물에 재사용.
        ///  사용자 지시: "크래프트 건물 완성시 홀로그램과 같은 건물이 지어져야" — BuildVisual 큐브 폴백 승격.
        ///  홀로그램 틴트/머티리얼 미적용(실물 렌더 — CreateHologramAssetMaterial 경로 비경유).
        ///  정규화: 3축 max 균일(TryBuildHologramGlbShape 동일 수식) + min.y 접지(groundPos 기준).
        ///  로드 실패(매핑 부재/리소스 null) 시 null 반환 — 호출부 기존 폴백 유지.
        /// </summary>
        public static GameObject LoadCompletedBlueprintGlb(string blueprintId, Vector3 groundPos, float footprintRadius)
        {
            if (string.IsNullOrEmpty(blueprintId)) return null;
            if (!BlueprintHologramGlbIds.TryGetValue(blueprintId, out var glbId) || string.IsNullOrEmpty(glbId)) return null;
            var prefab = Resources.Load<GameObject>($"Models/Polyfork/{glbId}");
            if (prefab == null)
            {
                Debug.Log($"[266차] 완성물 GLB 로드 실패 — 폴백 위임: {blueprintId} → {glbId}");
                return null;
            }
            var go = Object.Instantiate(prefab);
            go.name = "Structure_GLB";
            go.transform.position = groundPos;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return go;
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            float maxAxis = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (maxAxis > 0.0001f)
                go.transform.localScale = go.transform.localScale * ((footprintRadius * 2f * 0.9f) / maxAxis);

            var grounded = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) grounded.Encapsulate(renderers[i].bounds);
            float dy = grounded.min.y - groundPos.y;
            go.transform.position = new Vector3(groundPos.x, groundPos.y - dy, groundPos.z);
            Debug.Log($"[266차] 완성물 GLB 스폰: {blueprintId} → {glbId} (bounds {grounded.size})");
            return go;
        }

        private GameObject TryBuildHologramGlbShape(BlueprintData.BlueprintDef def)
        {
            if (string.IsNullOrEmpty(def.id)) return null;   // BlueprintDef는 구조체 — null 비교 불가(CS0019)
            if (!BlueprintHologramGlbIds.TryGetValue(def.id, out var glbId) || string.IsNullOrEmpty(glbId)) return null;

            var prefab = Resources.Load<GameObject>($"Models/Polyfork/{glbId}");
            if (prefab == null)
            {
                Debug.Log($"[259차] 홀로그램 GLB 로드 실패 — 폴백 경로로 위임: {def.id} → {glbId}");
                return null;
            }

            var go = Object.Instantiate(prefab, _ghostRoot.transform, false);
            go.name = "Hologram_GLB";

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return go;

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var size = bounds.size;
            float maxAxis = Mathf.Max(size.x, Mathf.Max(size.y, size.z));   // 3축 max — 높이 폭증 방지 계약
            Debug.Log($"[259차] 홀로그램 GLB 정규화 전 bounds: {def.id} size={size}");
            if (maxAxis > 0.0001f)
            {
                float s = (def.footprintRadius * 2f * 0.9f) / maxAxis;
                go.transform.localScale = go.transform.localScale * s;
            }

            // 접지 — 정규화 후 min.y를 루트 원점(지면)에 맞춘다(루트 로컬 y 오프셋, 루트 회전 무시 — 배치 시작 시점 비회전).
            var grounded = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) grounded.Encapsulate(renderers[i].bounds);
            float rootLossyY = Mathf.Max(0.0001f, _ghostRoot.transform.lossyScale.y);
            float localMinY = (grounded.min.y - _ghostRoot.transform.position.y) / rootLossyY;
            var lp = go.transform.localPosition;
            go.transform.localPosition = new Vector3(lp.x, lp.y - localMinY, lp.z);
            Debug.Log($"[259차] 홀로그램 GLB 정규화 후 bounds: {def.id} size={grounded.size}");
            return go;
        }

        /// <summary>
        /// [105차 A] 결함4 — 고스트 프리미티브(GameObject.CreatePrimitive 자동 콜라이더 포함)의
        /// 콜라이더를 전부 비활성화한다. 방치 시 LateUpdate 지면 레이캐스트가 자기 고스트에 히트해
        /// 추적 지터가 발생하고, Confirmed 고스트 콜라이더가 마우스 클릭을 가로챈다.
        /// </summary>
        private void DisableGhostColliders()
        {
            if (_ghostRoot == null) return;
            foreach (var col in _ghostRoot.GetComponentsInChildren<Collider>(true))
                col.enabled = false;
        }

        // [203차] 홀로그램 에셋 틴트 알파 상수 — 반투명 queue 3000 계약과 짝을 이루는 투명도 핀.
        private const float HologramTintAlpha = 0.35f;
        private const float HologramTextureAlpha = 0.2f;

        /// <summary>
        /// [203차] 사용자 임포트 "Unity Hologram VFX" 에셋 머티리얼 통합 — 3단 폴백 체인:
        /// 1차 Resources("Holograms/ConstructionHologram_Mat") 인스턴스 → 2차 Shader.Find 신규 생성
        /// → 3차 null 반환(호출자가 기존 URP Lit 경로 유지). 모든 속성 접근은 HasProperty 가드
        /// (셰이더 미발견 시 서브그래프 속성 부재). renderQueue 3000 = 기존 반투명 계약 유지.
        /// </summary>
        private static Material CreateHologramAssetMaterial(Color tint)
        {
            var loaded = Resources.Load<Material>("Holograms/ConstructionHologram_Mat");
            Material mat = loaded != null ? Object.Instantiate(loaded) : null;
            if (mat == null)
            {
                var shader = Shader.Find("Shader Graphs/Template_Hologram");
                if (shader != null) mat = new Material(shader);
            }
            if (mat == null) return null; // 3차 폴백 — 호출자가 기존 URP Lit 경로 유지

            if (mat.HasProperty("_Hologram_Color"))
                mat.SetColor("_Hologram_Color", new Color(tint.r, tint.g, tint.b, HologramTintAlpha));
            if (mat.HasProperty("_Texture_Tint_Color"))
                mat.SetColor("_Texture_Tint_Color", new Color(tint.r, tint.g, tint.b, HologramTextureAlpha));
            if (mat.HasProperty("_Fresnel_Power")) mat.SetFloat("_Fresnel_Power", 1.5f);
            if (mat.HasProperty("_Emission_Scale")) mat.SetFloat("_Emission_Scale", 2f);
            if (mat.HasProperty("_Pattern_Density")) mat.SetFloat("_Pattern_Density", 250f);
            mat.renderQueue = 3000; // 기존 반투명 queue 계약 유지
            return mat;
        }

        private void SetHologramMaterial(Renderer renderer)
        {
            // [203차] 에셋 머티리얼 우선 — 실패(null) 시 기존 URP Lit 반투명 경로 유지(폴백 계약).
            var assetMat = CreateHologramAssetMaterial(ValidColor);
            if (assetMat != null)
            {
                renderer.sharedMaterial = assetMat; // 렌더러 전용 인스턴스 — 로그/파괴 처리 불필요
                return;
            }

            var mat = MaterialHelper.CreateLitMaterial(ValidColor, "Hologram_Mat");
            if (mat != null)
            {
                // Configure URP Lit for transparent hologram look
                if (mat.HasProperty("_SurfaceType")) mat.SetFloat("_SurfaceType", 1);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 1); // Alpha blending
                mat.renderQueue = 3000;
                renderer.sharedMaterial = mat;
            }
        }

        private void LateUpdate()
        {
            if (_mode != PlacementMode.Following) return;

            // Raycast from camera to ground
            var cam = Camera.main;
            if (cam == null) return;

            var ray = cam.ScreenPointToRay(Input.mousePosition);
            // [106차 B 수리] 결함1 — 전역 무마스크 레이캐스트(Physics.Raycast(ray, hit, 1000f))는 커서가
            // 건물/플레이어/NPC 위를 지날 때 그 콜라이더 표면으로 마커를 순간이동시켰다(마을씬 테스트 15
            // 영상 43~44s 실측). 마을씬 물리 레이어는 Default(0) 단일 체계(VillageNpcSpawner.GroundSnapMask
            // 동일 근거)라 마스크로 지면/건물 분리 불가 → RaycastAll 후 '지면류'(Ground/Terrain/Floor) 히트를
            // 선호하고, 지면류가 없으면(커서가 건물/플레이어 위) 마커를 현재 위치에 유지한다(점프 방지).
            // [후속 수리] 실내 바닥(IndoorBuilder CreateQuad "Floor" — Default 레이어 MeshCollider, 마스크 통과)도
            // 지면류에 포함한다. 미포함 시 실내에서 지면류 히트가 전부 스킵 → 고스트가 원점 고정(커서 추적 안 됨).
            // 결함2 — Y 하드코딩(Plains+42) 폴백: 지면류 히트가 절차 지형(Terrain)이면 기존 GetHeightAt
            // 경로를 유지하고, 메시 지면(Ground_Inner 등)이면 히트 지표면 + 1f 오프셋으로 정확 접지.
            var hits = Physics.RaycastAll(ray, 1000f, VillageNpcSpawner.GroundSnapMask, QueryTriggerInteraction.Ignore);
            RaycastHit groundHit = default;
            bool hasGroundHit = false;
            foreach (var h in hits)
            {
                if (_ghostRoot != null && h.transform.IsChildOf(_ghostRoot.transform)) continue;
                string n = h.transform.name;
                if (n.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) < 0) continue;   // [후속 수리] 실내 바닥명 포함
                if (!hasGroundHit || h.distance < groundHit.distance) { groundHit = h; hasGroundHit = true; }
            }

            if (hasGroundHit)
            {
                float x = groundHit.point.x;
                float z = groundHit.point.z;
                float y = groundHit.transform.name.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0
                    ? TerrainGenerator.GetHeightAt(x, z, BiomeType.Plains, 42) + 1f   // 절차 지형 — 기존 GetHeightAt 계약 경로
                    : groundHit.point.y + 1f;                                        // 메시 지면 — 히트 지표면 정확 접지(부유/침하 수리)

                if (_ghostRoot != null)
                {
                    // [166차 A] 이동 대상 = Following 루트 한정 — Confirmed 고스트는 별도 보존 루트에 제자리 고정.
                    _ghostRoot.transform.position = new Vector3(x, y, z);
                }

                // Validate placement
                bool isValid = ValidatePlacementAt(new Vector3(x, y, z));
                UpdateTint(isValid);
            }
            // [106차 B] 지면류 히트 없음(건물/NPC/하늘 위) — 마커 현재 위치 유지(순간이동 차단), 틴트 유지.
        }

        private bool ValidatePlacementAt(Vector3 pos)
        {
            // Pure logic execution using the established ProjectName patterns
            var db = TerritoryDatabase.Instance;
            if (db == null) return false;

            var resolved = db.ResolveTerritoryAt(pos);
            if (resolved == null) return false;
            string territoryId = resolved.Value.ToString();

            var region = db.GetDefinition(territoryId);
            if (region.nation == NationType.None) return false;

            var existing = new List<(Vector3 pos, float radius)>();
            var mgr = ConstructionManager.Instance;
            if (mgr != null)
            {
                foreach (var entry in mgr.Structures)
                {
                    if (BlueprintData.TryGet(entry.blueprintId, out var eDef))
                        existing.Add((entry.pos, eDef.footprintRadius));
                }
            }

            if (!BlueprintData.TryGet(_blueprintId, out var def)) return false;
            return BlueprintData.ValidatePlacement(region.worldPosition, ConstructionManager.TerritoryRadius, pos, def.footprintRadius, existing);
        }

        private void UpdateTint(bool isValid)
        {
            Color target = isValid ? ValidColor : InvalidColor;
            foreach (var r in _renderers)
            {
                if (r == null || r.sharedMaterial == null) continue;
                // [203차] 에셋 머티리얼 우선 — 홀로그램 셰이더 속성을 직접 드라이브(자산 속성 우선 계약).
                if (r.sharedMaterial.HasProperty("_Hologram_Color"))
                {
                    r.sharedMaterial.SetColor("_Hologram_Color", new Color(target.r, target.g, target.b, HologramTintAlpha));
                    r.sharedMaterial.SetColor("_Texture_Tint_Color", new Color(target.r, target.g, target.b, HologramTextureAlpha));
                    continue;
                }
                if (r.sharedMaterial.HasProperty("_BaseColor")) r.sharedMaterial.SetColor("_BaseColor", target);
                else if (r.sharedMaterial.HasProperty("_Color")) r.sharedMaterial.SetColor("_Color", target);
            }
        }

        private void Update()
        {
            if (_mode == PlacementMode.Inactive) return;

            if (_inputCooldown > 0f)
            {
                _inputCooldown -= Time.deltaTime;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                // [105차 A] 결함6 — Esc 취소는 배치 중(Following)에서만 수행한다. Confirmed(시공 중)
                // 취소는 고스트 소멸 → 완료 전 실물 부재 창을 유발하므로 무시(로그 1회성 — 매 프레임 스팸 금지).
                if (_mode == PlacementMode.Following)
                {
                    CancelPlacement();
                    return;
                }
                if (!_escIgnoreLogged)
                {
                    Debug.Log("[105차 A] 시공 중 — Esc 무시(고스트 유지)");
                    _escIgnoreLogged = true;
                }
            }

            // Left click to confirm
            if (Input.GetMouseButtonDown(0) && _mode == PlacementMode.Following && _inputCooldown <= 0f)
            {
                ConfirmPlacement();
            }
        }

        private void ConfirmPlacement()
        {
            if (_ghostRoot == null) return;

            var pos = _ghostRoot.transform.position;
            bool confirmed = TryConfirmPlacement(pos, out string placeResult);

            if (confirmed)
            {
                _mode = PlacementMode.Confirmed;
                // [105차 A 결함2 → 166차 A 목록화] 확정 성공 시점의 설계도/위치/고스트를 건별 기록한다.
                // 완료 이벤트 수신 시 매칭 건(blueprintId 일치 + pos ε0.5m — TryPlace 등록 pos와 동일 값
                // 전달)의 ghost만 파괴한다. [166차 A] 루트 분리 — Following 커서 추적 루트를 Confirmed
                // 보존 루트로 이동(월드 좌표 유지)해 제자리 고정 → 신규 배치 시작의 Following 전수
                // Destroy·LateUpdate 커서 이동이 시공 중 홀로그램에 영향을 주지 않는다.
                var confirmedGhost = DetachGhostToConfirmedRoot();
                _confirmedRecords.Add(new ConfirmedRecord(_blueprintId, pos, confirmedGhost));
                _renderers.Clear(); // 고스트 렌더러는 Confirmed 건 소속 — 다음 배치 틴트 대상 제외
                // [IMPL-A 104차 F1] 성공 = Confirmed 펄스 + StructureCompleted 파괴.
                // 홀로그램은 시공 완료(StructureCompleted) 시점까지 잔존하며 완성 이벤트 수신 시 소멸한다.
                // 구독은 ConfirmPlacement 성공 시 1회 유지(-= 후 += 기존 패턴 — 중복 구독 없음).
                ConstructionManager.StructureCompleted -= OnStructureCompletedForDestroy;
                ConstructionManager.StructureCompleted += OnStructureCompletedForDestroy;
            }
            else
            {
                // [105차 A] 결함3 — 실패 = 실제 사유 토스트(UI 브리지) + Following 유지 (재배치 시도 허용).
                // 구 고정 문구는 폐기(사유 비노출 결함) — 실제 사유는 out result로 전달된다.
                ToastRequested?.Invoke(placeResult);
                Debug.Log($"[ConstructionHologram] 배치 실패 — Following 유지 (사유: {placeResult})");
            }
        }

        /// <summary>
        /// [166차 A] Following 고스트를 Confirmed 보존 루트로 이동한다(월드 좌표 유지 — 제자리 고정).
        /// 이후 _ghostRoot는 null이 되어 다음 배치의 신규 Following 루트로 재생성된다.
        /// </summary>
        private GameObject DetachGhostToConfirmedRoot()
        {
            if (_confirmedRoot == null)
            {
                _confirmedRoot = new GameObject("Hologram_Confirmed");
                _confirmedRoot.transform.SetParent(transform, false);
            }
            var ghost = _ghostRoot;
            ghost.transform.SetParent(_confirmedRoot.transform, true); // 월드 좌표 유지 — 커서 추적 루트와 분리
            ghost.name = "Hologram_Ghost_Confirmed";
            _ghostRoot = null;
            return ghost;
        }

        /// <summary>
        /// [262차 Phase B] 완성 실물 건물 홀로그램 형태 유지 — 완성 이벤트 시점(ghost 파괴 직전)에
        /// ghost 렌더러 world bounds 합산을 기준 부피로 삼고, 그 부피(1.5m 마진)에 중심이 드는
        /// 실물 렌더러에 기존 홀로그램 유효 틴트 머티리얼(SetHologramMaterial — 계약색 ValidColor 그대로)을 씌운다.
        /// ghost 통째 잔존 방식은 시공 로직과 충돌하므로 실물 머티리얼 적용 방식(지시서 우선안) 채택.
        /// CompleteStructure가 BuildVisual(실물)을 이벤트 발화 전 동기 생성하므로 핸들러 시점에 실물 존재.
        /// 런타임 전용 — EditMode는 실물 미생성 규약(FacilityPropBuilder 선례)에 따라 무동작.
        /// </summary>
        /// <summary>
        /// 시공 완료 이벤트 수신 — [166차 A] 확정 기록 목록에서 매칭 건(blueprintId 일치 + pos ε0.5m)의
        /// ghost만 파괴한다(실물 시각으로 교체됨). 타 건·Following 고스트는 무손상.
        /// </summary>
        private void OnStructureCompletedForDestroy(ConstructionManager.StructureEntry entry)
        {
            // [105차 A 결함2 → 166차 A 목록화] 불일치 완료 이벤트는 무시한다(구 코드: entry 무시·무조건
            // 전체 파괴 → 시공 중 2번째 홀로그램이 1번째 완료 시점에 소멸). 기록 목록이 비었어도 안전 무시.
            for (int i = _confirmedRecords.Count - 1; i >= 0; i--)
            {
                var record = _confirmedRecords[i];
                if (string.IsNullOrEmpty(record.BlueprintId) ||
                    entry.blueprintId != record.BlueprintId ||
                    (entry.pos - record.Pos).magnitude > 0.5f) continue;

                // [267차 폐기] 완성 실물 홀로그램 형태 유지(262차 Phase B) 철수 — 사용자 재정의 "다 지어지고
                //   난 다음은 홀로그램 형태로 남는게 아니라 홀로그램이었던 glb가 선명한 glb 원본 그대로".
                //   완성물은 266차 실물 GLB(무틴트) 그대로 — ghost만 파괴하고 선명 실물이 단독 잔존.
                if (record.Ghost != null) Destroy(record.Ghost); // 매칭 건 ghost만 — 타 건 무손상
                _confirmedRecords.RemoveAt(i);
                Debug.Log($"[166차 A] 완료 이벤트 매칭 파괴 — entry={entry.blueprintId} @ ({entry.pos.x:F1},{entry.pos.z:F1}) / 잔여 확정 기록 {_confirmedRecords.Count}건");
                if (_confirmedRecords.Count == 0)
                {
                    // [166차 A] 잔여 기록 0 — 목록 전 건 파괴(0건) + 구독 해제로 마무리. 진행 중
                    // 배치(Following)가 없으면 상태머신을 Inactive로 복귀한다(구 전체 정리 계약 승계).
                    if (_mode != PlacementMode.Following) _mode = PlacementMode.Inactive;
                    DestroyHologram();
                }
                return; // 완료 이벤트 1건 = 매칭 홀로그램 1건 소비
            }

            Debug.Log($"[166차 A] 완료 이벤트 불일치 무시 — entry={entry.blueprintId} @ ({entry.pos.x:F1},{entry.pos.z:F1}) / 확정 기록 {_confirmedRecords.Count}건");
        }

        /// <summary>
        /// [166차 A] 확정 홀로그램 전체 파괴 — 확정 기록 목록의 전 건 ghost만 Destroy한다.
        /// 구 계약(gameObject 전체 Destroy → Following 고스트·컴포넌트 동반 소멸)은 폐기:
        /// 목록의 전 건만 파괴하고 Following 고스트와 컴포넌트는 유지한다.
        /// </summary>
        private void DestroyHologram()
        {
            for (int i = _confirmedRecords.Count - 1; i >= 0; i--)
            {
                if (_confirmedRecords[i].Ghost != null) Destroy(_confirmedRecords[i].Ghost);
            }
            _confirmedRecords.Clear();
            ConstructionManager.StructureCompleted -= OnStructureCompletedForDestroy;
        }

        /// <summary>
        /// 배치 확정 시도 — TryPlace 결과를 그대로 전달한다.
        /// [105차 A] 결함3 — out result로 실제 사유("이미 음식점이 있는 마을" / "마을 반경 밖
        /// (마을 중심 반경+5m 내에서만 건설 가능)" / "재료 부족" 등)를 반환한다. 성공 반환은
        /// "건설 시작! ..." 형식(ConstructionManager.TryPlace 실측) — StartsWith 판정 유지.
        /// </summary>
        private bool TryConfirmPlacement(Vector3 pos, out string result)
        {
            result = null;
            var db = TerritoryDatabase.Instance;
            if (db == null)
            {
                result = "영지 없음";
                return false;
            }

            var resolved = db.ResolveTerritoryAt(pos);
            if (resolved == null)
            {
                result = "영지 없음";
                return false;
            }
            string territoryId = resolved.Value.ToString();

            if (ConstructionManager.Instance == null)
            {
                result = "건설 관리자 없음";
                return false;
            }

            string placeResult = ConstructionManager.Instance.TryPlace(territoryId, _blueprintId, pos);
            result = placeResult;
            if (!string.IsNullOrEmpty(placeResult) && placeResult.StartsWith("건설 시작"))
            {
                return true;
            }
            return false;
        }

        public void CancelPlacement()
        {
            // [166차 A] Following 고스트만 정리 — Confirmed 기록·보존 루트는 무손상(시공 중 유지 계약).
            ClearGhost();
            _mode = PlacementMode.Inactive;
            _blueprintId = null;
            _ghostRoot = null;
        }

        private void ClearGhost()
        {
            if (_ghostRoot != null)
            {
                Destroy(_ghostRoot);
                _ghostRoot = null;
            }
            _renderers.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            // [166차 A] 소멸 시 구독 해제 — 씬 언로드 등으로 컴포넌트가 먼저 소멸해도 완료 이벤트가
            // 파괴된 인스턴스를 역참조하지 않는다(구 코드는 DestroyHologram 경로에서만 해제).
            ConstructionManager.StructureCompleted -= OnStructureCompletedForDestroy;
        }
    }
}
