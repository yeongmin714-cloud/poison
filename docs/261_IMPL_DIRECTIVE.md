# [261차] 구현 지시서 — 갑옷 Spine 정렬 수리 (컴파일 금지 — 부모 담당)

> 정책 준수(구현 서브). 커밋/add 금지. **compile_test.sh 실행 금지(부모 배치 — 64차 선승인)**. 스펙: docs/261_ROUND_SPEC.md.

## 범위 파일
1. `Assets/Scripts/Systems/ArmorVisualAttachSystem.cs` — Armor 슬롯 정렬 1점만
2. 신규 테스트: `Assets/Scripts/Tests/EditMode/ArmorAlign261Tests.cs`(+.meta — 수기 32hex guid 하이픈 금지)
3. (핀 파생 시) 기존 AVAS 관련 테스트 갱신 — 핀만

## 사전 스웹 필수
- `grep -rn "ArmorVisualAttachSystem\|FitBodyGear\|SnapVisualToBone" Assets/Scripts/Tests/EditMode/ | grep -v Binary | head -20` — Armor 부착 경로를 핀하는 기존 테스트 확인(파손 예정분만 갱신).
- AVAS 소스 판독 포인트: AttachRoutine(1635행 부근)·Armor 슬롯 부착/스케일핏 완료 지점·visual 부모/본(Spine) 참조 방식.

## 수리 본체
1. AVAS의 Armor(갑옷) 슬롯 부착·스케일핏 완료 직후에 **1회성 중심 정렬** 삽입:
   - visual 렌더러 통합 world bounds center 산출(GetComponentsInChildren<Renderer> Encapsulate — Probe260/HorseMount 선례)
   - delta_world = boneTransform.position − bounds.center (boneTransform=Spine 부착 본 — 실제 필드명 소스 확인)
   - visual의 localPosition += 부모 역변환(InverseTransformVector 선례 — HorseMountSystem 482행) — 부모가 본이 아닐 경우 실제 계층에 맞는 역변환 사용
   - `[261차][ArmorAlign] slot=armor before=(x,y,z) after=(x,y,z)` 로그(정렬 전/후 |offset|) — Play 체감 대조용
   - `internal` 상수/플래그 불요 — 무조건 1회(멱등: 부착 경로 내 1회만 실행됨 확인)
2. **접촉 최소화**: Helmet/Shoes/Gloves/Back 슬롯 경로·스케일핏·GVS(병사)·WeaponEquipManager 무변경. Armor 경로가 공용 함수를 쓰면 공용 변경 대신 Armor 분기 1점(함수 파라미터 추가보다 분기 우선 — 최소 변경).
3. 주석: [261차] 근거(docs/261_ROUND_SPEC.md — 260차 FitDump Armor y=−0.505m 하방 편차, 안장 정렬 선례 적용).

## 신규 소스핀 테스트 (ArmorAlign261Tests — 소스스캔, CookingWindowFigmaPhase4Tests 선례)
- Pin1: `[261차][ArmorAlign]` 마커 존재
- Pin2: `InverseTransformVector` 또는 동등 역변환 호출이 Armor 정렬 지점에 존재(소스 부분문자열)
- Pin3: 정렬 전용 메서드/블록이 Armor 슬롯 경로에서만 호출됨(호출 1회 — Does.Not.Contain으로 타 슬롯 오염 아님 확인하거나 호출부 개수 검증)
- NUnit 함정 주의(Within=EqualTo 계열만).

## 산출물(필수)
수정/신설 파일 경로 / diff 요약(+N/−N) / 테스트 명세 / **컴파일 미실행 명시** / 범위 준수 선언. 한국어.
