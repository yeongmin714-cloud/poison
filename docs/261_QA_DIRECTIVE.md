# [261차] QA 지시서 — 전수 EditMode + FitDump 증거 정리 (최종 게이트)

> 정책 준수(QA 서브). 3단계 구분 필수. 한국어 보고.

## ① 컴파일
- 부모 배치컴파일 증거: compile.log(13:10, error CS=0 — AVAS 정렬+핀 수리 2건 반영). 재런 불필요(이후 소스 변경 stat 확인 — 있으면 background 재컴파일).

## ② EditMode 전수 (핵심)
1. 런 전 스냅샷: `cp TestOutput/editmode-results.xml /home/korea/tmp/baseline260_results.xml`(260차 최종 = 3283/3264/19).
2. 위생: `tasklist.exe | grep -i unity` 부재 확인.
3. 기동: `cd /mnt/c/Unity/code && nohup bash /mnt/c/Unity/code/run_editmode_check.sh > /home/korea/tmp/editmode261.log 2>&1 & echo PID=$!` — background=true. (600s 내 미완료 시 런은 nohup 생존 — 부모가 회수하므로 기동+스냅샷+증거 경로 기록까지만 확실히.)
4. 성립 3점(XML mtime 신선 / 러너 마커 / Unity.exe 소멸) + 런 로그 error CS=0.
5. 판정(python ElementTree, fullname+result):
   - 기대: **총 3286 / 통과 3267 / 실패 19** (= 260차 최종 + ArmorAlign261Tests 3건).
   - 실패 집합 = baseline 19건 1:1(NEW 0/GONE 0).
   - 신규 3건(ArmorAlign261Tests Pin1~3) 전부 Passed.
6. 보존: `cp TestOutput/editmode-results.xml TestOutput/qa261-editmode-results.xml`.

## ③ Play 검증
- 미실행 — 사용자 승인 게이트. Play 확인 항목: 갑옷 착용 체감(가슴/몸통 중앙 정렬 — [261차][ArmorAlign] 로그 병기) + 260차 4항목(말 좌석/룰렛 사운드+자동닫힘/원형 정렬).

## 산출물
3단계 구분 / 수치+실패집합 diff+신규 3핀 판정 / 증거 경로 / 미검증 항목 명시. 한국어.
