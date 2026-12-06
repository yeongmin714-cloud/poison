# [260차] 진단 지시서 D3 — 플레이어 장비 부착 관측 프로브 (Probe249 템플릿 복제 — 수리 금지)

> 정책 준수(구현 서브). 컴파일 금지(프로브 배치 런 1회만). 수리 금지 — 증거 수집만. 커밋/add 금지.
> **효율 계약**: 이전 2회 위임이 리서치에서 한도 소진. 아래 템플릿을 그대로 복제하고 판독을 최소화할 것 — 완벽한 소스 분석보다 관측 데이터 확보가 우선. 총 호출 예산 ~20회.

## 작업 1 — 프로브 신설: `Assets/Editor/Probe260PlayerFitAudit.cs`
**Probe249SoldierGearAudit.cs(119행, Assets/Editor/)를 구조 그대로 복제** — [InitializeOnLoad]+EditorApplication.update 스테이지머신+Entry()+Test_10_TerritoryCombat 오픈+EnterPlaymode+600프레임 대기+파일 기록+Exit(0). 변경점만:
- StageKey/클래스명/마커 `[260차][FitDump]`, ResultPath=`C:/Unity/code/Probe260_result.txt`, ObserveFrames는 **900**(AVAS 포즈 유예 2s+부착 폴링 여유).
- 관측 내용(BuildReport 교체):
  1. 플레이어(Tag Player) 슬롯 상태(GuardPlaceholder 있으면 그것, 없으면 EquipmentManager/PlayerInventory 경로 — 소스에서 확인, 2~3회 판독 한도)
  2. **투구·갑옷 미장착이면 프로그램 장착 시도** — PlayerInventory에 투구/갑옷 id 추가 후 장비 갱신 경로 발화(장착 경로는 소스 판독으로 확인; 불확실하면 시도 후 결과를 로그로 남기고 실패해도 3번 관측 진행)
  3. 장착 후 프레임 유예 → **AVAS 부착 visual 전수 측정**: 플레이어 리그 하위에서 AVAS가 생성한 visual(자식 오브젝트명/렌더러 bounds) 각각: 대상 본 world position과 오프셋 벡터+절대값, bounds size, 부모 본 이름. 본명/visual 판별 규칙은 ArmorVisualAttachSystem 소스에서 슬롯→본 매핑 확인(1회 판독).
  4. 참조: 플레이어 전신 렌더러 통합 bounds 높이(스케일 과소/과대 비율 분모).
- 각 측정 라인: `[260차][FitDump] slot=.. bone=.. offset=(x,y,z) |offset|=..m size=.. parent=..` — 예외/부재 시에도 `[260차][FitDump] slot=.. MISSING <사유>` 기록(빈 리포트 금지).

## 작업 2 — 배치 런 1회 (백그라운드)
1. `tasklist.exe | grep -i unity` 부재 확인.
2. `cd /mnt/c/Unity/code && nohup bash -c '"/mnt/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe" -quit -batchmode -projectPath "C:/Unity/code" -executeMethod Probe260PlayerFitAudit.Entry -logFile "C:/Unity/code/TestOutput/fitdump260.log"' > /home/korea/tmp/fitdump260_wrapper.log 2>&1 & echo PID=$!` — terminal(background=true).
3. 완료 대기(폴링) → 성립 3점: Probe260_result.txt 존재+신선 / 로그에 `[260차][FitDump]` 존재 / 프로세스 소멸.
4. `cp /mnt/c/Unity/code/Probe260_result.txt /home/korea/tmp/fitdump260.txt`.

## 산출물(필수)
1. 프로브 파일 경로
2. **편차 리포트**: 슬롯별 offset·size 표 + 이상치 판정(|offset|>5cm 등) + 유력 근원 가설(상수/본 매핑/스케일) — **수리 제안까지만**
3. 증거 경로(Probe260_result.txt/fitdump260.log 복사본) + 프로브 런 내 컴파일 에러 유무
4. 범위 준수 선언. 한국어.
