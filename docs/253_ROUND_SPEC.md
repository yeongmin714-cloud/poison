# 253차 라운드 스펙 — 화살 조준 카메라 동결 · 재료가방 그리드 · F키 병사 상태보기

> 감독자 작성 스펙. 구현/QA는 서브에이전트 분리 위임 (docs/AGENT_DELEGATION_POLICY.md).
> 승인 게이트: Play(배치 프로브·사용자 Play)와 커밋은 별도 사용자 승인 — 이번 위임은 구현+컴파일+EditMode까지만.

## 배경 증거 (252차 진단 체인 실측 — Editor.log 13:2x 세션)

### A. 화살 조준 = stale 카메라 트랜스폼 소비 (근원 확정 단계)
- `[BowAim]` 67발 전수: **camPos=(0.30,11.50,-6.00)로 세션 내내 동결(스폰 포즈)**, 반면 PlayerMovement `_camSmoothPos`는 플레이어 이동 추적(로그마다 변화), 회전은 정상 추적(yaw 6.4~353.6 변동).
- `[CameraWriterAudit]`: PlayerMovement.LateUpdate 대입 직후 다음 프레임 LateUpdate 진입 시 카메라 **position만 (0,0,0)으로 리셋, rotation 생존** (직전기록rot == rot진입).
- 결론: 렌더 직전 LateUpdate에서만 카메라가 보정되고, Update 시점(발사/조준 판독)에는 stale(스폰 포즈/0) 트랜스폼을 읽는다. + 대입 후 외부 기록자가 position만 덮어씀.
- 용의자(전수 grep 대상): TopDownCameraController.cs / PlayerMovement.cs(카메라 대입부) / CombatCameraEffects.cs(LateUpdate order 1000, localPosition additive 셰이크 — 로컬/월드 좌표계 불일치 후보) / CinemachineCameraBinder.cs / IndoorCameraFollow.cs / ArenaSpectatorCameraLock.cs / DialogueCameraDirector.cs / ShowcaseCameraZoom.cs / CameraZoomControllerRuntime.cs (Assets/Scripts/Systems/). 카메라 GO 컴포넌트에 CinemachineImpulseSource 존재(시네머시 임펄스 = 추가 후보).
- CameraPhaseProbe252.cs는 감사 감지 시 자동 부착되어 위상별 pos/localPos/parent/t2w를 기록 — 코드 판독으로 근원 미확정 시 다음 Play 판독용으로 유지(삭제 금지).

### B. 재료가방 그리드 부정합
- 대상: 크래프트벤치 보유재료(저장고) 그리드 — Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs (Figma 파생 rect 상수: StorageGridBounds(1296,223.8,456,537.6) 등, StorageCellSize/Gap/마진식 주석 49행 부근).
- [252차 T-C] rect 실측 덤프 프로브가 배선돼 있음(개방 후 첫 덤프, `_craftStorageRectDumped`). 사용자 마지막 Play에서 벤치창 미개방으로 덤프 데이터 없음.
- 접근: 코드 레벨로 셀 크기/갭/마진 수식 vs StorageGridBounds 기하 정합 감사 + 배치 프로브(가능 시) 실측. 시각 증거(스크린샷) 없음 — 수치 정합이 유일한 판정 기준.

### C. F키 병사 상태보기 무응답
- 사용자 마지막 Play 세션 전체에서 **F키 관련 로그 0건, SoldierInteract 로그 0건** — F 처리 블록(PlayerMovement.cs 683~)이 발화조차 하지 않았거나 모든 감지 경로가 조용히 통과.
- 처리 경로: `kb.fKey.wasPressedThisFrame` → OverlapSphere(_interactionRadius, _interactableLayers) → GuardPlaceholder.IsAlive 최근접 → SoldierInteractBridge.RaiseInteract → SoldierInteractUTK.Open. **병사 발견 경로에 로그 부재**(영주/아레나 경로만 로그 있음).
- 교란 변수: §248~249 "키보드단절=미해결(Notepad 감별 대기)" — 전 키 무응답 이슈 잔존 가능.
- 접근: ①병사 발견/미발견/게이트 진입 각 분기에 진단 로그 1행씩 선심(진단 로그 선심기 패턴 — 다음 Play에서 즉시 국소화) ②게이트 조건(radius/layer/IsAlive/kb null) 코드 감사.

## 스코프 파일 화이트리스트
- Task A: Assets/Scripts/Systems/{TopDownCameraController, PlayerMovement, CombatCameraEffects, CinemachineCameraBinder, ArrowManager}.cs (+위 목록의 기타 카메라 파일 판독·필요시 최소 수리), Tests/EditMode 신규 계약테스트 파일 1개
- Task B: Assets/Scripts/UI/Toolkit/{CraftBenchBaseUTK, CookingWindowUTK}.cs, Tests/EditMode 신규/기존 그리드 계약테스트
- Task C: Assets/Scripts/Systems/PlayerMovement.cs (F키 블록 676~825행 한정), Assets/Scripts/UI/Toolkit/{SoldierInteractUTK, InteractionPanelUTK}.cs, Tests/EditMode 신규 테스트
- 공통 금지: 대형 에셋, 무관 더티 파일, CameraPhaseProbe252.cs/CameraWriterAudit 삭제, `git add -A`

## 완료 기준
- A1(근원): 카메라 position을 덮어쓰는 외부 기록자를 코드 근거로 특정하고 제거/가드. 특정 불가 시 CameraPhaseProbe252 유지 + PlayerMovement 대입값에 근거한 방어 수리(조준 소비값 추적화로 증상 차단) + 근거 보고.
- A2(조준): 발사 시점 camPos가 PM 추적값(_camSmoothPos 계열)과 일치(엡실론 내) — `[BowAim]` 로그로 다음 Play 검증 가능 구조.
- B: 보유재료 그리드 셀 배치 수식이 StorageGridBounds 기하와 정합(셀 n개 행/렬, 갭, 오버플로우 0). 계약테스트로 잠금.
- C: F키 분기마다 진단 로그 1행 선심 + 게이트 조건 결함 있으면 수리. 로그 태그 "[253차][F키]".
- 공통: 컴파일 error CS=0, EditMode 전수 기존 baseline(19건, QAPROGRESS 현행값) 1:1 유지, 신규 실패 0.

## 증거 요건 (정책 §5-1)
수정 파일 경로 전수 + diff + 컴파일 증거(로그 경로) + 신규 테스트 명세 + 범위 준수 선언.
