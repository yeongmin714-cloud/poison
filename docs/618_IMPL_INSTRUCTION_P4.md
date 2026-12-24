# 618차 Phase 4 지시서 — 창 5타 콤보 확장 (구현 서브에이전트용)

> 발행: 감독자 (618차) / 상위 스펙: `docs/618_COMBAT_FIX_PLAN.md`
> 전제: Phase 2+3 수리는 이미 패치 완료(`Player_AC.controller` m_Speed 5건, `HumanoidClipDriver.cs` 조기 전환+임팩트 상수).
> 본 지시서는 **창(Spear) 체인 2→5타 확장**만 다룬다. 컴파일/EditMode 전수 검증은 이후 별도 QA 서브가 담당
> (본 지시서는 컴파일 확인 1회까지만 — 전수 EditMode는 QA 서브 소관).

## 확보 자산
- `Assets/VARCOCombatClips/stab11_883484d3.fbx` — 창3타용 신규 클립(2026-12-12 베이크·다운로드 완료, 17MB, .meta 미생성 — Unity 배치 1회로 생성됨)
- `stab12_17ded7dc.fbx` — 창4타용(기확보, 프로브 A 실측: 길이 7.433s, **버스트 3개**, t0=0.10/t1=7.43)
- `spear_attack10_b701ba25.fbx` — 창5타용(기확보, 프로브 A: 길이 11.433s, **버스트 3개**, t0=0.20/t1=11.43)
- 3종 모두 미절단(firstFrame/lastFrame=-1) — 전주/후주 다수 포함 추정.

## 설계 (617 검 선례 준용 + 별계 보존)

### 1. 타 구성 — Spear 체인 5클릭
- **클릭 1~2 = 기존 별계 그대로 무수정**: 클릭1=AttackThrust 오프너(SpearOpenerStrikeNormT 0.30·스윙2 0.75),
  클릭2=WeaponCombo 팔로업(SpearFollowupClickWindow=1.8s, `_spearAcceptedClicks` 소유권) —
  **이 경로의 재생·판정·타이밍을 하나도 바꾸지 마라.** SpearComboHit205Tests 무신규실패가 하드 게이트.
- **클릭 3~5 = 전용 스테이트 1클립=1클릭**: SpearComboStage3(stab11)/4(stab12)/5(spear_attack10).
- 클릭 3~5의 수용 윈도우는 표준 세그먼트 경로(MeleeComboClickWindow 0.85s)를 따른다 — 별계 1.8s는 클릭2 전용 유지.

### 2. 구현 단계
1. **트레이스 먼저**(수정 전): 스피어 경로 전수 추적 — AttackThrust 오프너 디스패치, 팔로업 수용
   (EvaluateSpearFollowupAcceptance), `_spearAcceptedClicks` 소유권, SpearOpenerClipLength 시간 게이트.
   통합점 후보를 나열하고 **클릭 1~2에 영향 0인 최소안**을 선택해 결과란에 기록.
2. **세그먼트 테이블 Spear 등록**(`WeaponMeleeSegmentTable`): entries = SpearComboStage3/4/5 만
   (스테이트 3개, 각 창 [0,1]). 주의 — 모니터의 스테이트 탐색(`TryFindMeleeSegmentIndexFor`)이
   AttackThrust/WeaponCombo를 "세그먼트 스테이트 아님"으로 그레이스 리셋시키지 않도록
   **Spear + 현재 상태가 오프너/팔로업이면 레거시 별계 모니터에 위임(분기 추가)**.
   클릭3 수용 시점에만 SpearComboStage3로 전환(전환부는 기존 ③ 큐 스위칭 블록 재사용 가능).
3. **체인 테이블**: `WeaponMeleeChainTable` Spear 2→5 (`HumanoidClipDriver.cs` L236).
4. **클립 절단 + 속도**: stab11/stab12/spear_attack10을 각각 **대표 스윙 1회 창**으로 절단
   (stab12/10은 프로브618 버스트 데이터, stab11은 본인 배치 스크립트로 동일 방식 측정 —
   ProbeRollClips616/ProbeClips618 선례 준용). 절단 후 실효 0.7~0.9s/세그먼트가 되게
   클립 절단(선호) 또는 SpearComboStage3/4/5 m_Speed로 조정.
5. **Player_AC 배선**: SpearComboStage3/4/5 신규 스테이트 + 모션 바인딩 —
   **Combo5Clip617Wiring 배치 스크립트 선례 완전 준용**(-executeMethod, 멱등, Exit(0/1),
   animationType=Human·sourceAvatar=null 셀프아바타). 기존 스테이트 모션 교체·삭제 금지.
6. **임팩트 상수**: 세그먼트 테이블 Spear 임팩트 = 절단 후 클립 로컬 NT 실측값(주석에 근거행 인용).
7. **manifest 갱신**: `Assets/VARCOCombatClips/manifest.json`에 stab11 항목 추가
   ({"key":"stab11","purpose":"창3타","taskId":"883484d3-7a08-4515-a4bd-05a763ea42ff","out":…}).

### 3. 세그먼트 스위칭 정합
- 조기 전환 로직(Phase 3에서 신설된 min(WindowEnd, Impact+grace) 경로)이 Spear 세그먼트에도 그대로
  적용되는지 확인 — 공용 경로면 자동, Sword 전용 분기면 일반화.
- Spear 진행 중 피격/HitLight 면책 목록(L1198/L1214 근처)에 SpearComboStage3/4/5 포함 여부 확인 후
  WeaponComboStage3/4/5와 동일하게 추가(면책 누락 시 피격 애니가 콤보를 깨트림).

## 범위(scope files)
- `Assets/Scripts/Systems/HumanoidClipDriver.cs` — 체인 테이블·세그먼트 테이블·모니터 위임 분기·면책 목록
- `Assets/Resources/Animation/Controllers/Player_AC.controller` — 신규 3스테이트만
- `Assets/VARCOCombatClips/*.fbx.meta` 3건 — 절단(clipAnimations)
- `Assets/Editor/` — 절단·배선 배치 스크립트 신규 1건 이내
- `Assets/VARCOCombatClips/manifest.json` — stab11 기록 1줄
- 테스트: `SpearComboHit205Tests.cs` 무수정 목표(핀테스트 — 수정 금지, 실패 시 원인 보고 후 대기)

## 금지
- 클릭 1~2 별계 수학·타이밍 무수정(1.8s 윈도우 포함). Fist/Bow 무수정.
- 핀테스트 리플렉션 핀 정적 시그니처 오버로드 금지 — 확장은 `*For` 신규 선례.
- VARCO 키 재발사 금지(과금). 커밋 금지. Play 실행 금지. 전수 EditMode 실행 금지(QA 서브 소관) —
  컴파일 확인(compile_test.sh)까지만.

## 완료 기준 · 증거
1. 컴파일 CS error=0 (로그 경로)
2. Player_AC 신규 3스테이트+모션 바인딩 YAML/로그 증거, 기존 스테이트 무변경 증거
3. 3클립 절단 창(프레임)·절단 후 길이·임팩트 NT 실측치 표
4. 트레이스 결과란: 통합점 선택 근거(File:Line) + 클릭1~2 무영향 판정 근거
5. diff 목록 + 증거물 파일 경로(TestOutput/qa618-p4-*.log)
