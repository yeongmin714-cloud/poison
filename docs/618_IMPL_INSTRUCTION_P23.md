# 618차 Phase 2+3 수리 지시서 (구현 서브에이전트용)

> 발행: 감독자 (618차) / 상위 스펙: `docs/618_COMBAT_FIX_PLAN.md` / 진단 근거: `TestOutput/probe618.log` + `docs/618_PROBE_INSTRUCTION.md` 출력 계약
> 범위: 앞·뒤 구르기 수리(Phase 2) + 검 5타 수리(Phase 3). **창 확장(Phase 4)은 본 지시서 제외 — 다음 지시서.**

## 확정 원인 (진단 완료 — 재검증 불필요)

### 앞·뒤 구르기
- 발화·인터럽트 결함 아님(Dodge 파라미터 4종 존재, 진입 전이 0건, AnyState 조건 0건 — 진단 보고 §1).
- 원인 = **클립 실효 길이 과다**: DodgeF=forward_roll09 절단 후 2.60s / DodgeB=backward_roll04 2.80s인데
  게임 롤 지속은 0.5s(`PlayerMovement.cs` L48) → 구르기 이동이 끝나도 동작의 극히 일부만 지나감.
  절단 창 자체는 정상(동작이 창 전체를 채움 — 프로브 A: t0=0.00/t1=2.60, 무동작 전주 없음).
- 선례: 레거시 Roll/RollBack 스테이트는 m_Speed=3.67로 가속 재생(Player_AC 참조).

### 검 5타
- 원인 = **지연 스위칭 × 긴 세그먼트 × 짧은 클릭윈도우**(`HumanoidClipDriver.cs` L2225 "현재 세그먼트 창
  완료 시점" 전환) — 프로브 B 실증: 클릭 간격 D=0.84s까지는 5/5 수용·세그5 도달, **D=0.90s부터 기계 수용
  1/5로 붕괴(세그 3~4 정체)**. 자연 클릭 리듬(스윙 완료 후 클릭 ≈0.9~1.5s)에서는 5타 구조적으로 불가능.
- 부수: Stage4(spin_sword_attack08)는 **버스트 2개**(5.83s), Stage3(sword_slash) 절단 후 4.717s —
  기존 상수 Stage4ImpactNormT=0.284(L294)는 실측과 불일치.

## 수리 지시 (최소 변경 원칙)

### Phase 2 — Player_AC Dodge 상속도
- DodgeF/DodgeB 스테이트 `m_Speed` 상향 → 실효 길이 0.6~0.75s 목표:
  DodgeF(2.60s)→speed 4.0~4.3 / DodgeB(2.80s)→speed 4.2~4.7. 프로브 실측 len 기준 재계산해 확정.
- **DodgeL/DodgeR은 무수정**(측면은 프로시저럴 스핀 연출 경로 — 현재 사용자 체감 정상, 최소 변경).
- 수정 수단: 컨트롤러 YAML 직접 패치 또는 에디터 배치 스크립트(선례: Combo5Clip617Wiring) — 서브 판단.
  YAML 직접 패치 시 m_Motion 인접 귀속 함정 주의(파일 내 m_Motion 줄은 다음 스테이트가 아니라 이전 스테이트 꼬리).
- 수리 후 에디터 배치 1회(컴파일)로 컨트롤러 무손상 확인.

### Phase 3 — 검 5타 체인
1. **조기 전환 신설**(`MonitorMeleeComboSegmentFor`, HumanoidClipDriver L2189~2250 최소 수정):
   - `pendingFollowupStages > 0 && normT >= 임팩트 경과 판정점`이면 창 완료(normT>=WindowEnd) 대기 없이
     즉시 다음 세그먼트 전환(기존 L2225~2238 전환 블록 재사용).
   - 판정점 = `spec.ImpactNormT` 통과 + 최소 그레이스(예: +0.05) — 임팩트 전 조기 전환은 금지(스윙 끊김 방지).
   - 창 완료 시점 전환 기존 경로는 큐가 있고 임팩트 미통과인 경우의 폴백으로 존.
2. **세그먼트 실효 시간 단축**: Player_AC WeaponComboStage3/4/5 `m_Speed` 조정 또는 재절단 중 선택 —
   기준: 프로브618 에너지 데이터상 스윙 실구간이 1s 내로 좁히 가능하면 **재절단 선호**,
   아니면 m_Speed로 실효 0.7~0.9s/세그먼트. 두 수단 병용 가능. 목표 체감: 자연 리듬(0.9~1.2s 클릭)에서
   클릭마다 다음 스윙이 즉시 이어짐.
3. **임팩트 상수 갱신**: Stage3/4/5ImpactNormT를 probe618 실측(절단 후 클립 로컬 NT)으로 재산정.
   Stage4는 버스트 2개 — **첫 버스트 정점** 기준(클릭 4타의 스윙 정점). 근거 행을 지시서 결과란에 인용.
4. **수용 게이트 구조 유지**: 만료-재시작(ResetInterruptedCombo allowExpiredRestart) 흡수 로직 무수정 —
   조기 전환으로 자연 리듬이 수용 가능해지므로 게이트를 건드릴 필요 없음.

## 범위(scope files)
- `Assets/Resources/Animation/Controllers/Player_AC.controller` — m_Speed/절단만 (스테이트 삭제·모션 교체 금지)
- `Assets/Scripts/Systems/HumanoidClipDriver.cs` — MonitorMeleeComboSegmentFor 최소 수정 + 임팩트 상수
- `Assets/Editor/` — 절단/배선 배치 스크립트 신규 1건 이내
- 테스트: `RegisteredMeleeComboTests.cs` 계약 문자열 갱신은 617 선례처럼 의도보존 주석과 1곳만 허용,
  바디 재작성 금지. `VarcoCombat275Tests.cs`/`SpearComboHit205Tests.cs` 무수정 목표.

## 금지
- Fist/Spear/Bow 체인 수학·별계(스피어) 무수정. 레거시 무파라미터 생성자/GetMeleeComboPlaybackLimit 등
  핀테스트 소유 정적 시그니처 오버로드 금지 — 확장은 `*For` 신규 메서드 선례.
- DodgeL/R·좌우 스핀 경로 무수정. Roll/RollBack 레거시 트리거 문자열 계약 무수정(PlayerRollRunRebindTests 계약 6).
- VARCO 키 재발사 금지. 커밋 금지. Play 실행 금지(사용자 게이트).

## 완료 기준 · 증거
1. 컴파일 CS error=0 (`compile_test.sh` 로그 경로 제출)
2. EditMode 전수 `run_editmode_check.sh` → baseline(19건) 1:1 대조 **신규 실패 0건** (XML 경로 제출)
3. 프로브 B 시뮬 재실행(ProbeClips618.Run의 B 파트) — 자연 리듬(D=0.9/1.5s)에서 세그5 도달로 갱신 확인.
   단, 시뮬이 조기 전환 로직을 반영하도록 포트 수정이 필요하면 수정 후 재실행(프로브 파일 수정 허용).
4. Player_AC 변경 전후 YAML diff(m_Speed/절단 항목) + 코드 diff 목록
5. 증거물: TestOutput/qa618-impl.log 등 파일 경로로 제출. 최종 응답에 파일:라인 근거 포함.
