# 275차 Phase B 구현 지시서 (1차 서브 리서치 확정 설계 — 2차 서브는 이 문서 그대로 실행)

> 1차 서브(delegation max_iterations)가 리서치만 완료하고 구현 미착수. 본 문서는 그 리서치 결과물 —
> **재조사 금지, 이 문서대로 구현만**. 스펙 원문: docs/275_COMBAT_EXPANSION_SPEC.md
> 클립 18개는 Assets/VARCOCombatClips/ 착지 완료(manifest.json에 key→taskId→파일 매핑).

## 사전 확정 실측 (재검증 불요 — 그대로 신뢰)

1. **컴파일/QA 명령**: 컴파일 게이트 = `bash compile_test.sh` → `compile.log`에서 `error CS` 카운트 0 + DLL mtime.
   테스트 = `./run_tests.sh editmode`(풀런은 부모 담당 — 서브는 `-testFilter`로 신규 테스트만).
   Unity 배치 실행 전 `tasklist.exe | grep unity.exe` 점유 확인. `-quit`+`-runTests` 병용 금지.
2. **HumanoidClipDriver.cs (2416L) 핵심 구조**:
   - 실제 근접 콤보 런타임 권위 경로 = **단일 `WeaponCombo` 상태를 클릭수로 분절**하는 방식
     (`AcceptPlayerMeleeComboClick` L1648, `MonitorMeleeComboClip` L1723).
     StageStateNames(AttackCombo/2/3) L122는 등록명 계약일 뿐 Play되지 않음 → 5타 확장은 분절 수학 확장이 본체.
   - `MeleeComboStateMachine`(동 파일): `< 2`·`== 2`·`/2f` 하드코딩 → **maxClicks 파라미터화**가 핵심 작업.
   - 스피어 별계: AttackThrust 오프너 + WeaponCombo 1회 팔로업(총 2클릭 상한 — 스테이트머신 하드코딩). 보존.
   - `MeleeComboClickWindow=0.85`(L131), `SpearFollowupClickWindow=1.8`(L143) 보존.
   - `TriggerAttack()` L2402~2405(병사 경로) 미수정 확정 — **절대 건드리지 말 것**.
3. **테스트 핀 계약 (무플립 보장 설계)**:
   - `HumanoidClipDriverComboTests.cs`(19메서드 중 4개)가 2클릭 수치(0.5/1.0 한도, 3클릭 거부)를 pin.
   - `PlayerRollRunRebindTests.cs` 계약 6 = 드라이버 소스에 `SetTrigger("Roll")/"RollBack"/"RollSideL"/"RollSideR"`
     문자열 존재(주석 포함 카운트) → **롤 레거시 트리거 문자열 삭제 금지**.
   - 설계: maxClicks 파라미터 신설 오버로드(신규 경로 사용) + 기존 무파라미터 오버로드는 레거시 2클릭 계약 유지.
   - 기존 테스트 무수정·이름 1:1 보존, 신규 테스트만 추가.
4. **WeaponData(Core)**: `WeaponType { Fist, Sword, Spear, Bow }` — 단검/둔기 타입 부재.
   체인 테이블: Fist=3(현 3타 계약), Sword=5, Spear=2(스피어 별계 보존), Bow=0, 폴백=3, 글로벌 상한 MaxMeleeComboClicks=5.
5. **PlayerCombat.cs (2553L)**: 좌클릭 경로 L665~654(else → `TryAttack()`), 패막=V키 홀드(269차),
   `AttackTarget` L2095 `_pendingCounterAttackMultiplier` 1회성 배율 패턴(점프공격 배율 동형 훅),
   피격 파이프라인 = PlayerHealth `TakeDamage → 패링 → TryBlockOnce → IncomingDamageModifier → ApplyDamage`(Core→Systems 제약 리플렉션 패턴).
6. **Player_AC.controller**: 파라미터 60여 개, `Block` bool·Dodge 트리거 부재.
   상태 AttackCombo/2/3·WeaponCombo·AttackThrust 존재. AttackCombo4/5·JumpAttack·Block·DodgeF/B/L/R 부재 → 신설.
7. **배치 스크립트 선례**: `Assets/Editor/SpearThrustClipWiring.cs` — `-executeMethod` 정적 엔트리 +
   `EditorApplication.Exit(0/1)` + AssetDatabase/AnimatorController API만 사용(**YAML 직접 편집 금지 계약 §11-5**) + 멱등.
   아바타 = `Assets/Resources/Models/UserProvided/fbx/Player_Rigged_Heat.fbx`(`Player_Rigged_HeatAvatar`, Humanoid 유효 실측).
8. **키 배치**: Block 홀드 = **B**(미사용 확정). 회피 입력 = 신규 키 없이 기존 **Shift+방향 롤 체계
   (PlayerMovement.LastRollKind) → 드라이버 엣지 → TriggerDodge(dir)** 재사용(이중 입력 충돌 차단).
9. patch 도구는 절대경로 사용(세션 cwd 함정 264차).

## 구현 항목 (이 순서대로)

### STEP 1 — B1+B2: 에디터 배치 스크립트 `Assets/Editor/VarcoCombatClips275Wiring.cs` 신설
SpearThrustClipWiring 선례 준용(-executeMethod, Exit(0/1), 멱등):
- 18 FBX(`Assets/VARCOCombatClips/*.fbx`) → `ModelImporter.animationType = Human` + `sourceAvatar = Player_Rigged_HeatAvatar`
  (CopyFromOther, 실패 시 CreateFromThisModel 폴백 — 결과 로그 기록)
- 막기 4클립(sword_guard03/staff_guard/dual_guard/shield_guard02) loopTime=true (clipAnimations 비면 AnimationUtility 폴백)
- Player_AC 상태 8종 신설 + 모션 배선(클립 파일명으로 AssetDatabase 로드):
  AttackCombo4=sword_swing17 / AttackCombo5=sword_attack146 / JumpAttack=sword_jump / Block=sword_guard03 /
  DodgeF=forward_roll09 / DodgeB=backward_roll04 / DodgeL=left_roll02 / DodgeR=right_roll
- 전이: 각 신규 상태 → Idle ExitTime 폴백 전이만. Block은 bool 파라미터(Idle↔Block 조건 전이).
  Dodge 트리거 4종 파라미터 신설(드라이버 파라미터 유무 게이트용).
- 무기별 오버라이드 컨트롤러는 **후속 통합점**으로 이번 라운드 착지물 아님(로그에 기록만).
- 실행 → 로그에 상태 수/클립 바인딩 수 실측 출력, BUILDER_EXIT 코드.

### STEP 2 — B3: HumanoidClipDriver.cs
- `StageStateNames` 5원소(AttackCombo, AttackCombo2, AttackCombo3, AttackCombo4, AttackCombo5)
- `MaxMeleeComboClicks` 2→5
- `WeaponMeleeChainTable` + `GetMeleeChainClicks(WeaponType)` (Fist=3/Sword=5/Spear=2/Bow=0/폴백=3)
- `MeleeComboStateMachine` maxClicks 파라미터화(기존 2 하드코딩 → 파라미터, 무파라미터 오버로드는 레거시 2 유지)
- `_stageHit/_VfxResolved` 배열 3→5, `IsPlayerMeleeComboActive` 3→Max
- 신규 트리거: `TriggerJumpAttack()` / `TriggerBlock(bool hold)` / `TriggerDodge(int dir)` — TriggerAttack 패턴 준수
- 레거시 롤 트리거 문자열(Roll/RollBack/RollSideL/RollSideR) 보존 + 신규 Dodge 분기는 폴백 구조로 병존
- 병사 TriggerAttack 경로 미수정

### STEP 3 — B4: PlayerCombat.cs
- 좌클릭 공중 판정 → 즉시 발화형 `TryJumpAttack`(정책: 즉시 발화 택일 — 근거 주석, 배율 1.5× — 반격 배율 선례 동형 훅)
- B키 홀드 → `TriggerBlock(bool)` + PlayerHealth 감산 훅(패링 검사 선행 유지, 감산 0.5 근거 주석)
- 롤 엣지 4방향 → `TriggerDodge(dir)`(레거시 트리거는 폴백 분기로 계약 6 문자열 보존)
- 콤보 윈도우: 근접 0.85s 유지, 5타 체인 — 무기별 attackSpeed 계약 존중

### STEP 4 — B5: 테스트
- 기존 테스트 무수정. 신규 EditMode 테스트 파일(예: `VarcoCombat275Tests.cs`) + `.cs.meta` 동반(2행 최소형 규약):
  ①5타 체인(클릭 5회 수용·6회 거부) ②무기별 체인 테이블(Fist=3/Sword=5/Spear=2/Bow=0) ③점프공격 게이트
  ④Block bool 파라미터+상태 존재(컨트롤러 YAML 독석 — 기존 YAML 독해 테스트 선례) ⑤Dodge 방향→상태명 매핑

### STEP 5 — 검증 (서브 수행분)
- `bash compile_test.sh` → CS=0 (로그: `TestOutput/compile275b.log` 명명 선례)
- 신규 테스트만 `-testFilter` 실행 → GREEN
- `tasklist.exe | grep unity.exe` 사전 점유 확인

## 보고 형식 (최종 요약 필수)
①변경 파일 전체 목록 ②심볼 grep 실측(StageStateNames 5원소/MaxMeleeComboClicks 값/신규 트리거 3종/롤 문자열 보존 4종)
③컴파일 로그 경로+CS 카운트 ④신규 테스트 필터 실행 결과(pass/fail) ⑤스펙과 다르게 구현한 결정+근거 ⑥BUILDER_EXIT 코드와 상태 수 실측
