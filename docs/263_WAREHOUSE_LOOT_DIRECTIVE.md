# [263차] 저장고 GLB·저장고 부재 알림·전리품 GLB — 구현 지시서 (이 문서가 진짜)

> 커밋/add 금지. Unity 배치(컴파일·테스트) 절대 실행 금지 — 부모가 검증. 편집 후 grep 자가검증만.
> 신규 .cs의 .meta 수기 작성 금지 — Unity 임포트 자동 생성. patch는 /mnt/c 절대 경로.

## B — 저장고 GLB 부착
- 현황: 저장고 = 영지 실내 스테이션. `InteriorStationPlacer.cs` 39행(id="warehouse", displayName="저장고")·60행 WarehouseTypeName="ProjectName.UI.TerritoryWarehouse, ProjectName.UI". `InteriorFurnishingPass.cs` 375~384행 TerritoryWarehouse 부착 + MarkWarehouseBuilt.
- 작업: 저장고 비주얼 빌드 지점을 실측(InteriorFurnishingPass/InteriorStationPlacer/PlayerCastleInteriorBuilder 중 메시 생성부 — CreatePrimitive/박스 조립류)하고 **GLB로 교체·부착**.
- 재원(Assets/Resources/Models 하): 1순위 `Dungeon/Chest_1.glb` 또는 `Dungeon/Chest_2.glb`(상자 — 저장고 느낌), 폴백 `Dungeon/FloorCrateA.glb`. Polyfork는 로드 체인 외일 수 있어 `RuntimeModelLoader` 폴백 체인(Models/Dungeon/ 147차 P-A2 선례)에 걸리는 Dungeon 팩 우선. 로드: `Resources.Load<GameObject>("Models/Dungeon/Chest_1")` 실측 후 적용.
- 부착 규약: 스테이션 footprint에 맞는 bounds 핏 localScale(최장축 정규화 선례 준용), 위치는 기존 비주얼 자리 유지. GLB 로드 실패 시 기존 비주얼 폴백 유지(크래시 금지).

## C — 저장고 부재 배치 알림 + 특사 게이트
- 현황: `SoldierManagementUTK.cs` ApplyPendingDeployment(561~574행) — 게이트는 Gather/Mine/Hunt만, 부재 시 UTKToastService.Show("저장고를 먼저 건설하세요")+_deployTip 라벨.
- 작업 ①: 게이트에 `GuardTask.Envoy` 추가(특사 배치도 저장고 선행). `TerritoryDeploymentUTK.cs`(영지 병사 배치 윈도우 — 사냥/채집/농경+특사 버튼, AssignTerritoryTask 경유)에도 동일 게이트 존재 여부 실측 → 부재 시 동일 게이트 적용(중복 적용 금지 — 한쪽에만 있으면 양쪽 UX 정합).
- 작업 ②: 부재 시 알림을 **NPC 대화 판넬 위 뱃지**로 — 열려 있는 병사 상호작용 창(`SoldierInteractUTK.cs` — F키 경유 병사 통합 상호작용 창) 상단 앵커 뱃지 신설("저장고가 필요합니다", 경고색 = 기존 StatusOrange 토큰). 배치 시도가 다른 창에서 일어나도 대화 판넬이 열려 있으면 그 위에 표시되도록 — 구현은 SoldierInteractBridge 이벤트 선례(Systems→UI 순환참조 회피) 준용. 기존 토스트+_deployTip은 유지(최소 변경 — 알림 추가만).
- 참고: "npc 대화 판넬" = SoldierInteractUTK(병사 F키 상호작용 창)로 판정 — 다른 후보(NPCDialogueWindow 등) 실측 결과 배치 시도와 연결되면 그쪽으로 앵커 변경, 보고에 판정 근거 명시.

## D — 전리품 GLB 대체
- 현황: `LootBasket.cs` 382~401행 — Sphere+Cylinder 프리미티브 바구니 비주얼(body/opening 조립).
- 작업: 비주얼을 GLB로 교체 — 1순위 `Polyfork/grain-sack-401d96.glb`(곡식 자루 — "헝겊더미/주머니에 무언가 들어간 형태"), 폴백 `Dungeon/Chest_1.glb`·`Dungeon/FloorCrateA.glb`(상자).
- Polyfork 로드 경로 실측: `Resources.Load<GameObject>("Models/Polyfork/grain-sack-401d96")` 시도 → 실패 시 Dungeon 폴백. 부착 시 기존 프리미티브 비주얼 코드는 폴백으로 보존(GLB 로드 실패 대비 — 로드 성공 시에만 교체).
- LootSpawnFX·스폰 로직 무변경 — 비주얼 교체만.

## 공통 검증(grep 자가검증)
- B: 저장고 비주얼 GLB 로드 심볼 존재 + CreatePrimitive 저장고 구간 제거/폴백 전환
- C: Envoy 게이트 조건 존재 + 뱃지 신설 심볼 존재 + 기존 토스트 유지
- D: LootBasket GLB 로드 심볼 존재 + 폴백 분기 존재
- 보고: 파일별 diff 통계 + grep 검증 결과 + 미검증 항목(Play 실측 몫 명시)
