# 214차 계획 — 창 2단 판정 · 화살 조준 카메라 근본 수리 · 검 그립 · 말 골격 · 폭탄 GLB/플루언트

> 작성: 2026-11-28 (계획 전용 — 승인 전 구현 0건)
> 리서치: 읽기전용 서브에이전트 1(창·검 완료) + 감독자 읽기전용 발견(화살·말·폭탄 — 위임 타임아웃분 직접 수행, 정책 §2.1 Discovery 허용)
> 증거 기준: 정적 코드 + GLB 오프라인 파싱 + **오늘 11-28 10:31 Play 세션 Editor.log 실측**

---

## 판정 요약 (5건 — 4건 근원 확정, 1건 프로브 선행)

| # | 증상 | 근원 | 확정도 |
|---|------|------|--------|
| 1 | 창 2번째 휘두르기 피격판정 없음 | PlayerCombat 입력 게이트가 창 더블탭을 쿨다운으로 거절(죽은 우회절) | **확정**(로그 실측) |
| 2 | 화살이 조준선 방향으로 안 나감 | 조준 카메라가 여전히 원점 매몰 카메라 — 207차 수리의 '원점 카메라 신규 생성' 분기 잔존 | **확정**(로그 실측) |
| 3 | 검 손잡이 그립 반대 | ①가드 오탐(칼날=최대 단면) ②glTFast X축 미러 — 이중 근원 | **확정**(오프라인 재현) |
| 4 | 말 다리 뒤집힘 | 클립(갈색마 리그) 로컬값이 GLB 바인드와 불일치 — Root만 잠근 207차 수리의 잔여 왜곡 | **고확신**(프로브 실측 기반) |
| 5 | 폭탄: 구형 → GLB 대체 + 플루언트 고품질 | 손에 쥔 폭탄이 여전히 검은 스피어(Bomb_InHand), 투척 GLB 부착 성패 로그 부재 | 확정(구조) |

---

## P1 — 창 2단 피격판정 수리 (확정 근원 · 최소 수리)

**근원 (확정)**
- `PlayerCombat.cs:1532-1533` 거절식:
  `if (ShouldRejectMeleeAttack(comboActive, comboFollowup, expiredComboRestart, canAttack) || (useSpearDriver && !canAttack && !spearFollowup && !spearRestart))`
- 창 입력 시 `comboActive/comboFollowup/expiredComboRestart` 전부 false(근접콤보 전용 플래그, `ShouldUseMeleeCombo=fistOrSword&&ready` :1632-1634) → 첫 항 = `!canAttack`. 우변 스피어 우회절은 `!canAttack`이 참일 때만 의미가 있으므로 **논리적으로 도달 불가(죽은 코드)**.
- **오늘 로그 실측**: `attack rejected type=Spear ... spearFollowup=True` (승인되어야 할 플래그가 true인 채 거절) · `Spear segment accepted=1` 다수 / **`accepted=2` 0건** · `[Spear] WeaponCombo follow-up hit resolved` 0건 — 스윙1만 매번 성공.
- 쿨다운원: `WeaponData.cs:29` `Spear = new WeaponData("창", 10f, 1.5f, ...)` → canAttack 게이트 1.5s. 클릭2가 더블탭 밴드(<1.5s)에 들어오면 델타 자체가 발행 안 됨 → 드라이버 2단 미승인.

**수리 (L1 권장 — 게이트 우선순위 교체, 1줄)**
```
bool rejected = useSpearDriver
    ? (!canAttack && !spearFollowup && !spearRestart)      // 창: 창 플래그가 권위 판정
    : ShouldRejectMeleeAttack(comboActive, comboFollowup, expiredComboRestart, canAttack);
if (rejected) { ...기존 거절 로그 유지... }
```
- 게이트 수리 후 계약: 0~1.8s 클릭2=팔로업(스윙2), ≥1.8s=만료 재시작(스윙1 재발사) — 기존 드라이버 계약 그대로(`HumanoidClipDriver.cs:143` 윈도우 정의·`:290/:295/:1084/:1104` 소비 — 205차 배치 확인済).

**범위 파일**: `Assets/Scripts/Systems/PlayerCombat.cs` (게이트 1식), `Assets/Scripts/Tests/EditMode/SpearComboHit205Tests.cs` (소스핀 보강 — 스피어 우회가 ShouldRejectMeleeAttack보다 선행 평가됨을 정규식 핀, RegisteredMeleeComboTests 패턴 준용)

**검증**: 컴파일 CS 0 · 신규 핀 GREEN · 집중 재런(-testFilter SpearCombo) — Play 기대: 더블클릭 → `accepted=2` + 2단 히트 로그 + 체감 데미지.

---

## P2 — 화살 조준 카메라 근본 수리 (207차 수리의 미완결부)

**근원 (오늘 로그 실측 — 확정)**
- `[BowAim] ... camId=-2552 camPos=(0.00, 0.00, 0.00)` — 조준 레이 원점이 여전히 세계 원점. `rayD y≈−0.73~−0.86`(원점에서 아래를 향함) → aim point가 원점 근처 지하/지면 → `velocity y=−42~−52`로 화살이 발사 즉시 전방 지면으로 꽂힘. "조준선 방향으로 안 나간다"의 실체.
- 발사 수학은 무죄(195차 판정 유지): dir=muzzle→aimPoint 정확. **카메라 선택이 틀렸을 뿐.**
- 207차 수리가 왜 안 잡았나: `PlayerMovement.cs:~1602` 취득 체인의 **"씬에 카메라가 없습니다! 카메라를 생성합니다" 분기가 여전히 원점(0,0,0)에 new Main Camera를 생성**해 FollowCamera로 봉인. 자가치유(1)는 파괴/비활성일 때만 재바인딩 — 원점 카메라는 살아있으므로 치유 발화 0. `IsPlausibleAimCamera` 60m 가드는 플레이어가 원점 근처(실측 muzzle z≈7.5 → 거리 ~8m)라 **통과해 무력**.
- 207차 프로브의 정상 세션(카메라 1개·(0.29,11.50,−6.01) 전바인딩)과 오늘 세션의 차이 = 취득 시점에 실렌더 카메라가 체인에 보였느냐 — 타이밍 의존적이라 재발 구조.

**수리 (3단)**
1. **원점 신규 생성 분기 제거**(근본): 취득 체인에서 카메라 미발견 시 생성 대신 **null 유지 + 다음 프레임 재시도**(자가치유(1) 루프가 실렌더 카메라 출현 시 자동 바인딩 — Setup 씬 부트가 카메라를 만들어주므로 수 프레임 내 수렴). 원점 카메라라는 범죄 자체를 소멸.
2. **셋업 주도 조기 등록**(보강): `TestTerritoryCombatSetup.SetupCamera`(:1603 부근)가 카메라 생성 직후 `PlayerMovement` 공개 등록 API(신설 — 예: `RegisterFollowCamera(Camera)`)를 호출 — 단일 진실원을 타이밍과 무관하게 조기 확정. (MainScene 등 다른 셋업 스크립트 카메라 생성처 동일 적용 — 구현 시 `new GameObject("Main Camera")` / `.tag="MainCamera"` 생성처 전수 grep 후 대상 확정)
3. **가드 방어 깊이**: `IsPlausibleAimCamera`에 '월드 원점 근접 카메라 기각' 항 추가(계층상 살아있어도 조준 진실원 부적격 — 후속 방어선).

**범위 파일**: `Assets/Scripts/Systems/PlayerMovement.cs`(취득 체인·등록 API), `Assets/Scripts/Systems/TestTerritoryCombatSetup.cs`(등록 호출), `Assets/Scripts/Systems/PlayerCombat.cs`(가드 보강 — 선택), `Assets/Scripts/Tests/EditMode/HorseArrowCamera207Tests.cs`(A계열 갱신 — 생성 분기 소멸 핀 전환)

**검증**: 컴파일 CS 0 · 계약 갱신 GREEN · 전수 baseline 1:1 — Play 기대: `[BowAim] camPos=팔로우 실좌표(0,0,0 아님)` + 리티클 조준점 착탄 체감.

---

## P3 — 검 그립 수리 (이중 근원 — 미러 불변 판정으로 교체)

**근원 (오프라인 재현 — 확정)**
- 판정부 `WeaponEquipManager.cs:574-580`: 검 브랜치가 "최대 단면=가드" 앵커 — wood_sword.glb(4,044 verts) 단면 프로파일 실측: 칼날부 폭 0.57~0.70(**argmax T≈0.175=칼날에 찍힘**), 진가드 T≈0.72~0.78, 손잡이 협부 0.22~0.28 → **tipEnd를 손잡이 쪽 끝으로 선언(오답)**.
- 여기에 **glTFast 런타임 임포트 X축 미러**가 겹침 — 런타임 로그 gripT=**0.90** = 원본 판정(0.096)의 정확한 거울값(장착 3회 전부 동일). 창(긴축 Z)은 미러 영향 0(로그 gripT=0.67=원본 그대로) — X미러가 두 관측을 동시 설명하는 유일 해. 검 7종 중 긴축 X는 wood_sword뿐.
- 결과: 손이 칼날 끝단에 스냅 + (실제)손잡이가 팔뚝 방향 정렬 = "손잡이가 반대" 체감과 정확히 일치. 11-27 AO 재베이크는 무관(형상 동일 실측).

**수리 (미러-불변)**
1. 검 브랜치 판정을 **끝 상대 비교**로 교체 — 지속 5슬라이스 최대 단면(또는 반Span 평균)이 넓은 쪽=칼날 → tipEnd(창의 headMinus/headPlus 검증 패턴 준용). 원본·미러 양쪽에서 동일 물리 끝 지칭(실측: 칼날쪽 0.695 vs 손잡이쪽 0.493).
2. 그립 앵커 = **손잡이 협부 런 무게중심**(목표 gripT≈0.86~0.88 — 손잡이 중간) — "손에 딱" 정착.
3. (선택 경화) glTFast X-플립 명시 보상 — 1+2 채택 시 불요, 유지 보수용 옵션으로만 기록.

**범위 파일**: `Assets/Scripts/Systems/WeaponEquipManager.cs`(검 브랜치 판정+앵커), 신규 EditMode 계약(wood_sword 기대값 tipEnd=칼날쪽·gripT≈손잡이 — 오프라인 산출식 고정, 176차식 '미러 미적용 원본 기준 검증' 허점 차단)

**검증**: 컴파일 CS 0 · 신규 계약 GREEN — Play 기대: wood_sword 손잡이 손 정착·칼날 바깥. (타 검 6종 회귀 = 긴축 Z라 판정 경로 동일 유지 확인)

---

## P4 — 말 골격 포즈 수리 (프로브 선행 → 델타 리타깃)

**근원 (고확신 — 207차 프로브 실측 기반)**
- 클립(갈색마 FBX 리그로 저작)의 골격 로컬값이 백마 GLB 바인드와 불일치 — 프로브 실측: `spine.001` 클립 구동 `localEuler=(20,357,182)` vs 바인드 `(338,180,0)`(spine.002~006도 전부 상이) → Root만 잠근 207차 `HorseRootPoseLock`은 몸통·다리 잔여 왜곡을 남김 = **"다리 뒤집힘"**.
- 207차 자체 경고 예측 정확 적중("Root만 복원이면 spine 로컬값이 갈색마 리그 규약이면 잔여 왜곡 가능").
- 말 컨트롤러(백마_AC)는 Walk/Gallop/Rear/Idle 4상태 전부 갈색마 클립 → 잠금식 전골격 바인드 락은 **탑승 보행 애니까지 정지**시켜 부적격.

**수리 (2단)**
- **H1 바인드 델타 프로브**(수정 0건): 에디터 배치 프로브가 ①갈색말 대기/걷기/질주/앞발 FBX의 바인드 localRotation(클립 리그 X 기준) ②백마/적토마/황마 GLB의 바인드 localRotation(대상 리그 Y) 전수 캡처 → 본경로 매칭(195차 38/38 선례) → **per-bone 델타 상수 테이블 산출**. 3품종 바인드가 서로 동일한지 동시 판정(동일하면 테이블 1벌, 상이하면 품종별).
- **H2 런타임 보정 확장**: `HorseRootPoseLock` → `HorseSkeletonPoseCorrector` 확장 — LateUpdate에서 클립 구동 **후** per-bone 델타 쿼터니언 보정 적용(바인드 델타 리타깃 — 4상태 전부 유효, 정적 봉인 아님). 테이블 미발견 본은 현행 동작 폴백. 에셋 무손상(클립/GLB 수술 불요).
- (대안 비교 기록) 클립 자체를 품종 리그용으로 오프라인 베이크하는 영구 수리도 가능하나 비용 큼 — 델타 런타임 보정이 최소 변경이고 195차 AnimationMode 샘플링 패턴으로 검증 가능.

**범위 파일**: `Assets/Scripts/Systems/HorseMountSystem.cs`(락→보정 확장), 신설 `Assets/Editor/HorseBindDeltaProbe214.cs`(프로브), 산출 테이블 상수 + 신규 계약테스트(샘플 포즈 캡처 vs 기대 — StartAnimationMode 선행 계약 준수, 195차 함정 반영)

**검증**: 컴파일 CS 0 · 프로브 리포트+계약 GREEN — Play 기대: 말 정립 자세(다리 정방향) + Idle/Walk/Gallop 애니 지속.

---

## P5 — 폭탄 GLB 완전 대체 + 플루언트 투척 고품질화

**현행 실측**
- 투척 폭탄: GLB 부착 **이미 배선**(201차 — `bomb_explosive`→`bomb` 폴백, 구형 지름 정규화, 구형 MeshRenderer OFF, 콜라이더 무손상) — 단, **부착 성패 로그 부재**로 Play에서 실패 시 무음 폴백(진단 불가).
- **손에 쥔 폭탄 = 여전히 검은 스피어**(`BombArmController.cs:506-516` Bomb_InHand CreatePrimitive(Sphere)) — 무장/조준 내내 보이는 것이 사용자가 보는 "구형"의 유력 주체.
- bomb_explosive.glb/bomb.glb 실존(Resources/Models/UserProvided/, 단일 메시·baseColorTexture 보유 — 렌더 정상권).
- 투척 애니 후보 실존: `Assets/Animations/Mixamo/Throw In.fbx`·`Assets/Animations/MeshyUser/Crouch_Pull_and_Throw.fbx` + Player_AC에 `Toss` 상태 존재(L473) — 배선 조사 후 채택.

**수리/고품질화 (플루언트)**
1. **손 폭탄 GLB 교체**: CreateHandVisual을 스피어→GLB 로드+최대축 bombScale 정규화(투척 GLB 경로 :578-616 재용 — 폴백 체인 동일). 구형 프리미티브 소멸.
2. **투척 GLB 부착 로그**: 부착 성공(키·bounds·스케일)/폴백 발동 시 1회 로그 — 무음 폴백 제거(진단 가능성 계약).
3. **플루언트 투척 연출**(기존 계약 위에 얹기):
   - 투척 애니 트리거 배선(Toss 상태 또는 Throw In 클립 — HumanoidClipDriver 트리거 패턴 준용, 구현 시 현재 Toss 매핑 조사 후 결정)
   - 비행 스핀: 투척 폭탄 GLB가 진행 방향 축으로 천천히 회전(탄 회전 감)
   - 트레일: 기존 절차 PS+리본 유지 + **VFX_Trail**(208차 임포트 — TrailRenderer 3겹 리본, Resources 복사본) 추가 부착 — 스토어급 잔상
   - 발사 순간 머즐 플래시(소형)+ 착지 직전 퓨즈 불꽃 강조 — 슬로우모션 신설 금지 계약(212차) 준수
   - 유지 계약: 착지 빨간 링(Bomb.cs)·호 그라디언트/대시/착지 펄스(207차)·폭발 다단(A→B→C→E, 충격링 제거 유지)·물리(스피어 콜라이더+Rigidbody) 전부 무손상
4. 상수 트림 후보 Play 후 결정: 스핀 속도·VFX_Trail time/폭·플래시 크기.

**범위 파일**: `Assets/Scripts/Systems/BombArmController.cs`(손 GLB·로그·스핀·플래시), `Assets/Scripts/Systems/HumanoidClipDriver.cs` 또는 폭탄 발사 경로(투척 애니 트리거 — 조사 후), `Assets/Scripts/Tests/EditMode/BombExplosionVFX205Tests.cs` 등 관련 핀 무손상 확인 + 신규 계약(손 GLB 배선·로그 마커)

**검증**: 컴파일 CS 0 · 신규 계약 GREEN — Play 기대: ①손에 GLB 폭탄 ②던질 때 투척 모션+회전+고급 트레일 ③기존 착지 링/호 유지.

---

## 공통 QA·운영 계약

- 구현/QA 서브에이전트 분리 위임(정책 준수) — 병렬 구현 서브에이전트는 **Unity 배치 실행 금지**(UnityLockfile), 편집 전부 착지 후 단일 QA 런.
- 컴파일 error CS 0 → EditMode 전수(현재 baseline 20 실패 1:1 대조 — 207차 기준 2877중 2857) → 신규 계약 GREEN.
- **Play는 별도 승인 게이트**(통합 재Play — 195~214차). 커밋도 별도 승인.
- 핀 위생: P1 게이트식 변경은 SpearComboHit205Tests 핀 갱신 필수(205차 배선 핀), P2는 HorseArrowCamera207Tests A계열(207차 계약) 재결합.

## 확인 2건 (사용자 결정)
1. **QAPROGRESS 기록 갭**: 208~213차가 QAPROGRESS에 미기입 상태(메모리·git 커밋에는 존재) — 214차 진행 시 백필 기입할지.
2. **P4 H1 프로브**는 에디터 배치 1런 필요(수정 0건·수 분) — 승인 시 P4 착수 전 실행.

---

## [실행 기록 2026-11-28 — 승인 후 결정 변경]

- **P4 재판정(프로브 4런 — W0/W0b/W0c/W0d/W0e)**: 바인드 델타 리타깃 가설(D=By·inv(Bx)) **기각** — 클립은 절대 로컬값으로 리그X와 0.00° 일치하나 GLB 골격과는 본 오프셋 dPos 0.26m·dRot 169° 차이 = **서로 다른 골격**(회전 전이가 포즈 파괴 — f_hoof worldY 0.035→0.586). GO 프레임 보정(G=90°X)도 비강체라 불충분. B3(회전=바인드 복원)=STANDING 확정 → **채택: Animator/컨트롤러 부착 제거(바인드 정립 유지)+HorseAmbientIdle(절차적 미세 sway)**. 정밀 리타깃(엔드이펙터 매칭 클립 베이크)은 별도 툴 라운드 후보 — 장기 항목.
- 산출 프로브: Assets/Editor/{HorseBindDeltaProbe214, HorsePoseMatrix214, HorsePoseMatrix2B214}.cs + TestOutput/horse_bind_delta_214/(report·deltas.json·pose PNG 일체 — before PNG가 사용자 체감(배 하늘) 재현).
- QA: 컴파일 CS 0 → 전수 1차(신규 실패 2건 = 테스트 기대값 분기 오타) → 테스트 수리 → 재런 **2898/2878/20 baseline 1:1** 확정.
