# [260차] 진단 지시서 D — 플레이어 장비 부착 편차 정량화 (수리 금지 — 증거 수집만)

> 정책: docs/AGENT_DELEGATION_POLICY.md 준수(구현 서브). **확정 전 수리 금지 계약 — 이 태스크는 진단 산출물만 제출.** 커밋/add 금지.

## 배경
256차(포즈 게이트+멱등 가드) 후에도 사용자가 장비 부착을 "완벽하지 않다"고 보고 — 구체 증상(부유/침투/스케일/부위별 오차) 미확정. 본 태스크는 편차를 수치로 정량화하는 것이 유일 목표.

## 산출물 — 에디터 배치 프로브 [260차][FitDump]
1. Probe248/249 선례 패독(`grep -rn "Probe248\|Probe249" Assets/ --include="*.cs"` 로 프로브 파일 위치/실행 패턴 확인) 후 동일 패턴으로 에디터 프로브 신설.
2. 프로브 내용: EditMode에서 플레이어 리그 + 투구/갑옷(신발/장갑 가능하면) 장착 경로(AVAS — ArmorRefitPose256Tests 하네스 선례 재사용) 실행 → **fit 안정화(가드 통과) 후** 슬롯별 측정:
   - visual(GetComponentsInChildren<Renderer> 통합 bounds) world center vs **대상 본(부착 본) world position** — 오프셋 벡터(x/y/z)+절대 크기
   - visual bounds size vs 본/신체 참조 크기 비율(스케일 과소/과대 판별)
   - 부착 부모 본 이름·로컬 오프셋(FitBodyGearPosition/AVAS 경로별)
3. 실행: `-executeMethod` 배치(compile_test.sh 패턴 준용) — 로그 `[260차][FitDump] slot=helmet bone=Head offset=(dx,dy,dz) |offset|=..m sizeRatio=..` 형식. 로그 전문을 `/home/korea/tmp/fitdump260.txt`로 저장(tee).
4. **프로덕션 코드(AVAS/WeaponEquipManager/GVS) 수정 금지** — 프로브 파일 1개만 신설 가능.

## 보고 형식
- 슬롯별 편차 표(오프셋·크기비율) + 명백한 이상치 판정(예: 오프셋 >5cm, sizeRatio <0.7/>1.4) + 유력 근원 가설(상수/부착 본/스케일 정규화) — **수리 방향 제안까지만, 수리 실행 없음**.
- 프로브 로그 경로 + 프로브 파일 경로 + 컴파일 증거(error CS=0) + 범위 준수 선언. 한국어.
