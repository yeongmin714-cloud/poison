# 270차 전체 수정 계획 — 크래프트 정합·탭 확장·결과 이동·설명창·허기·음식 메뉴·실내 밝아짐·상호작용 UI·검 그립

> 작성: 감독자(270차). 사용자 지시 10건 + clarify 확정 1건(결과 이동 = 크래프트 창 재료 보관함 탭).
> **본 문서는 계획서다 — 승인 전 구현 착수 금지.** 승인 후 Phase별 단발 위임 체인(88차 패턴)으로 소화.
> 공통 규약: 구현/QA 서브 분리(AGENT_DELEGATION_POLICY) · 확정 전 수리 금지 · 컴파일 CS=0 · baseline 19건 1:1 · Play/커밋 게이트 유지.

---

## Phase 0 — Figma 원장 판독 (선결제 · 전 Phase의 진실치 공급)

**목적**: 사용자가 피그마를 수정했다고 명시한 요소의 원장을 먼저 판독해 진실치를 확정한다.

**판독 대상**:
1. 크래프트 3종 원장(요리/물약/장비) — 259차 crafting-panel 원장 대비 변경분 전수
2. **재료 보관함 그리드 확장** — "재료.음식 / 재료.장비 / 재료.물약" 3탭 구조(좌표·라벨·활성색·탭 바 형태)
3. **음식 선택 메뉴** — 기존 264차 `358:94`(PoisonFood_Interaction_264) 존속 여부 + 변경분
4. **독약 선택 UI** — 사용자 언급 프레임 탐색(보유 독약 목록·선택 행 위계) — 신규 프레임이면 좌표/토큰 전수
5. **아이템 설명창** — 조합 결과 표출용 프레임(신규 여부 판정 — 기존 크래프트 창 "선택한 결과 상세" 섹션 재사용 vs 신설)

**산출**: `docs/270_CRAFT_FIGMA_SPEC.md` — 프레임 ID·좌표·색·폰트·문장 진실치 표.
**방법**: Figma MCP(재실행 절차 — refs/figma-mcp-bridge.md). 읽기 판독만 — 노드 직접 제작 금지(계약 유지).

---

## Phase A — 크래프트 3종 Figma 100% 정합 + 재료 보관함 3탭 확장

**현황(리컨)**: 활성 창 3종 = `CookingWindowUTK`(요리) + `AlchemyCraftingPanelUTK`(물약, 259차) + `WeaponCraftingPanelUTK`(장비, 259차). 공용 베이스 `CraftBenchBaseUTK` — 재료 보관함 = "플레이어 인벤토리" 뷰(`StorageSource` L101), 그리드 진실치 StorageGridBounds(1296,223.8,456,537.6)·5열 30칸(L38~63). 사용자 체감: 3종 중 피그마와 100% 불일치 존재.

**작업**:
1. 3종 창 vs Phase 0 원장 1:1 정합 — 좌표/색/폰트/문장/섹션 위계 전수 대조 후 편차 수리(정합 판정이 전부 OK면 수리 0건 + 편차 후보 보고 — 185차 선례).
2. **재료 보관함 3탭 신설**(CraftBenchBaseUTK 공용 — 3종 동시 적용): 탭 바(원장 토큰) + 탭별 필터. 카테고리 매핑은 원장 라벨+ItemCategory 대조로 확정(재료.음식=고기/농작물계, 재료.장비=제작 재료계, 재료.물약=약초계 — Phase 0에서 확정 후 박제).
3. 탭 전환 시 그리드 재렌더(기존 RefreshStorage 재사용 — 필터 파라미터화).

**범위 파일**: CraftBenchBaseUTK.cs · CookingWindowUTK.cs · AlchemyCraftingPanelUTK.cs · WeaponCraftingPanelUTK.cs
**검증**: 신규 핀(탭 3종 라벨·필터 매핑·Storage 진실치 불변) + 각 창 개방 렌더 정상. FigmaV3 정합 판정 통과.

---

## Phase B — 크래프트 결과 → 보관함 탭 이동 배선

**현황(리컨)**: `ExecuteCraft`(CraftBenchBaseUTK L939) → 파생 `TryCraft`(CookingBenchUTK L93 · AlchemyBenchUTK L208(+TryCraftDrug L708) · WeaponForgeUTK L127 · AlchemyCraftingPanelUTK TryCraftDrug L1168). 결과 아이템은 인벤 AddItem 경로 — 보관함은 인벤 뷰라 자연 표시되나 **탭 필터가 없어 전부 혼합 노출**.

**작업**:
1. 결과 아이템 카테고리 판정 → 매칭 탭(장비/음식/물약) **자동 선택** — 조합 직후 보관함이 해당 탭으로 전환되어 결과가 즉시 보이게(사용자 확정: "결과도 함께 이동").
2. 결과가 3탭 어디에도 속하지 않는 경우(도구/퀘스트 등) = 전체(기본) 탭 폴백 — Phase 0 원장에 폴백 탭 명시 여부 확인.
3. 파생 TryCraft의 AddItem 경로는 무수정 — 라우팅은 탭 선택 상태 변경만(최소 변경 원칙).

**범위 파일**: CraftBenchBaseUTK.cs(+필요 시 파생 3종 소량)
**검증**: 핀 — 카테고리→탭 매핑 순수 함수 3분기(장비/음식/물약/폴백) + 성공 후 활성 탭 전환 배선.

---

## Phase C — 아이템 설명창 (조합 표출 + 서술형 설명 + 효과 색 강조)

**요구(사용자)**: 조합 성공 시 설명창에 결과 아이템 표출. 설명은 **회복량/지속시간/부가효과 식 분리가 아니라 전체 서술 문장 1건** + 효과 구절만 다른 색으로 강조. 예: 음식 — "포만감을 채우고, 선물시 친밀도를 올릴 수 있다".

**작업**:
1. 표출 위치 — Phase 0 원장 판정: 기존 "선택한 결과 상세" 섹션(CraftBenchBaseUTK `DetailHeading` L98) 재사용 우선(기존 UI 재사용+문장 교체 선호 계약), 신규 프레임이면 원장 정합.
2. **서술형 설명 데이터**: `ItemData.description`(기존 필드)을 문장 원장으로 사용. 효과 강조 = 규칙 기반 키워드 하이라이트(사전: 포만감/친밀도/회복/중독/화상/공격력/방어력/이동속도 등 — StatusEffectVocabulary 효과 어휘와 정합) — UTK Label rich text(`enableRichText`) 지원 확인 후 `<color>` 태그 적용, 미지원 시 2-Label 분할(일반+강조 이어붙이기) 폴백.
3. 강조색 = Phase 0 원장 진실치(미정이면 FXPalette/UTKTheme 계열 단일 소스).
4. 조합 성공 → 설명창 표출 배선(ExecuteCraft 성공 분기 L945~949).

**범위 파일**: CraftBenchBaseUTK.cs(+필요 시 신규 헬퍼 1파일 — 설명 문장 하이라이트 순수 함수)
**검증**: 핀 — 하이라이트 순수 함수(입력 문장→분절) 3케이스(음식/물약/장비) + rich text 배선 + 조합 성공 표출.

---

## Phase D — 음식 우클릭 메뉴 + 독약 선택 UI

**현황(리컨)**: 264차(b)에서 음식 우클릭 → 원형창(`PoisonFoodWindowUTK`, 358:94 토큰) + `PoisonFoodSystem.ApplyPoisonToSlot(int, out error)` 구현 완료. 부족분 2가지: ①"먹기" 동작 배선 확인(264차는 독뿌리기 중심 — 먹기 버튼이 ConsumableSystem.ConsumeFood로 연결됐는지 실측) ②독뿌리기가 독약을 **자동 선택**하는지 → **선택형**(보유 독약 중 원하는 독약)으로 확장.

**작업**:
1. 원형창 "먹기" 슬롯 → ConsumeFood 배선(부재 시 추가 — 기존 우클릭 먹기 경로와 동일 함수 경유).
2. "독뿌리기" → **독약 선택 UI**(Phase 0 원장) 개방 — 보유 독약 목록(독약 판정 = PoisonFoodSystem.IsPoisonPotion 재사용) + 선택 → ApplyPoisonToSlot에 **독약 슬롯 지정형** 오버로드 확장(필요 시). 독약 없음 상태 = 기존 "독약 없음" 변형 유지.
3. 음식 판정 엄격 유지 — 음식(Food)만 우클릭 메뉴(다른 카테고리 무관).

**범위 파일**: PoisonFoodWindowUTK.cs · PoisonFoodSystem.cs · InventoryWindowUTK.cs(우클릭 분기 L1426 인근 — 무수정 예상)
**검증**: 핀 — 먹기 배선 + 독약 선택→적용 체인 + 독약 부재 가드. 기존 PoisonFoodApply264Tests 무손상.

---

## Phase E — 허기 상태이상 — 기존 구현 검증·보강 (✅ 270차 선실시 완료 — 사용자 확정 스펙 반영)

> **확정 스펙(사용자)**: 식사를 하지 않고 **게임 내 6시간** 경과 시 허기 발동. → 270차에서 즉시 구현·검증 완료(아래).

**리컨 확정**: 허기는 **이미 구현돼 있음** — `StatusEffectId.Hunger`(표기 "허기" StatusEffectBarUTK L155 · 색 #E67E22 · 갱신형 600s · 해제=식사 L178 · 회복 차단 L146/L154) + `TickHunger`(PlayerStatusEffectSystem L379~392 — 게임시간 적산, 미식 지속 시 AddEffect) + `MarkMealTime`(식사 시 리셋 L395) + 스테이터스 창 게이지(StatusWindowUTK) + 글리프.

**작업(검증 우선 — 확정 전 수리 금지)**:
1. 배선 실측: ConsumableSystem.ConsumeFood → MarkMealTime 호출 존재(63-B #7⑥ 훅 — 실측) + TimeManager Tick 경유 L313 확인.
2. 발동 조건 상수 실측: `HungerGameSeconds`(미식 한계 게임시간) — 플레이 체감상 발동이 안 보였다면 값 과대 의심 → 사용자 합의 후 조정(상수 트림 루프).
3. Play 검증: 게임시간 경과 시 허기 바/글리프 표출 + 음식 섭취 시 즉시 해제.
4. 수리가 필요하면 "미배선 수리/상수 조정"만 — 체계 재설계 금지.

**범위 파일**: 진단 결과에 따라 ConsumableSystem.cs 또는 PlayerStatusEffectSystem.cs(상수 1건)
**검증**: 기존 StatusEffectSystemTests 무손상 + (수리 시) 배선 핀.

---

## Phase F — 실내 급밝아짐 재진단·수리 (266차 가드로도 미해결)

**현황(리컨)**: 266차(b) ⑤ 수리 — `CombatFXGate` L142 `if (!ConstructionManager.IsIndoorScene())` 히트 임팩트 실광 가드 존재. 그런데도 사용자 체감 지속 → **다른 광원 원천** 또는 **판정 오탈** 의심.

**진단(1단계 — 수리 금지)**:
1. `IsIndoorScene()` 구현 판독 — 씬 이름 기반이라면 유저 실제 실내 씬명과 불일치 가능성(오탈 = 가드 무효).
2. 실내에서 발화 가능한 광원/포스트 원천 전수 조사: `FxImpactLight.Spike` 호출부(PlayerCombat 패링 PERFECT L1453 포함 — 가드 부재 확인) · `ScreenBloomFX.Spike` · ScreenVignetteFX · 횃불/벽난로 · DayNightCycle/Weather 조명 누출 · AmbianceBrightener(266차 계획 언급 유력 후보 — 미확정).
3. 실내 프로브(피격·패링·스킬 이벤트 강제 발화 + 프레임 캡처)로 재현 — 어떤 이벤트에 밝아지는지 사용자 체감과 대조(피격 시? 패링 시? 시간 경과?).

**수리(2단계 — 진단 확정 후)**: 원천별 실내 가드(IsIndoorScene 공용 헬퍼 단일화) 또는 판정 수리. 상수 트림이 아닌 **가드 누락 보완**이 본체.

**범위 파일**: 진단 확정 후 확정(예상: CombatFXGate.cs · FxImpactLight 호출부 · IsIndoorScene 소유 파일)
**검증**: 실내 프로브 재현 캡처 Before/After + 광원 원천 가드 핀.

---

## Phase G — 병사 상호작용 UI 흔들림 수리

**현황(리컨)**: `SoldierInteractUTK` — 개방 시 병사 월드좌표 앵커(`_anchorWorldPos` L244)를 200ms 자체 폴링마다 **재투영** → 병사 애니(호흡/Idle 보정)·이동·카메라 움직임에 창이 계속 따라 움직임 = 사용자 체감 "자꾸 움직이는".

**수리(최소 변경)**: 개방 순간 화면 좌표 **1회 확정 후 고정**(재투영 중지) — 병사가 멀어져도 창은 제자리(닫기는 유저 동작). 카메라 이동 시 창이 화면 밖으로 가는 문제는 고정 방식의 자연스러운 귀결(원장 315:138 계약 유지). 투영 불가 케이스(`_anchorSuppressed` L245) 기존 위계 유지.

**범위 파일**: SoldierInteractUTK.cs(투영 갱신 블록 1곳)
**검증**: 핀 — 재투영 루프 부재(개방 후 좌표 불변) + 기존 200ms 자동닫기/투영불가 위계 무손상. Play 체감 게이트.

---

## Phase H — 검 손잡이 그립 보정 (손잡이 전체가 손에 오도록)

**현황(리컨)**: `WeaponEquipManager._gripTable` — GripPose(localPosition/localRotation/GripEnd/GripClampMax/GripCenter). 검 = bounds 최하단부(그립부)가 테이블 localPosition 앵커에 착지하는 방식(L17~19) — 현재 손잡이 **윗부분**이 손에 걸친 상태 = 그립 앵커가 손잡이 중앙 대비 위쪽에 치우침.

**수리(사용자 승인 상수 트림 루프)**:
1. 검 GripPose의 그립축 오프셋 조정 — 손잡이 중앙~하단이 손 원점에 오도록 그립축 방향 이동량 상수화/조정.
2. 루프: 배치 프로브(검 장착 근접 캡처) + vision 판독 → 1회차 트림 → 재판정(Probe260 루프 패턴 동일).
3. 유의: GripClampMax(검 0.5m 클램프 L42) · 휴머노이드 애니 손 포즈와의 간섭(그립은 부착물 오프셋만 — 포즈 무수정) · 창/창2단 등 다른 검 계열 소비처 회귀 검사.

**범위 파일**: WeaponEquipManager.cs(그립 테이블 검 항목)
**검증**: 핀 진화(그립 오프셋 상수) + 캡처 vision PASS + 기존 검 관련 테스트(unionAABB 정규화 등) 무손상.

---

## 실행 순서 · 병렬 구조

- **직렬 체인**: Phase 0 → A → B → C → D (Figma 진실치 공급 + 같은 파일군 충돌 회피 — 88차 순차 단발 패턴)
- **독립 병렬 가능**: E(허기 검증) · F(실내 진단) · G(상호작용 고정) · H(그립 루프) — A~D와 파일 충돌 없음(단, Unity 배치는 flock 직렬화)
- 예상 라운드 분할: 270차(Phase 0~A) → 271차(B~D) → 272차(E~H) — 진행 중 사용자 지시로 조정

## 공통 검증 · 게이트

1. Phase별: 컴파일 CS=0 + 집중 EditMode(신규 핀 GREEN + 관련 기존 무손상) — QA 서브 분리 실행.
2. 전수 baseline 대조(19건 1:1) — 커밋 게이트에서만.
3. Play 체감 — 사용자 게이트: 크래프트 3종 정합·탭·결과 이동·설명창 강조·허기·음식 메뉴·실내 밝기·상호작용 고정·검 그립.
4. Figma 원장 정합 판정 — "정합 OK면 수리 0건 + 편차 후보 보고" 원칙(185차).

## 리스크 / 미확정 (Phase 0에서 해소)

- 크래프트 3종 중 어느 창이 불일치인지 — 원장 대조 전까지 미확정(사용자 "100프로 정합이 아니" — 3종 전수 대조로 커버).
- 독약 선택 UI 프레임 존재 형태(신규/변형) — 판독 필요.
- 설명창 재사용 vs 신설 — 판독 필요(기존 재사용 우선 계약).
- 재료 탭 카테고리 매핑 — 원장 라벨 + ItemCategory 대조로 확정.
- 실내 밝아짐 원천 — 진단 전 수리 금지(266차 수리가 맞았다면 다른 원천).
- Phase C rich text 지원 여부 — UTK Label 실측 후 폴백 경로 확정.
