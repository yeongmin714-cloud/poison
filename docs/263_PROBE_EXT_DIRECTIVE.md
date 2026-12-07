# [263차] 확장 프로브 지시서 — Weapon/Shoes/Gloves/Back 측정 확장 + 스케일 이상 재확인 (최소 태스크)

> 정책 준수(구현 서브). 커밋/add 금지. **compile_test.sh 금지(프로브 배치 런 1회만 — no -quit)**.
> 배경: 260차 프로브(Probe260PlayerFitAudit.cs, Assets/Editor/)가 Helmet/Armor 2슬롯만 측정(138~142행 매핑). 261차 실측으로 중심 정렬은 검증됐고, 이번은 잔여 슬롯 확장+fullBody 스케일 이상값(3.4~5.5m) 재확인.

## 작업 1 — 프로브 확장 (Assets/Editor/Probe260PlayerFitAudit.cs만 수정)
1. 슬롯 매핑에 Weapon(오른손 본 — AVAS/EM 소스에서 Weapon 부착 본 확인)/Shoes/Gloves/Back 추가 — 측정 방식 기존과 동일(visual bounds center vs bone position offset + size).
2. fullBody 측정 유지 + **스케일 이상 판정 추가**: 플레이어 루트 localScale·humanoidHeadY·fullBody height를 로그에 명시(`[263차][Scale] rootScale=.. headY=.. height=..`) — Test_10에서 3.4~5.5m가 실제인지(스케일 원인) 판정 재료.
3. 기존 Helmet/Armor 측정 무변경 — 261차 수치와 비교 가능하게.

## 작업 2 — 배치 런 1회 (260차 D4 성공 패턴 — no -quit)
1. `tasklist.exe | grep -i unity` 부재 확인.
2. terminal(background=true): `cd /mnt/c/Unity/code && nohup bash -c '"/mnt/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe" -batchmode -projectPath "C:/Unity/code" -executeMethod Probe260PlayerFitAudit.Entry -logFile "C:/Unity/code/TestOutput/fitdump263.log"' > /home/korea/tmp/fitdump263_wrapper.log 2>&1 & echo PID=$!` — background=true로 기동(또는 process wait).
3. 성립: Probe260_result.txt 갱신(내용 기준 — DrvFs mtime 부실 주의) + `[263차][Scale]` + 슬롯 라인 수 증가 + Unity.exe 소멸.
4. `cp /mnt/c/Unity/code/Probe260_result.txt /home/korea/tmp/fitdump263.txt`.

## 산출물
확장 측정 표(슬롯×offset×size — 261차 Helmet/Armor 비교 포함) + 스케일 판정(이상치 근원 가설: 루트 스케일? 리그? Test_10 한정?) + 증거 경로 + 런 내 error CS 유무. 한국어. **수리 금지 — 측정만.**
