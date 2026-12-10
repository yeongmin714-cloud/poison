using UnityEngine;
using System.Collections.Generic;
using ProjectName.Core;

namespace ProjectName.Systems
{
    /// <summary>
    /// 무기 장착/해제 정적 유틸 (싱글턴 아님).
    /// 검/창/활 GLB(Assets/Resources/Models/UserProvided/{id}_sword|_spear|_bow.glb)를
    /// 플레이어 Animator의 RightHand 본에 부착/제거한다.
    /// - GameSetup.Start: 기본 장착(steel) — 기존 인라인 검 부착 블록에서 이관
    /// - InventoryWindow 무기 슬롯: 사용자 장착/해제
    /// 부착 규격(2026-09-12 그립 정밀화 — 테스트 영상 5: 전 무기 공용 고정 오프셋이
    /// 창/활/단도에서 길이·피벗·축 차이로 어긋나는 문제 수리):
    ///   - 타입별 그립 포즈 테이블(_gripTable): localPosition/localRotation/목표길이.
    ///     검은 기존 GameSetup 실측 튜닝값 유지, 창/활은 신규 초기값(로그 실측 후 조정).
    ///   - GLB bounds 자동 그립 정렬: 자식 렌더러 bounds 합산 → 최장축=그립축으로 간주,
    ///     bounds 최하단부(그립부)가 테이블 localPosition 앵커에 착지하도록
    ///     pivot-to-grip 오프셋을 localPosition에서 차감 (부착 후 1회, 프레임 지연 없음 —
    ///     renderer bounds는 Instantiate 즉시 유효).
    ///   - 스케일 보정: bounds 최장축이 목표 길이(검0.9/창1.8/활1.0/단도0.45m)의
    ///     0.4~2.2배 범위를 벗어날 때만 targetLength로 균등 스케일 보정.
    ///   - [2026-09-12 P2 공격 FX 개편] 장착 완료 후 WeaponSwingTrail(무기 트레일) 재부착 —
    ///     bounds 최장축 팁(=그립 반대편 끝, 41차 그립 정렬 로직 재사용)에 흰 궤적 TrailRenderer.
    /// </summary>
    public static class WeaponEquipManager
    {
        // ── 타입별 그립 포즈 튜닝 테이블 (2026-09-12: 전 무기 공용 고정 오프셋 → 타입별 분리) ──
        // 값은 초기값 — Play 후 "[Weapon] 그립 정렬" 로그의 offset/bounds 실측으로 미세 조정.
        //   LocalPos  : 그립부(무기 bounds 최하단부)가 착지할 손(RightHand) 본 기준 앵커.
        //               (0,0,0)이면 그립부가 정확히 손 원점에 정렬.
        //   LocalEuler: 손 본 기준 부착 회전(Euler).
        //   TargetLen : bounds 최장축 목표 길이(m) — 0.4~2.2배 범위 밖일 때만 균등 스케일 보정.
        // 검 실측 튜닝값 유지. 단도(dagger)는 WeaponType 항목이 없어 Sword 경로로 장착되며
        // id의 "dagger" 토큰으로 TargetLen만 0.45로 오버라이드(포즈는 검과 동일).
        struct GripPose
        {
            public Vector3 LocalPos;
            public Vector3 LocalEuler;
            public float TargetLen;
            public int GripEnd;   // [2026-09-15 Phase H-GRIP] 0=자동(피벗 신뢰/휴리스틱), -1=bounds 최소축 끝, +1=최대축 끝
            public float GripClampMax; // [2026-09-16] 그립 오프셋 과보정 클램프 절대 상한(m) — 대형 무기(활/창 1.0), 검 0.5
            public WeaponType PoseType; // [TEST28-69차 후속6] DATA 모드용 유형 스탬프 — GetGripPose에서 채움
            public bool GripCenter;  // [TEST25-66차] true = 그립점을 bounds 중앙으로(활 손잡이 등 중앙 그립 무기)
            public bool IdOverride;  // [TEST25-66차] id 전용 테이블 항목 — bounds 비신뢰 가드를 우회해 규칙 적용
            // [TEST26-67차] 정점 기반 그립 — world AABB가 glTFast 임포트에서 크게 왜곡(검 1.0m→1.47m 실측)되어
            //   mesh 정점을 직접 슬라이스 분석한다. 0=off(기존 경로), 1=중앙 그립(활), 2=가드/창날 기준(검/창).
            public byte GripStrategy;
            public float GripGuardFactor;   // 전략 2: 최대 단면(가드/창날)→손잡이 끝 진행 계수(검 0.5, 창 0.75)
            public float GripTrimT;         // [270차 H-2/H-3] DATA 경로 gripT 폼멸 방향 트림(스팬 fraction) — 0=off, wood_sword 0.30(전장 30%≈0.27m, 루프 1+2회차 합산)
        }

        /// <summary>bounds 지정축 성분 추출 헬퍼 (그립부/피벗 위치 판정용).</summary>
        static float AxisComponent(Vector3 v, int axis) => axis == 0 ? v.x : axis == 1 ? v.y : v.z;

        /// <summary>[237차] 그립 뒤집힘 자동 교정 시도 가드 — 장착 1회당 교정 시도 1회 한정
        /// (ApplyBoundsGripAlignment 진입 시 리셋, 무한루프 금지).</summary>
        static bool _gripFlipCorrectAttempted;

        /// <summary>[237차] 팁-끝 재판정 공용 — 교정 후 선택 팁이 메시 중심보다 손에서 먼 쪽인지(정상=true).
        /// [무번호 27-P2] 진단 판정식과 동일 기준(선택 팁 손 거리 vs 메시 중심 손 거리) — 재판정 전용 헬퍼.</summary>
        static bool IsTipFarFromHand(Transform handBone, Transform weaponRoot, Mesh mesh, Vector3 tipWorld)
        {
            var tb = mesh.bounds;
            float handDistTip = Vector3.Distance(handBone.position, tipWorld);
            float handDistCenter = Vector3.Distance(handBone.position, weaponRoot.TransformPoint(tb.center));
            return handDistTip >= handDistCenter;
        }

        internal static void SolveSwordTipAndGrip(System.Func<int, float> cross, int slices, out int tipEnd, out float gripT)
        {
            // [214차] 검 판정 교정 2차(사용자 리포트: wood_sword 손잡이 반대) — 가드=최대 단면 앵커는
            // wood_sword에서 실패한다(칼날부 단면 0.57~0.70이 argmax — 실측 T≈0.175, 진가드 범프 T≈0.72~0.78은
            // 그보다 작음) → tipEnd가 손잡이 쪽 끝으로 선언되고 그립이 칼날 끝단에 스냅.
            // 1차 판정 = 끝 상대 비교(미러 불변 — glTFast 런타임 X축 미러에서도 동일 물리 끝 지칭; 창 headMinus/headPlus 계열):
            // 끝 5슬라이스 최대 단면이 1.5배 이상 큰 쪽 = 칼날. 판별이 근소(1.5배 미만)하면 기존 가드-스팬 규칙 폴백.
            float endMinus = 0f, endPlus = 0f;
            for (int s = 0; s < 5; s++) endMinus = Mathf.Max(endMinus, cross(s));
            for (int s = slices - 5; s < slices; s++) endPlus = Mathf.Max(endPlus, cross(s));
            float wideEnd = Mathf.Max(endMinus, endPlus);
            float narrowEnd = Mathf.Min(endMinus, endPlus);
            if (narrowEnd > 0f && wideEnd >= narrowEnd * 1.5f)
            {
                tipEnd = endMinus > endPlus ? -1 : +1;
                // 그립 앵커 = 손잡이(칼끝 반대쪽) 끝에서 안쪽으로 걸어 칼날 최대 단면 60% 미만의 좁은 런 무게중심
                float bladeMax = wideEnd;
                float sumT = 0f; int runN = 0;
                if (tipEnd < 0)
                {
                    for (int s = slices - 1; s >= 0; s--) { if (cross(s) >= bladeMax * 0.6f) break; sumT += (s + 0.5f) / slices; runN++; }
                }
                else
                {
                    for (int s = 0; s < slices; s++) { if (cross(s) >= bladeMax * 0.6f) break; sumT += (s + 0.5f) / slices; runN++; }
                }
                gripT = runN > 0 ? sumT / runN : (tipEnd < 0 ? 0.85f : 0.15f);
                return;
            }
            // [237차] 근소 차 폴백 미러불변화 — 끝 상대 비교로 교체: 끝 5슬라이스 최대 단면이 넓은 쪽 = 칼끝
            // (1차 판정 1.5배 규칙과 동일 철학의 연속판 — 창 headMinus/headPlus 계열). 동률 시 끝 5슬라이스 평균,
            // 그마저 동률이면 +쪽 고정(결정론 — 균일 봉 등 무테이퍼 형태 안전화). argmax 가드 위치와
            // 그립 앵커 산식(가드→손잡이 끝 45%)은 기존 계약 유지 — tipEnd 부호 반전과 gripT=1−값이
            // 거울 쌍을 이뤄 X축 미러에서도 동일 물리 끝·동일 물리 그립점을 지칭한다.
            float endMinus5 = 0f, endPlus5 = 0f;
            for (int s = 0; s < 5; s++) endMinus5 = Mathf.Max(endMinus5, cross(s));
            for (int s = slices - 5; s < slices; s++) endPlus5 = Mathf.Max(endPlus5, cross(s));
            int guardSlice = 0; float bestCross = -1f;
            for (int s = 0; s < slices; s++) { if (cross(s) > bestCross) { bestCross = cross(s); guardSlice = s; } }
            float guardT = (guardSlice + 0.5f) / slices;
            if (endPlus5 > endMinus5) tipEnd = +1;
            else if (endMinus5 > endPlus5) tipEnd = -1;
            else
            {
                float meanMinus = (cross(0) + cross(1) + cross(2) + cross(3) + cross(4)) / 5f;
                float meanPlus = 0f;
                for (int s = slices - 5; s < slices; s++) meanPlus += cross(s);
                meanPlus /= 5f;
                tipEnd = meanPlus > meanMinus ? +1 : meanMinus > meanPlus ? -1 : +1;
            }
            gripT = guardT + 0.45f * ((tipEnd < 0 ? 1f : 0f) - guardT);   // 가드→손잡이 끝 45% (계약 유지)
        }

        static readonly Dictionary<WeaponType, GripPose> _gripTable = new Dictionary<WeaponType, GripPose>
        {
            // [TEST28-69차 후속6] 전 무기 GripStrategy=3(DATA 모드) — 유형별 규칙으로 칼끝/그립점을 런타임 정점에서
            //   산출 + 회전 보정(손잡이=손 원점, 칼날=팔뚝 방향=하늘). GLB마다 제각각인 저자 오리엔테이션을 정점 실측으로 흡수.
            { WeaponType.Sword, new GripPose { LocalPos = new Vector3(0f, 0.05f, 0.02f), LocalEuler = new Vector3(0f, 0f, 90f),   TargetLen = 0.9f, GripClampMax = 0.5f, GripStrategy = 3 } },
            { WeaponType.Spear, new GripPose { LocalPos = new Vector3(0f, 0.45f, 0.02f), LocalEuler = new Vector3(-90f, 180f, 0f), TargetLen = 1.8f, GripEnd = -1, GripClampMax = 1.0f, GripStrategy = 3 } },
            { WeaponType.Bow,   new GripPose { LocalPos = new Vector3(0f, 0.05f, 0.06f), LocalEuler = new Vector3(0f, 90f, 0f),  TargetLen = 1.0f, GripClampMax = 1.0f, GripStrategy = 3 } },
        };

        // [TEST25-66차] 무기 id별 그립 오버라이드 — 타입 테이블보다 우선. 키 = GLB 파일명(확장자 제외) 또는 장비 id.
        //   GLB 지오메트리 파싱 실측: wood_bow는 Y축 1.9m 좌우 대칭(피벗=중앙=손잡이) → GripCenter로 중앙 그립
        //   (기존 휴리스틱은 하단 끝면을 그립으로 잡아 offset Y +0.811 = 손에서 0.8m 이탈 — Editor.log 실측).
        //   wood_spear는 피벗=창두(65차 확정) → GripEnd=-1 유지. wood_sword는 비대칭 1.01로 bounds 비신뢰 가드에
        //   걸려 테이블 포즈로 떨어졌던 것 → IdOverride로 가드 우회 후 정렬 경로 진행 + 실측 로그로 검증.
        static readonly Dictionary<string, GripPose> _gripTableById = new Dictionary<string, GripPose>
        {
            // [TEST26-67차] GripStrategy 2 = 정점 슬라이스 분석(최대 단면=가드/창날 → 손잡이 방향 factor 진행 지점의
            //   정점 무게중심을 그립점). GLB 정점 파싱 실측: 검은 x≈0 가드(단면 0.46), x>0.3 손잡이(0.14~0.2),
            //   x<-0.3 칼날(0.33, 끝 테이퍼) / 창은 z≈-0.9 창날(0.09), 나머지 샤프트(0.03~0.05).
            // [270차 H-2/H-3] 사용자 지시 — 그립 접점을 손잡이 중앙으로: H-1 근접 캡처 판정(손=손잡이 상단~칼날 뿌리)에 따라
            //   전장 15~20% 폼멸 방향 이동 → GripTrimT=0.175(스팬 17.5%≈0.157m/전장 0.9m). wood_sword id 전용(타 검 회귀 방지).
            //   [270차] 루프 2회차 — 1회차(0.175, gripT 0.45→0.28) 후 근접 캡처에서 손이 여전히 손잡이 상단~가드 경계 잔존,
            //   폼멸 방향 추가 10~15% 이동 필요(손잡이 하단 여유 과다) → 0.175+0.13 합산치 0.30(전장 30%) 적용.
            { "wood_sword", new GripPose { LocalPos = Vector3.zero, LocalEuler = new Vector3(0f, 0f, 90f),    TargetLen = 0.9f, GripClampMax = 0.5f, IdOverride = true, GripStrategy = 3, GripGuardFactor = 0.5f, GripTrimT = 0.30f } },
            { "wood_bow",   new GripPose { LocalPos = Vector3.zero, LocalEuler = new Vector3(0f, 90f, 0f),    TargetLen = 1.0f, GripClampMax = 1.0f, IdOverride = true, GripStrategy = 3 } },
            // [TEST28-69차] 단검 — id 테이블 미등록으로 구 bounds 경로(손↔중심 0.206m 실측)를 탔던 것 수리
            { "wood_dagger", new GripPose { LocalPos = Vector3.zero, LocalEuler = new Vector3(0f, 0f, 90f),   TargetLen = 0.45f, GripClampMax = 0.5f, IdOverride = true, GripStrategy = 3, GripGuardFactor = 0.6f } },
            // [TEST28-69차] 창 방향 3차 — (-90,180)=head-up 수직, (-180,180)=오른아래 대각(스크린샷 65 실측).
            //   검이 (0,0,90)으로 손에 맞는 것과 동일 원리: 손의 그립축에 모델 길이축 정렬 → (-90,0,0).
            { "wood_spear", new GripPose { LocalPos = Vector3.zero, LocalEuler = new Vector3(-90f, 0f, 0f), TargetLen = 1.8f, GripClampMax = 1.0f, GripEnd = -1, IdOverride = true, GripStrategy = 3, GripGuardFactor = 0.75f } },
        };

        // 단도(dagger) 목표 길이 — Sword 포즈 공유, TargetLen만 오버라이드
        const float DaggerTargetLen = 0.45f;
        // 스케일 보정 허용 범위 — 목표 길이의 0.4~2.2배. 범위 내 GLB는 원본 스케일 존중(강제 정규화 폐지)
        const float GripScaleMinRatio = 0.4f;
        const float GripScaleMaxRatio = 2.2f;
        // bounds 신뢰 가드 (2026-09-13 P4): 최장축 L / 차장축 S 비율이 이 값 미만이면 거의 정육면체 —
        // 최장축=그립축 판정이 노이즈에 지배됨(목검 GLB bounds (1.41,1.43,1.29) 실측 사례).
        // 미달 시 bounds 기반 오프셋/스케일 보정을 스킵하고 타입별 GripPose 테이블 포즈를 그대로 사용.
        const float BoundsTrustMinRatio = 1.15f;
        // [272차] 그립 갭 자가진단 문턱 — Sword DATA 정렬 완료 후 손 원점↔메시 최근접점(정점 실측)이 이 값 이상이면
        //   그립 앵커 보정 1회. Probe272 f600 wood_sword 팁-끝 진단 min=0.18m는 AABB 코너 프록시라 실측 최근접점
        //   기준으로 재판정 — 정상 그립(스냅 폐곡관계)은 표면 근접 <0.05m로 미발화(과보정 방지).
        const float GripGapFixThreshold = 0.05f;

        // ── 신규 full-id(weapon_{type}_{tier}) → Resources GLB명 결정 테이블 ──
        // GblItemIconRenderer._itemToModel과 동일 규칙(2026-09-11). dagger 등 suffix 분기가
        // 없는 무기와 기존 wood 3종의 ItemData.id 장착을 지원. 기존 짧은 id("steel" 등)는
        // 이 테이블에 없어 기존 suffix 분기(_sword/_spear/_bow)로 폴백 — 하위 호환 유지.
        static readonly Dictionary<string, string> _itemIdToGlb = new Dictionary<string, string>
        {
            { "weapon_sword_wood",     "wood_sword" },
            { "weapon_spear_wood",     "wood_spear" },
            { "weapon_bow_wood",       "wood_bow" },
            { "weapon_dagger_wood",    "wood_dagger" },
            { "weapon_sword_steel",    "steel_sword" },
            { "weapon_spear_steel",    "steel_spear" },
            { "weapon_bow_steel",      "steel_bow" },
            { "weapon_dagger_steel",   "steel_dagger" },
            { "weapon_sword_stone",    "stone_sword" },
            { "weapon_spear_stone",    "stone_spear" },
            { "weapon_bow_stone",      "stone_bow" },
            { "weapon_dagger_stone",   "stone_dagger" },
            { "weapon_sword_crystal",  "crystal_sword" },
            { "weapon_spear_crystal",  "crystal_spear" },
            { "weapon_bow_crystal",    "crystal_bow" },
            { "weapon_dagger_crystal", "crystal_dagger" },
        };

        // 현재 부착된 검 인스턴스 (null = 비장착)
        static GameObject _current;

        // [105차] 바디 측정 오염 제외용 — ArmorVisualAttachSystem의 플레이어 바디 측정에서
        //   무기 GLB(예: wood_spear bounds z=1.27m)를 제외하기 위한 읽기 전용 노출.
        public static GameObject CurrentVisual => _current;

        /// <summary>현재 장착 중인 검 id (steel/crystal/stone/wood). null = 비장착.</summary>
        public static string CurrentId { get; private set; }

        /// <summary>
        /// 현재 장착 타입 (비장착 = Fist).
        /// 모델 프리팹 로드 실패 시에도 세팅을 유지 — 모델 없이 클립(애니메이션) 모드만으로 타입 전환 가능.
        /// </summary>
        public static WeaponType CurrentType { get; private set; } = WeaponType.Fist;

        /// <summary>검이 장착 중인지 여부.</summary>
        public static bool IsEquipped => _current != null;

        /// <summary>
        /// [68차 P3] 손 본 탐색 public static 추출 — ItemHoldManager 재사용.
        /// 1) Animator HumanMapping(GetBoneTransform) → 2) 이름 기반 폴백
        /// ([2026-09-15 Phase H-GRIP2] 선례 — Generic/미매핑 아바타의 조용한 장착 스킵 차단).
        /// </summary>
        public static Transform GetHandBone(Animator animator, bool bowLeft)
        {
            if (animator == null) return null;
            var handBone = animator.GetBoneTransform(bowLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (handBone != null) return handBone;
            foreach (var t in animator.GetComponentsInChildren<Transform>(true))
            {
                string tn = t.name.ToLowerInvariant();
                bool match = bowLeft
                    ? (tn.Contains("lefthand") || tn.Contains("left_hand") || tn.Contains("hand_l") || tn.EndsWith(":lefthand"))
                    : (tn.Contains("righthand") || tn.Contains("right_hand") || tn.Contains("hand_r") || tn.EndsWith(":righthand"));
                if (match) return t;
            }
            return null;
        }

        /// <summary>검 장착 (하위 호환 오버로드 — WeaponType.Sword로 위임).</summary>
        public static void Equip(string id, Transform player)
        {
            Equip(id, player, WeaponType.Sword);
        }

        /// <summary>
        /// 무기 장착. 기존 무기가 있으면 먼저 제거 후 새 무기를 RightHand에 부착.
        /// id는 "steel" / "crystal" / "stone" / "wood" (타입별 GLB 접미사 _sword/_spear/_bow와 결합).
        /// 프리팹 로드 실패 시 경고 후 모델 부착만 스킵 — CurrentType/PlayerCombat 반영은 유지되어
        /// 클립(애니메이션) 모드만으로 타입 전환이 동작한다.
        /// </summary>
        public static void Equip(string id, Transform player, WeaponType type)
        {
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning("[WeaponEquipManager] id가 비어 있음 — 장착 스킵");
                return;
            }
            if (player == null)
            {
                Debug.LogWarning("[WeaponEquipManager] player가 null — 장착 스킵");
                return;
            }

            // ⓪ [68차 P3] 아이템 홀드 중이면 먼저 정리 — 손에 무기+아이템 동시 부착 방지.
            //    ItemHoldManager.UnholdIfHolding은 Equip을 호출하지 않아 상호 정리 무한루프 없음.
            ItemHoldManager.UnholdIfHolding();

            // ① 기존 무기 제거 (중복 장착 방지)
            UnequipInternal(logOnDestroy: false);

            // ② 타입 반영 — 모델 유무와 무관하게 먼저 세팅 (로드 실패 시 클립 모드만 전환)
            CurrentType = type;

            // [TEST28-69차] 활(양손) 장착 → 방패(Back) 자동 해제 — 활은 양손 무기라 방패와 동시 착용 불가
            if (type == WeaponType.Bow && EquipmentManager.Instance != null
                && !string.IsNullOrEmpty(EquipmentManager.Instance.GetItemId(EquipmentManager.EquipmentSlot.Back)))
            {
                EquipmentManager.Instance.UnequipSlot(EquipmentManager.EquipmentSlot.Back);
                Debug.Log("[WeaponEquipManager] 🏹 활(양손) 장착 — 방패(Back) 자동 해제");
            }

            // 등급 보정: id에 포함된 티어(steel/stone/crystal)로 무기 데미지 배율 적용 (wood/기타 = 1.0)
            SyncPlayerCombat(type, WeaponData.GetTierMultiplier(id), id);

            // ③ 플레이어 자식 중 Animator → 그립 손 본 획득 — [TEST28-69차 후속6] 활=왼손(활쏘기 자세: 왼손 활대/오른손 시위), 그 외=오른손
            bool bowLeft = type == WeaponType.Bow;
            var animator = player.GetComponentInChildren<Animator>();
            // [68차 P3] 손 본 탐색 GetHandBone으로 추출 — ItemHoldManager 재사용(로직 동일 보장).
            var handBone = GetHandBone(animator, bowLeft);
            if (handBone == null)
            {
                Debug.LogWarning($"[WeaponEquipManager] 플레이어에서 Animator/{(bowLeft ? "LeftHand" : "RightHand")} 본 미발견 — 장착 스킵");
                return;
            }

            // ④ GLB 프리팹 로드 + 인스턴스화
            //    1) 신규 full-id(weapon_{type}_{tier}) → 매핑 테이블로 GLB명 결정 (dagger 등 신규 무기 지원)
            //    2) 기존 짧은 id(steel 등) → 기존 suffix 분기(_sword/_spear/_bow) 유지 (하위 호환)
            string glbKey;
            if (!_itemIdToGlb.TryGetValue(id, out glbKey))
            {
                string suffix = type == WeaponType.Bow ? "_bow" : type == WeaponType.Spear ? "_spear" : "_sword";
                glbKey = id + suffix;
            }
            var prefab = Resources.Load<GameObject>("Models/UserProvided/" + glbKey);
            if (prefab == null && glbKey != id) prefab = Resources.Load<GameObject>("Models/UserProvided/" + id); // 폴백: 원본 id 경로
            if (prefab == null)
            {
                Debug.LogWarning($"[WeaponEquipManager] 무기 프리팹 로드 실패: Models/UserProvided/{glbKey} (및 {id}) — 모델 없이 클립 모드만 전환");
                return;
            }
            var sword = Object.Instantiate(prefab, handBone);
            sword.name = glbKey;

            // [2026-09-15 Phase H-GRIP2] GLB 낙하/물리 간섭 차단 — 무기 모델이 손에 안 보이는 known trap.
            //   GLB 프리팹에 Rigidbody가 있으면 중력으로 손에서 떨어져 화면에 안 보인다(비가시 현상).
            //   + 콜라이더는 비활성(스윙 중 플레이어/몬스터 밀어내기 방지), 렌더러는 강제 활성(가시 보장).
            var rbs = sword.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++) { rbs[i].isKinematic = true; rbs[i].useGravity = false; Object.Destroy(rbs[i]); }
            var cols = sword.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;
            var rendsDiag = sword.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rendsDiag.Length; i++) rendsDiag[i].enabled = true;
            // 무기 모델 자체의 로컬 스케일 0/음수 방어(임포트 결함 → 비가시)
            if (sword.transform.localScale.sqrMagnitude < 1e-8f) sword.transform.localScale = Vector3.one;
            Debug.Log($"[Weapon] 인스턴스: {glbKey} 렌더러={rendsDiag.Length} rb제거={rbs.Length} colliderOff={cols.Length} hand={handBone.name}");

            // ⑤ 그립 포즈: [TEST25-66차] id 전용 오버라이드 우선 → 타입별 테이블
            var pose = GetGripPose(type, id, glbKey);
            sword.transform.localRotation = Quaternion.Euler(pose.LocalEuler);
            sword.transform.localPosition = pose.LocalPos;

            // ⑥ GLB bounds 기반 그립 자동 정렬 + 스케일 보정
            //    (부착 후 1회, 프레임 지연 없음 — renderer bounds는 Instantiate 즉시 유효)
            //    반환값 = 무기 bounds 최장축 팁(그립 반대편 끝) 월드 좌표 — 스윙 트레일 부착점.
            bool gripAligned = ApplyBoundsGripAlignment(sword, handBone, pose, out Vector3 tipWorld);

            // [262차][Grip] 검 팁 방향 실측 1행 — 팁 월드 방향 × 캐릭터 전방 내적(±).
            //   (+)=전방(정상) / (-)=몸 쪽(뒤집힘) — Play 없이 로그 부호만으로 반전 여부 판독 가능.
            if (type == WeaponType.Sword && gripAligned && tipWorld.sqrMagnitude > 1e-8f && handBone != null)
            {
                Vector3 tipDir = (tipWorld - handBone.position).normalized;
                Vector3 charFwd = handBone.root != null ? handBone.root.forward : Vector3.forward;
                Debug.Log($"[262차][Grip] 검 팁 방향 — tipDir={tipDir:F2}, 캐릭터 전방 내적={Vector3.Dot(tipDir, charFwd):F2} (+=전방, -=몸쪽)");
            }

            // ⑥' [TEST25-66차] 그립 실측 로그 — 손 본 ↔ 무기 bounds 중심 거리(그립 튜닝 판정 근거 고정).
            //    중앙 그립(활)은 0에 수렴해야 정상, 끝 그립(창)은 자루 절반 길이가 정상값.
            var rendsPost = sword.GetComponentsInChildren<Renderer>();
            if (rendsPost.Length > 0 && handBone != null)
            {
                var pb = rendsPost[0].bounds;
                for (int i = 1; i < rendsPost.Length; i++) pb.Encapsulate(rendsPost[i].bounds);
                Debug.Log($"[Weapon] 그립 실측: {glbKey} 손({handBone.name})↔bounds중심 {Vector3.Distance(handBone.position, pb.center):F3}m, bounds={pb.size:F2}");
            }

            // ⑦ 상태 갱신 + 로그
            _current = sword;
            CurrentId = id;
            // [256차 P-A] 무기 경로 선심 — 무기 비주얼은 본(Hand) 자식 1회 부착(Equip이 유일 진입점).
            //   코드 판독 판정: 공격/피격 이벤트에 무기 재부착 시스템 없음(호출부=HotbarUI 1~4키·Test셋업만).
            //   본 자식이라 포즈를 자동 추종 — 아래 로그로 Play에서 의도치 않은 재장착(Equip) 발화 여부를 직독한다.
            Debug.Log($"[256차][WEM] Equip 부착 slot=Weapon itemId={glbKey} 이유=장착요청(hand={handBone.name} — 공격/피격 재부착경로 없음)");
            Debug.Log($"[WeaponEquipManager] ✅ 무기 장착: {glbKey} (type={type}) → RightHand({handBone.name})");

            // ⑧ [P2 공격 FX 개편] 스윙 트레일 (재)부착 — 장착마다 갱신(GLB 교체 시 구 트레일 폐기 후 재생성).
            //    그립 정렬 실패(렌더러 0개 등) 시 팁 미산출 → 트레일 스킵(경고, 장착 자체는 계속).
            //    bounds 비신뢰 가드 스킵(테이블 포즈 사용) 케이스도 팁을 반환하므로 트레일은 정상 부착.
            if (gripAligned)
                WeaponSwingTrail.Attach(sword, tipWorld, type);   // [TEST25-66차] 무기 타입 전파(기존 기본값 Fist 버그 수리)
            else
                Debug.LogWarning("[Weapon] 스윙 트레일 스킵: 그립 정렬 실패로 팁 미산출");

            // ⑨ [2026-09-13 P5 장비칸 동기화] EquipmentManager 무기 슬롯 등록 —
            //    인벤 우클릭/드래그 장착도 좌측 장비칸 2×5(GetSlotData 소스)에 표시되도록 동기화.
            //    순수 등록(인벤 소모 없음 — 무기 장착 기존 설계 준수). id → ItemData는
            //    EquipmentManager가 PlayerInventory.GetItemById 정적 조회로 채운다.
            if (EquipmentManager.Instance != null)
                EquipmentManager.Instance.SetWeaponSlot(id);
            else
                Debug.LogWarning("[WeaponEquipManager] EquipmentManager.Instance 없음 — 무기 슬롯 미동기화");

            // ⑩ [65차 P1] 로드아웃 2슬롯 등록 — 장착 무기를 로드아웃 슬롯 1·2 + 핫바 1·2에 자동 등록
            //    (숫자키 1·2 즉시 전환 — 핫바 ActivateAssignedItem의 무기 토글 경로 재사용).
            //    RegisterWeaponLoadout 내부 전체 try-catch 격리 — 로드아웃/핫바 연동 실패가
            //    장착 자체를 중단시키지 않는다.
            RegisterWeaponLoadout(id, type);

            // ⑪ [237차 P2a] 활 애니 진입 통지 — 장착 완료 지점에서 플레이어 계층의 HumanoidClipDriver에
            //    무기 타입을 알린다. Bow → BowIdle(겨냥 대기) 블렌드 진입, 활 → 타 무기 전환 시 Idle 복귀.
            //    플레이어 전투 컴포넌트와 동일 계층 관계(GetComponentInChildren — PlayerCombat 취득 경로 선례).
            //    드라이버 부재(EditMode 등)는 무해 가드, 매 장착 1회 호출.
            var clipDriver = player.GetComponentInChildren<HumanoidClipDriver>();
            clipDriver?.NotifyWeaponEquipped(type);
        }

        /// <summary>타입별 그립 포즈 조회. [TEST25-66차] id 전용 오버라이드 우선 → 타입 테이블. dagger full-id는 Sword 포즈에 TargetLen만 0.45로 오버라이드. [후속6] 반환 포즈에 유형 스탬프.</summary>
        static GripPose GetGripPose(WeaponType type, string id, string glbKey = null)
        {
            GripPose pose;
            // id 전용 오버라이드 우선 — 장비 id → GLB 키 순 조회
            if (!string.IsNullOrEmpty(id) && _gripTableById.TryGetValue(id, out var byId))
                pose = byId;
            else if (!string.IsNullOrEmpty(glbKey) && _gripTableById.TryGetValue(glbKey, out var byGlb))
                pose = byGlb;
            else if (!_gripTable.TryGetValue(type, out pose))
                pose = _gripTable[WeaponType.Sword]; // 미등록 타입(Fist 등) 폴백 — 검 포즈
            if (type == WeaponType.Sword && !string.IsNullOrEmpty(id) && id.Contains("dagger"))
                pose.TargetLen = DaggerTargetLen;
            pose.PoseType = type; // [TEST28-69차 후속6] DATA 모드 칼끝 규칙 분기용
            return pose;
        }

        /// <summary>
        /// GLB bounds 기반 그립 자동 정렬 + 스케일 보정 (부착 직후 1회 — 프레임 지연 없음).
        /// 0) 신뢰 가드(2026-09-13 P4): 최장축 L/차장축 S 비율 &lt; 1.15(거의 정육면체)면 bounds 비신뢰 →
        ///    오프셋/스케일 보정 스킵, 테이블 포즈 그대로 사용 + TargetLen 기반 팁 반환(true).
        /// 1) 인스턴스 자식 렌더러 bounds 합산 → 최장축 = 그립축으로 간주.
        /// 2) 최장축 길이가 TargetLen의 0.4~2.2배 범위를 벗어나면 targetLength로 균등 스케일 보정.
        /// 3) bounds 최하단부(그립부)가 테이블 localPosition 앵커에 착지하도록 pivot-to-grip
        ///    오프셋을 localPosition에서 차감 — GLB 피벗이 어디에 있든 동일 그립 지점
        ///    (앵커 (0,0,0)이면 그립부가 정확히 손 원점). 렌더러 0개/예외 시 테이블 포즈 유지.
        /// 반환: 정렬 성공 시 true + tipWorld(최장축 끝, 그립 반대편 팁의 월드 좌표) — 실패 시 false + Vector3.zero.
        /// (신뢰 가드 스킵 케이스도 테이블 포즈로 정렬된 것으로 간주 → true + 테이블 기반 팁)
        /// </summary>
        static bool ApplyBoundsGripAlignment(GameObject weapon, Transform handBone, GripPose pose, out Vector3 tipWorld)
        {
            tipWorld = Vector3.zero;
            _gripFlipCorrectAttempted = false;   // [237차] 장착 1회당 교정 시도 가드 리셋 — 장착당 1회 한정(무한루프 금지)
            try
            {
                // [TEST28-69차 후속6] DATA 모드(strategy=3) — 유형별 규칙으로 칼끝/그립점을 런타임 정점(Unity 공간)에서
                //   산출해 회전까지 보정: 손잡이=손 원점, 칼날=팔뚝 방향(하늘), 활=장축=월드 상방+왼손.
                //   기존 strategy=2의 "끝 단면 작은 쪽=손잡이" 가정은 실제로 작은 쪽=칼끝(테이퍼)라 그립이 칼날 중간에
                //   찍히고 칼날이 땅을 향했다(테스트 27/28 영상 실측).
                if (pose.GripStrategy == 3 && ComputeWeaponDataGrip(weapon, handBone, pose, out var tipData))
                {
                    tipWorld = tipData;
                    // [테스트 42 #3] 스윙 트레일 팁-끝 검증 진단 — 선택된 칼끝(tipWorld)이 그립보다 '손에서 더 먼 쪽'인지.
                    //   [무번호 27-P2] 기존 판정(tipIsFar = handDistMax >= handDistMin)은 "칼끝=max 코너"를 암시 가정했다.
                    //   wood_spear는 피벗=창두(65차)로 칼끝이 mesh min 끝 — 실제 팁이 손에서 먼 쪽(1.08m)임에도
                    //   max 코너(0.49m)와의 비교로 ⚠뒤집힘 오경보(11-12 Play 로그 실측, 선택값은 정상).
                    //   수리: 실제 선택된 tipWorld의 손 거리 vs 메시 중심 손 거리 비교 — 선택값을 직접 검증한다.
                    var mf = weapon.GetComponentInChildren<MeshFilter>(true);
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var tb = mf.sharedMesh.bounds;
                        float handDistMin = Vector3.Distance(handBone.position, weapon.transform.TransformPoint(tb.min));
                        float handDistMax = Vector3.Distance(handBone.position, weapon.transform.TransformPoint(tb.max));
                        float handDistTip = Vector3.Distance(handBone.position, tipWorld);
                        float handDistCenter = Vector3.Distance(handBone.position, weapon.transform.TransformPoint(tb.center));
                        bool tipIsFar = handDistTip >= handDistCenter;   // [무번호 27-P2] 판정식 유지 — 재판정은 하단 헬퍼(동일 기준)로 수행
                        string tipDirection = tipIsFar ? "먼 쪽(정상)" : "가까운 쪽 ⚠뒤집힘";
                        Debug.Log($"[Weapon] 팁-끝 진단: 손 거리 min={handDistMin:F2}m / max={handDistMax:F2}m, 팁={handDistTip:F2}m/중심={handDistCenter:F2}m → 칼끝 = 손에서 {tipDirection}, tipWorld={tipWorld:F2}");
                        // [237차] 뒤집힘 자동 교정 안전망 — 뒤집힘 확정 시 tipEnd 반전 재정렬 1회
                        // (거울 gripT로 재계산한 기존 정렬 경로 재실행). 장착 1회당 1회 한정 —
                        // 재판정 정상이면 채택, 재판정도 뒤집힘이면 원복+경고 1행(무한루프 금지).
                        if (!tipIsFar && !_gripFlipCorrectAttempted)
                        {
                            _gripFlipCorrectAttempted = true;
                            Quaternion savedRot = weapon.transform.localRotation;
                            Vector3 savedPos = weapon.transform.localPosition;
                            Vector3 savedScale = weapon.transform.localScale;
                            if (ComputeWeaponDataGrip(weapon, handBone, pose, out var tipFixed, true)
                                && IsTipFarFromHand(handBone, weapon.transform, mf.sharedMesh, tipFixed))
                            {
                                tipWorld = tipFixed;
                                Debug.Log("[Weapon] 그립 뒤집힘 자동 교정 — 재판정=정상");
                            }
                            else
                            {
                                weapon.transform.localRotation = savedRot;
                                weapon.transform.localPosition = savedPos;
                                weapon.transform.localScale = savedScale;
                                Debug.LogWarning("[Weapon] 그립 뒤집힘 자동 교정 실패 — 재판정도 뒤집힘 → 원복");
                            }
                        }
                    }
                    // [272차] 그립 갭 자가진단(GripGapFix) — Sword DATA 정렬+뒤집힘 재판정 완료 '후' 최종 상태를
                    //   장착 1회당 1회 측정한다. 손 원점↔메시 최근접점(대표 메시 정점 실측 — 팁-끝 진단의
                    //   AABB 코너 프록시와 달리 실제 표면 근접도)이 GripGapFixThreshold 이상이면 최근접
                    //   영역이 손 원점에 오도록 그립 앵커를 보정한다. 근거: Probe272 f600 wood_sword
                    //   localPos=(-0.155,0.155,0.161)·코너 min=0.18m — 다만 손↔bounds중심 0.327m ≈ 설계
                    //   0.315m(gripT=0.15 손잡이 중앙)로 그립 스냅 자체는 폐곡관계 정확 → 근원(gripT/축 매핑)
                    //   수정이 아닌 최종 상태 자가진단으로 실측 갭만 보정(정상 그립은 미발화 — 과보정 방지).
                    if (pose.PoseType == WeaponType.Sword)
                    {
                        var mfGap = weapon.GetComponentInChildren<MeshFilter>(true);
                        var meshGap = mfGap != null ? mfGap.sharedMesh : null;
                        var vertsGap = meshGap != null ? meshGap.vertices : null;
                        if (vertsGap != null && vertsGap.Length > 0)
                        {
                            Vector3 closestW = Vector3.zero;
                            float closestD = float.MaxValue;
                            foreach (var vGap in vertsGap)
                            {
                                Vector3 wGap = mfGap.transform.TransformPoint(vGap);
                                float dGap = (wGap - handBone.position).sqrMagnitude;
                                if (dGap < closestD) { closestD = dGap; closestW = wGap; }
                            }
                            float gap = Mathf.Sqrt(closestD);
                            if (gap >= GripGapFixThreshold)
                            {
                                weapon.transform.localPosition -= handBone.InverseTransformPoint(closestW);
                                Debug.Log($"[272차] GripGapFix: 손({handBone.name})↔메시 최근접점 {gap:F3}m ≥ {GripGapFixThreshold:F2}m → 그립 앵커 보정 1회 (localPos={weapon.transform.localPosition:F3})");
                            }
                            else
                            {
                                Debug.Log($"[272차] GripGapFix: 손({handBone.name})↔메시 최근접점 {gap:F3}m < {GripGapFixThreshold:F2}m — 그립 정상, 보정 미발화");
                            }
                        }
                    }
                    return true;
                }

                // [TEST26-67차] 정점 기반 그립 — world AABB가 glTFast 임포트에서 크게 왜곡(사용자 실측 로그:
                //   검 bounds=(1.38,1.35,1.47) vs GLB 원본 (1.0,0.98,0.56))되어 이 값으로 계산하면 어긋난다.
                //   mesh 정점을 직접 분석해 그립점을 손 원점에 스냅. 실패 시 기존 bounds 경로로 폴백.
                if (pose.GripStrategy != 0 && ComputeGripPointsLocal(weapon, pose.GripStrategy, pose.GripGuardFactor, out Vector3 gripWorld, out Vector3 vertTip))
                {
                    Vector3 gripLocal = weapon.transform.InverseTransformPoint(gripWorld);
                    weapon.transform.localPosition -= handBone.InverseTransformPoint(gripWorld);
                    Vector3 gripAfter = weapon.transform.TransformPoint(gripLocal);
                    float handErr = Vector3.Distance(handBone.position, gripAfter);
                    Debug.Log($"[Weapon] 그립 정렬(정점 strategy={pose.GripStrategy}): gripLocal={gripLocal:F3}, 손오차={handErr:F3}m (0에 수렴=정상)");
                    tipWorld = vertTip;
                    return true;
                }

                var rends = weapon.GetComponentsInChildren<Renderer>();
                if (rends.Length == 0)
                {
                    Debug.LogWarning("[Weapon] 그립 정렬 스킵: 렌더러 없음 — 테이블 포즈 그대로 부착");
                    return false;
                }
                var b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                if (b.size.sqrMagnitude < 1e-10f) return false;

                // 무기 최장축 = 그립축
                int axis = 0;
                float len = b.size.x;
                if (b.size.y > len) { axis = 1; len = b.size.y; }
                if (b.size.z > len) { axis = 2; len = b.size.z; }

                // 신뢰 가드 (2026-09-13 P4): 최장축 L과 차장축 S의 비율이 미달이면 bounds 비신뢰.
                // 거의 정육면체 GLB(목검 (1.41,1.43,1.29) 실측)는 최장축 판정이 노이즈로 뒤집혀
                // 그립 오프셋 오차가 발생 → bounds 기반 오프셋/스케일 보정 스킵,
                // 타입별 GripPose 테이블 포즈 그대로 사용.
                // tipWorld는 테이블 TargetLen 기반 그립축 끝으로 반환 — 스윙 트레일 부착 보호.
                float secondLen = axis == 0 ? Mathf.Max(b.size.y, b.size.z)
                                : axis == 1 ? Mathf.Max(b.size.x, b.size.z)
                                : Mathf.Max(b.size.x, b.size.y);
                float asymRatio = secondLen > 0.0001f ? len / secondLen : float.MaxValue;
                if (!pose.IdOverride && asymRatio < BoundsTrustMinRatio)
                {
                    // 테이블 포즈 기준 그립축(+Y 축) 끝 = TargetLen 지점 (스케일 보정 없음 → 로컬 좌표 그대로)
                    tipWorld = weapon.transform.TransformPoint(new Vector3(0f, pose.TargetLen, 0f));
                    Debug.Log($"[Weapon] bounds 비신뢰(비대칭 {asymRatio:F2} 미달) — 테이블 포즈 사용");
                    return true;
                }

                // 스케일 보정 — 목표 길이 대비 0.4~2.2배 범위 밖만 균등 보정
                float scaleFix = 1f;
                if (len > 0.0001f && (len < pose.TargetLen * GripScaleMinRatio || len > pose.TargetLen * GripScaleMaxRatio))
                {
                    scaleFix = pose.TargetLen / len;
                    weapon.transform.localScale *= scaleFix;
                }

                // pivot-to-grip 오프셋(스케일 보정 배율 반영) → localPosition에서 차감
                Vector3 pivot = weapon.transform.position;

                // [TEST25-66차] 중앙 그립 — 그립점 = bounds 중앙(활 손잡이). 기존 끝면 휴리스틱은 하단 활끝을
                //   그립으로 잡아 offset Y +0.811m(손에서 0.8m 이탈 — Editor.log 실측)을 낳았다. 활 GLB는
                //   Y축 1.9m 좌우 대칭(피벗=중앙=손잡이 — 파싱 실측)이므로 중앙 스냅이 기하학적으로 정답.
                if (pose.GripCenter)
                {
                    Vector3 centerGrip = b.center;
                    Vector3 offC = handBone.InverseTransformPoint(pivot + (centerGrip - pivot) * scaleFix)
                                 - handBone.InverseTransformPoint(pivot);
                    weapon.transform.localPosition -= offC;
                    Vector3 dirC = (b.center - centerGrip).sqrMagnitude > 1e-8f
                        ? (b.center - centerGrip).normalized : weapon.transform.up;
                    Vector3 tipPreC = b.center + dirC * (len * 0.5f);
                    tipWorld = pivot + (tipPreC - centerGrip) * scaleFix;
                    Debug.Log($"[Weapon] 그립 정렬(중앙 그립): bone={handBone.name}, offset={offC:F3}, bounds={b.size:F2} (스케일=x{scaleFix:F2})");
                    return true;
                }

                // [2026-09-15 Phase H-GRIP] 그립부 결정 — 피벗 관례 우선.
                //   대부분의 무기 GLB는 피벗이 손잡이(그립부)에 있다. 피벗이 최장축 끝부(≤15% 또는 ≥85%)에
                //   있으면 그립부 = 피벗으로 간주해 bounds 오프셋 보정을 건너뛴다(테이블 튜닝 포즈 그대로 = 손에 정확히 부착).
                //   끝부가 아니면 기존 휴리스틱(낮은 쪽 → 손 근처) 사용, 타입별 GripEnd(±1) 강제값이 있으면 그것을 우선.
                float pivotT = Mathf.InverseLerp(AxisComponent(b.min, axis), AxisComponent(b.max, axis), AxisComponent(pivot, axis));
                bool pivotAtGrip = pivotT <= 0.15f || pivotT >= 0.85f;

                if (pose.GripEnd != 0)
                {
                    Vector3 forceGrip = FaceCenter(b, axis, pose.GripEnd < 0 ? b.min : b.max);
                    Vector3 offF = handBone.InverseTransformPoint(pivot + (forceGrip - pivot) * scaleFix) - handBone.InverseTransformPoint(pivot);
                    weapon.transform.localPosition -= offF;
                    Vector3 dirF = (b.center - forceGrip).normalized;
                    tipWorld = pivot + ((b.center + dirF * (len * 0.5f)) - forceGrip) * scaleFix;
                    Debug.Log($"[Weapon] 그립 정렬(타입강제 end={pose.GripEnd}): bone={handBone.name}, offset={offF:F3}, bounds={b.size:F2} (스케일=x{scaleFix:F2})");
                    return true;
                }
                if (pivotAtGrip)
                {
                    // 피벗 = 손잡이 → 오프셋 보정 없음. 팁은 피벗 반대쪽 최장축 끝.
                    Vector3 dirP = (b.center - pivot).sqrMagnitude > 1e-8f ? (b.center - pivot).normalized : weapon.transform.up;
                    Vector3 tipPreP = b.center + dirP * (len * 0.5f);
                    tipWorld = pivot + (tipPreP - pivot) * scaleFix;
                    Debug.Log($"[Weapon] 그립 정렬(피벗=그립부 신뢰 pivotT={pivotT:F2}): bone={handBone.name}, bounds={b.size:F2} (스케일=x{scaleFix:F2})");
                    return true;
                }

                // 기존 휴리스틱: 그립부(최하단부) = 최장축 양끝 면 중심 중 더 낮은 쪽.
                // 수평 무기(Y差 2cm 미만)는 손 원점에 가까운 쪽을 그립으로 판정.
                Vector3 eMin = FaceCenter(b, axis, b.min);
                Vector3 eMax = FaceCenter(b, axis, b.max);
                Vector3 grip = (eMax.y - eMin.y >= 0.02f) ? eMin
                             : (eMin.y - eMax.y >= 0.02f) ? eMax
                             : ((eMin - handBone.position).sqrMagnitude <= (eMax - handBone.position).sqrMagnitude ? eMin : eMax);

                // pivot-to-grip 오프셋(스케일 보정 배율 반영) → localPosition에서 차감 (pivot은 상단에서 선언)
                Vector3 gripScaled = pivot + (grip - pivot) * scaleFix;
                Vector3 offset = handBone.InverseTransformPoint(gripScaled) - handBone.InverseTransformPoint(pivot);

                // [TEST24-FIX G] 휴리스틱 과보정 방지 — offset이 과대(활/창: y −0.9 이상 등 로그 실측)하면
                // 그립축 방향의 과도한 이동이 '손에서 크게 벗어남'을 낳는다. 절대 상한을 두고 초과 시 clamp:
                // 가장 긴 성분만 상한(타입별 GripClampMax)으로 제한하되, 방향(부호)은 유지해 회귀 최소화.
                //   2026-09-16: 상한을 무기 타입별로 분리 — 대형 무기(활/창 1.0)는 큰 정렬 오프셋 허용, 검은 0.5 유지.
                float GripClampMax = pose.GripClampMax;
                Vector3 offClamped = offset;
                for (int a = 0; a < 3; a++)
                {
                    float v = offClamped[a];
                    if (Mathf.Abs(v) > GripClampMax)
                        offClamped[a] = Mathf.Clamp(v, -GripClampMax, GripClampMax);
                }
                weapon.transform.localPosition -= offClamped;
                if (offClamped != offset)
                    Debug.LogWarning($"[Weapon] 그립 오프셋 과보정 클램프: {offset:F3} → {offClamped:F3} (활/창 자루 중심 유지 접근)");

                // 팁 월드 좌표 = bounds 중심 + (최장축 방향 단위벡터 × 최장축 절반 길이) — 그립 반대편 끝.
                // 스케일 보정 배율(scaleFix)과 그립 재앵커링 이동을 반영한 최종 월드 좌표로 환산.
                Vector3 axisDir = (b.center - grip).normalized;       // 그립 → 팁 쪽 최장축 단위벡터
                Vector3 tipPre = b.center + axisDir * (len * 0.5f);   // 스케일 보정 전 팁(최장축 끝면 중심)
                tipWorld = pivot + (tipPre - grip) * scaleFix;

                Debug.Log($"[Weapon] 그립 정렬: bone={handBone.name}, offset={offset:F3}, bounds={b.size:F2} (스케일=x{scaleFix:F2})");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Weapon] 그립 정렬 실패(테이블 포즈 유지): {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// [TEST28-69차 후속6] DATA 모드 그립 — 유형별 규칙으로 칼끝 방향·그립점을 런타임 정점(Unity 공간)에서 산출해
        /// 회전 보정+그립 스냅까지 수행한다(16종 무기 GLB 단면 실측 기반).
        ///   검/단검: 끝 3슬라이스 평균 단면이 작은 쪽=칼끝(테이퍼), 최대 단면=가드 → 그립=가드에서 손잡이 끝 45% 지점.
        ///   창: 끝 5슬라이스 최대 단면이 큰 쪽=촉(헤드 벌어짐 — wood/stone 0.09 vs 0.05, steel/crystal 동일 실측) → 그립=버트에서 33%.
        ///   활: 장축 중앙 그립, 장축을 월드 상방으로(왼손 수직 활).
        /// 근접 무기 칼날은 팔뚝 방향(손→팔꿈치 = 자세 무관 하늘 쪽)으로 정렬 — "손잡이가 손에, 칼날은 하늘" 구현.
        /// </summary>
        static bool ComputeWeaponDataGrip(GameObject weapon, Transform handBone, GripPose pose, out Vector3 tipWorld, bool flipped = false)
        {
            tipWorld = Vector3.zero;
            try
            {
                MeshFilter best = null; int bestCount = 0;
                foreach (var mf in weapon.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf != null ? mf.sharedMesh : null;
                    if (m != null && m.vertexCount > bestCount) { bestCount = m.vertexCount; best = mf; }
                }
                if (best == null || bestCount == 0) return false;
                var mesh = best.sharedMesh;
                Vector3[] verts = mesh.vertices;
                if (verts == null || verts.Length == 0) return false;
                Bounds b = mesh.bounds;
                Vector3 size = b.size;
                int axis = 0; float len = size.x;
                if (size.y > len) { axis = 1; len = size.y; }
                if (size.z > len) { axis = 2; len = size.z; }
                if (len < 0.05f) return false;

                const int Slices = 20;
                float lo = b.min[axis];
                int o0 = (axis + 1) % 3, o1 = (axis + 2) % 3;
                var minO = new float[Slices]; var maxO = new float[Slices];
                for (int s = 0; s < Slices; s++) { minO[s] = float.MaxValue; maxO[s] = float.MinValue; }
                foreach (var v in verts)
                {
                    int s = Mathf.Clamp((int)((v[axis] - lo) / len * Slices), 0, Slices - 1);
                    if (v[o0] < minO[s]) minO[s] = v[o0];
                    if (v[o0] > maxO[s]) maxO[s] = v[o0];
                    if (v[o1] < minO[s]) minO[s] = v[o1];
                    if (v[o1] > maxO[s]) maxO[s] = v[o1];
                }
                float Cross(int s) => maxO[s] > minO[s] ? maxO[s] - minO[s] : 0f;

                Vector3 axisUnit = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;

                int tipEnd;    // +1=+축 끝이 칼끝, -1=-축 끝이 칼끝
                float gripT;   // 스팬 fraction 그립 위치
                if (pose.PoseType == WeaponType.Bow)
                {
                    tipEnd = +1; gripT = 0.5f;   // 활: 좌우 대칭 — 중앙 그립
                }
                else if (pose.PoseType == WeaponType.Spear)
                {
                    // 창: 촉 = 끝 5슬라이스 최대 단면이 큰 쪽(헤드 벌어짐)
                    float headMinus = 0f, headPlus = 0f;
                    for (int s = 0; s < 5; s++) headMinus = Mathf.Max(headMinus, Cross(s));
                    for (int s = Slices - 5; s < Slices; s++) headPlus = Mathf.Max(headPlus, Cross(s));
                    tipEnd = headMinus >= headPlus ? -1 : +1;
                    gripT = tipEnd < 0 ? 0.67f : 0.33f;   // 버트에서 33% — 실측 그립(스팬 0.62~0.67)
                }
                else SolveSwordTipAndGrip(Cross, Slices, out tipEnd, out gripT);

                // [237차] 뒤집힘 자동 교정 재판정 경로 — 팁-끝 진단이 뒤집힘을 확정하면 tipEnd 반전 +
                // 거울 gripT로 재정렬한다(기존 정렬 경로 재실행 — 가드 위치/산식 재용).
                if (flipped)
                {
                    tipEnd = -tipEnd;
                    gripT = 1f - gripT;
                }

                // [270차 H-2] 검 그립 1회차 트림 — 폼멸(=tipEnd 반대쪽 끝) 방향으로 gripT를 GripTrimT만큼 이동.
                //   gripT는 b.min[axis]=0 기준 스팬 fraction → tipEnd=+1이면 폼멸=T0(감소), tipEnd=-1이면 폼멸=T1(증가).
                //   뒤집힘 재판정(flipped) 미러 뒤에 적용해 어느 방향 선언에서도 "폼멸 방향"이 물리적으로 성립.
                //   사용자 지시[270차]: 접점=손잡이 중앙. 루프 2회차 — wood_sword GripTrimT=0.30만 적용(1회차 0.175 후 손잡이 상단 잔존 → 추가 이동).
                if (pose.GripTrimT > 0f)
                    gripT = Mathf.Clamp01(gripT + (tipEnd < 0 ? pose.GripTrimT : -pose.GripTrimT));

                // 그립점 = gripT 위치 ±2슬라이스 정점 무게중심(메시 로컬)
                float gLo = lo + len * Mathf.Clamp01(gripT - 2f / Slices);
                float gHi = lo + len * Mathf.Clamp01(gripT + 2f / Slices);
                Vector3 sum = Vector3.zero; int n = 0;
                foreach (var v in verts)
                {
                    if (v[axis] >= gLo && v[axis] <= gHi) { sum += v; n++; }
                }
                if (n == 0) return false;
                Vector3 gripMesh = sum / n;

                // 회전 보정 — 칼날축(그립→칼끝)을 손 공간에서 원하는 방향으로
                Vector3 bladeWorld = best.transform.TransformDirection(axisUnit * tipEnd).normalized;
                Vector3 desiredWorld;
                if (pose.PoseType == WeaponType.Bow)
                {
                    desiredWorld = Vector3.up;   // 활: 장축=월드 상방(왼손 수직 활)
                }
                else
                {
                    var animator = handBone.GetComponentInParent<Animator>();
                    Transform elbow = null;
                    if (animator != null)
                        elbow = IsLeftHandBone(handBone)
                            ? animator.GetBoneTransform(HumanBodyBones.LeftLowerArm)
                            : animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    // [무번호 83] 창: 촉 = 팔뚝 반대 방향(손→전방) — 검의 "칼날 하늘"(촉=elbow 방향) 계약이 창에
                    //   그대로 적용되면 찌르기 시 촉이 뒤를 향함(사용자 실측 11-20: "창을 반대로 들고 있는 것 같아").
                    //   [262차] 검/단검도 동일 증상("칼날이 몸 방향") 리포트 — elbow 방향(손→팔뚝)은 몸 쪽이므로
                    //   창 선례와 동일하게 팔뚝 반대 방향으로 반전한다(그립 회전 180° 역전 해소). 회전 보정은
                    //   FromToRotation(최장축 팁 방향 → desired)이 담당 — 최장축 기준 반전 성립(임의 Euler 미사용).
                    desiredWorld = elbow != null
                        ? (handBone.position - elbow.position).normalized
                        : Vector3.up;
                }
                Vector3 bladeInHand = handBone.InverseTransformDirection(bladeWorld);
                Vector3 desiredInHand = handBone.InverseTransformDirection(desiredWorld);
                if (bladeInHand.sqrMagnitude > 1e-8f && desiredInHand.sqrMagnitude > 1e-8f)
                {
                    Quaternion corr = Quaternion.FromToRotation(bladeInHand, desiredInHand);
                    weapon.transform.localRotation = corr * weapon.transform.localRotation;
                }

                // 회전 후 그립점 재스냅 — 그립 → 손 원점
                Vector3 gripWorld = best.transform.TransformPoint(gripMesh);
                weapon.transform.localPosition -= handBone.InverseTransformPoint(gripWorld);

                // [207차 P3] 플레이어 활 스케일 정규화 — wood_bow 장축 1.9m가 바디 배율 1.56
                //   (TerritoryBuilder 신장 1.16→1.80 전파)을 타고 월드 2.96m로 렌더(11-27 Editor.log:
                //   bounds=(0.55,2.96,0.72), 팁 y=-0.20m 지면 관통). 병사 선례 준용
                //   (GuardVisualAttachSystem: 활 목표길이=0.75×신장, NormalizeHandItemScale) —
                //   플레이어 신장 1.8m 기준 0.75×1.8=1.35m로 부착 직후 1회 균일 보정.
                //   중앙 그립(gripT=0.5)·LocalEuler=(0,90,0)·desiredWorld=up 유지 — 이번 라운드는
                //   크기만(방향 트림은 Play 체감 후 별도).
                if (pose.PoseType == WeaponType.Bow)
                {
                    NormalizePlayerBowScale(weapon, handBone, best);
                    // 스케일 보정으로 그립점이 이동할 수 있으므로 재스냅 — 그립=손 원점 유지(무보정 시 무동작)
                    gripWorld = best.transform.TransformPoint(gripMesh);
                    weapon.transform.localPosition -= handBone.InverseTransformPoint(gripWorld);
                }
                // [224S 후속] 비-활 DATA 경로(검/단검/창) 스케일 정규화 — DATA 분기 성공 시 ApplyBoundsGripAlignment가
                //   조기 반환해 구 bounds 경로의 TargetLen 스케일 보정에 도달하지 못하던 결함 수리.
                //   활 블록과 동일 순서 규약: 회전 보정 → 그립 재스냅 → 스케일 보정 → 손 원점 재스냅.
                else if (NormalizeDataWeaponScale(weapon, pose.TargetLen))
                {
                    // 스케일 보정으로 그립점이 이동 → 직전 재스냅 2줄 재용 — 그립=손 원점 유지
                    gripWorld = best.transform.TransformPoint(gripMesh);
                    weapon.transform.localPosition -= handBone.InverseTransformPoint(gripWorld);
                }

                // 팁(월드) = 그립에서 가장 먼 정점(스윙 트레일 부착용)
                // [270차 H-4] 원점 수리 — 위 재스냅 블록이 남긴 gripWorld는 최종 localPosition 스냅 '직전' 값이라,
                //   정점 좌표(스냅 '후' transform)와 원점이 불일치 → 스냅 이동량 Δ(=손−그립)만큼 팁 거리 왜곡.
                //   실측(probe270-grip3.log): TrimT=0.30의 정상 그립(gripT=0.15, 손잡이 중앙)에서 팁=0.14m < 중심=0.33m
                //   오판 → [237차] 뒤집힘 자동 교정이 발동해 gripT=0.85(미드블레이드)로 재정렬 — 손=가드 부착 회귀 원인.
                //   수리: 최종 스냅 '후' 그립점(=손 원점)을 다시 읽어 팁 거리를 실측 — 목검 그립 앵커 체인 복원.
                gripWorld = best.transform.TransformPoint(gripMesh);
                Vector3 farW = gripWorld; float farD = -1f;
                foreach (var v in verts)
                {
                    Vector3 w = best.transform.TransformPoint(v);
                    float d = (w - gripWorld).sqrMagnitude;
                    if (d > farD) { farD = d; farW = w; }
                }
                tipWorld = farW;
                Debug.Log($"[Weapon] 그립 정렬(DATA): bone={handBone.name}, type={pose.PoseType}, gripT={gripT:F2}, blade={bladeWorld:F2}→desired={desiredWorld:F2} — 손잡이=손 원점·칼날=팔뚝 방향");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Weapon] DATA 그립 실패(기존 경로 폴백): {e.Message}");
                return false;
            }
        }

        // ────── [207차 P3] 플레이어 활 DATA 그립 스케일 정규화 — 병사 선례 준용 ──────
        // 목표 = 활 비율 0.75 × 플레이어 신장 1.8m = 1.35m 월드(GuardVisualAttachSystem.WeaponLengthRatio의
        //   활 0.75×신장과 동일 규격 — NormalizeHandItemScale의 "실측 bounds 기반 균일 배수 보정 1회" 방식 이식).
        //   실측 1순위: 활 루트 자식 렌더러 bounds 합산의 y 성분 — DATA 그립이 장축을 월드 up으로 정렬한
        //   직후이므로 world AABB y=장축(wood_bow는 Y축 장축, 11-27 실측 bounds=(0.55,2.96,0.72)).
        //   폴백: 렌더러 bounds 무효 시 대표 메시 로컬 bounds.y × 손 본 체인 lossyScale.y
        //   (활 루트는 손 본 자식 — lossyScale.y에 바디 전파 배율 누적).
        //   실측 실패/보정 배율 상식 밖(0.05~20)이면 무동작 — 파손 방지(병사 선례 bounds 무효 가드 준용).
        static void NormalizePlayerBowScale(GameObject weapon, Transform handBone, MeshFilter primaryMesh)
        {
            const float PlayerHeight = 1.8f;                  // 플레이어 기준 신장(m) — TerritoryBuilder 전파 완료 값
            const float BowLengthRatio = 0.75f;               // 병사 선례와 동일 활 비율
            float targetLen = PlayerHeight * BowLengthRatio;  // = 1.35m

            // 1순위 — 렌더러 world bounds 합산 y(장축이 월드 up으로 정렬된 직후의 실측)
            var rends = weapon.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                if (b.size.y > 0.01f) { ApplyPlayerBowScale(weapon, b.size.y, targetLen); return; }
            }

            // 폴백 — 손 본 체인 배율 근사: 대표 메시 로컬 장축 × 손 본 lossyScale.y
            var mf = primaryMesh != null && primaryMesh.sharedMesh != null
                ? primaryMesh : weapon.GetComponentInChildren<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || handBone == null) return;
            ApplyPlayerBowScale(weapon, mesh.bounds.size.y * Mathf.Abs(handBone.lossyScale.y), targetLen);
        }

        /// <summary>실측 월드 장축 → 목표 길이 균일 배수 보정 1회. 실측 무효/배율 상식 밖이면 무동작(false).</summary>
        static bool ApplyPlayerBowScale(GameObject weapon, float worldLen, float targetLen)
        {
            if (worldLen <= 0.01f) return false;
            float k = targetLen / worldLen;
            if (float.IsNaN(k) || k < 0.05f || k > 20f)
            {
                Debug.LogWarning($"[Weapon] 활 스케일 정규화 스킵[207차 P3]: 실측 {worldLen:F2}m → 배율 {k:F3} 상식 밖 — 무동작");
                return false;
            }
            weapon.transform.localScale *= k;
            Debug.Log($"[Weapon] 활 스케일 정규화[207차 P3]: 실측 장축 {worldLen:F2}m → ×{k:F3} (목표 {targetLen:F2}m = 0.75×1.8m)");
            return true;
        }

        /// <summary>
        /// [224S 후속] 비-활 DATA 그립 경로 스케일 정규화 — 구 bounds 경로의 TargetLen 스케일 보정 계약을
        /// DATA 경로에서 재현한다. 실측 기준은 무기 렌더러 union world AABB 최장축 — 정점 최다 단일 메시는
        /// 다중 노드 스케일 혼합 GLB에서 시각 진실과 어긋난다(224차 Play 실측: 대표 메시 1.56m vs union 2.16m).
        /// union 최장축이 TargetLen의 GripScaleMinRatio~GripScaleMaxRatio 허용 밴드 밖일 때만 TargetLen로
        /// 균등 배수 보정 1회(밴드 내 원본 스케일 존중 — 창 현측 불변). 실측 무효/배율 상식 밖이면 무동작(false) —
        /// NormalizePlayerBowScale 가드 선례 준용. 적용 성공 시 true — 호출부는 그립점을 손 원점에 재스냅한다.
        /// </summary>
        static bool NormalizeDataWeaponScale(GameObject weapon, float targetLen)
        {
            if (weapon == null || targetLen <= 0.01f) return false;
            var rends = weapon.GetComponentsInChildren<MeshRenderer>();
            if (rends.Length == 0) return false;
            Bounds pb = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) pb.Encapsulate(rends[i].bounds);
            float worldLen = Mathf.Max(pb.size.x, pb.size.y, pb.size.z);
            if (worldLen <= 0.01f) return false;
            if (worldLen >= targetLen * GripScaleMinRatio && worldLen <= targetLen * GripScaleMaxRatio) return false;
            float k = targetLen / worldLen;
            if (float.IsNaN(k) || k < 0.05f || k > 20f)
            {
                Debug.LogWarning($"[Weapon] DATA 스케일 정규화 스킵: 실측 최장축 {worldLen:F2}m → 배율 {k:F3} 상식 밖 — 무동작");
                return false;
            }
            weapon.transform.localScale *= k;
            Debug.Log($"[Weapon] DATA 스케일 정규화: 실측 최장축 {worldLen:F2}m → ×{k:F3} (목표 {targetLen:F2}m, 허용 밴드 {GripScaleMinRatio:F1}~{GripScaleMaxRatio:F1}배)");
            return true;
        }

        /// <summary>손 본이 왼손인지 — 이름 토큰 판정(LeftHand/left_hand/hand_l 등).</summary>
        static bool IsLeftHandBone(Transform handBone)
        {
            string tn = handBone.name.ToLowerInvariant();
            return tn.Contains("lefthand") || tn.Contains("left_hand") || tn.Contains("hand_l") || tn.EndsWith("_l") || tn.EndsWith(":lefthand");
        }

        /// <summary>
        /// [TEST26-67차] mesh 정점 기반 그립점/팁 산출(월드 좌표 반환).
        /// 전략 1: 최장축 중앙(활 손잡이 — GLB 파싱 실측: Y축 1.9m 대칭, 피벗=중앙).
        /// 전략 2: 최장축 20 슬라이스 단면 분석 — 최대 단면(가드/창날)에서 끝 단면이 더 작은 쪽(손잡이/버트)으로
        /// factor만큼 진행한 지점 ±1 슬라이스 정점 무게중심. 월드 좌표 반환으로 자식 노드 변환/스케일과 무관.
        /// </summary>
        static bool ComputeGripPointsLocal(GameObject weapon, byte strategy, float factor, out Vector3 gripWorld, out Vector3 tipWorld)
        {
            gripWorld = default; tipWorld = default;
            try
            {
                MeshFilter best = null; int bestCount = 0;
                foreach (var mf in weapon.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf != null ? mf.sharedMesh : null;
                    if (m != null && m.vertexCount > bestCount) { bestCount = m.vertexCount; best = mf; }
                }
                if (best == null || bestCount == 0) return false;
                var mesh = best.sharedMesh;
                Vector3[] verts = mesh.vertices;
                if (verts == null || verts.Length == 0) return false;
                Bounds b = mesh.bounds;
                Vector3 size = b.size;
                int axis = 0; float len = size.x;
                if (size.y > len) { axis = 1; len = size.y; }
                if (size.z > len) { axis = 2; len = size.z; }
                if (len < 0.05f) return false;

                Vector3 gripMesh;
                if (strategy == 1)
                {
                    gripMesh = b.center;
                }
                else
                {
                    const int Slices = 20;
                    float lo = b.min[axis];
                    float span = len;
                    var minO = new float[Slices]; var maxO = new float[Slices];
                    int o0 = (axis + 1) % 3, o1 = (axis + 2) % 3;
                    for (int s = 0; s < Slices; s++) { minO[s] = float.MaxValue; maxO[s] = float.MinValue; }
                    foreach (var v in verts)
                    {
                        int s = Mathf.Clamp((int)((v[axis] - lo) / span * Slices), 0, Slices - 1);
                        if (v[o0] < minO[s]) minO[s] = v[o0];
                        if (v[o0] > maxO[s]) maxO[s] = v[o0];
                        if (v[o1] < minO[s]) minO[s] = v[o1];
                        if (v[o1] > maxO[s]) maxO[s] = v[o1];
                    }
                    int guardSlice = 0; float bestCross = -1f;
                    for (int s = 0; s < Slices; s++)
                    {
                        float cross = maxO[s] - minO[s];
                        if (cross > bestCross) { bestCross = cross; guardSlice = s; }
                    }
                    float cross0 = maxO[0] - minO[0];
                    float cross1 = maxO[Slices - 1] - minO[Slices - 1];
                    int endSlice = cross1 <= cross0 ? Slices - 1 : 0;   // 끝 단면이 작은 쪽 = 손잡이(버트)
                    int gripSlice = Mathf.RoundToInt(Mathf.Lerp(guardSlice, endSlice, Mathf.Clamp01(factor)));
                    float gLo = lo + span * (gripSlice - 1) / Slices;
                    float gHi = lo + span * (gripSlice + 2) / Slices;
                    Vector3 sum = Vector3.zero; int n = 0;
                    foreach (var v in verts)
                    {
                        if (v[axis] >= gLo && v[axis] < gHi) { sum += v; n++; }
                    }
                    if (n == 0) return false;
                    gripMesh = sum / n;
                }

                // 그립점(월드) + 팁(그립점에서 가장 먼 정점 — 스윙 트레일 부착용)
                Vector3 gW = best.transform.TransformPoint(gripMesh);
                Vector3 far = gW; float farD = -1f;
                foreach (var v in verts)
                {
                    Vector3 w = best.transform.TransformPoint(v);
                    float d = (w - gW).sqrMagnitude;
                    if (d > farD) { farD = d; far = w; }
                }
                gripWorld = gW;
                tipWorld = far;
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Weapon] 정점 그립 분석 실패(기존 경로 폴백): {e.Message}");
                return false;
            }
        }

        /// <summary>bounds의 지정축 끝면 중심점(나머지 축은 bounds 중심) — 그립부 후보 좌표.</summary>
        static Vector3 FaceCenter(Bounds b, int axis, Vector3 end)
        {
            Vector3 c = b.center;
            if (axis == 0) c.x = end.x;
            else if (axis == 1) c.y = end.y;
            else c.z = end.z;
            return c;
        }

        /// <summary>검 해제. 장착된 검이 있으면 파괴하고 상태를 초기화.</summary>
        public static void Unequip()
        {
            UnequipInternal(logOnDestroy: true);
        }

        /// <summary>내부 해제 경로 (Equip 재사용 시 로그 억제).</summary>
        static void UnequipInternal(bool logOnDestroy)
        {
            // [65차 P1] 해제되는 무기의 로드아웃 Equipped 플래그만 해제 — 등록(ItemId) 자체는 유지
            // (핫바 등록도 유지 = 재장착 토글 가능). Equip의 선제 해제 경로(logOnDestroy=false)도 동일 통과.
            ClearLoadoutEquippedFlag(CurrentId);

            if (_current != null)
            {
                Object.Destroy(_current);
                if (logOnDestroy)
                    Debug.Log($"[WeaponEquipManager] 🔓 검 해제: {CurrentId}");
            }
            else if (logOnDestroy)
            {
                Debug.Log("[WeaponEquipManager] 해제할 장착 검 없음");
            }
            _current = null;
            CurrentId = null;
            CurrentType = WeaponType.Fist;
        }

        // =====================================================================
        //  [65차 P1] 무기 로드아웃 2슬롯 — 피그마 15:33/221:8(무기 슬롯 1·2 + 핫키 배지 1/2).
        //  장착 무기를 핫바 1·2번에 자동 등록해 숫자키 1·2로 즉시 전환
        //  (핫바 ActivateAssignedItem의 무기 토글 경로 재사용).
        // =====================================================================

        /// <summary>로드아웃 슬롯 1개 — id/타입/장착 여부. Equipped는 런타임 상태(저장 대상 아님).</summary>
        public struct WeaponLoadoutEntry { public string ItemId; public WeaponType Type; public bool Equipped; }

        private static readonly WeaponLoadoutEntry[] _loadout = new WeaponLoadoutEntry[2];
        private const string LoadoutPrefsId = "poison_weapon_loadout_{0}";

        /// <summary>지연 로드 게이트 — 게임 부팅 1회(최초 로드아웃 접근 시) PlayerPrefs 복원.</summary>
        static bool _loadoutLoaded;

        /// <summary>로드아웃 슬롯 조회(index0 = 0/1). 범위 밖 = default(빈 슬롯). 최초 접근 시 prefs에서 복원.</summary>
        public static WeaponLoadoutEntry GetLoadoutSlot(int index0)
        {
            LoadLoadoutFromPrefs();
            return (uint)index0 < 2u ? _loadout[index0] : default;
        }

        /// <summary>
        /// 장착 무기를 로드아웃 2슬롯에 등록(Equip 성공 분기 후크 — public: EditMode 테스트 직접 호출용).
        ///   - 동일 id 기등록 → 그 슬롯 유지(등록 갱신만, 재배치 금지).
        ///   - [0] 비어 있으면 [0], 아니면 [1] — [1]도 차면 [1] 덮어쓰기(최근 장착 우선).
        ///   - 등록 직후 핫바 연동: HotbarUIUTK.AssignItem(슬롯index, GetItemById(id)) —
        ///     Systems는 UI 어셈블리 참조 불가(asmdef 방향)라 리플렉션 호출
        ///     (TerritoryManager.FindTypeInAssemblies 선례). 조회 실패 시 경고 1건 + 로드아웃 등록은 유지.
        /// 전체 try-catch 격리 — 핫바/로드아웃 실패가 장착을 중단시키지 않는다.
        /// </summary>
        public static void RegisterWeaponLoadout(string id, WeaponType type)
        {
            try
            {
                LoadLoadoutFromPrefs();
                if (string.IsNullOrEmpty(id)) return;

                // 동일 id 기등록 슬롯 탐색 — 있으면 그 슬롯 유지
                int target = -1;
                for (int i = 0; i < _loadout.Length; i++)
                {
                    if (_loadout[i].ItemId == id) { target = i; break; }
                }
                if (target < 0)
                    target = string.IsNullOrEmpty(_loadout[0].ItemId) ? 0 : 1;   // [0] 우선, 포화 시 [1] 덮어쓰기

                _loadout[target].ItemId = id;
                _loadout[target].Type = type;
                _loadout[target].Equipped = true;
                SaveLoadoutSlot(target);

                // 등록 직후 핫바 연동 — 로드아웃 슬롯 0/1 = 핫바 슬롯 1/2(index 0/1)
                PushWeaponToHotbar(target, id);

                Debug.Log($"[WeaponLoadout] 무기 {id} → 로드아웃 슬롯 {target + 1} + 핫바 {target + 1}번 등록");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[WeaponLoadout] 로드아웃 등록 실패(장착은 유지): {e.Message}");
            }
        }

        /// <summary>poison_weapon_loadout_{0}/{1}에서 ItemId/Type 복원(부팅 1회 게이트). Equipped는 항상 false 시작.</summary>
        static void LoadLoadoutFromPrefs()
        {
            if (_loadoutLoaded) return;
            _loadoutLoaded = true;
            for (int i = 0; i < _loadout.Length; i++)
            {
                string baseKey = string.Format(LoadoutPrefsId, i);
                string id = PlayerPrefs.GetString(baseKey, "");
                if (string.IsNullOrEmpty(id))
                {
                    _loadout[i] = default;   // 키 부재 = 빈 슬롯 — in-memory 잔재 정리(재부팅/테스트 일관성)
                    continue;
                }
                _loadout[i].ItemId = id;
                _loadout[i].Type = (WeaponType)PlayerPrefs.GetInt(baseKey + "_type", (int)WeaponType.Sword);
            }
        }

        /// <summary>슬롯별 PlayerPrefs 저장(id + type int). 빈 슬롯은 키 삭제.</summary>
        static void SaveLoadoutSlot(int index)
        {
            if ((uint)index >= 2u) return;
            string baseKey = string.Format(LoadoutPrefsId, index);
            var e = _loadout[index];
            if (string.IsNullOrEmpty(e.ItemId))
            {
                PlayerPrefs.DeleteKey(baseKey);
                PlayerPrefs.DeleteKey(baseKey + "_type");
            }
            else
            {
                PlayerPrefs.SetString(baseKey, e.ItemId);
                PlayerPrefs.SetInt(baseKey + "_type", (int)e.Type);
            }
            PlayerPrefs.Save();
        }

        /// <summary>해제된 무기 슬롯의 Equipped 플래그 해제(등록 유지). Equipped는 비저장 상태라 prefs 쓰기 없음.</summary>
        static void ClearLoadoutEquippedFlag(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            try
            {
                LoadLoadoutFromPrefs();
                for (int i = 0; i < _loadout.Length; i++)
                {
                    if (_loadout[i].ItemId == id && _loadout[i].Equipped)
                    {
                        _loadout[i].Equipped = false;
                        return;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[WeaponLoadout] Equipped 플래그 갱신 실패: {e.Message}");
            }
        }

        /// <summary>
        /// 핫바 자동 등록 — HotbarUIUTK.AssignItem(index, PlayerInventory.GetItemById(id)) 리플렉션 호출.
        /// Systems→UI 어셈블리 직접 참조 불가(asmdef 방향, TerritoryManager 선례).
        /// ItemData는 Core 타입이라 리플렉션 인자로 직접 전달 가능.
        /// 실패(타입/메서드 미발견, 아이템 조회 실패) 시 경고 1건 — 로드아웃 등록은 유지.
        /// </summary>
        static void PushWeaponToHotbar(int slotIndex, string id)
        {
            try
            {
                var hotbarType = System.Type.GetType("ProjectName.UI.Toolkit.HotbarUIUTK, ProjectName.UI");
                if (hotbarType == null)
                {
                    // 폴백: 로드된 전체 어셈블리 스캔(TerritoryManager.FindTypeInAssemblies 선례)
                    foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        hotbarType = asm.GetType("ProjectName.UI.Toolkit.HotbarUIUTK");
                        if (hotbarType != null) break;
                    }
                }
                if (hotbarType == null)
                {
                    Debug.LogWarning("[WeaponLoadout] HotbarUIUTK 타입 미발견 — 핫바 자동 등록 스킵(로드아웃 등록은 유지)");
                    return;
                }

                var item = PlayerInventory.GetItemById(id);
                if (item == null)
                {
                    Debug.LogWarning($"[WeaponLoadout] 핫바 등록용 ItemData 조회 실패: {id} — 로드아웃 등록은 유지");
                    return;
                }

                var assign = hotbarType.GetMethod("AssignItem", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (assign == null)
                {
                    Debug.LogWarning("[WeaponLoadout] HotbarUIUTK.AssignItem 미발견 — 핫바 자동 등록 스킵(로드아웃 등록은 유지)");
                    return;
                }
                assign.Invoke(null, new object[] { slotIndex, item });
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[WeaponLoadout] 핫바 연동 실패(로드아웃 등록은 유지): {e.Message}");
            }
        }

        /// <summary>PlayerCombat에 해당 타입의 WeaponData를 반영 (전투 스탯/클립 모드 동기화).
        /// tierMultiplier ≠ 1이면 damage 등급 보정 복제본을 전달 — 정적 스탯 인스턴스는 오염하지 않음.</summary>
        static void SyncPlayerCombat(WeaponType type, float tierMultiplier, string equipId)
        {
            if (PlayerCombat.Instance == null) return;
            var baseData = type == WeaponType.Bow ? WeaponData.Bow
                     : type == WeaponType.Spear ? WeaponData.Spear
                     : WeaponData.Sword;
            PlayerCombat.Instance.SetWeapon(tierMultiplier != 1f ? baseData.CreateTieredCopy(tierMultiplier) : baseData);

            // 2026-09-12(P5): 무기별 애니 판정 가시화 — 38차 [Equip] 로그 0건 규명용(로직 미변경).
            // 활=ArcheryShot(활발사) / 창=Attack(찌르기) / 그 외(검)=WeaponCombo(3연타)
            Debug.Log($"[Equip] 무기 애니 경로 결정: {type} → {(type == WeaponType.Bow ? "ArcheryShot(활발사)" : type == WeaponType.Spear ? "Attack(찌르기)" : "WeaponCombo(3연타)")} (equipId={equipId}, 배율={tierMultiplier})");
        }
    }
}
