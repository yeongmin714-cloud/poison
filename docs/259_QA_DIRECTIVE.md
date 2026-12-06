# [259차] QA 지시서 — QA 서브에이전트용

> 정책: `docs/AGENT_DELEGATION_POLICY.md` 준수(너는 QA 서브에이전트 — 구현과 분리).
> 스킬 절차: qa-verification 스킬의 run_editmode_check.sh 프로토콜 + baseline 대조 + XML 파싱(python ElementTree, fullname+result)을 따른다.
> 구현 완료 보고(감독자 검토 통과): 배선 5곳 교체·폐기 주석 3파일·신규 테스트 CraftingPanelFigma259Tests(10건)·컴파일 compile.log(09:28) error CS=0.

## 검증 항목

### ① 컴파일(Compile)
- 구현 서브 증거 참조: `/mnt/c/Unity/code/compile.log`(2026-12-06 09:28) `grep -c "error CS"` = 0 + 래퍼 "completed successfully".
- 재런 불필요(소스 수정 없음 확인: 구현 이후 신규 .cs mtime이 compile.log보다 최신이면 재런 — stat으로 대조).

### ② EditMode 전수 (핵심)
1. **런 전 baseline 스냅샷 필수**: `cp /mnt/c/Unity/code/TestOutput/editmode-results.xml /home/korea/tmp/baseline258_results.xml`(258차 2차 런 = 3262/3243/19). 기존 qa258 XML이 이미 있으면 그것 우선(`ls -lt TestOutput/*.xml | head`).
2. **런 전 위생**: `tasklist.exe | grep -i unity`로 Unity.exe 프로세스 부재 확인 — 존재하면 에디터 오픈 중, 런 금지·보고.
3. 기동: `run_editmode_check.sh` 사용(`/mnt/c/Unity/code/`). background=true + 절대경로 명령(`cd /mnt/c/Unity/code && nohup bash /mnt/c/Unity/code/run_editmode_check.sh > /home/korea/tmp/editmode259.log 2>&1 & echo PID=$!` 패턴 — foreground nohup은 도구 거부).
4. **런 성립 3점 판정**(스킬 필수): ①결과 XML 존재+mtime 런 시작보다 신선 ②로그 내 테스트 러너 마커("Running tests" 등) ③Unity.exe 프로세스 소멸. "passed" 문자열만 믿고 판정 금지. `grep -c "error CS" /home/korea/tmp/editmode259.log`(또는 프로젝트 로그)도 0 확인.
5. **판정(python ElementTree — grep 과계수 함정)**: fullname+result dict → failed 집합 추출.
   - 기대치: **총 3262+10=3272 / 통과 3243+10=3253 / 실패 19** (baseline 19건 1:1 유지, GONE 0, 신규 실패 0).
   - baseline 실패 집합(스냅샷 XML)과 신규 실패 집합 fullname diff — 1:1 완전 일치가 합격.
   - 신규 테스트: CraftingPanelFigma259Tests의 케이스명이 XML에 존재 + 전부 Passed (케이스명은 테스트 파일에서 [Test] 메서드명 grep — substring 필터로 XML 검색 시 메서드명만 매칭됨에 주의).
6. 결과 보존: `cp TestOutput/editmode-results.xml TestOutput/qa259-editmode-results.xml`.

### ③ Play 검증
- **미실행 — 사용자 승인 게이트**(정책 §6). Play 확인 항목만 보고에 명시: 물약 시설(E키)·장비 시설(E키)·성내 제작대·영지 제작대 → 신규 crafting-panel 창 정합 체감 + [WpnPanel]/물약 패널 로그.

## 산출물(증거 표준 — 전부 필수)
1. 검증 3단계 구분 표기(컴파일/EditMode/Play 각각 — 하나로 뭉뚱그림=무효)
2. EditMode: 총/통과/실패 수치 + baseline 실패집합 diff 결과 + 신규 테스트 명단/판정
3. 증거물 경로: XML 경로, 런 로그 경로, compile.log 경로
4. 미검증 항목 명시(못 돌린 것 + 사유)
5. 한국어 보고
