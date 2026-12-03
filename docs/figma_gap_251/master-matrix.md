# 게임 UI 창 전수 × Figma 프레임 교차 상태 매트릭스 (2026-12-03, 144차 감사 이후 변동분 포함)

- 방법: grep 기반 정적 조사(읽기전용, 코드 수정 0건). 근거 없는 판정은 `미확인` 표기.
- 스캔 범위: `Assets/Scripts/UI/Toolkit/*.cs` 104파일 = 창/패널 대상 81종 + 인프라성 13종 + 유틸 10종(부록), 인프라 10종 제외
- 배선 판정: 외부 프로덕션 호출부(자기파일·Tests 제외) 또는 자가부트(RuntimeInitializeOnLoadMethod)+자체 키 토글을 활성으로 인정.

## 0) 144차 이후 변동 요약(주시 목록 15종 재판정)

| 창/주시항목 | FigmaID(헤더 대표) | 현재 배선 | 변동 판정 | 근거 |
|---|---|---|---|---|
| **SleepPanelUTK** | 227:262 | 활성(외부 호출부 1파일 1건) | 144차 배선완료 → 유지 확인 대상 | UI/Toolkit/UTKWireUp.cs:41 |
| **MonsterInfoUTK** | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | 101:5 실대응=Nameplate 검증(아래 §2 참조) | MonsterInfoUTK.cs(자가부트) |
| **NameplateOverlayUTK** | 101:5 | 활성(외부 호출부 2파일 2건) | 101:5 실대응 후보(게이지 진실치 참조) | UI/IndoorSceneTransition.cs:581 · UI/Toolkit/UIToolkitBootstrap.cs:83 |
| **ConstructionWindowUTK** | 239:683 | 활성(외부 호출부 1파일 3건) | 144차 이후 정합 지속 여부 | UI/Toolkit/AttackFormationUTK.cs:372 · UI/Toolkit/AttackFormationUTK.cs:387 · ConstructionWindowUTK.cs:2476(자체 uKey 토글) · ConstructionWindowUTK.cs(자가부트) |
| **RestaurantWindowUTK** | 237:792 | 자가부트만(외부 호출부 0·토글 미확인) | 144차 이후 정합 지속 여부 | RestaurantWindowUTK.cs(자가부트) |
| **WeeklyTaxWindowUTK** | 243:3, 244:281, 81:134, 1:1 | 미배선(참조 0) | 144차 배선보류 → 현재 재판정 | — |
| **RecommendedTaxWindowUTK** | 244:281 | 활성(외부 호출부 2파일 3건) | 144차 이후 정합 여부 | UI/Toolkit/InteractionPanelUTK.cs:1537 · UI/Toolkit/InteractionPanelUTK.cs:1539 |
| **DynamicEventUTK** | 246:141 | 자가부트만(외부 호출부 0·토글 미확인) | 144차 이후 정합 여부 | DynamicEventUTK.cs(자가부트) |
| **ArenaWindowUTK** | 255:647, 255:659, 255:846, 255:682 | 활성(외부 호출부 2파일 2건) | 144차 이후 정합 여부 | UI/Toolkit/ArenaResultWindowUTK.cs:147 · UI/Toolkit/InteractionPanelUTK.cs:1463 · ArenaWindowUTK.cs(자가부트) |
| **ArenaResultWindowUTK** | 280:163, 280:381 | 자가부트만(외부 호출부 0·토글 미확인) | 144차 이후 정합 여부 | ArenaResultWindowUTK.cs(자가부트) |
| **TrainingHallWindowUTK** | 269:322, 271:366, 271:12, 271:284 | 활성(외부 호출부 1파일 1건) | 144차 이후 정합 여부 | UI/Toolkit/ConstructionWindowUTK.cs:257 |
| **AttackFormationUTK** | 204:1963 | 활성(외부 호출부 2파일 2건) | 144차 이후 정합 여부 | UI/CastleAttackFormationStation.cs:57 · UI/Toolkit/ConstructionWindowUTK.cs:255 · AttackFormationUTK.cs(자가부트) |
| MercenaryPaymentNoticeUTK | — | 미확인(파일 부재) | — | — |
| **HorseTamingUTK** | 302:2 | 자가부트만(외부 호출부 0·토글 미확인) | 144차 이후 정합 여부 | HorseTamingUTK.cs(자가부트) |
| **QuestJournalUTK** | 93:230 | 자가부트만(외부 호출부 0·토글 미확인) | 93:230 quest-window 공유/파생 여부 | QuestJournalUTK.cs(자가부트) |

---

## §1) 활성 배선 + Figma 프레임 부재(역반영 대상) — 10종

| 창명 | 기능(파일 헤더 요약) | 배선상태 | 우선도 후보(의견) | 근거(파일:라인) |
|---|---|---|---|---|
| **BowAimReticleUTK** | using UnityEngine; using UnityEngine.UIElements; using ProjectName.Systems; | 활성(외부 호출부 1파일 1건) **[144차 A그룹 — 변동없음]** | 중(전투 조준) | UI/Toolkit/UIToolkitBootstrap.cs:90 |
| **CraftingWindowUTK** | U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않 | 활성(외부 호출부 1파일 1건) **[144차 A그룹 — 변동없음]** | 상(핵심 제작) | UI/Toolkit/ConstructionWindowUTK.cs:254 |
| **EncyclopediaWindowUTK** | U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않 | 활성(자가부트+자체키 토글, 외부 호출부 0) **[144차 A그룹 — 변동없음]** | 후순(도감) | EncyclopediaWindowUTK.cs:384(자체 jKey 토글) · EncyclopediaWindowUTK.cs(자가부트) |
| **EscMenuUTK** | using UnityEngine; using UnityEngine.UIElements; using ProjectName.Core; using ProjectName.Systems; | 활성(외부 호출부 1파일 1건) **[144차 A그룹 — 변동없음]** | 상(필수 메뉴) | UI/Toolkit/UTKWindowManager.cs:142 |
| **GuardInfoUTK** | using UnityEngine; using UnityEngine.UIElements; using ProjectName.Systems; // GuardPlaceholder, GuardEquipmen | 활성(외부 호출부 1파일 1건) | 중(수비 정보) | UI/Toolkit/HotbarUIUTK.cs:177 · GuardInfoUTK.cs(자가부트) |
| **InvadedLordDialogueUTK** | using ProjectName.Core; using ProjectName.Systems; using ProjectName.Core.Data; using UnityEngine; | 활성(외부 호출부 1파일 1건) **[144차 A그룹 — 변동없음]** | 중(침공 이벤트) | UI/Toolkit/InteractionPanelUTK.cs:1453 |
| **QuestChoiceUTK** | U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않 | 활성(외부 호출부 1파일 1건) **[144차 A그룹 — 변동없음]** | 상(퀘스트 분기) | UI/Toolkit/QuestWindowUTK.cs:972 |
| **SoldierInteractUTK** | using UnityEngine; using UnityEngine.UIElements; using ProjectName.Core; // PlayerInventory using ProjectName. | 활성(외부 호출부 1파일 1건) **[144차 A그룹 — 변동없음]** | 중(병사 인터랙션) | UI/Toolkit/InteractionPanelUTK.cs:1510 · SoldierInteractUTK.cs(자가부트) |
| **StatusEffectBarUTK** | using System.Collections.Generic; using UnityEngine; using UnityEngine.UIElements; using ProjectName.Systems;  | 활성(외부 호출부 1파일 1건) | 상(HUD 상시) | UI/Toolkit/UTKWireUp.cs:121 · StatusEffectBarUTK.cs(자가부트) |
| **TerritoryInfoPopupUTK** | using UnityEngine; using UnityEngine.UIElements; using ProjectName.Core.Data; using ProjectName.Systems; | 활성(외부 호출부 1파일 1건) **[144차 A그룹 — 변동없음]** | 중(영지 정보) | UI/Toolkit/TerritoryDeploymentUTK.cs:296 |

## §2) Figma 프레임 ↔ 게임 배치 상태 — 55프레임

| FigmaID | 프레임명 | 게임 창(UTK) | 배선상태 | 상태 | 근거 |
|---|---|---|---|---|---|
| 280:381 | 투기장 패배결과 | ArenaResultWindowUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | ArenaResultWindowUTK.cs 헤더/주석 |
| 280:163 | 투기장 승리결과 | ArenaResultWindowUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | ArenaResultWindowUTK.cs 헤더/주석 |
| 269:322 | 훈련소 병사 훈련관리 | TrainingHallWindowUTK | 활성(외부 호출부 1파일 1건) | 정합 | TrainingHallWindowUTK.cs 헤더/주석 |
| 261:3 | 대화·베팅 상호작용 | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 255:647 | 투기장 베팅 | ArenaWindowUTK | 활성(외부 호출부 2파일 2건) | 정합 | ArenaWindowUTK.cs 헤더/주석 |
| 246:141 | 이벤트발생 영상패널 | DynamicEventUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | DynamicEventUTK.cs 헤더/주석 |
| 244:281 | 단일영지 세금관리 | RecommendedTaxWindowUTK, WeeklyTaxWindowUTK | 활성(외부 호출부 2파일 3건) | 정합 | RecommendedTaxWindowUTK.cs 헤더/주석 |
| 243:3 | 영지별 주간세금 | WeeklyTaxWindowUTK | 미배선(참조 0) | 미배선 | WeeklyTaxWindowUTK.cs 헤더/주석 |
| 239:683 | 전초기지 건설관리 | ConstructionWindowUTK | 활성(외부 호출부 1파일 3건) | 정합 | ConstructionWindowUTK.cs 헤더/주석 |
| 237:792 | 음식점 판매관리 | RestaurantWindowUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | RestaurantWindowUTK.cs 헤더/주석 |
| 227:262 | 수면 시스템 | SleepPanelUTK, UTKWireUp | 활성(외부 호출부 1파일 1건) | 정합 | SleepPanelUTK.cs 헤더/주석 |
| 210:169 | 고용비 알림 | MercenaryPaymentNoticeUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | MercenaryPaymentNoticeUTK.cs 헤더/주석 |
| 204:1963 | 공격조 전투배치 | AttackFormationUTK | 활성(외부 호출부 2파일 2건) | 정합 | AttackFormationUTK.cs 헤더/주석 |
| 15:4 | fluent-game-inventory | InventoryClusterFigmaLayout, InventoryClusterPanelRegions 외 | 활성(외부 호출부 3파일 9건) | 정합 | InventoryClusterFigmaLayout.cs 헤더/주석 |
| 23:6 | HUD_Canvas | HUDUTK, UTKCircularGauge | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | HUDUTK.cs 헤더/주석 |
| 40:44 | empty-circular-minimap | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 63:5 | crafting-panel(장비) | CraftBenchBaseUTK | 미배선(주석/문자열 참조만 7건) | 미배선 | CraftBenchBaseUTK.cs 헤더/주석 |
| 64:2 | crafting-panel(요리) | CookingWindowUTK | 활성(외부 호출부 2파일 2건) | 정합 | CookingWindowUTK.cs 헤더/주석 |
| 64:337 | crafting-panel | CraftBenchBaseUTK, UTKControls | 미배선(주석/문자열 참조만 7건) | 미배선 | CraftBenchBaseUTK.cs 헤더/주석 |
| 69:4 | soldier-management | SoldierManagementUTK, UTKTheme | 활성(외부 호출부 1파일 1건) | 정합 | SoldierManagementUTK.cs 헤더/주석 |
| 70:4 | loot-panel | LootWindowUTK | 활성(외부 호출부 1파일 2건) | 정합 | LootWindowUTK.cs 헤더/주석 |
| 72:4 | fishing-result | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 72:80 | gathering-result | HarvestResultUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | HarvestResultUTK.cs 헤더/주석 |
| 72:143 | mining-result | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 74:4 | game-shop | ShopWindowUTK | 활성(외부 호출부 3파일 3건) | 정합 | ShopWindowUTK.cs 헤더/주석 |
| 76:7 | game-shop 보조 | ShopWindowUTK, WarehouseWindowUTK | 활성(외부 호출부 3파일 3건) | 정합 | ShopWindowUTK.cs 헤더/주석 |
| 81:4 | interaction-panel | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 81:51 | interaction-panel | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 81:91 | interaction-panel | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 81:134 | interaction-panel | WeeklyTaxWindowUTK | 미배선(참조 0) | 미배선 | WeeklyTaxWindowUTK.cs 헤더/주석 |
| 82:2 | interaction-panel | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 82:45 | interaction-panel | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 93:185 | interaction-panel | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 83:4 | character-status | GuardStatusWindowUTK, StatusWindowUTK | 활성(외부 호출부 1파일 1건) | 정합 | GuardStatusWindowUTK.cs 헤더/주석 |
| 84:4 | equipment-inventory | GuardStatusWindowUTK, StatusWindowUTK 외 | 활성(외부 호출부 1파일 1건) | 정합 | GuardStatusWindowUTK.cs 헤더/주석 |
| 93:230 | quest-window | QuestJournalUTK, QuestWindowUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | QuestJournalUTK.cs 헤더/주석 |
| 94:6 | daily-combat-log | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 95:167 | medieval-world-map | MinimapRouteOverlay, WorldMapWindowUTK | 활성(외부 호출부 2파일 3건) | 정합 | MinimapRouteOverlay.cs 헤더/주석 |
| 95:188 | 탐색리스트(95:167그룹) | WorldMapSidePanelWindow | 활성(외부 호출부 1파일 2건) | 정합 | WorldMapSidePanelWindow.cs 헤더/주석 |
| 95:255 | 지역정보(95:167그룹) | WorldMapSidePanelWindow | 활성(외부 호출부 1파일 2건) | 정합 | WorldMapSidePanelWindow.cs 헤더/주석 |
| 101:5 | monster-health-bar | FarmPlateOverlayUTK, NameplateOverlayUTK | 활성(외부 호출부 1파일 1건) | 정합 | FarmPlateOverlayUTK.cs 헤더/주석 |
| 110:14 | monster-health-bar 보조 | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 156:18 | selection-ring | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 172:2 | selection-ring 보조 | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 160:4 | fishing-panel | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 163:4 | fishing-상호작용 | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 163:23 | npc-dialogue | NPCDialoguePanelUTK | 활성(외부 호출부 2파일 6건) | 정합 | NPCDialoguePanelUTK.cs 헤더/주석 |
| 187:14 | npc-dialogue 보조 | NPCDialoguePanelUTK | 활성(외부 호출부 2파일 6건) | 정합 | NPCDialoguePanelUTK.cs 헤더/주석 |
| 163:45 | sleep | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 163:64 | lordroom | InteractionPanelUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | InteractionPanelUTK.cs 헤더/주석 |
| 163:83 | lockpick | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 173:4 | potion-status | PotionStatusUTK | 미배선(참조 0) | 미배선 | PotionStatusUTK.cs 헤더/주석 |
| 175:65 | fluent-gauge-bar | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |
| 302:2 | 말길들이기 타이밍 | HorseTamingUTK | 자가부트만(외부 호출부 0·토글 미확인) | 부분정합 | HorseTamingUTK.cs 헤더/주석 |
| 314:2 | MCP테스트 | — | — | 미배선(Figma 단독) | 매핑 선언 파일 없음(grep 0건) |

**리스트 외 ID(256개)** — 게임 코드가 언급하나 77프레임 목록에 없는 값(구프레임/서브프레임/텍스처ID 의심, Figma 실측 필요·미확인):

- 15:12 → InventoryWindowUTK
- 15:133 → InventoryClusterPanelRegions
- 15:141 → ItemDescriptionWindowUTK
- 15:142 → ItemDescriptionWindowUTK
- 15:15 → InventoryWindowUTK
- 15:153 → ItemDescriptionWindowUTK
- 15:19 → InventoryWindowUTK
- 15:197 → WarehouseWindowUTK
- 15:21 → InventoryWindowUTK
- 15:218 → WarehouseWindowUTK
- 15:22 → InventoryWindowUTK
- 15:33 → InventoryWindowUTK
- 15:5 → InventoryClusterPanelRegions, InventoryWindowUTK
- 15:6 → InventoryWindowUTK
- 15:9 → InventoryWindowUTK
- 160:11 → FishingUTK
- 160:24 → FishingUTK
- 160:29 → FishingUTK
- 160:30 → FishingUTK
- 160:34 → FishingUTK
- 160:36 → FishingUTK
- 160:39 → FishingUTK
- 160:42 → FishingUTK
- 160:43 → FishingUTK
- 160:44 → FishingUTK
- 160:8 → FishingUTK
- 163:24 → UTKTheme
- 16:9 → StatusWindowUTK
- 173:17 → PotionStatusUTK
- 173:20 → PotionStatusUTK
- 173:23 → PotionStatusUTK
- 173:24 → PotionStatusUTK
- 173:28 → PotionStatusUTK
- 173:33 → PotionStatusUTK
- 173:36 → PotionStatusUTK
- 173:39 → PotionStatusUTK
- 173:5 → PotionStatusUTK
- 1:1 → WeeklyTaxWindowUTK
- 210:172 → MercenaryPaymentNoticeUTK
- 21:6 → ItemDescriptionWindowUTK
- 221:20 → InventoryWindowUTK
- 221:8 → InventoryWindowUTK
- 225:4 → InventoryClusterPanelRegions, InventoryWindowUTK, UTKGoldBalance
- 225:8 → WarehouseWindowUTK
- 227:292 → SleepPanelUTK
- 227:342 → SleepPanelUTK
- 227:374 → SleepPanelUTK
- 22:3 → ItemDescriptionWindowUTK
- 22:5 → ItemDescriptionWindowUTK
- 239:1021 → ConstructionWindowUTK
- 239:696 → ConstructionWindowUTK
- 239:701 → ConstructionWindowUTK
- 239:845 → ConstructionWindowUTK
- 239:849 → ConstructionWindowUTK
- 239:859 → ConstructionWindowUTK
- 239:860 → ConstructionWindowUTK
- 239:861 → ConstructionWindowUTK
- 239:905 → ConstructionWindowUTK
- 239:982 → ConstructionWindowUTK
- 239:985 → ConstructionWindowUTK
- 23:142 → HotbarUIUTK
- 23:68 → HotbarUIUTK, QuickSlotUTK
- 23:69 → HotbarUIUTK
- 23:70 → HotbarUIUTK
- 23:80 → HotbarUIUTK
- 23:86 → HotbarUIUTK
- 23:87 → HotbarUIUTK
- 23:88 → HotbarUIUTK
- 23:98 → HotbarUIUTK
- 23:99 → HotbarUIUTK
- 243:26 → WeeklyTaxWindowUTK
- 243:27 → WeeklyTaxWindowUTK
- 246:187 → DynamicEventUTK
- 246:189 → DynamicEventUTK
- 255:654 → ArenaWindowUTK
- 255:658 → ArenaWindowUTK
- 255:659 → ArenaWindowUTK
- 255:660 → ArenaWindowUTK
- 255:664 → ArenaWindowUTK
- 255:669 → ArenaWindowUTK
- 255:671 → ArenaWindowUTK
- 255:673 → ArenaWindowUTK
- 255:676 → ArenaWindowUTK
- 255:680 → ArenaWindowUTK
- 255:682 → ArenaWindowUTK
- 255:684 → ArenaWindowUTK
- 255:685 → ArenaWindowUTK
- 255:686 → ArenaWindowUTK
- 255:688 → ArenaWindowUTK
- 255:689 → ArenaWindowUTK
- 255:691 → ArenaWindowUTK
- 255:697 → ArenaWindowUTK
- 255:701 → ArenaWindowUTK
- 255:704 → ArenaWindowUTK
- 255:724 → ArenaWindowUTK
- 255:732 → ArenaWindowUTK
- 255:760 → ArenaWindowUTK
- 255:765 → ArenaWindowUTK
- 255:781 → ArenaWindowUTK
- 255:788 → ArenaWindowUTK
- 255:789 → ArenaWindowUTK
- 255:790 → ArenaWindowUTK
- 255:802 → ArenaWindowUTK
- 255:803 → ArenaWindowUTK
- 255:814 → ArenaWindowUTK
- 255:817 → ArenaWindowUTK
- 255:818 → ArenaWindowUTK
- 255:821 → ArenaWindowUTK
- 255:824 → ArenaWindowUTK
- 255:825 → ArenaWindowUTK
- 255:832 → ArenaWindowUTK
- 255:842 → ArenaWindowUTK
- 255:843 → ArenaWindowUTK
- 255:844 → ArenaWindowUTK
- 255:846 → ArenaWindowUTK
- 255:850 → ArenaWindowUTK
- 255:851 → ArenaWindowUTK
- 255:852 → ArenaWindowUTK
- 255:855 → ArenaWindowUTK
- 255:857 → ArenaWindowUTK
- 255:871 → ArenaWindowUTK
- 255:895 → ArenaWindowUTK
- 255:904 → ArenaWindowUTK
- 255:913 → ArenaWindowUTK
- 259:12 → ArenaWindowUTK
- 259:3 → ArenaWindowUTK
- 259:4 → ArenaWindowUTK
- 259:7 → ArenaWindowUTK
- 259:9 → ArenaWindowUTK
- 269:324 → TrainingHallWindowUTK
- 269:329 → TrainingHallWindowUTK
- 269:338 → TrainingHallWindowUTK
- 269:339 → TrainingHallWindowUTK
- 269:352 → TrainingHallWindowUTK
- 269:434 → TrainingHallWindowUTK
- 269:437 → TrainingHallWindowUTK
- 269:438 → TrainingHallWindowUTK
- 269:441 → TrainingHallWindowUTK
- 269:443 → TrainingHallWindowUTK
- 269:445 → TrainingHallWindowUTK
- 269:448 → TrainingHallWindowUTK
- 269:450 → TrainingHallWindowUTK
- 269:561 → TrainingHallWindowUTK
- 269:562 → TrainingHallWindowUTK
- 271:12 → TrainingHallWindowUTK
- 271:135 → TrainingHallWindowUTK
- 271:272 → TrainingHallWindowUTK
- 271:274 → TrainingHallWindowUTK
- 271:276 → TrainingHallWindowUTK
- 271:279 → TrainingHallWindowUTK
- 271:284 → TrainingHallWindowUTK
- 271:286 → TrainingHallWindowUTK
- 271:290 → TrainingHallWindowUTK
- 271:291 → TrainingHallWindowUTK
- 271:292 → TrainingHallWindowUTK
- 271:293 → TrainingHallWindowUTK
- 271:295 → TrainingHallWindowUTK
- 271:296 → TrainingHallWindowUTK
- 271:298 → TrainingHallWindowUTK
- 271:299 → TrainingHallWindowUTK
- 271:301 → TrainingHallWindowUTK
- 271:302 → TrainingHallWindowUTK
- 271:344 → TrainingHallWindowUTK
- 271:346 → TrainingHallWindowUTK
- 271:347 → TrainingHallWindowUTK
- 271:350 → TrainingHallWindowUTK
- 271:355 → TrainingHallWindowUTK
- 271:356 → TrainingHallWindowUTK
- 271:358 → TrainingHallWindowUTK
- 271:360 → TrainingHallWindowUTK
- 271:361 → TrainingHallWindowUTK
- 271:362 → TrainingHallWindowUTK
- 271:364 → TrainingHallWindowUTK
- 271:365 → TrainingHallWindowUTK
- 271:366 → TrainingHallWindowUTK
- 271:390 → TrainingHallWindowUTK
- 271:399 → TrainingHallWindowUTK
- 288:7 → UTKControls
- 302:20 → HorseTamingUTK
- 302:27 → HorseTamingUTK
- 302:31 → HorseTamingUTK
- 302:34 → HorseTamingUTK
- 39:31 → HotbarUIUTK
- 39:33 → HotbarUIUTK
- 39:34 → HotbarUIUTK
- 39:37 → HotbarUIUTK
- 63:101 → ItemDescriptionWindowUTK
- 63:122 → WeaponForgeUTK
- 63:153 → WeaponForgeUTK
- 63:190 → WeaponForgeUTK
- 63:21 → WeaponForgeUTK
- 63:26 → WeaponForgeUTK
- 63:27 → WeaponForgeUTK
- 63:29 → WeaponForgeUTK
- 63:31 → WeaponForgeUTK
- 63:33 → WeaponForgeUTK
- 64:164 → CookingWindowUTK
- 64:199 → CookingWindowUTK
- 64:201 → CookingWindowUTK
- 64:25 → CookingWindowUTK
- 64:353 → AlchemyBenchUTK
- 64:36 → CookingWindowUTK, CraftBenchBaseUTK, InventoryWindowUTK
- 64:38 → CookingWindowUTK, CraftBenchBaseUTK
- 64:41 → CookingWindowUTK
- 64:58 → CookingWindowUTK
- 64:65 → CookingWindowUTK
- 64:72 → CookingWindowUTK
- 69:114 → SoldierManagementUTK
- 69:116 → SoldierManagementUTK
- 69:117 → SoldierManagementUTK
- 69:118 → SoldierManagementUTK
- 69:137 → SoldierManagementUTK
- 69:138 → SoldierManagementUTK
- 69:140 → SoldierManagementUTK
- 69:142 → SoldierManagementUTK
- 69:146 → SoldierManagementUTK
- 69:147 → SoldierManagementUTK
- 69:18 → SoldierManagementUTK
- 69:19 → SoldierManagementUTK
- 69:194 → SoldierManagementUTK
- 69:196 → SoldierManagementUTK
- 69:21 → SoldierManagementUTK
- 69:23 → SoldierManagementUTK
- 69:25 → SoldierManagementUTK
- 69:29 → SoldierManagementUTK
- 69:30 → SoldierManagementUTK
- 69:32 → SoldierManagementUTK
- 69:34 → SoldierManagementUTK
- 69:5 → SoldierManagementUTK
- 69:6 → SoldierManagementUTK
- 70:29 → LootWindowUTK
- 70:5 → LootWindowUTK
- 72:17 → HarvestResultUTK
- 72:30 → HarvestResultUTK
- 72:34 → HarvestResultUTK
- 72:38 → HarvestResultUTK
- 72:39 → HarvestResultUTK
- 72:41 → HarvestResultUTK
- 72:59 → HarvestResultUTK
- 72:60 → HarvestResultUTK
- 74:41 → ShopWindowUTK
- 76:41 → WarehouseWindowUTK
- 83:45 → StatusWindowUTK
- 83:46 → StatusWindowUTK
- 84:73 → StatusWindowUTK
- 84:8 → StatusWindowUTK
- 85:102 → StatusWindowUTK
- 93:10 → StatusWindowUTK
- 93:391 → QuestWindowUTK
- 93:392 → QuestWindowUTK
- 93:435 → QuestWindowUTK
- 93:7 → StatusWindowUTK
- 93:9 → StatusWindowUTK
- 95:168 → WorldMapWindowUTK
- 95:175 → WorldMapWindowUTK
- 95:238 → WorldMapWindowUTK

---

## §3) 미배선 레거시(B그룹) 재판정 — 24종

| 창명(144차) | 파일 존재 | 프로덕션 호출부 | 판정 | 후계/근거 |
|---|---|---|---|---|
| AchievementUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| AlchemyStationUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | AlchemyBenchUTK 승계 — AlchemyBenchUTK.cs:219 |
| ArenaMenuUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | ArenaMenuUI(uGUI) 리플렉션 연결 — ArenaSystem.cs:785 |
| AutoMoveUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | AutoMoveUI(uGUI) 잔존·호출부 0 — UI/AutoMoveUI.cs |
| ChurchUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | ChurchUI(uGUI) 현역 — ChurchNPCInteraction.cs:88, 폐기 기록 GoldEconomyTests.cs:139 |
| DeathScreenUTK **★사망화면** | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | DeathScreenUI(uGUI) GameManager 연결 — GameManager.cs:226 |
| EndingCreditsUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | EndingCreditsUI(uGUI) 현역 — GameEndingManager.cs:29(리플렉션) |
| EnvoyMissionUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| FestivalUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| LoadingScreenUTK **★로딩** | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | LoadingScreenUI(uGUI) GameManager 연결 — GameManager.cs:438 |
| MainMenuUTK **★메인메뉴** | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | MainMenuUI(uGUI) 잔존·호출부 0 — UI/Functions/MainMenuUI.cs 존재, 기동 경로 미확인 |
| MercyUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | MercyUI(uGUI) 잔존 — Systems/MercyUI.cs |
| MissionResultUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| NPCDailyUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| NPCDialogueUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | NPCDialoguePanelUTK(UTK) 승계 — Toolkit/NPCDialoguePanelUTK.cs 존재 |
| RTSSelectionOverlayUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| ReadDocumentUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| RepairStationUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 폐기 확정, 후계 미확인 — 폐기 기록 GoldEconomyTests.cs:139 |
| RevengeListUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| RouteConfirmationUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | RouteConfirmationUI(uGUI) 현역 — InventoryWindow.cs:3784 |
| SaveSlotUTK **★세이브슬롯** | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | SaveSlotUI(uGUI) 현역(SleepUI 경로) — Systems/SleepUI.cs:279 |
| SpyMissionUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | 후계 미확인 — 주석 참조만, 파일 소멸 |
| FastTravelUTK **★빠른이동** | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | FastTravelUI(uGUI) 현역 — WorldMapWindowUTK.cs:1451, MapWindow.cs:343/1055 |
| SleepUTK | ❌ 소멸(144차 D5/D6 폐기) | 0(주석만) | 폐기 확정 | SleepPanelUTK로 이식 완료 — SleepPanelUTK.cs:1127, UTKWireUp.cs:39 |

**★ 의견**: 메인메뉴/로딩/사망/세이브슬롯/빠른이동 5종은 게임 루프 필수 기능이며 uGUI 후계가 이미 현역(DeathScreen·Loading·SaveSlot·FastTravel 확인) — UTK 재창 제작보다 (a) 후계 UI 유지 + Figma 역반영 선별, (b) UTK 신설은 Figma 프레임 확보 후 착수 권고. MainMenuUI/AutoMoveUI는 클래스 호출부 0 — 실제 기동 경로(씬 부트 등) 확인 필요(미확인).

### §3-부록) B그룹 외 미배선/부분배선(144차 목록 외) — 25종

| 창명 | FigmaID(헤더 대표) | 배선상태 | 근거 |
|---|---|---|---|
| AfterlifeCardUIUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | AfterlifeCardUIUTK.cs(자가부트) |
| ArenaBattleUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | ArenaBattleUTK.cs(자가부트) |
| CookingBenchUTK | 부재 | 미배선(참조 0) | — |
| EInteractionPromptUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | EInteractionPromptUTK.cs(자가부트) |
| GameStatsUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | GameStatsUTK.cs(자가부트) |
| GasSprayUTK | 부재 | 미배선(주석/문자열 참조만 1건) | Systems/GasSprayer.cs:151 |
| GuardSquadHotbarUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | GuardSquadHotbarUTK.cs(자가부트) |
| LoadGameUTK | 부재 | 미배선(참조 0) | — |
| LockpickingUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | LockpickingUTK.cs(자가부트) |
| LordAudienceUTK | 부재 | 미배선(참조 0) | — |
| LordFeedWindowUTK | 부재 | 미배선(참조 0) | — |
| MercenaryHireUTK | 부재 | 미배선(참조 0) | — |
| MinimapUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | MinimapUTK.cs(자가부트) |
| MonsterInfoUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | MonsterInfoUTK.cs(자가부트) |
| OptionsUTK | 부재 | 미배선(참조 0) | — |
| PlayerFlagUTK | 부재 | 미배선(참조 0) | — |
| RestaurantCoinPopupOverlayUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | RestaurantCoinPopupOverlayUTK.cs(자가부트) |
| RestaurantInitialPriceModalUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | RestaurantInitialPriceModalUTK.cs(자가부트) |
| SettingsMenuUTK | 부재 | 미배선(참조 0) | — |
| TerritoryDeploymentUTK | 부재 | 미배선(참조 0) | — |
| TestTerritoryProduction247PanelUTK | 부재 | 미배선(참조 0) | — |
| TimeClockGlassUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | TimeClockGlassUTK.cs(자가부트) |
| TimeDisplayUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | TimeDisplayUTK.cs(자가부트) |
| TutorialGuideUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | TutorialGuideUTK.cs(자가부트) |
| WarNotificationUTK | 부재 | 자가부트만(외부 호출부 0·토글 미확인) | WarNotificationUTK.cs(자가부트) |

### 부록 A) 정합 확인(활성 배선 + Figma 프레임 매핑 있음) — 참고

AlchemyBenchUTK, ArenaWindowUTK, AttackFormationUTK, ConstructionWindowUTK, CookingWindowUTK, FarmPlateOverlayUTK, GuardStatusWindowUTK, InventoryWindowUTK, ItemDescriptionWindowUTK, LootWindowUTK, NPCDialoguePanelUTK, NameplateOverlayUTK, RecommendedTaxWindowUTK, ShopWindowUTK, SleepPanelUTK, SoldierManagementUTK, StatusWindowUTK, TrainingHallWindowUTK, WarehouseWindowUTK, WeaponForgeUTK, WorldMapSidePanelWindow, WorldMapWindowUTK (22종)

### 부록 B) 유틸/비창 파일(행 제외)

AcquisitionCinema, CraftCompletionFxPlayer, HerbRespawnUTK, IndoorMinimapBaker, MinimapRouteOverlay, TargetScreenProjector, WeaponItemResolver, WorldMapTerrainBaker, WorldMapTerritoryIntelContent, WorldMapTerritoryTooltipContent

### 부록 C) 인프라성 파일(창 아님)

FigmaCanvasLayout, GblItemIconRenderer, InventoryClusterFigmaLayout, InventoryClusterPanelRegions, ItemIconTextureOverrides, UIToolkitBootstrap, UTKBackgroundHealer, UTKCircularGauge, UTKClickRipple, UTKCompositionLifecycle, UTKControls, UTKCursorOverlay, UTKDragDrop, UTKGaugeStripArc, UTKGoldBalance, UTKInputGate, UTKPressGlow, UTKTextureSafe, UTKTheme, UTKThreeColumnLayout, UTKWindowBase, UTKWindowManager, UTKWireUp
