# 617차 스펙 — 검 5타 콤보: 기존 2타 유지 + VARCO 신규 3타 이어붙이기

> 작성: 감독자 (617차, 2026-12-11)
> 배경: 275차가 검 체인을 5타로 늘리면서 단일 Weapon_Combo_2 클립(스윙 2회)을 5등분해
> 스윙 중간 잘림=경직 결함 발생(616차 확정). 사용자 확정 방침: **기존 2타는 그대로 두고,
> VARCO 신규 클립 3개를 뒤에 이어붙여 5타 콤보 완성**.

## 0. 확보된 클립 (이미 착지됨 — 재구매 금지)

`Assets/VARCOCombatClips/` — 플레이어 프록시 리그(Stylized Adventure Boy, papillion 계정)에
inPlace=true로 베이크한 신규 3건. 클립명 "Take 001", Humanoid 머슬 스페이스:

| 클릭 | 키 | 파일 | 상태 |
|---|---|---|---|
| 3타 | sword_slash | `sword_slash_91acd9c3.fbx` | COMPLETED, 17MB |
| 4타 | spin_sword_attack08 | `spin_sword_attack08_74dbaba3.fbx` | COMPLETED, 17MB |
| 5타 | rising_sword_slash | `rising_sword_slash_60b9adfe.fbx` | COMPLETED, 17MB |

매니페스트: `TestOutput/combo578_manifest.json`. 과금 완료(30pt). **같은 키 재발사 금지(중복 과금 실측).**

## 1. 설계 (최소 변경 원칙)

### 1.1 타 구성 — Sword 체인 5클릭의 세그먼트 테이블
- **클릭 1~2 = Weapon_Combo_2 기존 2타 (건드리지 않음)**: 클립 원본의 2스윙 분절(레거시 2클릭
  수학의 경계 0.5/1.0)을 그대로 사용. 현행 maxClicks=5의 1/5, 2/5 경계를 **1/2, 2/2로 회복**.
- **클릭 3~5 = 신규 클립 1클립=1클릭**: 각 클릭이 자기 클립을 전체(또는 스윙창 절단 후) 재생.

### 1.2 재생 메커니즘
- Player_AC에 신규 3스테이트(후보명 `WeaponComboStage3/4/5` — Player_AC에서 충돌 없는지 확인 후
  사용) 모션 = 신규 3클립. **기존 스테이트(Attack/AttackBase/AttackThrust/AttackCombo/2/3/
  AttackCombo4/5/WeaponCombo)의 모션은 절대 교체 금지** — 등록명 계약·핀테스트 보호.
- 드라이버는 기존 Play 패턴(`_anim.Play(state, 0, normT)`)으로 클릭→스테이트 분기.
- WeaponCombo 상태는 클릭 1~2 전용으로 계속 사용.

### 1.3 상태머신(HumanoidClipDriver.MeleeComboStateMachine)
- 무파라미터 생성자 = **레거시 2클릭 수학 하드 보존(핀테스트 소유) — 건드리지 않음**.
- 체인 인지형(maxClicks=5) 경로만 세그먼트 모델로 확장: 세그먼트 = (스테이트명, 클립 내 창).
- `Evaluate` playbackLimit 산식·Hold 경계 `_anim.Play(state,0,boundary)`의 리와인드 버그 계약
  (275차: 세션 시작 시 state machine 재생성, accepted/maxClicks 일치) 유지 — 세그먼트 창으로 일반화.
- 계약 정적 메서드(`HasComboFollowupCapacity`, `CanAcceptBufferedFollowup`, `GetMeleeSegmentPlaybackLimitFor`,
  `GetMeleeComboStrikeNormalizedTimeFor`, `TryResolveMeleeComboHitFor` 등)는 **핀테스트가
  GetMethod로 리플렉션 핀함 — 시그니처 오버로드 금지(AmbiguousMatchException 실측)**.
  런타임 확장은 `*For` 접미 신규 메서드로(275차 선례).
- **확장 전 핀테스트 파일 목록을 먼저 열거**(grep: `GetMethod"` + 대상 메서드명)하고 지시서에 첨부할 것.
  정적 테이블/헬퍼는 정의 1건+호출 0건=dead code — **call-site 카운트까지 grep**.
- `WeaponMeleeChainTable` Sword=5 유지. `MaxMeleeComboClicks=5` 상수 유지(VarcoCombat275Tests 핀).

### 1.4 피격/이펙트 정합
- 클릭 3~5의 스윙 정점(임팩트 normalizedTime)은 각 클립에서 실측(1.5절 프로브) 후
  LegacySwingImpactTable 패턴의 세그먼트 테이블로. `TryResolveMeleeComboHitFor`가 세그먼트별
  클립 창을 존중해 판정할 것.
- VFX(아크게이지·큐FX 등) 경계 산식이 단일 클립 normalizedTime을 가정하는 곳은 세그먼트 인지로 보정.

### 1.5 신규 클립 스윙창 실측(616차 교훈 — 전주 무동작 결함 재발 방지)
- VARCO 클립은 긴 무동작 전주/후주를 포함할 수 있음(롤클립 4종 실측: 9.13s 중 실제 동작 2s).
- `Assets/Editor/ProbeRollTiming616.cs`·`ProbeRollClips616.cs` 선례 준용으로 손 궤적 프로브로
  3클립 각각의 실제 스윙 창 [t0, t1] 실측 → 결과를 지시서 결과란에 기록.
- 전주가 유의미하면 616차와 동일하게 **임포터 절단(clipAnimations) 또는 재생 창 한정**으로 처리
  (스테이트 모션에 그대로 올려도 클릭~스윙 지연이 없어야 함). 클립명 유지 시 Player_AC 배선 무수정.
- 임포트 정책(275차 확정): animationType=Human, **sourceAvatar=null(셀프 아바타)** —
  CopyFromOther=InvalidRig 실패 실측. FBX→에셋 임포트는 Unity 배치(executeMethod)로.

## 2. 범위 (scope files)
- `Assets/Scripts/Systems/HumanoidClipDriver.cs` — 상태머신/세그먼트 테이블/스트라이크 해소
- `Assets/Scripts/Systems/PlayerCombat.cs` — 히트 해소 호출부(VFX 경계 포함, 최소 수정)
- `Assets/Editor/` — 신규 배선 스크립트 1건 + 스윙 프로브 1건 (신규 파일, 기존 에디터 스크립트 수정 최소화)
- `Assets/Resources/Animation/Controllers/Player_AC.controller` — 신규 3스테이트 추가(모션 바인딩)
- 테스트: `Assets/Scripts/Tests/EditMode/RegisteredMeleeComboTests.cs` 1건만 —
  "All Sword click-count segments must play the same Weapon_Combo_2 clip" 계약은 이번 변경으로
  **정당 진화** → 275차 선례대로 expected 문자열 1곳만 의도보존 주석과 함께 갱신. **테스트 바디 재작성 금지.**
- 그 외 테스트 무수정 목표.

## 3. 금지 사항
- VARCOCombatClips FBX **git add/LFS 금지**(§213 정책). 커밋은 사용자 지시 시 별도.
- 기존 스테이트 모션 교체·삭제 금지. Fist/Spear/Bow 체인 수학 변경 금지(변경 없음 검증 포함).
- 핀테스트가 소유한 레거시 정적의 수학 변경 금지.
- Play(사용자 게이트) 실행 금지 — EditMode 배치 검증까지만.

## 4. 완료 기준 · 증거
1. 컴파일 CS error=0 (증거: 배치 로그)
2. EditMode 전수 `run_editmode_check.sh` → baseline XML 1:1 대조 **신규 실패 0건**
   (baseline: 240차 기준 19건 — 기존 실패 목록 유지 확인)
3. Player_AC에 신규 3스테이트 + 모션 바인딩 YAML/로그 증거, 기존 8+1 스테이트 모션 무변경 증거
4. 세그먼트 창 실측 로그(클립 3건의 스윙 창 t0/t1·임팩트 NT)
5. diff 목록 + 변경 파일 경로 제출
6. 증거물: `TestOutput/wire617.log`, `TestOutput/probe617.log` 등 파일 경로로 제출
