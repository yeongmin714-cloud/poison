# 266차 계획 — 6개 항목 (계획 전용 — 실행은 별도 승인)

> 원칙: **확정 전 수리 금지** — 각 항목 Phase 0 진단(실측)으로 원인 확정 후 Phase 1 수리.
> 위임: 구현/QA 서브에이전트 분리(docs/AGENT_DELEGATION_POLICY.md). Play 캡처 판정은 영상→프레임+vision 관례.
> 선행 상태: 263~265차 통합 저장(전수 baseline 대조 후 커밋)이 본 계획의 전제.

---

## 항목 1 — 아이콘 중앙 그림이 그리드에 꽉 차지 않음

**증상**: GLB 아이콘(인벤/아이콘화)에서 중앙 그림이 셀 대비 작게 나옴.

**정찰 확정(266차 정찰)**:
- `Assets/Scripts/UI/GblItemIconRenderer.cs`
  - L126 `private const float IconFillMargin = 1.12f;`
  - `FrameIconCamera()` L891~897: `cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * IconFillMargin;` — 주석 "충전률 92% 목표"
  - 즉 **의도된 92% 충전**이 현재 계약 — 사용자 요구(셀 꽉 참, §254~255차 선호)와 불일치.

**Phase 0 (진단)**: Play에서 아이콘 3종 캡처 → 프레임 추출+vision으로 셀 대비 그림 점유율 실측(현재치 기록).
**Phase 1 (수리)**: `IconFillMargin` 트림 1.12 → 1.0(꽉 참) 또는 1.02(1px 여백 — Phase 0 실측 후 선택). 부작용 검토: 최장축 기준이라 단축이 짧은 모델은 여전히 좌우 여백 존재 — "꽉 참"의 기준을 최장축 100%로 확정하고 보고.
**검증**: 리베이크 1회 후 동일 3종 캡처 재측정(전후 점유율 비교) + GblItemIconSyncBakeContractTests 기존 핀 통과.

---

## 항목 2 — 독약 레시피 아이콘 미부착(여전히)

**증상**: 물약 제작창(CraftingWindowUTK) 독약 레시피 행에 아이콘 없음.

**정찰 확정**:
- `Assets/Scripts/UI/Toolkit/CraftingWindowUTK.cs` — L11 `using ProjectName.UI; // ItemIconDatabase` → **레시피 아이콘은 ItemIconDatabase 경로**(정적 DB), GLB 동기베이크 파이프라인(GblItemIconRenderer.GetOrCreateIcon)과 별계.
- `Assets/Scripts/Tests/EditMode/DrugIconResolveProbe263Tests.cs`(263차) — drug_01~10 Resources.Load/HasModel/ResolveModelKey는 핀됐으나, probe 자신이 명시: **"GetOrCreateIcon은 Play 전용 가드라 에디터 배치에서 ④동기베이크 단계 미실측 — Play 실측 별도"**. 즉 해석 체인은 녹색이어도 **부착 단계는 미검증 상태로 방치**된 것이 현재 상태.

**Phase 0 (진단)**: ①CraftingWindowUTK 레시피 행 아이콘 배선 위치 특정(행 생성부 → ItemIconDatabase.TryGet 호출부) ②독약 결과 아이템 id가 ItemIconDatabase에 등록돼 있는지 전수 대조 ③미등록이면 아이콘 소스 결정 — GLB(drug_0x) 동기베이크 경로로 갈지 정적 DB 등록으로 갈지(기존 물약 아이콘과 동일 경로 우선).
**Phase 1 (수리)**: 진단 결과에 따라 — (a) 레시피 행 아이콘 바인딩이 누락/폴백 중이면 바인딩 수리, (b) DB 부재면 등록(GLB 파이프라인 연동 선호 — 인벤 아이콘과 동일 소스로 일관).
**검증**: EditMode 소스핀(레시피 행 아이콘 배선) + Play 캡처(독약 레시피 행 아이콘 표출 — 사용자 확인).

---

## 항목 3 — 크래프트 건물 완성 시 기초 구조물로 변경 → 구조물 GLB 출력

**증상**: 배치 시 홀로그램은 완성 건물 GLB를 보여주나, 완성 시 기초적 구조물(플레이스홀더)로 교체됨.

**정찰 확정**:
- `Assets/Scripts/Systems/ConstructionManager.cs`
  - `CompleteStructure()` L671: `BuildVisual(s)` + `StructureCompleted?.Invoke(s)`
  - 주석: "음식점 실물 시각은 RestaurantPropBuilder(StructureCompleted 구독)가 담당" — 즉 **건물별 실물 빌더 구독 패턴이 존재**, 크래프트 건물은 해당 빌더가 없거나 기본 플레이스홀더로 BuildVisual 처리되고 있을 것.
- 홀로그램: `ConstructionHologram.cs`(GLB 표시 — 262차 "배치 건물 홀로그램 유지"로 GLB화 완료 상태).
- 관련: `FacilityPropBuilder.cs`(시설 소품 빌더).

**Phase 0 (진단)**: ①`BuildVisual()` 본문 판독 — 크래프트 건물(대장간/공방 등)이 어떤 메시로 완성되는지 확정 ②ConstructionHologram이 로드하는 GLB 경로/프리팹 확정 ③RestaurantPropBuilder 구독 패턴을 템플릿으로 확인.
**Phase 1 (수리)**: 크래프트 건물 완성물이 홀로그램과 동일 GLB를 스폰하도록 수리 — (a) BuildVisual 내 플레이스홀더 분기를 GLB 스폰으로 교체하거나 (b) RestaurantPropBuilder 선례의 구독 빌더 신설(건물당 1빌더). 홀로그램 소스와 **동일 프리팹/동일 스케일 기준** 사용.
**검증**: EditMode 소스핀(완성→GLB 스폰 배선) + 배치 프로브(ForceComplete 경로로 완성 캡처) + Play 캡처.

---

## 항목 4 — 장비 제작 "알 수 없는 제작법"

**증상**: 장비 제작 시도 시 실패 메시지.

**정찰 확정**:
- 메시지 원장: `Assets/Scripts/Core/CraftingHelper.cs` L219 `message = "알 수 없는 제작법입니다.";`
- 발화 조건: `CraftWeapon(resultId)` → `WeaponCraftDatabase.TryGetByResult(resultId)` 실패 — 즉 **창이 보낸 resultId와 DB 등록 id 불일치**가 1차 가설.
- 장비 제작창: 259차 신설(WeaponCraftingPanelUTK — 259차 세션에서 탭 필터 정리 이력).

**Phase 0 (진단)**: ①장비 제작창의 제작 호출부에서 resultId 산출식 판독 ②WeaponCraftDatabase 등록 전수(resultId 목록)와 창 표시 레시피 목록 대조 ③불일치 유형 확정(등록 누락 vs id 접두/접미 변형 vs 다른 DB).
**Phase 1 (수리)**: 불일치 유형에 따라 — 창의 resultId 산식 수리(선호) 또는 DB 등록 보완. **재료 소모가 먼저 일어나지 않는지** 확인(현재 코드는 TryGet 실패 시 소모 없이 메시지 반환 — 안전).
**검증**: EditMode 소스핀(id 대조표) + 제작 성공 롤까지 프로브 + Play 확인.

---

## 항목 5 — 실내씬 피격 시 실내씬이 갑자기 밝아짐

**증상**: 실내 씬에서 피격 순간 화면/씬이 밝아짐.

**정찰 확정**:
- HitVFX.cs(Core) — 스파크/HitFlash(렌더러 머티리얼 색)/데미지 숫자만 존재. **씬 조명/노출 조작 없음** → 1차 가설 아님.
- 유력 후보(존재 확인): `Assets/Scripts/Systems/AmbianceBrightener.cs` — 이름이 정확히 "밝아짐" 기능. `IndoorPostProcessController.cs`, `GlobalPostFxBootstrap.cs`, `CombatFXGate.cs`도 후보.
- 전제: 실내 씬의 어두운 톤은 실내 조명/포스트 프로세스(IndoorPostProcessController)가 관리 — 피격 트리거가 이 중 무언가를 전역 스코프로 건드리는 경로.

**Phase 0 (진단)**: ①AmbianceBrightener의 트리거/호출부 전수 판독(누가, 언제 밝히는가 — 피격 연계 여부) ②피격 경로에서 호출되는 모든 FX/조작 열거(CombatFXGate 게이트 포함) ③Play 프로브 — 실내 피격 1회 재현 + 밝아짐 시점 프레임 캡처 → 어떤 컴포넌트가 변하는지(조명 intensity/노출/포그색) 특정. **확정 전 수리 금지.**
**Phase 1 (수리)**: 확정 원인에 따라 — 피격 트리거의 실내 스코프 가드(Indoor 씬 판정 시 스킵) 또는 전역 조작→로컬 스코프 전환.
**검증**: Play 전후 캡처(피격 시 밝기 무변) + 회귀 핀.

---

## 항목 6 — 패링 시 쇼크웨이브 에셋 미적용(여전히)

**증상**: 패링 성공 시 지면에 쇼크웨이브 에셋이 붙어야 하나 이전 모습 그대로.

**정찰 확정**:
- 배선은 완료 상태: `ShockwaveRingFX.TrySpawnParryShockwave(groundPos, big)`(L460, tintWhite: true) — `PlayerCombat.cs` L1074(서드 링 big=true)·L1477(본체 링 grade==Perfect) 2곳에서 호출. ShockwaveWhiteTint264Tests 핀 전부 녹색.
- 경로 상수: `FX/Shockwaves/VFX_Shockwave_06_Teal_Big_1s` / `..._Small_1s` — Resources/FX/Shockwaves/에 프리팹+meta 존재(미커밋 ?? 상태).
- EditMode 녹색 = **존재 핀**일 뿐 — Play 도달성/렌더는 미증명(문자열 핀의 도달성 맹점 — 164차 정립 함정).

**1차 가설(확정 전)**: ①프리팹 로드 실패(경로/guid/재질 참조 — LoadShockwavePrefab 경고 로그 확인 가능) ②도달 불가(실제 Play 패링 성공 경로가 L1074/L1477을 지나지 않음) ③스폰되나 비가시(TintWhite의 sharedMaterial 변조 — §235~236 함정 / 스케일·수명 문제).

**Phase 0 (진단)**: 무인 배치프로브(248~249차 확립 패턴 — SessionState 스테이지+프레임 관측+결과 파일+Exit): 패링 성공 강제 → ①TrySpawnParryShockwave 진입/반환값 ②LoadShockwavePrefab 성공/경고 ③스폰된 인스턴스의 활성/스케일/수명 ④스크린샷 캡처. → 셋 중 어느 단계가 끊기는지 확정. **이 항목은 수리가 아니라 진단이 본질 — 진단 결과를 사용자 보고 후 수리 방향 확정**(tintWhite 제거 여부 포함).
**Phase 1 (수리)**: 진단 확정에 따라 — 로드 경로 수리 / 도달 경로 수리 / 렌더 수리.
**검증**: 프로브 재실행(에셋 렌더 확인) + Play 캡처(사용자 비교 기준).

---

## 실행 순서(승인 후)

1. **263~265차 통합 저장** — 전수 baseline 대조(TestResults263lru.xml 19건 1:1) 완료 후 커밋(진행 중 — 이 계획과 무관하게 먼저 종결).
2. 항목 6(진단 프로브 — 사용자 체감 보고에 직결) → 항목 4(진단 간단) → 항목 1(상수 트림) → 항목 3 → 항목 2 → 항목 5. 단, 항목 간 파일 충돌 없음(전부 다른 파일군) — 2병렬 위임 가능 구간은 진단 Phase뿐.
3. 라운드마다: 진단 보고 → 수리 → EditMode+프로브 → Play 캡처 보고 → 커밋 게이트.
