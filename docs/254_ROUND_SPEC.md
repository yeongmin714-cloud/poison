# 254차 라운드 스펙 — UTK 창 배타성(다른 창 개방 시 기존 창 자동 닫힘)

> 사용자 요구: 고의적으로 함께 뜨도록 설정된 창이 아니면, 다른 UI 창을 열 때 기존에 열려 있던 창은 닫히게 한다(겹침 난잡 해소).
> 정책: docs/AGENT_DELEGATION_POLICY.md — 구현/QA 분리 위임. 컴파일/EditMode는 별도 QA 위임(구현 중 Unity 배치 실행 금지). 커밋은 별도 승인.

## 설계 (최소 변경 — 기존 레지스트리 활용)

기존 구조(실측): `Assets/Scripts/UI/Toolkit/UTKWindowManager.cs`(148행) — static `_openStack`(List<UTKWindowBase>), `Register`(UTKWindowBase.Show에서 호출)/`Unregister`(Hide/Close에서), ESC=최상단 Close, `UITransitionState.AnyWindowOpen` 갱신. `UTKWindowBase.cs`(388행) = 공통 베이스(Show/Hide/Close).

### 규칙
1. `UTKWindowBase`에 가상 속성 신설:
   ```csharp
   /// [254차] null = 단독 배타(기본) / "그룹명" = 동일 그룹 창과만 공존 / "persistent" = 항시 표시(HUD류) — 배타 대상/트리거 제외
   protected virtual string CoGroup => null;
   ```
2. `UTKWindowManager.Register(window)` 진입부(스택 추가 전)에 배타 적용:
   - 자기 자신이 "persistent"면 아무것도 닫지 않음(기존 동작 유지).
   - 나머지: 스택 순회(복사본 대상 — Close()가 Unregister로 스택 변형)하여 닫을 대상 판정:
     - 대상이 "persistent" → 유지.
     - 자기 CoGroup이 null → 대상 전부 닫음(persistent 제외).
     - 자기 CoGroup이 "xxx" → CoGroup != "xxx"인 대상만 닫음(같은 그룹 공존).
   - 닫기는 `w.Close()` 사용(기존 Unregister/AnyWindowOpen 갱신 경로 재사용). 자기 자신은 제외.
   - 닫힌 창 로그 1행: `[254차][WinExcl] 개방 '<새창>'(group=<g>) → 닫힘: <닫힌창들>` (Debug.Log).
3. 의도적 동시 표시 그룹 지정(실측 근거 있는 것만 — 교차 개방 호출부):
   - `ItemDescriptionWindowUTK` ↔ `InventoryWindowUTK`: 동일 그룹 "inventory" (InventoryWindowUTK.cs 1553/1598/1663행이 상세창 Clear를 직접 관리하는 상시 짝 관계).
   - `RestaurantInitialPriceModalUTK` ↔ `RestaurantWindowUTK`: 동일 그룹 "restaurant" (레스토랑 창 위 모달).
   - 추가 교차 개발 발견 시(아래 감사 항목) 동일 원칙: **호출부 근거가 있는 짝만 그룹 지정**, 추측 금지 — 근거 없으면 기본 배타(사용자 요구의 기본값).
4. persistent(면책) 후보 감사 — Show 후 항시 존재가 정상인 HUD류: HUDUTK, MinimapUTK, EInteractionPromptUTK, PlayerFlagUTK, GameStatsUTK, PotionStatusUTK, AttackFormationUTK, GasSprayUTK, FishingUTK, LockpickingUTK, AfterlifeCardUIUTK, HarvestResultUTK. 각 파일에서 Show() 호출 시점/생명주기 판독 후 **진짜 항시/액션 오버레이만** "persistent" 지정, 일회성 팝업(예: HarvestResult)은 기본 배타 유지. 판정 근거를 보고에 남길 것(파일:행).

### 절대 유지(범위 금지)
- 252/253차 진단 프로브·로그([BowAim]/[253차][F키]/CameraPhaseProbe252/[252차][CraftStorageRect]) 무변경.
- ESC 닫기/UITransitionState/UTKWindowManager의 기존 public API 시그니처 불변(신규 멤버만 추가).
- PlayerMovement.cs / ArrowManager.cs / CraftBenchBaseUTK.cs / SoldierInteractUTK.cs / Tests/EditMode/ArrowAimTrackedCameraTests.cs 편집 금지(253차 미커밋 산출물 보호).

## 작업 지시
1. UTKWindowBase.cs: CoGroup 가상 속성 신설 + 주석(마커 [254차]).
2. UTKWindowManager.cs: Register에 배타 적용 블록(위 규칙) + 닫힘 로그.
3. 그룹 지정: ItemDescriptionWindowUTK/InventoryWindowUTK("inventory"), RestaurantInitialPriceModalUTK/RestaurantWindowUTK("restaurant") — 각 파일에 `protected override string CoGroup => "inventory";` 1줄씩(마커 [254차]).
4. persistent 후보 감사 후 지정(근거 병기).
5. 신규 계약테스트: Assets/Scripts/Tests/EditMode/UTKWindowExclusivity254Tests.cs — ①기본 배타: fake 창 A 개방 후 B 개방 → A 닫힘(OpenCount/TopWindow로 검증 — fake UTKWindowBase 파생 최소 스텁, Show 오버라이드 없이 Close/Unregister 경로) ②동일 그룹 공존: A("inventory")+B("inventory") 공존 ③타 그룹 교체: A("inventory") 후 C(기본 null) 개방 → A 닫힘 ④persistent 면책: persistent 창 개방 상태에서 타 창 개방 → 유지 ⑤소스핀: Register 배타 블록 마커 존재. 기존 테스트와 충돌 없게 static 상태 finally 복원.

## 증거 요건
수정 파일 전수 경로 / diff / 신규 테스트 명세 / persistent 판정 근거(파일:행) / 범위 준수 선언 / 컴파일 미실행 명시.
