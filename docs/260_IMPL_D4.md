# [260차] 진단 지시서 D4 — 프로브 재런 (정정: -quit 제거 — 최소 태스크)

> D3의 프로브 파일(Assets/Editor/Probe260PlayerFitAudit.cs, 11:26 착지)은 정상 — 런이 `-quit` 플래그 때문에 Entry 직후 종료됐다(실측: fitdump260.log 807행 Entry 로그 후 진행 0, return code 0 조기 종료). 플레이모드 프로브는 에디터 틱이 살아있어야 하므로 **-quit 없이** 기동(프로브가 스스로 EditorApplication.Exit(0) 호출 — Probe249 패턴).

## 작업 (이것만 — 판독 최소화)
1. `tasklist.exe | grep -i unity`로 Unity.exe 부재 확인.
2. 기동 — terminal(background=true):
```
cd /mnt/c/Unity/code && nohup bash -c '"/mnt/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe" -batchmode -projectPath "C:/Unity/code" -executeMethod Probe260PlayerFitAudit.Entry -logFile "C:/Unity/code/TestOutput/fitdump260b.log"' > /home/korea/tmp/fitdump260b_wrapper.log 2>&1 & echo PID=$!
```
3. 폴링: `/mnt/c/Unity/code/Probe260_result.txt` 생성 + `grep -c "260차..FitDump" TestOutput/fitdump260b.log` > 0 + tasklist에서 Unity.exe 소멸. (배치 총 소요 ~5-8분 — 프로세스 wait로 대기 가능하면 그렇게.)
4. `cp /mnt/c/Unity/code/Probe260_result.txt /home/korea/tmp/fitdump260.txt`.

## 산출물
Probe260_result.txt 전문 요약(슬롯별 offset/size) + 이상치 판정 + 근원 가설(수리 제안까지만) + 증거 경로 + 컴파일 에러 유무(런 로그 grep). 한국어. **프로브 파일 수정 불요 — 런만.**
