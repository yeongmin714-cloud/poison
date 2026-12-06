# [260차] 진단 지시서 D2 — 플레이어 장비 부착 편차 프로브 (수리 금지 — 증거 수집만)

> 정책 준수(구현 서브). 커밋/add 금지. **compile_test.sh 실행 금지** — 프로브 배치 런 1회만(백그라운드).
> 선행: docs/260_IMPL_D.md(배경). B3/B4 교훈: 장시간 배치는 terminal(background=true)+nohup으로 기동 후 폴링.

## 작업 1 — 프로브 신설 (프로덕션 코드 무접촉)
- Probe248/249 선례 패독(`grep -rn "Probe248\|Probe249\|executeMethod" Assets/Scripts --include="*.cs" -l` + 해당 파일의 실행/네임스페이스 패턴) 후 동일 관행으로 에디터 프로브 1파일 신설(예: Assets/Scripts/Editor/ArmorFitDumpProbe260.cs — 기존 프로브 위치/어셈블리 관행 따름).
- 내용(EditMode에서 Unity 없이 실행 가능하게): 플레이어 리그 생성 + 투구/갑옷 장착(AVAS 경로 — ArmorRefitPose256Tests 하네스 재사용 패턴 정독) → fit 안정화(PoseStableGrace/가드 통과 후) → **슬롯별 측정**:
  - visual 렌더러 통합 world bounds center vs 대상 부착 본 world position — 오프셋 벡터+절대값
  - visual bounds size vs 본/신체 참조 크기 비율(스케일 과소/과대)
  - 부착 부모 본 이름 + 로컬 오프셋
- 로그 형식: `[260차][FitDump] slot=helmet bone=Head offset=(x,y,z) |offset|=..m sizeRatio=.. parent=..` — 슬롯 전수 + 요약 1행.

## 작업 2 — 배치 실행 (백그라운드 1회)
- 기동: `cd /mnt/c/Unity/code && nohup bash -c '"/mnt/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe" -quit -batchmode -projectPath "C:/Unity/code" -executeMethod <프로브클래스.메서드> -logFile "C:/Unity/code/TestOutput/fitdump260.log"' > /home/korea/tmp/fitdump260_wrapper.log 2>&1 & echo PID=$!` — terminal(background=true) + 절대경로. (프로브가 에디터 어셈블리 필요 시 Probe248 선례 실행법 우선.)
- ⚠ 기동 전 `tasklist.exe | grep -i unity` 부재 확인. 런 성립 3점(XML 불요 — 로그 마커 `[260차][FitDump]` 존재 + 프로세스 소멸 + 에러 CS 0).
- 로그 전문 복사: `cp TestOutput/fitdump260.log /home/korea/tmp/fitdump260.txt`.

## 산출물(필수)
1. 프로브 파일 경로 + 측정 항목 설명
2. **슬롯별 편차 표**(오프셋·크기비율) + 이상치 판정(예: |offset|>5cm, sizeRatio<0.7/>1.4) + 유력 근원 가설(상수/부착 본/스케일) — **수리 방향 제안까지만, 수리 실행 없음**
3. 로그 경로(/home/korea/tmp/fitdump260.txt) + 컴파일 상태(프로브 런 로그 error CS 유무)
4. 범위 준수 선언. 한국어.
