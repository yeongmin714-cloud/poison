# [261차] 라운드 스펙 — 플레이어 갑옷 부착 하방 편차 수리 (260차 FitDump 확정분)

> 기원: 사용자 "장비 부착 완벽하지 않음" → 260차 Phase D 진단 완료 → "진행" 승인(사용자, 2026-12-06).
> 진단 근거(260차 확정): Probe260PlayerFitAudit FitDump — **Armor(Spine) visual bounds center가 본 대비 y=−0.505m(|0.521m|) 하방 — 유일 이상치**(기준 5cm의 10배). Helmet(Head) 0.046m 경계 내. 유력 근원: 갑옷 GLB 피벗이 어깨 걸이식(원점 상방) → bounds 중심이 본보다 하방.

## 수리 설계 (최소 변경 — Armor 슬롯만)
- 방식: **안장 정렬 선례 적용**(HorseMountSystem 478~482행 — bounds 중심을 목표점에 InverseTransformVector로 정렬). AVAS가 Armor visual 부착·스케일핏 완료 후 **visual bounds 중심을 Spine 본 world position에 정렬**(delta_world = bone.position − bounds.center → root/bone 역변환으로 visual localPosition 가산).
- 근거: Helmet 선례(중심≈본, 0.046m)가 AVAS의 사실상 정합 관행 — Armor만 예외적으로 어긋난 것을 관행에 통일. 매직 넘버 대신 폐곡관계 정렬로 GLB 교체에도 자동 대응.
- 접촉 범위: Armor 슬롯 경로만 — Helmet/Shoes/Gloves/Back·GVS(병사) 무변경. 스케일핏(NormalizeBodyGearScale류) 무변경.
- 증거 로그: 정렬 전/후 오프셋 `[261차][ArmorAlign] slot=armor before=(..) after=(..)` — Play 체감 대조용.

## 완료 기준
1. 컴파일 error CS = 0 (부모 배치).
2. FitDump 재측정: Armor |offset| ≤ 0.10m, Helmet 기존 수준 유지(~0.046m), 타 슬롯 무변경.
3. 신규 소스핀 테스트(정렬 호출 존재+마커) 통과, 기존 테스트 무손상(전수 baseline 19건 1:1).
4. Play 체감 확인은 사용자 승인 게이트.

## 위임 구성
- 구현 1건(코드+핀, 컴파일 금지 — 부모 배치) → 프로브 재런 1건(260차 D4 정정 커맨드 — no -quit) → QA 1건(전수 EditMode + FitDump 수치 검증).
- 승인 게이트: 커밋(사용자) / Play 체감(사용자).
