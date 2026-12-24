# 618차 Phase 1 진단 지시서 (QA 서브에이전트용)

> 발행: 감독자 (618차) / 상위 스펙: `docs/618_COMBAT_FIX_PLAN.md`
> 임무: **수리 0건** — 실측·추적만. Unity 실행(배치 프로브)은 이 지시서의 범위 내에서만.
> 산출: `TestOutput/probe618.log` + 진단 보고(아래 출력 계약).

## 배경 (감독자 정적 실측 요약)
- 앞·뒤 구르기: 배선 전무 결손 없음(PlayerMovement L1180~1336 → HumanoidClipDriver L1628~1644 → Player_AC DodgeF/B/L/R 스테이트+모션 바인딩 확인). 좌우는 프로시저럴 스핀(L1634)이라 항상 보임. 앞·뒤만 DodgeF/B 클립 경로라 미작동으로 보고됨.
- 롤클립 절단 현황(2026-12-12 00:54 적용): forward_roll09=프레임 99~177 / backward_roll04=9~93 (left_roll02/right_roll은 미확인)
- 검 5타: WeaponComboStage3/4/5 스테이트+모션+세그먼트 테이블(HumanoidClipDriver L276~295) 존재. 유력 원인=지연 스위칭(L2225 "현재 세그먼트 창 완료 시점" 전환) × Stage4 절단 클립 수 초(L291 주석: 정점 2.28s/창 4.70s) × 클릭윈도우 0.85s. 단, 주석상 정점 NT=2.28/4.70=0.485인데 Stage4ImpactNormT=0.284(L294)로 불일치 — 실측으로 판정할 것.

## 작업 1 — 프로브 A: 클립 실측 (에디터 배치)
- 신규 에디터 프로브 1건 작성(선례: `Assets/Editor/ProbeSwingTiming617.cs`, `ProbeRollClips616.cs` — 손 궤적/본 트래킹으로 동작 구간 판정). 파일명 예: `Assets/Editor/ProbeClips618.cs`.
- 실행: Unity 배치 `-executeMethod`(선례 스크립트 상단의 발사 방식 준용, Exit(0/1)). 장시간 소요되므로 터미널 background 실행 + 완료 통보 사용.
- 대상 9클립 (`Assets/VARCOCombatClips/`):
  - 롤 4종: forward_roll09_57e0b6c0, backward_roll04_7ab6ff04, left_roll02_ac8e7f6c, right_roll_e968ae4c
    → 현재 절단 창(firstFrame/lastFrame), 절단 후 클립 길이, 절단 창 내 실제 동작(롤 회전) 구간 [t0,t1], 동작이 창 밖에 있으면 그 실제 위치
  - 창 2종: stab12_17ded7dc, spear_attack10_b701ba25
    → 원본 길이, **스윙(스탭) 개수**, 각 스윙 정점 시각, 실제 동작 창 [t0,t1] (전주/후주 포함 여부)
  - 검 3종: sword_slash_91acd9c3, spin_sword_attack08_74dbaba3, rising_sword_slash_60b9adfe
    → 절단 후 클립 길이 + 절단 창 로컬 스윙 정점 NT 실측 → 코드 상수 Stage3/4/5ImpactNormT(0.710/0.284/0.380)와 대조
- 결과 전량을 `TestOutput/probe618.log`에 기록(클립명·창·길이·정점·스윙수 표 형태).

## 작업 2 — 프로브 B: 체인 수학 시뮬 (EditMode 테스트 프로브)
- `MeleeComboStateMachine` 순수 수학만 시뮬(런타임 의존 없는 부분). EditMode 테스트 프로브 또는 정적 엔트리로:
  - 5클릭 리듬 3종 시뮬: (i) 0.3s 간격 연타 (ii) 0.8s 간격 (iii) 불규칙(0.2/1.5/0.3/0.3s)
  - 각 리듬에 대해 세그먼트 1→5 도달 여부, Evaluate/EvaluateFor의 Hold/Exit 판정 시점, 창 완료 스위칭 지연(세그먼트3=1.60s/4=4.70s/5=2.65s 가정)이 수용에 미치는 영향
  - 특히: 세그먼트 4 재생 중(4.7s) 5번째 클릭이 수용되는가? 수용 큐(pendingFollowupStages)가 Exit로 빠지는 조건은?
  - `AcceptPlayerMeleeComboClick`(HumanoidClipDriver L1999~) 수용 게이트 전수 나열(코드 추적 — 읽기)

## 작업 3 — 프로브 C: Dodge 인터럽트 경로 추적 (읽기)
- TriggerDodge(HumanoidClipDriver L680~690) 발화 직후 다음 프레임에 DodgeF/B 상태를 깨는 경로 존재 여부:
  - L1444 부근 Speed 홀드 보호 목록에 DodgeF/B/Dodge 미포함 확인(포함 시 무해)
  - 로코모션/이동 계열이 매 프레임 상태를 강제하는 경로(CrossFade/Play) 추적
  - Player_AC의 DodgeF/DodgeB 상태의 진출 전이(m_Transitions 참조 객체) 설정 — exit time/조건
- 결론: (a) 절단 창 불일치 (b) 재생 후 인터럽트 (c) 발화 자체 실패 중 무엇이 유력인지 로그·코드 근거로 판정

## 출력 계약 (진단 보고)
1. 결론 각 1줄: ① 앞·뒤 구르기 원인 ② 검 5타 소실 원인 — File:Line + 실측치 근거
2. 프로브 A 표(9클립) — 로그 파일 경로 포함
3. 프로브 B 시뮬 결과(리듬별 세그먼트 도달)
4. 수리 권고안 최소 변경 관점(Phase 2/3용) — 단 **수리 실행 금지**
5. 금지: Assets/ 런타임 스크립트·테스트 코드 수정 금지(에디터 프로브 신규 파일만 예외), Player_AC 컨트롤러 수정 금지, VARCO 키 재발사 금지, 커밋 금지
