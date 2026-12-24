# 616 — Play 검증 회귀 4건 수리계획 (수정계획 요청 · 실행 별도 승인)

> 2026-12-11 · 배경: 275차 전투확장 + 276차 몬스터애니의 유일 잔여였던 Play 게이트에서 사용자 발견 4건.
> 원칙: 진단 확정 전 수리 금지(§사용자 정책) — Phase 0 원인 특정 → 근거 보고 → 수리 승인 → 수리.

## 사용자 보고 4건
1. 앞/뒤 구르기 불가 (양옆 구르기는 정상)
2. 공격 콤보 매끄럽지 않고 경직 (특히 검)
3. 점프 공격 먹히지 않음
4. 슬라임 걷기 애니메이션 미적용

## 선특정 파일 (진단 리콘 완료 — 616차)
- 회피/구르기: `Assets/Scripts/Systems/PlayerMovement.cs` (입력·롤 지속) + `Assets/Scripts/Systems/HumanoidClipDriver.cs` (DodgeDir 상수 553~556, 롤클립 옆눕힘 변형 주석 :282, 콤보 분절 수학 :79~149)
- 콤보: `HumanoidClipDriver.cs` (playbackLimit=_acceptedClicks/_maxClicks, LegacySwingImpactNormTFallback 0.50, MeleeChainClicksFallback 3) + `PlayerCombat.cs`
- 슬라임(절차 몬스터): `Assets/Scripts/Systems/Animation/Procedural/Locomotion/CreatureLocomotionModules.cs` + Quadruped Extensions 계열
- 클립 원본: `Assets/VARCOCombatClips/` (Dodge 4방 포함 — 275차 18클립)

## Phase 0 — 원인 특정 (616차 완료 — 4건 중 3건 확정, 1건 후보 수렴)
> 위임 서브 600s 타임아웃 → 부모 직접 진단(64차 상설 승인). 정적 실측+어젯밤 런타임 로그(Editor.log) 근거.

- **T0.4 슬라임 — 확정 ✅**: Test_10 스폰 경로(`TestTerritoryCombatSetup.SpawnMonster` :1888)가 `MonsterSpawner.CreateMonster`의 절차애니 부착 분기(:536~543 — SpecialCreatureAnimator+ApplyCreatureModule)를 이관받지 못함 → slime가 Blob 모듈(홉·펄스) 없이 스폰. 런타임 로그 `[AnimalAI] ⚠️ slime: RigAnimationController/QuadrupedProceduralAnimation 없음`이 간접 증거(슬라임 GLB 프리팹의 자동부착분은 4족 경로만). **수리 경로**: SpawnMonster에 특수형 부착 블록 복제(creatureType+ApplyCreatureModule(def.id)).
- **T0.3 점프공격 — 메커니즘 정상, 체감 원인 = 전부 빈 스윙**: 어젯밤 발화 4회 **전부 `target=빈 스윙`** — 판정/발화/애니(Play 폴백 :536, 상태+모션 연결 확인) 정상. 원인 후보 = 공중에서 `FindTargetInCursorDirection`(커서 레이 :2138) 빗나감(공중 시점 → 커서가 몬스터 위/빈 곳 향함) + `MeleeSweepFallback` 반경 보완 미도달. **수리 경로**: 공중 시 타겟 탐색 보완(하방/근접 폭 완화) — 구체 트림은 Play 재측정.
- **T0.2 콤보 경직 — 기제 확정, 튜닝 과제**: `MeleeComboStateMachine.Evaluate`(:70~103) — 클릭 분절 홀드 구조(275차 계약). 검 maxClicks=5 → 클릭당 클립 **20%** 진행 후 Hold(프리즈) → 클릭 간 정지가 경직 체감 본체. 구 2클릭(50%) 대비 프리즈 빈도 2.5배. clickWindow 0.85s. **수리 옵션(사용자 취향 결정 필요)**: A) 검 maxClicks 5→3 / B) Hold 연출 개선(경계 프리즈 → 짧은 블렌드·임팩트 유지) / C) clickWindow 조정.
- **T0.1 회피 앞/뒤 — 3계층 전부 정상, 클립 재생 의심(프로브 필요)**: ①발화 로그 **22회**(dir=0/1 포함 — 입력·발화 정상) ②Player_AC 상태 4방 → VARCO 롤클립 4종 배선 정상(forward_roll09/backward_roll04/left_roll02/right_roll, 종료 전이 4방 동일 Idle) ③FBX 원본 17MB 정상. 좌/우 "정상"은 절차 스핀(`BeginSideRollSpin` :1527/:1530)이 마스킹 가능 → **4방 클립 전부 무음 실패 가능성**. 유력 후보 = VARCO 롤클립(275차 신규 임포트분) 재생 실패 또는 재생 직후 덮어쓰기. **결정 검증**: 무인 Play 프로브(248/249 선례) — Play("DodgeF") 후 stateInfo·모션 유효성 실측, 또는 사용자 체감 디테일 확인.

## Phase 1 — 수리 (616차 착지 — 사용자 승인 2026-12-11)
- **T1.4 슬라임 ✅ 착지**: `TestTerritoryCombatSetup.SpawnMonster`(:1935 부근)에 slime 전용 SpecialCreatureAnimator 부착 블록 신설(creatureType=Slime + ApplyCreatureModule("slime") — Blob 모듈). rabbit/wolf 무변경.
- **T1.3 점프공격 ✅ 착지**: `PlayerCombat` 신규 `FindAirborneSweepTarget()` — 공중 커서 미스 시 수평 거리 우선 재판정(사거리×1.6, 세로 허용 4m). TryJumpAttackIfAirborne의 스윕 폴백 교체.
- **T1.1 회피 ✅ 착지(임포터 절단)**: 근원 = VARCO 롤클립의 긴 무동작 전주 구간(forward 9.13s 중 활성 3.5~5.5s — ProbeRollTiming616 실측). `TrimRollClips616` 배치로 clipAnimations 절단(클립명 "Take 001" 유지 → 서브클립 fileID 불변 → Player_AC 배선 무수정): forward 2.60s / backward 2.80s / left 2.20s / right 2.20s. ProbeRollClips616b로 착지 검증.
- **T1.2 콤보 경직 — 미수리(사용자 결정 필요)**: Weapon_Combo_2 클립 = **4.53s에 스윙 2회 분포**(에너지 프로파일 실측 — bin 1~3·4~7 2피크). 275차 검 체인 5타 = 스윙 2회를 5분절 → 스윙 중간 절단이 경직 체감의 근원. 옵션: A) 검 체인 5→2(클립 실측 정합) B) 5타 유지+전용 5연속 스윙 클립 확보(VARCO 추가 구매) C) 현재 유지. → 사용자 선택 대기.

## Phase 2 — QA 게이트 (616차 통과 ✅)
- 컴파일: error CS=0 + Exiting batchmode ✅
- EditMode 전수: **3452/3434/18** — baseline219 XML 1:1 대조 **신규 실패 0**(소멸 2건은 기존 수리분) ✅
- 착지 검증 프로브: ProbeRollClips616b(절단 후 Take 001 2.60/2.80/2.20s bindings=130) ✅

## Phase 3 — Play 재검증 (사용자 게이트 — 사용자 Play)
- 체크리스트: 앞/뒤 구르기(즉시 동작) · 검 콤보(T1.2 결정 후) · 점프공격 적중 · 슬라임 걷기(홉·펄스)
- 커밋 게이트: 사용자 지시 대기(더티: TestTerritoryCombatSetup.cs · PlayerCombat.cs · 롤클립 4종 FBX reimport · 진단 프로브 3파일)

## 리스크·주의
- §207차: 컴파일/임포트 중 강제종료 금지 (지금 시작 지연 이슈와 겹침 — 수리 작업 전 에디터 정상 종료 확인)
- C: 93% 압박 — Library 생성성 작업 최소화
- 본 계획은 확정 전 수리 금지 계약에 따라 Phase 0 근거가 확정돼야 Phase 1 진입
