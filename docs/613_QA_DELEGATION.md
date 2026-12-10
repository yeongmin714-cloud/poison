# 위임 지시서 — 6.13 확장: EditMode 전체 게이트 (QA 서브에이전트용)

> 감독자가 작성. 구현 서브에이전트와 별개 세션 — 자기검증 아님.

## 대상 변경(이번 라운드 구현분)
1. `Assets/Scripts/Systems/Animation/Procedural/SpecialCreatureAnimator.cs` — 절차 모듈 디스패치 본체(+235줄: DispatchLocoModule/AnimateCrawl·Slither·Blob·Flap·ClamModule/TriggerLunge/UpdateLunge). 기존 49차 메서드 무수정 계약.
2. `Assets/Scripts/Tests/EditMode/SpecialCreatureModuleDispatchTests.cs` — 신규 20테스트(구현 세션에서 필터 실행 20/20 passed 확인됨 — 그러나 구현자 자가실행이므로 QA가 재실행해야 유효).

## QA 작업
1. **EditMode 전체 게이트 실행** (Unity batchmode 표준 절차 — `-runTests -testPlatform EditMode -testResults` 경유, 프로젝트 루트 `/mnt/c/Unity/code`. 실행 전 UnityLockfile 부재 확인, 다른 Unity 프로세스 없어야 함).
2. 결과 집계: **passed / failed / skipped 총계** 보고.
3. 기준선 비교: 기존 게이트 = **passed 3403 / failed 18** (240차 기준). failed 총계가 18 초과하거나 passed 감소 시 → **신규 실패 목록**(테스트명 + 실패 메시지)을 반드시 열거. 18 이하 유지라도 이번 신규 테스트 파일(SpecialCreatureModuleDispatchTests)이 실제로 실행되어 passed에 포함됐는지 결과 XML/로그에서 확인해 보고.
4. 컴파일은 구현 세션에서 이미 exit 0 확인됐으므로 재실행 불요 — 단, 테스트 실행 자체가 컴파일을 포함하므로 테스트가 아예 못 돌면 컴파일 실패로 보고.

## 보고 양식
- passed/failed/skipped 수치
- 기준선 대비 판정(유지/신규 실패)
- 신규 테스트 파일 실행 확인(테스트 count)
- 실패 목록(있으면 전문)
- 산출 파일 정리 여부(testResults 임시 파일 등)

범위 밖 코드 수정 금지 — QA는 판정과 증거 수집만.
