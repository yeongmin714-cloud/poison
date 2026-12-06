# [261차] FitDump 재측정 지시서 — 갑옷 정렬 검증 (최소 태스크 — 런+판독만)

> 260차 D4 성공 커맨드 그대로(플레이모드 프로브 — **-quit 없이**). 프로브 파일(Probe260PlayerFitAudit.cs) 무수정.

## 절차
1. `tasklist.exe | grep -i unity` 부재 확인.
2. 기동 — terminal(background=true):
```
cd /mnt/c/Unity/code && nohup bash -c '"/mnt/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe" -batchmode -projectPath "C:/Unity/code" -executeMethod Probe260PlayerFitAudit.Entry -logFile "C:/Unity/code/TestOutput/fitdump261.log"' > /home/korea/tmp/fitdump261_wrapper.log 2>&1 & echo PID=$!
```
3. 폴링: Probe260_result.txt 갱신(또는 재생성) + 로그에 `[260차][FitDump]` 존재 + `[261차][ArmorAlign]` 로그 존재(fitdump261.log — 정렬 전/후 |offset| 기록) + Unity.exe 소멸. (소요 ~3-5분)
4. `cp /mnt/c/Unity/code/Probe260_result.txt /home/korea/tmp/fitdump261.txt` + fitdump261.log에서 `[261차][ArmorAlign]` 라인 발췌.

## 판정 기준
- Armor |offset| **≤ 0.10m**(260차 0.521m에서 감소) + Helmet 기존 수준 유지(~0.046m ±0.02) + 타 측정 슬롯 변화 없음.
- `[261차][ArmorAlign] before/after` 로그로 정렬 발화 자체도 확인.

## 산출물
재측정 표(260차 대비) + 판정(기준 충족 여부) + `[261차][ArmorAlign]` 로그 발췌 + 증거 경로 + 런 내 error CS 유무. 한국어.
