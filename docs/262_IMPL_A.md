# [262차] 구현 지시서 A — 쇼크웨이브 VFX 팩 적용 + 홀로그램 유지 + 검 그립 반전 (컴파일 금지)

> 정책 준수(구현 서브). 커밋/add 금지. **compile_test.sh 실행 금지(부모 배치)**. 스펙: docs/262_ROUND_SPEC.md.
> 효율 계약: 소스 판독은 대상 지점만(grep→국소 판독). 총 호출 예산 ~35회.

## Phase A — 쇼크웨이브 VFX 프리팹 적용
**범위**: `Assets/Scripts/Systems/LootSpawnFX.cs` + 병사 걸음 링 구현(특정: `grep -rn "MoveRing" Assets/Scripts/Systems/CombatVFXController.cs Assets/Scripts/Systems/CombatFXGate.cs | head` — CombatFxMoveRingPhaseFTests가 핀하는 실제 스폰 코드).
1. 팩 프리팹 원장: `find "Assets/Vefects/Easy Shockwaves VFX URP/VFX" -name "*.prefab"` — 변형 목록 파악 후 선택: 전리품=골드/옐로 계열 1종(폴백 대체), 병사 걸음=흰/청/무채 계열 1종. **선택 근거를 보고에 명시**.
2. 로드: `Resources.Load` 경로 필요 여부 확인 — 팩 프리팹이 Resources 밖이면 직접 참조 불가 → (a)Resources.Load 가능 경로 이동은 에셋 이동(메타 guid 유지 이동 금지 — 새 위치 복사본 생성 금지, 이동하면 guid 유지 이동) 또는 (b)Addressables 없이 인스펙터 주입 불가(코드 스폰) → **Resources 폴더로 복사 대신 경로 이동 판단**. 어려우면 기존 Hovl 프리팹 로드 패턴(How loaded?)을 먼저 확인하고 동일 패턴 사용.
3. 대체: SpawnGoldRing 트리플 캐스케이드 → VFX 프리팹 1회 스폰(스케일/색은 프리팹 고유값 존중 — 임의 강제 금지). ShockwaveRingFX 절차 링도 동일 대체. 병사 걸음 링 → VFX 프리팹(스폰 주기/위치 기존 로직 유지 — FX 종류만 교체).
4. **폴백 계약**: 프리팹 로드 실패 시 기존 절차 링 유지(경고 1회). 기존 절차 코드는 삭제하지 말고 폴백으로 존속.
5. 풀링/머티리얼 인스턴스 관행 준용(기존 FX 시스템의 스폰 패턴 확인 후 동일).

## Phase B — 배치 건물 홀로그램 유지
**범위**: `Assets/Scripts/Systems/ConstructionHologram.cs` (+완성 이벤트 수신처 — 소스에서 특정).
1. 완성 경로 확인: Confirmed ghost가 언제/누구에게 파괴되는지(49행 주석 — 완료 이벤트 매칭 소비) + 완성 건물 Instantiate 지점.
2. 수리(최소): 완성 건물의 렌더러에 **홀로그램 형태 유지** — 홀로그램 유효 틴트/머티리얼을 완성 건물에 적용(색은 기존 홀로그램 계약색 그대로). ghost를 통째로 남기는 방식은 시공 로직과 충돌 위험이 있으므로, 실물 건물에 홀로그램 머티리얼/틴트를 씌우는 방향이 우선. 기존 머티리얼 복원 경로(있다면)는 유지하되 기본값을 홀로그램 형태로.
3. [262차][HoloPersist] 로그 1행(적용 슬롯/렌더러 수).

## Phase C — 검 그립 반전
**범위**: `Assets/Scripts/Systems/WeaponEquipManager.cs` (그립 테이블·bounds 정렬부만).
1. 소스 판독: _gripTable 검(Weapon) 항목 localRotation + bounds 자동 정렬(최장축/최하단부 앵커) + 팁 방향 결정 로직(TrailRenderer 팁 부착 = bounds 최장축 반대편 끝).
2. "칼날이 몸 방향" = 그립 회전이 180° 역전 상태. 수리: 검 타입 localRotation에 180° 반전 적용 — **축 실측 필수**: bounds 최장축이 팁 방향 축이면 그 축 기준 회전 반전(localRotation *= Quaternion.Euler(0,180,0) 등은 부정확할 수 있음 — 최장축 기준 반전을 명시적으로 구현). 팁=최장축 한쪽 끝, 그립=반대 끝인데 현재 몸쪽이 팁으로 잡힌 거면 **끝점 선택 반전**(tip/grip 스왑)이 정답일 수 있음 — 소스 구조에 맞는 쪽으로 최소 변경하고 **선택 근거 보고**.
3. [262차][Grip] 로그: 팁 world 방향 + 캐릭터 전방 벡터 내적(±) 1행 — Play 없이 코드 리뷰 가능한 검증 포인트. 기존 "[Weapon] 그립 정렬" 로그 유지.

## 산출물(필수)
파일 경로+diff 요약 / VFX 프리팹 선택 근거(변형 목록+선택) / 그립 반전 방식 근거 / 컴파일 미실행 명시 / 범위 준수 선언. 한국어.
