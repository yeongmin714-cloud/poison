# [260차] QA 지시서 — 전수 EditMode + 신규 핀 판정 (최종 게이트)

> 정책 준수(QA 서브). 3단계 구분 필수. 한국어 보고.

## ① 컴파일
- 부모 배치컴파일 증거 참조: compile.log(11:17, error CS=0 — A+C+B 반영) + D4 프로브 런 로그(TestOutput/fitdump260b.log, error CS grep=0 — 프로브 파일 포함 전수 컴파일).
- 재런 불필요 근거: D4 이후 소스 변경 유무 stat으로 확인(변경 있으면 재컴파일 — background 절대경로).

## ② EditMode 전수 (핵심)
1. 런 전 스냅샷: `cp TestOutput/editmode-results.xml /home/korea/tmp/baseline259_results.xml`(259차 최종 = 3277/3258/19). 실패집합 기존 파일: `/home/korea/tmp/qa259_expected19_failures.txt`(259차 확정 19건).
2. 위생: `tasklist.exe | grep -i unity` 부재 확인.
3. 기동: `cd /mnt/c/Unity/code && nohup bash /mnt/c/Unity/code/run_editmode_check.sh > /home/korea/tmp/editmode260.log 2>&1 & echo PID=$!` — background=true.
4. 성립 3점(XML mtime 신선 / 러너 마커 / Unity.exe 소멸) + 런 로그 error CS=0.
5. 판정(python ElementTree, fullname+result):
   - **기대: 총 3283 / 통과 3264 / 실패 19** (= 259차 최종 + 신규 6건 증분).
   - 실패 집합 = baseline 19건 1:1(NEW 0/GONE 0).
   - 신규 6건(`RouletteSfxAutoClose260Tests` — Pin1~6) 전부 Passed.
   - 갱신 핀 통과 확인: HorseMountSeatSnapRecoverTests(Phase A 갱신)·StatusEffectBarFigma315Tests(Phase C 갱신)·CraftBench/PlayerCastle 등 259차 핀 — 실패 19에 없으면 통과.
6. 보존: `cp TestOutput/editmode-results.xml TestOutput/qa260-editmode-results.xml`.

## ③ Play 검증
- 미실행 — 사용자 승인 게이트. Play 확인 항목 기록: ①말 안장 중앙 착석([260차][Seat] 로그) ②룰렛 틱 사운드+결과 후 3초 자동 닫힘 ③상태이상 원 1개 정렬 ④장비 부착 체감(FitDump 리포트 대조).

## 산출물
3단계 구분 / 수치+실패집합 diff+신규 6건 판정 / 증거 경로(XML·로그) / 미검증 항목 명시. 한국어.
