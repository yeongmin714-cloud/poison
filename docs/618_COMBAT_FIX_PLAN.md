# 618차 스펙 — 구르기 앞뒤 수리 + 검 5타 수리 + 창 5타 콤보 확장

> 작성: 감독자 (618차, 2026-12-12)
> 배경: 사용자 Play 피드백 — ① 앞·뒤 구르기 안 됨(좌우는 됨) ② 검 4타까지만 재생, 5타 없음 ③ 창 콤보 확장 요청.
> 사용자 승인: Phase 1~4 전체 (창3타 클립 10pt 구매 포함).

## 0. 정적 실측 확정 사항 (감독자, File:Line)

### 0.1 앞·뒤 구르기 — 배선 전무 결손 없음, 런타임 동작 결함으로 판정
- 입력 4방향 완비: `PlayerMovement.cs` L1180~1223(HandleRoll Shift+방향 양엣지), L1338(StartRoll), L1350(LastRollKind 기록)
- 드라이버 4방향 분기: `HumanoidClipDriver.cs` L1628~1644
  - Forward/Back → `TryFireDodgeWithLegacyFallback(DodgeDirForward/Back, …)`
  - Left/Right → `BeginSideRollSpin`(프로시저럴 스핀, 클립 무관 항상 보임) — **좌우만 되는 이유**
- TriggerDodge: L680~690 — `_anim.Play(stateName,0,0f)` + SetTrigger + `_attackHoldUntil` +0.5s
- Player_AC: DodgeF/B/L/R 스테이트 존재 + 모션 바인딩 확인
  - DodgeF=forward_roll09_57e0b6c0 / DodgeB=backward_roll04_7ab6ff04 / DodgeL=left_roll02 / DodgeR=right_roll
- 롤클립 절단 meta 존재(2026-12-12 00:54 적용): forward=프레임 99~177, backward=9~93
- **의심점**: Dodge 발화 후 인터럽트 후보 — L1444의 Speed 홀드 보호 목록은 WeaponComboStage3/4/5만 포함,
  **DodgeF/B는 미포함**. 절단 창이 실제 동작 구간과 불일치할 가능성도 미배제(616차 전주 무동작 결함 선례).
- 진단 로그: `Debug.Log("[HumanoidClipDriver] Dodge 발화 dir=" …)` L689 — Play 로그에서 발화 유무 즉시 판별 가능

### 0.2 검 5타 — 클립·스테이트·수학 전부 존재(신규 구매 불필요), 런타임 결함
- WeaponComboStage3/4/5 스테이트 + 모션 바인딩 확인(sword_slash/spin_sword_attack08/rising_sword_slash)
- 세그먼트 테이블: `HumanoidClipDriver.cs` L276~295 (클릭1~2=레거시 WeaponCombo [0,0.5][0.5,1], 3~5=전용 스테이트 [0,1])
- 체인 테이블 Sword=5: L232~238 / MaxMeleeComboClicks=5: L187
- **유력 원인(가설)**: ③ 큐 스위칭이 "현재 세그먼트 창 완료 시점" 한정(L2225, 지연 스위칭 계약) —
  Stage4 절단 클립이 수 초(주석 기준 4.70s, L291)라 클릭 4→5 전환이 수 초 지연. 사용자가 그 사이
  5클릭하면 콤보 홀드/수용 게이트(AcceptPlayerMeleeComboClick L1999~)에서 시퀀스 종료·신규 시퀀스로 흡수.
- **내부 정합 의심**: 주석상 spin 정점 2.28s/창 4.70s → NT 0.485인데 Stage4ImpactNormT=0.284(L294) — 불일치.
  probe617 실측값과 상수 대조 필요.

### 0.3 창 — 신규 확장 자산
- 현재 Spear=2(AttackThrust 오프너+WeaponCombo 팔로업 별계, L230): SpearFollowupClickWindow=1.8s 계약 보존
- 275차 배치에서 이미 확보(미배선·미절단): stab12_17ded7dc(용도 "창4타"), spear_attack10_b701ba25(용도 "창5타"), staff_guard(창막기)
- 창3타 클립 1건 신규 베이크 필요(10pt, papillion 리그 27030954-dc76-446c-b0fa-54d156bdbdc6, inPlace=true) — 감독자 집행
- 단검/둔기 클립도 확보돼 있으나 WeaponType 부재로 본 스펙 범위 외

## 1. Phase 구성

### Phase 1 — RT 진단 (수리 0건) — QA 서브
지시서: `docs/618_PROBE_INSTRUCTION.md`
- 프로브 A: 클립 9종 절단 창·길이·스윙 정점/스윙 수 실측(롤4+창2+검3) → TestOutput/probe618.log
- 프로브 B: MeleeComboStateMachine 순수 수학 5클릭 리듬 시뮬(빠른연타/느린연타) — 세그먼트 5 도달 판정
- 프로브 C: 코드 추적 — Dodge 발화 후 인터럽트 경로 / 5클릭 수용 게이트 전수 나열
- 산출: 원인 확정 보고(File:Line + 실측치)

### Phase 2 — 앞·뒤 구르기 수리 — 구현 서브
- 원인별 수리 경로: (a) 절단 창 불일치 → 재트림(TrimRollClips616 선례) (b) 재생 후 인터럽트 → Speed 홀드
  보호 목록에 DodgeF/B/Dodge 추가(L1444 선례 준용) (c) 기타 프로브 확정 원인
- 금지: 좌우 프로시저럴 스핀 경로 무수정, 레거시 Roll/RollBack 트리거 문자열 계약 무수정(PlayerRollRunRebindTests 계약 6)

### Phase 3 — 검 5타 수리 — 구현 서브
- 지연 스위칭 지연 문제: 버퍼된 후속 클릭 존재 시 창 완료 대기 없이 조기 전환하거나, Stage4 클립 재절단으로
  창 단축 — 프로브 B 결과로 최소 변경안 선택
- 임팩트 상수는 Play 실측 영상 판정 트림(166-B 트림 루프 선례) — Stage3/4/5ImpactNormT 갱신 가능
- 핀테스트 소유 레거시 수학(무파라미터 생성자, GetMeleeComboPlaybackLimit 등) 무수정 — `*For` 신규 메서드 선례

### Phase 4 — 창 5타 확장 — 구현 서브
- 4a(감독자): 창3타 클립 베이크(10pt) + stab12/spear_attack10 절단 창은 프로브 A 실측값으로 구현 서브가 절단
- 4b: 617 선례 완전 준용 —
  - Player_AC에 SpearComboStage3/4/5 신규 스테이트(모션=stab12/spear_attack10/창3타클립, 임포터 절단 후 [0,1])
  - `WeaponMeleeSegmentTable`에 Spear 등록(클릭1~2=기존 오프너/팔로업 별계 수학 그대로, 3~5=전용 스테이트)
  - `WeaponMeleeChainTable` Spear 2→5
  - 주의: 오프너(AttackThrust)/팔로업(WeaponCombo) 별계 수학(SpearFollowupClickWindow=1.8s 등) 무수정 —
    클릭 3 진입만 새 세그먼트 경로로. 세그먼트 모니터의 스테이트 탐색(L2194)이 AttackThrust도 인지하는지 확인 필요
- 막기(staff_guard)는 별도 과제(본 스펙 범위 외)

## 2. 검증 게이트 (각 Phase 완료 기준)
1. 컴파일 CS error=0 (compile_test.sh 로그)
2. EditMode 전수 `run_editmode_check.sh` → baseline(240차 기준 19건) 1:1 대조 신규 실패 0건
3. Phase 2~3: 프로브 실측 로그 + (가능 시) Play 녹화 프레임 판정 — Play는 사용자 게이트, 배치프로브 자가검증으로 대체(승인됨)
4. Phase 4: Player_AC Spear 스테이트 배선 YAML 증거 + 세그먼트 수학 유닛 프로브
5. 증거물: TestOutput/probe618.log, TestOutput/qa618-*.log 등 파일 경로 제출

## 3. 금지 사항
- VARCOCombatClips FBX git add/LFS 금지(§213). 커밋은 사용자 지시 시 별도.
- 기존 스테이트 모션 교체·삭제 금지. Fist/Bow 체인 수학 변경 금지.
- 핀테스트가 리플렉션 핀한 정적 시그니처 오버로드 금지(AmbiguousMatchException 실측).
- Play(사용자 게이트) 실행 금지 — EditMode/배치프로브까지만.
- 같은 VARCO 키 재발사 금지(중복 과금 실측).
