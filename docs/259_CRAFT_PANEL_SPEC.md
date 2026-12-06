# [259차] 크래프트 패널 정합 스펙 — 물약·장비 제작창 피그마 단일소스 이관

> 목적: 요리제작 창(CookingWindowUTK ← Figma 64:2)과 동일한 crafting-panel 형태로
> 물약제작(64:337)·장비제작(63:5) 창을 신설하고 시설 배선을 교체한다.
> 제정: 2026-12-05 / 진실원: docs/figma_truth_259/ (raw_*.json 전수 + digest_*.txt 좌표/색 전수)
> Figma 파일키: 02vPXOGzFJUUYTaEPSVz3R — 변형 노드: 64:337(물약/BREWING) · 63:5(장비/CRAFTING) · 64:2(요리/COOKING·참조)

## 0. 현재 상태(실측)와 문제

- 요리(bp_cooking 시설 E키) → CookingWindowUTK — 1632×912 Figma crafting-panel 정합 ✓ (사용자 승인 상태)
- 물약(bp_alchemy 시설 E키) → AlchemyBenchUTK — **520×560 소형 슬롯그리드**(마인크래프트식) ✗
- 장비(bp_forge 시설 E키) → CraftingWindowUTK — **1060×660 제네릭 레시피북** ✗
- 성 내 제작대(CraftingStation)·영지 제작대(TerritoryCraftingStation) → WeaponForgeUTK — 520×560 소형 ✗
- 피그마 3변형 골격은 ±1px 동일(CraftingPanel 504×912 / DetailPanel 576×912 / StoragePanel 504×912) — 하나의 구현으로 3변형 정합 가능.

## 1. 공통 진실치 (64:337·63:5 공통 — 캔버스 절대좌표, 패널 로컬 = 캔버스 −(144,84))

| 요소 | 캔버스 좌표 | 크기 | 채움/스트로크 |
|---|---|---|---|
| 캔버스 루트 | (0,0) | 1920×1080 | #0B0E14@0.750 (게임 창은 불투명 #0B0E14 처리 — CookingWindowUTK 선례) |
| CraftingPanel | (144,84) | 504×912 | fill #161B22@0.702 · stroke #30363D@0.502 w1.2 · **r14.4** (글래스 크롬 계약) |
| Decal 4모서리 | (144,84)/(634,84)/(144,982)/(634,982) | 14.4×14.4 | Line 2개 #58A6FF w1.8 (수평12+수직12) |
| PanelHeader | (168,108) | 456×52.8 | stroke #30363D@0.502 w1.2 |
| Title | (168,113) | — | fs24/700 #F0F6FC |
| Subtitle | 변형별 | — | fs14.4/500 #8B949E |
| CloseBtn | (593,112) | 31.2×31.2 | fill #FFFFFF@0.059 · stroke w1.2 · r7.2 |
| TabContainer | (168,180) | 456×36.2(물약)/37.2(장비) | — |
| Tab 활성 | 최좌 | 변형별 폭 | fill #58A6FF · r7.2 · 라벨 fs14.4(물약)/15.6(장비) 700 #0B0E14 |
| Tab 비활성 | 우측 나열 | 변형별 폭 | fill #000000@0.000 · stroke #30363D@0.502 w1.2 · r7.2 · 라벨 #8B949E |
| CombinationSection | (168,235 물약)/(168,236 장비) | 456×194.4 | fill #FFFFFF@0.012 · stroke w1.2 · r9.6 |
| SectionLabel | (187,255/256) | — | fs14.4/700 #58A6FF — 물약='연금 레시피 슬롯' / 장비='조합 레시피 슬롯' |
| 재료 ItemSlot ×3 | (187/271/355, 293/294) | 76.8×76.8 | fill #21262D · stroke w1.2 · r9.6 + TierStrip h3.6(#1F6FEB/#BC8CFF/#D29922) |
| 재료 Count | 슬롯 내 하단 | — | fs13.2/600 #8B949E ('12/12' 형식 — 보유/요구) |
| FlowArrow | (446,321/322) | 28.8×21.6 | arrow-right |
| 결과 ItemSlot | (490,286/287) | 91.2×91.2 | fill #30363D · stroke #58A6FF w1.8 · r9.6 |
| EstimatedRate | (187,392/393) | 417.6×19 | 라벨 fs14.4/400 #8B949E + 값 fs14.4/700 — 100%=#56D364(실패=#FF7B72, [243차] 값색 계약 동일) |
| Divider | (168,449/450) | 456×1.2 | fill #30363D |
| RecipeListSection | (168,469/470) | 456×419.2/420 | 내부 RecipesScroll — digest 전수 참조 |
| CraftFooter | (168,909) | 456×63.2 | CraftButton fill #58A6FF — 라벨 문구 변형별(하단 표) |
| DetailPanel | (672,84) | 576×912 | Header(696,108,528×52.8) + ItemName(696,180,528×75.6) + ItemImage(696,275,528×384) + Description(696,678,528×294) |
| StoragePanel | (1272,84) | 504×912 | Header + StorageStats(1296,180,456×25) + StorageGrid(1296,224,456×538) + StorageFooter(1296,781,456×56) |

- 레시피 행: RecipeRowActive fill #FFFFFF@0.039 + stroke #58A6FF w1.2 r7.2 / 일반 stroke #30363D@0.502 w1.2 r7.2 — h72, 행 간격 79(캔버스 496→575→654), 목록 라벨('제조 가능한 물약 목록'/'제작 가능한 레시피 목록') (168,469) fs14.4/700 #8B949E.
- 푸터 CraftButton: (168,923) 456×48.8 · fill #58A6FF · r7.2 · 라벨 fs16.8/700 #0B0E14.
- StorageStats 배지: '보유 재료 리스트' (1306,185) fs13.2/700 #F0F6FC / StorageFooter: WeightRow (1296,795) 456×20 + ProgressBar (1296,829) 456×7.2 fill #FFFFFF@0.078 r3.6.
- 전수 좌표/색/폰트는 digest_64_337.txt / digest_63_5.txt(각 300행)가 원장 — 구현은 이 파일을 소스로 소비.
- 레시피 목록 행·스토리지 셀 내부 수치는 64:2를 이미 소비한 CookingWindowUTK([243차] 셀 진실원)와 64:337/63:5가 동일 구조 — CookingWindowUTK 상수 재사용 우선, digest 값과 충돌 시 digest가 진실.

## 2. 변형별 델타

| 항목 | 물약 64:337 | 장비 63:5 | 요리 64:2(참조) |
|---|---|---|---|
| 타이틀/서브 | 물약 제작 / BREWING | 아이템 제작 / CRAFTING | 요리 제작 / COOKING |
| 탭 | 전체·공격성·회복성·마약성·정신성·물리성 (6개, 폭 70/72.4, fs14.4, 컨테이너 h36.2) | 전체·무기·장비·도구 (4개, 폭 108.6/111, fs15.6, h37.2) | 전체·주식·부식·소스 |
| 조합 라벨 | 연금 레시피 슬롯 | 조합 레시피 슬롯 | 요리 레시피 슬롯 |
| 성공률 라벨 | 제조 성공 확률 | 제작 성공 확률 | 조리 성공 확률 |
| 푸터 버튼 | '물약 제조하기 (BREW)' | '아이템 제작하기 (CRAFT)' | (요리 참조) |
| 디테일 헤딩 | '물약 성분 및 제조 정보' | '무기 사양 및 제작 정보' | (요리 참조) |
| 데이터 소스 | HerbComboDatabase.AllCombos(82조합) + DrugDatabase(10단계) | WeaponCraftDatabase | RecipeCatalog |

## 3. 데이터·로직 매핑 (기존 로직 재사용 — 제작 규칙 무변경)

- **물약 패널**: AlchemyBenchUTK의 데이터 체인을 그대로 승계 —
  레시피 = HerbComboDatabase.AllCombos + DrugDatabase 단계 전체, 제작 = CraftingHelper.CraftAlchemy(성공률 롤) + TryCraftDrug(확정),
  재료 번역 = HerbIdTranslation 단일 소스, 재고 = GetItemCount/RemoveItem.
- **장비 패널**: WeaponForgeUTK의 체인 승계 — 레시피 = WeaponCraftDatabase(재료 3칸+결과), 제작 = CraftingHelper.CraftWeapon(확정, EXP+20, CraftSucceeded 발화).
- **탭 필터 설계**: DB에 형식 카테고리 필드가 없음(실측 — 조합/무기 레시피 모두 `effect` 텍스트뿐). 계약:
  '전체' = 전부 표시. 개별 탭 = 효과 텍스트 키워드 파생 필터(스펙 부록 매핑표), 미매칭 레시피는 '전체'에만 표시 — 키워드 매핑은 구현 스펙에 문자열로 박음(임의 발명 금지).
- **탭 필터 매핑 부록 (결정론 — 임의 발명 금지)**: 결과물 resultId 기준 키워드 포함 판정.
  - 물약 6탭: 공격성=['attack','power','괴력','화염','독','burn'] · 회복성=['hp','mp','heal','회복','치유'] · 마약성=DrugDatabase 단계 전체+['sedative','마약'] · 정신성=['stealth','은신','정신','환각'] · 물리성=['defense','agility','방어','민첩','강철'] — 미매칭 레시피는 '전체'에만 표시.
  - 장비 3탭: 무기=['weapon','sword','bow','검','활','도끼','망치'] · 장비=['armor','helm','shield','갑옷','투구','방패'] · 도구=['tool','pickaxe','axe_tool','곡괭이','도구'] — 판정 불가분은 '전체' 전용.
- **기능 이식 제외(정직 기록)**: CraftingWindowUTK 고유의 프리셋/즐겨찾기/RecipeDiscoverySystem 기능은 피그마 패널 설계에 없어 새 창에 이식하지 않는다 — 유실은 보고에 명시(필요 시 별도 지시).

## 4. 구현 전략

- **신규 파일 2종** (요리 창 무접촉 — 회귀 0):
  - `Assets/Scripts/UI/Toolkit/AlchemyCraftingPanelUTK.cs` — "물약 제작"/BREWING, 64:337 진실치
  - `Assets/Scripts/UI/Toolkit/WeaponCraftingPanelUTK.cs` — "아이템 제작"/CRAFTING, 63:5 진실치
  - 둘 다 UTKWindowBase + FigmaBounds(144,84,1632,912) + Frameless — CookingWindowUTK 골격 패턴 복제
    (탭바 BuildTabBar/조합 슬롯/레시피 목록/디테일/스토리지 섹션 구조, [243차] 셀 진실원 상수 재사용).
- **배선 교체 5곳** (Systems/UI 라우팅만 — 로직 무변경):
  - ConstructionWindowUTK.OnFacilityOpenRequested: "alchemy_facility" → AlchemyCraftingPanelUTK.Open / "forge" → WeaponCraftingPanelUTK.Open
  - AlchemyStation.cs:101 → AlchemyCraftingPanelUTK.Open
  - CraftingStation.cs:81·TerritoryCraftingStation.cs:131 → WeaponCraftingPanelUTK.Open
- **구 창 배선 제거(파일 유지)**: AlchemyBenchUTK·WeaponForgeUTK·CraftingWindowUTK는 Open 호출처 소멸(도달 불가) — 파일·기존 테스트는 존속(삭제 금지), 헤더에 [259차] 폐기 주석.

## 5. 완료 기준

1. 배치컴파일 error CS = 0.
2. 신규 계약테스트: 변형별 진실치 핀(패널 글래스 #161B22@0.702·r14.4, 탭 목록/폭/fs, 조합 라벨 문구, 성공률 라벨 문구, 배선 5곳) — 소스스캔 방식(CookingWindowFigmaPhase4Tests 선례).
3. 기존 테스트 유지: CookingWindowFigmaPhase4Tests·CraftingFigma315Tests·기존 벤치 테스트 전부 무손상 통과.
4. 전수 EditMode = baseline(19건) 대비 신규 실패 0.
5. Play 게이트(사용자): 물약/장비 시설 E키 → 패널 창 정합 확인.
