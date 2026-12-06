## 12-06 14:3x — 262차 — 쇼크웨이브 VFX 팩 적용+배치 건물 홀로그램 유지+검 그립 반전+크래프트 결과 재료가방 표시+룰렛 fit-scale+재료그리드 셀 내부 정합 (컴파일 CS0·전수 3293/3274/19 — Play 대기)

**사용자 요구(6건)**: ①사용자 추가 쇼크웨이브 에셋으로 전리품/병사 걸음 원형 FX 교체 ②배치 완료 건물이 홀로그램 형태로 유지 ③검 그립 반대 수리(칼날이 몸→바깥) ④크래프트 결과가 재료가방에 뜨도록 ⑤룰렛 창 세로 짤림(비율 유지) ⑥재료그리드 셀 내부 피그마 정합.

**Phase A 쇼크웨이브**: 사용자 팩 `Assets/Vefects/Easy Shockwaves VFX URP`(9색×3크기×수직/수평 108종). 선정: 전리품=`VFX_Shockwave_04_Yellow_1s`(골드 계약색 부합), 병사 걸음=`VFX_Shockwave_06_Teal_1s`(팩에 흰/청 부재 — 유일 냉색, Black은 지면 시인성 배제). 프리팹 2종을 **guid 유지 이동**으로 `Assets/Resources/FX/Shockwaves/` 확보(이동 방식 — 복사본 생성 금지). ShockwaveRingFX에 프리팹 스폰 계층(+82행 — 지연로드+캐시+경고 1회+자가파괴, MagentaSentinel 준용)·LootSpawnFX 트리플 골드 링 캐스케이드→프리팹 1회 스폰·SpawnMoveTrailDust 시그니처/TrailDust 상수 불변 내부만 프리팹 우선. **폴백 계약**: 로드 실패 시 기존 절차 링 존속(삭제 0 — 46차 에셋-only 계약 존중).

**Phase B 홀로그램 유지**: 근원 — `ConstructionManager.CompleteStructure`가 실물 BuildVisual을 이벤트 전 동기 생성, ghost는 완성 매칭 시 파괴. 수리: `ApplyHologramToCompletedBuilding` 신설(+38행) — ghost 렌더러 world bounds 합산(1.5m 마진·중심 포함·PS 제외)으로 실물 렌더러 식별 후 기존 `SetHologramMaterial`(계약색 0.35,0.9,1 — 렌더러 전용 인스턴스) 적용. 런타임 전용(FacilityPropBuilder 규약 준용). ghost 잔존 방식은 배제(시공 로직 충돌). [262차][HoloPersist] 로그.

**Phase C 검 그립**: 근원(소스 판독) — 팁/그립 끝점 선택은 정상이며 [237차] 뒤집힘 자동 교정 존재. 진짜 원인 = 회전 목표 `desiredWorld = elbow − hand`(손→팔뚝=몸 쪽)가 계약 자체. 수리: **desired 방향 반전** `hand − elbow`(팔뚝 반대) — [무번호 83] 창 수리 선례("반대로 들고 있는 것 같아" 동일 증상). FromToRotation(최장축 팁→desired)이 180° 반전을 정확히 성립(임의 Euler 곱셈 미사용). 활 무영향, 창 기존식 수렴. [262차][Grip] 로그(팁 월드 방향×전방 내적).

**Phase D 재료가방 결과 표시**: 근원(소스 판독) — 벤치 저장고 그리드 4종(벤치 베이스/연금/장비/요리)은 **전부 PlayerInventory 뷰**이며 제작 결과는 이미 인벤 적재됨. 안 뜬 원인 = 뷰의 **재료 전용 필터**(IsAlchemyIngredient/IsWeaponIngredient/IsCookingIngredient). 수리: 3필터를 RefreshStoragePanel에서 제거(전 아이템 표시 — PlaceIngredient 배치 게이트용은 존속) — **이중 지급 0·CraftingHelper 무변경**(별도 저장고 적재 시 인벤+저장고 중복이 됐을 것 — 판단 근거 보고). 부수: 카운트 배지 SetCount(int)→SetCount(string)(진실 서체)·벤치 셀 티어스트립 신설.

**Phase E 룰렛 fit-scale**: WinW=498/WinH=757 고정 창이 세로 짤림. 수리: Show()에서 `fitScale = min(1, max(0.1, (루트 resolvedStyle.height − 40) / WinH))` → `style.scale = new Scale((s,s,1))`(744행) — **비율 유지 등가 스케일**, WinW/WinH·349:99 진실원·내부 배치 무변경. 중앙 정렬: left 계산은 스케일 전 레이아웃 박스 기준 + transform-origin center — 시각 중심 유지 확인.

**Phase F 재료그리드 셀 내부 감사·수리**: 진실원(242 핀+digest_64_337) 대조 표 — 프레임/아이콘/카운트 지오/빈셀 4그리드 전부 일치 ✅, **서체 이탈**(카운트 SetCount(int) USS fs13/#F0F6FC vs 진실 fs13.2/600 #8B949E)·**벤치 티어스트립 미호출**만 이탈 → 수리(위 Phase D 부수분). 오버플로 셀(25셀 진실 그리드 밖)·CookingWindow 카운트 배지는 감사 대상 외/진실원 부재 — **미수리 정직 기록**.

**검증(구현 위임 3건[A+B·B2·PINS] — 모두 컴파일 금지 지시+부모 배치[64차 선승인])**: 컴파일 error CS **0**(13:56 [A+B]·14:05 [+PINS] 2회 — 1회 통과). 전수 EditMode **3293/3274/19 = 261차 최종(3286/3267/19)+신규 7 증분 정확 일치**·baseline 19건 1:1(GONE 0/NEW 0)·신규 7핀 7/7(Round262ContractsTests). 런=부모 직접 background 기동+XML 판독 회수[64차 선승인 — QA 위임 반복 600s 타임아웃 세션]. 증거: TestOutput/qa262-editmode-results.xml·/home/korea/tmp/baseline261_results.xml·compile.log(2회).

**파일**: ShockwaveRingFX.cs·LootSpawnFX.cs·ConstructionHologram.cs·WeaponEquipManager.cs·AlchemyCraftingPanelUTK.cs·WeaponCraftingPanelUTK.cs·CookingWindowUTK.cs·CraftBenchBaseUTK.cs·DailyRouletteUTK.cs + 프리팹 이동 2종 + 신규 Round262ContractsTests(+meta). 스펙/지시서: docs/262_ROUND_SPEC.md·262_IMPL_A/B/PINS.

**Play 미실행 — 승인 대기. 다음 Play 판독**: ①전리품 습득·병사 걸음 시 쇼크웨이브 VFX 체감(황금/청록 링) ②건물 배치 완성 후 홀로그램 형태 유지 ③검 칼날 바깥 방향([262차][Grip] 내적 부호) ④제작(요리/약물/장비) 완료 후 재료가방에 결과 아이템 표시 ⑤룰렛 세로 안 짤림 ⑥재료그리드 셀 내부 체감. **커밋 승인 대기(253~262차 누적).**

---

## 12-06 13:5x — 261차 — 플레이어 갑옷 Spine 중심 정렬(260차 진단 확정분 수리) (컴파일 CS0·전수 3286/3267/19 — Play 대기)

**사용자 승인**: 260차 보고의 261차 후보(갑옷 부착 수리)에 대해 "진행" — 즉시 수행.

**수리(Armor 단독 — 최소 변경)**: AVAS InstantiateAttached 루프의 덩치 재중심화(29-P13) 직후에 Armor 슬롯만 `AlignArmorVisualToBone(visual, bone)` 분기 1점(827~828행) — 통합 bounds 중심을 부착 본(Spine) world position에 정렬(delta_world=bone.position−bounds.center → parent.InverseTransformVector 가산 — **안장 정렬 선례**(HorseMountSystem 482행) 동일 방식, 폐곡관계로 GLB 교체 자동 대응). 증거 로그 `[261차][ArmorAlign] slot=armor before=(..) |offset|=.. after=(..) |offset|=.. (bone=Spine)`. Helmet/Shoes/Gloves/Back·스케일핏·GVS 무변경(+30/−0). 신규 ArmorAlign261Tests 3핀(마커·역변환 호출·Armor 단독 호출 1회 잠금).

**검증(컴파일 CS0 도달 3회)**: 1차 배치에서 ArmorAlign261Tests CS0019(`Does.Contain(...) || src.Contains(...)` — 제약식‖bool 혼용) 3행 → 지시서 교체로 수리. 2차 전 서브가 **런타임 핀 리스크 발견**(727행 OR체인이 IndexOf 최초 출현 — 거리 7.6k) → 검색 문자열 `if (...)\n` 접두/접미 정밀화(827행 단독 게이트만 매칭, 거리 70자). 3차 배치 error CS **0**(13:10). FitDump 재측정: `[261차][ArmorAlign] before |0.240m| → after |0.000m|`(중심=본 정확) — frame900에서 중심−본 **+0.014m** 유지(헬멧 선례 수준). 전수 EditMode **3286/3267/19 = 260차 최종(3283/3264/19)+신규 3 증분 정확 일치**·baseline 19건 1:1(GONE 0/NEW 0)·신규 3핀 3/3. QA 위임 타임아웃 → 런 nohup 생존 완결 → **부모 XML 판독 회수[64차 선승인, 수행 주체 명시]**. 증거: TestOutput/qa261-editmode-results.xml·/home/korea/tmp/baseline260_results.xml·compile.log·TestOutput/fitdump261.log.

**파일**: ArmorVisualAttachSystem.cs(+30/−0)·ArmorAlign261Tests.cs(신규+meta)+핀 수리 2회. 스펙/지시서: docs/261_ROUND_SPEC.md·261_IMPL_DIRECTIVE.md·261_FIX_CS0019.md·261_FIX_PIN2.md·261_PROBE_DIRECTIVE.md·261_QA_DIRECTIVE.md.

**⭐260차 Phase D 정정(상단 260차 엔트리 병기)**: FitDump offset은 **피벗(트랜스폮 원점) 기준**이고 갑옷 GLB 원점=메시 하단(중심이 피벗보다 ~0.53m 상방 — size y 절반과 일치) → 260차 "0.5m 이상치"는 중심 기준 아님(당시 중심은 이미 본 부근 ≈+0.04m). 261차 수리의 실효 = 중심을 본에 정확히 정규화(+0.014m)·GLB 무관 결정론화. 후속 진단 후보: Test_10 fullBody height 이상값(3.4~5.5m — 플레이어 스케일 의심)·Weapon/Shoes/Gloves/Back 미측정 슬롯.

**Play 미실행 — 승인 대기. 다음 Play 판독**: 갑옷 착용 체감(몸통 중앙 정렬 — [261차][ArmorAlign] 로그 병기) + 260차 4항목(말 안장 착석·룰렛 틱/3초 자동닫힘·상태이상 원형 정렬). **커밋 승인 대기(253~261차 누적).**

---

## 12-06 11:5x — 260차 — 말 좌석 안장중심 앵커+룰렛 사운드/3초 자동닫힘+상태이상 원형 정렬+장비 부착 진단 (컴파일 CS0·전수 3283/3264/19 — Play 대기) · ⭐261차 정정: Phase D FitDump 지표는 피벗 기준(갑옷 GLB 원점=메시 하단) — 0.5m 이상치는 중심 기준 아님

**⭐정정(261차, 2026-12-06 진행 승인 후 수행)** — Phase D "Armor 0.5m 이상치"는 프로브 지표 한계로 정정: FitDump의 offset은 본↔visual **트랜스폼 피벗**(원점) 기준이고 갑옷 GLB 원점이 메시 하단(중심이 피벗보다 ~0.53m 상방 — size y 1.091의 절반과 일치)이라 중심 기준으론 260차 시점에도 이미 본 부근(≈+0.04m). 261차 수리는 중심을 Spine 본에 정확히 정렬(+0.014m)로 정규화한 것으로, 체감 개폭은 작을 수 있음 — 실체감 국소화는 Play 게이트. 부실 mtime 함정도 병기: Probe260_result.txt는 갱신됐으나 DrvFs mtime이 구값 표기(내용 기준 판정).


**사용자 요구(4건)**: 말 안장 중앙 착석(머리 쪽 체감 해소) / 룰렛 사운드+연출 종료 후 3초 자동 닫힘(기준점 사용자 확정) / 상태이상 원형 2개 어긋난 중첩 해소 / 장비 부착 재확인·정밀화. 계획 승인: 사운드=에이전트 생성(절차 합성).

**Phase A 좌석(HorseMountSystem +36/−21)**: 근원 — 좌석 z=SeatZOffset(0.2, 말 로컬)이 말 루트 스케일(×~2.11) 상속으로 월드 ~0.42m 전방(안장 시각물은 루트 x/z 정렬) → 수리: ResolveSeatLocal 신설(좌석 x/z=안장 bounds 중심 말 로컬 파생 — 시각물과 동일 앵커), SeatZOffset=0 재정의(전방 미세 트림용·Play 튜닝 대기), 폴백 z=SeatFallbackZ 0.2 기존 계약 유지, 진단 로그 [260차][Seat]. 핀 갱신 HorseMountSeatSnapRecoverTests(핀만).

**Phase B 룰렛(DailyRouletteUTK + 사운드 에셋)**: 클립=부모 절차 합성 생성(roulette_tick 45ms 래칫·roulette_stop 200ms 확정음 — 44.1kHz mono 16bit −6dBFS). 위젯: TickEverySteps=8(Spinning 중 16ms 스텝 카운터마다 PlayUI roulette_tick)·roulette_stop(Result 진입 1발·상태 게이트)·AutoCloseDelaySeconds=3(Result 진입 1회성 지연 닫기 — Close 멱등·IsOpen/상태 게이트, 수동 닫힘 선행 무해). 에셋: SFX_Roulette_Tick/Stop.wav(Unity 임포트 meta)+roulette_tick/stop.asset+AudioConfig.clips 10행. **교훈: AudioConfig.clips는 SoundClipData asset meta guid 참조(wav guid 아님 — B3 서브 정정)**. 신규 RouletteSfxAutoClose260Tests 6핀. 위임 4회(B1/B2 타임아웃·B3 max_iterations — 근원=서브가 배치컴파일 대기로 예산 소진 → **서브에 컴파일 금지 지시+부모 배치[64차 선승인]**로 B4 완결).

**Phase C 원형 정렬(StatusEffectBarUTK +31/−10)**: 근원(vision 실측) — 호스트 border 원(지름 44·r22) vs HudGaugeRing 텍스처 원(128px 캔버스 4px 인셋 → 44 요소에서 지름 41.25) 2.75px 차 = 어긋난 중첩. 수리: StatusCircle 자식 신설(RingTexInsetRatio=4/128 파생 인셋·지름 41.25·r≈20.625·bg+의미색 스트로크 1.8), 호스트 bg/border 제거(히트 영역 전용). 핀 갱신 StatusEffectBarFigma315Tests(r22→circle 기준).

**Phase D 장비 부착 진단(수리 없음 — 확정 전 수리 금지 계약)**: Probe249 템플릿 복제 Probe260PlayerFitAudit(Play 진입 관측형 — **플레이모드 프로브 -quit 금지 교훈**: D3 런이 Entry 직후 조기 종료 → D4 -quit 제거로 해소, 193초 완결). FitDump: **Armor(Spine) offset y=−0.505m(|0.521m|) 유일 이상치 — 갑옷 visual이 본 대비 대폭 하방(GLB 피벗 어깨 걸이식 가설)**, Helmet 0.046m 경계 내, Weapon/Shoes/Gloves/Back는 프로브 범위 밖(EM 장착 확인). 수리 제안: §218 슬롯별 트림 테이블 선례의 AVAS Spine +Y 트림(부호 실측 기반) — **261차 확정 대기(사용자)**. 증거 Probe260_result.txt·/home/korea/tmp/fitdump260.txt.

**검증(구현 위임 4건+QA 위임 2건 — QA 1회 타임아웃이나 런은 nohup 생존 완결 → 부모 XML 판독 회수[64차 선승인 — 판정 수행 주체 명시])**: 컴파일 error CS **0**(11:17 부모 배치[A+C+B 반영] + D4 프로브 런[전수]). 전수 EditMode **3283/3264/19 = 259차 최종(3277/3258/19)+신규 6 증분 정확 일치**·baseline 19건 1:1(GONE 0/NEW 0)·신규 6핀 6/6·Phase A/C 갱신 핀 통과(실패 19건에 부재). 증거 TestOutput/qa260-editmode-results.xml·/home/korea/tmp/baseline259_results.xml·compile.log.

**파일**: HorseMountSystem.cs·StatusEffectBarUTK.cs·DailyRouletteUTK.cs·AudioConfig.asset·Sounds/roulette_*.asset(+meta)·SFX_Roulette_*.wav(+meta)·Editor/Probe260PlayerFitAudit.cs(에디터 프로브) + 핀 갱신 2파일 + 신규 테스트 1(+meta). 스펙/지시서: docs/260_ROUND_SPEC.md·260_IMPL_AC/B/B2/B3/B4/D/D2/D3/D4·260_QA_DIRECTIVE.md. 계획 원문: ~/.hermes/plans/2026-12-06_101030-round260-4fix.md.

**Play 미실행 — 승인 대기. 다음 Play 판독**: ①말 안장 중앙 착석([260차][Seat] 로그) ②9:00 룰렛 틱 사운드+결과 후 3초 자동 닫힘 ③상태이상 원 1개 정렬 ④장비 부착 체감(FitDump 대조 — 갑옷 하방 체감). **커밋 승인 대기(253~260차 누적). 261차 후보: 갑옷 Spine +Y 트림 수리(진단 확정분 — 승인 시 즉시).**

---

## 12-06 09:5x — 259차 — 물약·장비 제작창 Figma crafting-panel 정합(신설 2파널+배선 5곳 승계) — 강제종료 중단 재개 완결 (컴파일 CS0·전수 3277/3258/19 — Play 대기)

**사용자 요구**: 피그마에서 물약제작·장비제작·요리제작이 거의 동일 crafting-panel 스타일인데 게임은 요리만 피그마 형태 — 물약·장비도 피그마 형태로 정합. 중간 컴퓨터 강제종료로 중단됐던 작업 → 재개 실측 후 완결.

**중단 시점 실측(재개 시)**: 스펙(docs/259_CRAFT_PANEL_SPEC.md)+진실원(figma_truth_259 digest 63:5/64:337)+신규 2파널 골격(AlchemyCraftingPanelUTK 105KB·WeaponCraftingPanelUTK 99KB) 착지 완료 상태. 미완 = WeaponCraftingPanelUTK에 물약 복사 잔여 MatchesFilter 2중 정의(`RecipeTab.Drug`·`row.IsDrug`·`row.Effect` 참조 — 이 파일 enum/rowModel에 부재 → CS0117/CS1061 예정)·배선 5곳 미교체·폐기 주석·계약테스트 미착지.

**구현(위임 1건 — docs/259_IMPLEMENT_DIRECTIVE.md)**: ①잔여 MatchesFilter 제거(판정텍스트=ResultId+ResultName 정의 유지 — 헤더 21행 계약) ②배선 5곳 — ConstructionWindowUTK(forge→WeaponCraftingPanelUTK.Open / alchemy_facility→AlchemyCraftingPanelUTK.Open)·AlchemyStation:101·CraftingStation:81·TerritoryCraftingStation:131([259차 §4] 근거 주석, 구 IMGUI 폴백 유지) ③폐기 주석 3파일(AlchemyBenchUTK·WeaponForgeUTK·CraftingWindowUTK — 파일·기존 테스트 존속, 삭제 금지) ④신규 계약테스트 CraftingPanelFigma259Tests 10건(양 패널 글래스 #161B22@0.702 r14.4·물약 6탭 70/72.4 fs14.4 h36.2·장비 4탭 108.6/111 fs15.6 h37.2·조합/성공률/푸터/디테일 문구·배선 5곳·폐기 3파일·탭 필터 키워드 부록 8셋 — 소스스캔 CookingWindowFigmaPhase4Tests 선례).

**핀 파손→갱신(구현 2차 위임 — QA 1차 런 확정)**: 배선 교체 파급을 핀한 기존 테스트 3건 신규 실패 → 로직 무변경 핀만 갱신: CraftBenchStorageCellFigma242Tests(UTKSlot opt-in 화이트리스트 4→6파일)·PlayerCastleInteriorCollisionAndKitchenTests 2건(라우팅 핀 typeof(구 창)→typeof(신규 패널)+메시지 쌍). 사전 스윕 grep이 배선 문자열만 봐서 파생 핀(typeof/화이트리스트)을 놓친 사례 — 파생 핀은 실패 집합에서 특정하는 절차 유효.

**검증(구현 위임 2건+QA 위임 2건 — docs/259_QA_DIRECTIVE·259_QA2_DIRECTIVE)**: 컴파일 error CS **0**(09:28·09:42 2회 — 핀 갱신 후 재확인). 전수 EditMode **3277/3258/19 = 구현 직전 실효 baseline(3267/3248/19 — 12/5 21:19 전수 20건 중 HologramFloorFilter 핀 1건은 중단 전 21:21 수리로 소멸) + 신규 10 증분 정확 일치**·baseline 19건 이름 1:1 유지·GONE 0. 1차 런 3277/3255/22(파손 3건) → 핀 갱신 → 재런 3277/3258/19(파손 3건 전부 Passed 복귀·신규 10/10). 증거: TestOutput/qa259-editmode-results.xml(1차)·editmode-results.xml(재런)+/home/korea/tmp/qa259_rerun2_VERDICT.md·compile.log(2회).

**파일**: AlchemyCraftingPanelUTK.cs(신규 — 중단 전 착지)·WeaponCraftingPanelUTK.cs(신규+잔여 제거 −17)·ConstructionWindowUTK(+4/−2)·AlchemyStation·CraftingStation·TerritoryCraftingStation(각 1행)·AlchemyBenchUTK·WeaponForgeUTK·CraftingWindowUTK(폐기 주석 +1) + 신규 CraftingPanelFigma259Tests(+meta) + 핀 갱신 2파일. 스펙/지시서: docs/259_CRAFT_PANEL_SPEC.md·259_IMPLEMENT_DIRECTIVE.md·259_QA_DIRECTIVE.md·259_PINFIX_DIRECTIVE.md·259_QA2_DIRECTIVE.md.

**기능 이식 제외(정직 기록, 스펙 §3)**: 구 CraftingWindowUTK 고유 프리셋/즐겨찾기/RecipeDiscoverySystem은 피그마 패널 설계에 없어 미이식 — 필요 시 별도 지시.

**Play 미실행 — 승인 대기. 다음 Play 판독**: 물약 시설·장비 시설(E키)·성내 제작대·영지 제작대 → 신규 crafting-panel 창 정합 체감(요리 창과 동일 골격) + [WpnPanel]/물약 패널 로그. **커밋 승인 대기(253~259차 누적).**

---

## 12-05 09:5x — 258차 — 게임 내 9:00 상태이상 룰렛(빠칭코 머신 회전판) — Figma 시안 대기·정합 수리 후속 (컴파일 CS0·전수 3262/3243/19 — Play 대기)

**사용자 요구**: 게임 내 시각 9:00(하루 주기 시계)마다 상태이상 1종 랜덤 추첨 → 플레이어 적용. 시각 연출 3차 확정: 원형 룰렛→플린코 낙하→**빠칭코 머신 손잡이 회전식**(전면 그림판 14칸 회전→감속 정지). UI 문구 4차 확정: 타이틀/부제/9시/저주/공 요소 전무, 심볼 14종=인게이지 절차 글리프 동일 도형.

**Phase B 위젯**: 신규 UI/Toolkit/DailyRouletteUTK.cs(619행) — UTKWindowBase 파생 프레임리스 글래스(#161B22@0.702 r14.4 공용 토큰) + 하우징/원형 돔/그림판(14칸 **원형 배지 원주 균등** — 웨지 금지=벡터메시 금지 계약)/보더 트릭 삼각 포인터/크랭크 다이얼(그림판 동반 회전). 순수 함수 3종: SpinProgress(ease-out 1-(1-t)^3, 2.8s)·FinalWheelAngleDeg(랩 정렬 4회전)·BadgeCenter. 배선 UI→Systems 단방향(asmdef 방향 준수): OnRouletteStarted 구독→연출→NotifyRouletteFinished. 조기 닫힘 폴백 통보(효과 누락 방지). 칸 색=StatusEffectVocabulary 단일소스, 심볼=StatusEffectBarUTK.BuildGlyphWithColor(id, white) 위임 — StatusEffectBarUTK 2점(BuildGlyph internal 1점+BuildGlyphWithColor 오버로드 1점, 로직 복제 없음, [258차] 근거 주석). 결과명=StatusEffectBarUTK.DisplayName 위임(Daze=혼탁 등 인게이지 원장). **부수: 257차 미착지였던 EffectColor→Vocabulary 위임 정리(작업 전 원본 로컬 switch 잔존 확인) + Figma315Tests.C3 핀 어휘 원장 이동 수반.**

**Phase C 스케줄러**: 신규 Systems/DailyRouletteSystem.cs(206행) — OnTimeChanged hour==9 최초 도달, CurrentDay 일차 가드 1일 1회(수면 스킵 날 무발동), 14종 균등 풀(RoulettePool 상이 14·구성 보장)+PickResult 순수 함수(음수/초과 랩 안전), DurationOf 14종 표(기본 균일 600초 실시간), 자가부트 RuntimeInitializeOnLoadMethod(씬 배선 불필요), DDOL isPlaying 가드(254 선례). 마커 [258차][Roulette] day=<n> result=<id>.

**테스트**: DailyRoulette258Tests 15건(핀1~6 — 소스핀+행위). 수기 .meta 3종 폐기 후 Unity 재생성 수리(113차 함정 예방).

**검증(구현 위임 600s 타임아웃 → 64차 폴백 부모 직접 검증)**: 마커 grep으로 전량 착지 확인 후 부모 검증 전환. 컴파일 CS 0(compile_test.sh 2회 — 후속 오류 소멸 재확인). 전수 EditMode 2회: 1차 3262/3242/20 — 신규 1건 = Pin4 랩 경계 비교 함정(칸1 랜딩각 359.999939≡0, float32 ULP@1800 — 생산 수식 옳음, 테스트 DeltaAngle 원주 관용 수리) → 2차 **3262/3243/19 = baseline 19건 1:1 유지·GONE 0·신규 실패 0**, 총수/통과 증분 = 신규 15 정확 일치. 증거: TestOutput/qa258a-editmode-results.xml(1차)·editmode-results.xml(2차)·qa258a-compile.log.

**파일**: DailyRouletteUTK.cs(신규 619)·DailyRouletteSystem.cs(신규 206)·DailyRoulette258Tests.cs(신규 448)·StatusEffectBarUTK(+31/−24 — 257 미완분 정리+글리프 2점)·StatusEffectBarFigma315Tests(핀 이동 수반). 스펙: docs/258_ROUND_SPEC.md(+부록 피그마 프롬프트 4판 — 라벨 5종 인게이지 원장 교정: 혼탁/저체온/약화/취기/방어 취약).

**Figma**: 시안 미생성 상태(파일 판독 — 룰렛 프레임 부재, 채널 연결 정상). 사용자가 부록 프롬프트를 Figma 에이전트에 실행 → 시안 생성되면 판독→정합 수리 패스(원형 배지↔시안 형태 수용).

**Play 미실행 — 승인 대기. 다음 Play 판독**: 게임 시각 9:00 도달 시 룰렛 창 자동 개방·회전 연출·정지 칸 상태이상 적용 체감 + [258차][Roulette] 로그. **커밋 승인 대기(253~258차 누적).**

---

## 12-04 21:0x — 257차 — 병사/몬스터 상태이상 일반화 + 체력바 위 미니 상태이상 인디케이터 (컴파일 CS0·전수 3247/3228/19 — Play 대기)

**사용자 요구**: 플레이어 상태이상 UI 유지 + 병사도 상태이상 가능 + 체력바 위 미니 표시(동일 형태·아주 작게). 부여 원 확정(사용자 ①): 플레이어의 가스/폭탄·독 공격도 병사/몬스터에 적용.

**Task A 시스템 일반화**: 신규 Systems/StatusEffectVocabulary.cs(EffectColor 14종+어휘 상수 이관 — 단일 소스화, StatusEffectBarUTK 위임 1점 시그니처 유지) + 신규 Systems/CombatantStatusEffectSystem.cs(MonoBehaviour 컴포넌트 — 인스턴스 저장소·Add/Remove/Has/Remaining/GetActiveEffects·OnChanged·Update 틱·**DoT**(Poisoning 1.5/Burn 5 DPS — 가스/폭탄 계약 참조)·Daze 0.6/Slowness 0.5 이동계수 Getter·멱등 Ensure). 부여 확장: GasCloudLauncher Poison case(병사=가스마스크 미착용 면역 게이트 존중/몬스터)·Bomb Molotov(Burn 4s). 자동 부착: GuardPlaceholder Awake + MonsterSpawner.CreateMonster. 몬스터 스킬(→플레이어) 유지. CombatantStatusEffect257Tests 12건.

**Task B 미니 인디케이터**: GuardHeadUI(69→128)·MonsterHeadUI(342→408) OnGUI에 미니 상태이상 행 — HP바 바로 위, **IconSize 15px(44의 1/3·HP바 높이 2.1배 가시 최소)**·간격 2px, 어휘=StatusEffectVocabulary 정적 참조(동일 형태). 활성 이펙트 있을 때만 표기(0건/시스템 미부착 = 미표기), 이름/Lv 라인 밀어 중첩 방지(비활성 시 원좌표 무변경), 첫 표시 로그 1회([257차][MiniStatus]). 플레이어는 기존 StatusEffectBarUTK 유지(미니 없음). MiniStatusIndicator257Tests 10건.

**검증(구현 위임 2건(병렬)+마무리 1건 + QA 1회)**: 컴파일 compile257 error CS **0**. 전수 EditMode **3247/3228/19 = baseline 19건 1:1 유지**·GONE 0·신규 실패 0. 신규 테스트 22/22(선언 20→실측 22 — 핀 구분 실측 기준). 갱신 StatusEffectBarFigma315Tests.C3 Passed(어휘 이관 핀 갱신).

**파일**: StatusEffectVocabulary.cs(신규)·CombatantStatusEffectSystem.cs(신규)·StatusEffectBarUTK(위임 1점)·GasCloudLauncher·Bomb·GuardPlaceholder·MonsterSpawner·GuardHeadUI·MonsterHeadUI + 테스트 갱신 1·신규 2. 스펙: docs/257_ROUND_SPEC.md.

**Play 미실행 — 승인 대기. 다음 Play 판독**: 가스/폭탄 투척 → 적 병사/몬스터 중독·화상·미니 아이콘 체감(HP바 위 15px) + [257차][MiniStatus] 로그. **커밋 승인 대기(253~257차 누적).**


## 12-04 19:5x — 256차 — 피격/공격 후 장비 위치 벗어남 수리(포즈 게이트+멱등 가드) — 플레이어·병사 공통 (컴파일 CS0·전수 3225/3206/19 — Play 대기)

**사용자 요구**: 장비 장착 후 피격하거나 공격하면 장착이 벗어남(플레이어·병사) — 피격/공격 후에도 위치 유지.

**근원(판독 확정)**: 양 시스템 모두 본 부착 구조(GVS Instantiate(prefab,bone)+FitBodyGearPosition / AVAS SnapVisualToBone) — 재부착/재피팅이 **애니 포즈 중(피격·공격 애니)**에 실행되면 그 포즈의 bone.position 오차가 부모 본 localOffset에 봉인 → 이후 idle에서 벗어남. 재부착 유발자 특정: ①피격→내구도 이벤트 미발화(EquipmentDurabilitySystem 이벤트 0건) ②병사 TakeDamage는 HP/HitFX만(장비 무변경) ③무기는 1회 부착(공격/피격 재부착 없음) → 유력 = 재부착 시점의 현재 포즈 봉인(전투 중 스폰/장착·EM.OnEquipmentChanged 파괴 시 (slot,동일itemId) 재발화 잠재 결함).

**Task A 플레이어(AVAS+무기)**: 멱등 가드 수리 — HandleEquipmentChanged 동일 아이템(v.name==itemId) 재발화 스킵(내구도/상태 변화의 포즈 중 재피팅 차단) + 포즈 독립 수리 — TransientRefitRoutine 재피팅 전 PoseStableGraceRoutine(2.0s, Head 본 정지 판정 0.005m×2) + 선심 10점([256차][AVAS]/[256차][WEM]). ArmorRefitPose256Tests 8건.

**Task B 병사(GVS)**: FitBodyGearPosition → FitBodyGearPositionCore 위임(시그니처 유지) + **PendingFit 유예 큐** — 비-idle(IsReferencePose=Idle만 기준, 리그부재=즉시피팅) 시 스냅 봉인 금지→유예 큐 적재, Update 소화 → idle에서 forceFit 재피팅, 유예 상한 2s 폴백 + 선심 5지점([256차][GES]) + GuardPlaceholder TakeDamage 선심 1점. GuardRefitPose256Tests 9건.

**검증(구현 위임 2건(병렬) + QA 1회)**: 컴파일 compile256 error CS **0**. 전수 EditMode **3225/3206/19 = baseline 19건 1:1 유지**·GONE 1(G1Glass 핀 회복)·신규 실패 0. 신규 테스트 17/17(선언 10건→XML 실측 17건 — 핀 구분 실측 기준 기록).

**파일**: ArmorVisualAttachSystem.cs(+72/−9)·WeaponEquipManager.cs(+4)·GuardVisualAttachSystem.cs(611→700)·GuardPlaceholder.cs(+1) + 신규 테스트 2파일. 스펙: docs/256_ROUND_SPEC.md.

**Play 미실행 — 승인 대기. 다음 Play 판독**: 피격/공격 반복 후 장비 위치 체감 + [256차][AVAS]/[GES]/[WEM] 마커(재부착 발화 시점·이유 — 포즈 봉인 잔존 여부 국소화). **커밋 승인 대기(253~256차 누적).**


## 12-04 18:3x — 255차 — Figma 수정 배선(크래프트·건설) + 세이브 UI 개방 + 클릭FX 그리드 한정 + 아이콘 꽉 참 + 스테이터스 정합 (컴파일 CS0·전수 3208/3188/19 — Play 대기)

**Phase 0**: MCP 플러그인 불요 — Figma REST 직접 회수(~/.figma_token, 858프레임, 사용자 수정 12-04 01:56). 진실치 원장: docs/figma_gap_255/truth-values.md. 발견: 신규 프레임 315:236 "CraftingWindowUTK"(1060×660)·64:337 탭 5개(65:3/65:5 신설)·벤치 저장고 기하 = 코드와 정합.

**Phase 1-A 크래프트**: 분류탭 3칩 수리(144×36 r8·선택 #254665/#B9DBFF)·프리셋 저장 버튼 수리(124×34 r8·우측 정렬)·재료 행 부족 강조 신설(#E5AD65/#DCE4ED 분기)·즐겨찾기 = 정합 수정 0. **Phase 1-B 건설**: ①~④ 전부 정합 — 수정 0(기록 주석 2행만). 신규 테스트 15건(CraftTableFigma315 5·ConstructionFigma239Wire255 10).

**Phase 2 세이브**: ESC 메뉴 "💾 세이브" 버튼 신설(index 5 — 기존 5버튼 무재배·EscMenuFigma314Tests 핀 유지) → SleepPanelUTK.Open(null) — bed-null 가드(수면 실행 버튼 비활성·세이브 섹션 bed 무관 유지·SleepFor null 전달 차단) + 잠자기 체인 진단 로그 4종 선심([255차][세이브E] — 키보드단절 국소화용). SaveWire255Tests 4건.

**Phase 3 클릭FX**: UTKClickRipple/UTKPressGlow OnRootPointerDown에 `evt.target as UTKSlot` 게이트 — 비슬롯(창/버튼/패널) 조기 반환·조용한 스킵 → **테두리 사각박스(경계 플래시) 오발화 차단**, 물결도 슬롯만. 상수/핀 계약 유지. ClickFxGridGate255Tests 6건.

**Phase 4 아이콘 꽉 참(사용자 지시 계약 — Figma 38.4/33.6 대체)**: 인셋 0 + **iconSize = 각 셀 크기**(Inventory 81.6·벤치 저장고 81.6·벤치 슬롯 76.8(가변 — CookingBench 60셀 분기 수리)·Cooking 입력 76.8/결과 91.2/저장고 81.6/레시피행 52.8) — 배지 인셋(7.6/4.6) 유지. 핀 갱신 5파일(242/243/244/Cooking/G1Glass)·신규 IconFill255Tests 5건. Warehouse는 아이콘 상수 부재(보고만).

**Phase 5 스테이터스(StatusWindowUTK)**: 기하 이탈 수리 — Stats 174.4·LevelBlock 120×145.6·CoreStatsGrid 360×145.6(구분선 9.1)·SpecialStats(84:4) 528·게이지 간격 10.2/7.2·84:4 StatsGrid 360×104.4(행 피치 26.1, route 분기) + 가독성 토큰(제목 24→22·부제 13.2→14.4·닫기 15.6; #8B949E 대비 5.62:1 AA 통과 무수리) · EquipmentPanel 정합 무수리. StatusFigma255Tests 6건.

**검증(구현 위임 6건 + 소형 후속 4건 + QA 3회(런 전용) + 부모 집중 런 3회)**: 컴파일 compile255b error CS **0**(CS0120 GetPriv·CS0029 StyleLength `.value.value` 함정 7건 수리). 전수 EditMode **3208/3188/20 = baseline 19건 1:1 유지**·GONE 1(Phase1 핀 전환)·신규 실패 0. 신규 21건 **21/21** + G1 핀 갱신 후 집중 런 7/7 GREEN.

**파일**: CraftingWindowUTK·ConstructionWindowUTK(주석)·EscMenuUTK·SleepPanelUTK·InteractionPanelUTK·Bed·UTKWireUp·UTKClickRipple·UTKPressGlow·InventoryWindowUTK·CraftBenchBaseUTK·CookingWindowUTK·StatusWindowUTK + 테스트 갱신 5파일 + 신규 테스트 4파일(21건). 스펙: docs/255_ROUND_PLAN.md·truth-values.md.

**Play 미실행 — 승인 대기. Play 확인**: 크래프트 테이블 분류탭/즐겨찾기★/프리셋/부족강조 · ESC 세이브(침대 없이) + 잠자기 체인 로그(E키 무반응 국소화) · 슬롯 클릭만 물결(사각박스 소멸) · 아이콘 꽉 참(인벤/창고/벤치/요리) · 스테이터스 가독성. **커밋 승인 대기(253+254+255차 누적).**

## 12-04 16:4x — 254차 — UTK 창 배타성(기존 창 자동 닫힘) + DontDestroyOnLoad EditMode 가드 (컴파일 CS0·전수 3172/3153/19 — Play 대기)

**요구**: 고의적 동시 표시 창이 아니면 다른 창 개방 시 기존 창 닫힘(겹침 난잡 해소). 설계: `UTKWindowBase.CoGroup` 가상 속성(기본 null=단독 배타 / 그룹명=동일 그룹 공존 / "persistent"=면책 양면) + `UTKWindowManager.Register` 진입부 `ApplyCoGroupExclusivity`(복사본 순회·Close() 경로 재사용·`[254차][WinExcl]` 닫힘 로그).

**그룹 지정(호출부 근거 기반)**: inventory(InventoryWindowUTK↔ItemDescriptionWindowUTK — 1553/1598/1663행 상시 짝)·restaurant(RestaurantWindowUTK↔RestaurantInitialPriceModalUTK 모달)·persistent=FishingUTK만(613~616행 상태 연동 자동개폐 HUD). 나머지 후보 11종 감사 후 미지정(근거 병기: 사용자 토글/일회성/호출부 근거 부족/UTKWindowBase 비상속 — VisualElement·MonoBehaviour는 Register 대상 아님).

**검증(구현 2위임+QA 3위임 — 런 전용 마감 [214차])**: 컴파일 compile254 error CS **0**(1차 CS0507 테스트 스텁 1어휘 수리 — friend 어셈블리는 protected internal override 필수). 전수 EditMode **3172/3153/19 = baseline 19건 1:1 유지·신규 실패 0**·GONE 1(253차 ArrowManager 핀 회복 — 253차 실패 0 완결). 신규 UTKWindowExclusivity254Tests **5/5 GREEN**(1차 4건 실패 → 근원=UTKWindowManager Ensure()의 DontDestroyOnLoad 무조건 호출 EditMode 예외(기존 인프라 결함 최초 노출) → isPlaying 가드 1점 수리로 해소).

**파일**: UTKWindowBase.cs(CoGroup 신설)·UTKWindowManager.cs(배타 블록+가드)·ItemDescriptionWindowUTK/InventoryWindowUTK/RestaurantInitialPriceModalUTK/RestaurantWindowUTK/FishingUTK(CoGroup override) + 신규 Tests/EditMode/UTKWindowExclusivity254Tests.cs. 스펙: docs/254_ROUND_SPEC.md.

**Play 미실행 — 승인 대기. Play 확인**: 창 겹침 해소 체감(예: 인벤 열고 창고 열면 인벤 닫힘 / 상세정보는 인벤과 공존 유지 / 낚시 HUD는 유지) + [254차][WinExcl] 로그. **커밋 승인 대기(253차 누적분과 함께).**

## 12-04 15:3x — 253차 — 화살 조준 카메라 동결 근원 수리 + 벤치 보유재료 그리드 6행 정합 + F키 진단 선심 (컴파일 CS0·baseline 1:1 — Play 대기)

**A. 화살/카메라 근원 확정·수리**: 근원 = `PlayerMovement.HandleCameraShake()` 비활성 else 분기가 매 프레임(Update 위상) `_cameraOriginalLocalPosition`(바인드 시 캡처=스폰 포즈)을 localPosition에 복원 → position만 리셋·회전 생존([CameraWriterAudit] 실측 3점 일치: 루트 카메라라 localPosition==position / Update 조준이 스폰 포즈 판독 → [BowAim] 67발 camPos=(0.30,11.50,-6.00) 동결 / LateUpdate ApplyFollowCamera 재기록 → 렌더 정상). 수리 = 구 필드·캡처·복원 5곳 완전 제거 → `_cameraShakeLastOffset` 월드 additive(strip+얹기, 80-P5 선례)로 대체, 비활성+오프셋 0 = 카메라 위치 무기록. A2 = `TryGetTrackedAimCameraSnapshot(out Camera,out Vector3)` 신설 게터 + ArrowManager.TrySolveAim 레이 산출 직전 추적 스냅샷 소비·즉시 원복(게이트: 팔로우 억제 미적용/카메라 일치/2프레임 신선) + [BowAim] `snap=` 토큰(rayO==snap 검증). 배제 근거: TopDown/Arena/Indoor/Showcase/Dialogue는 pos+rot 동시 기록(회전 생존과 모순)·CinemachineBinder 무기록·CombatCameraEffects는 진폭 ~0.05.

**B. 벤치 보유재료 그리드**: 부정합 근원 = 셀 25개(5행) vs StorageGridBounds.height 537.6 = 6행 총합(6×81.6+5×9.6) → 하단 1스트라이드 빈밴드. 수리 = StorageCellCount 25→30(6행×5열) + 말행 marginBottom 절단(세로 총합 537.6, 오버플로우 0). 크로스체크: 창고 그리드 GetStorageGridContentHeight(30)==537.6 동일 기하 일치. 셀/갭/bounds Figma 상수 불변.

**C. F키 병사 상호작용**: 사용자 마지막 Play에서 F키 로그 0건·SoldierInteract 로그 0건. 진단 로그 3분기 선심([253차][F키] 진입/병사 발견/폴백 종단) + 게이트 감사 결함 0(radius 2.5·layers Everything·kb null 가드·IsAlive·F 홀드 충돌 없음) + SoldierInteractUTK UIRoot null 시 1행 경고. 키보드단절(248~249차 미해결) 잔존 시 다음 Play에서 진입 로그 0건으로 국소화 가능.

**검증(구현 4위임 + QA 2위임; 2차 QA 런 600s 타임아웃이나 배치는 독립 완주 → 부모 XML 판독 회수 [64차 선승인])**: 컴파일 compile253b error CS **0**(1차 런 CS0165 1건 — CS0165 최소 수리: trackedPos 기선언). **전수 EditMode 3167/3147/20 = baseline 19건 이름 1:1 유지·GONE 0**·신규 실패 1건(핀 리터럴 stale — CS0165 수리와 불일치)→핀 진화(근거: 컴파일 필수 수리) 후 집중 런 ArrowAimTrackedCameraTests **8/8 GREEN**. 신규 14건 = ArrowAimTrackedCameraTests 8 + SoldierInteractFDiagTests 3 + CraftBenchStorageGridGeometry253Tests 3 → **14/14**.

**파일**: PlayerMovement.cs(셰이크/게터/F키 로그)·ArrowManager.cs(소비/토큰/CS0165)·CraftBenchBaseUTK.cs(30셀)·SoldierInteractUTK.cs(경고)·CraftBenchStorageCellFigma242Tests.cs(핀 갱신) + 신규 테스트 3파일. 스펙: docs/253_ROUND_SPEC.md.

**Play 미실행 — 승인 대기. 다음 Play 판독 항목**: [BowAim] snap= 토큰 일치(조준 tracked) · CameraPhaseProbe252 위상 요약 · [252차][CraftStorageRect] 그리드 덤프(30셀 6행 정합) · [253차][F키] 로그(F키 무응답 국소화). **커밋 승인 대기.**


## 12-04 13:3x — 252차 — 화살 조준 카메라 진단 체인+UI 정합+탑승 공격+원형 상호작용 전환 (커밋 bced8530 — 기록 백필)

화살: [BowAim] 발사 로그 렌더바인딩/TrackedAim/Main/전수 인스턴스+카메라 컴포넌트 덤프·CameraWriterAudit 무조건화·CameraPhaseProbe252 위상 포렌식(외부 기록자 확정 — 카메라 position만 생성 포즈 리셋·회전은 추적 생존). UI: F키 병사→원형 상호작용창(SoldierInteractUTK 315:138) 직접 개방+병사 옆 앵커·상호작용 패널 배치 실패 진단 덤프·인벤 첫 개방 12프레임 트레이스(카운터 결함 수리)·벤치/요리창 보유재료 rect 덤프. 탑승 공격: 좌클릭 억제 게이트 해제(근접/활/큐)+탑승 자세 보호 가드 3건+발길질 달리기 정지 엣지 트리거+공격 후 SitHold 복귀 모니터. 테스트: HotbarHoldKey/MountKick/BombReleaseAim189 핀 계약 진화 — 집중 107·96·89·35/35 GREEN. 말 GLB(백마/적토마 등 46M) UserProvided 추가. ※ 라운드 완료 시점 기록 누락 → 253차에서 백필(감독자 세션).

## 12-04 00:0x — 251차 — G3 전수 재판정 + Figma 잔존 소급 11프레임 + 코드 5창 (QA GREEN — Play 대기)

**전수 재판정(REST digest 67프레임 일괄)**: 활성 창 배경 잔존 소급 대상 11프레임 특정 — ①fill만 3종(243:3 WeeklyTax·210:169 고용비·302:2 말길들이기 #11151B+불투명 스트로크) ②완전 소급 2종(280:163/280:381 투기장 결과 — 스트로크/r 부재) ③물약상태 173:4(#0B0E14@0.851+스트로크@0.8) ④이벤트영상 246:141(w1.0·r10) ⑤상호작용 4변형(163:4/45/64/83 — @0.700/@0.500 미세 이탈, r9.6 유지). MCP 23콜 적용 → REST 재실측 **11/11 ALL OK**.

**코드 5창(위임 1배치 145s)**: WeeklyTaxWindow(108행 fill→GlassPanelFill, 보더/r 기존 정합)·MercenaryPaymentNotice(팔레트 RootFill 상수→GlassPanelFill)·DynamicEvent(fill+border 1.0→GlassStrokeWidth+r6→GlassRadius **[계약 진화 G3]** — 246:141 r14.4 재실측 근거)·ArenaResultWindow(ApplyFigmaGlass(root) 승패 공용 경로 1회 — 투명호스트+ArenaResultRoot, 125차 RootBg 라인 유지 오버라이드 승계)·HorseTaming(FrameBg #11151B→GlassPanelFill + 루트 스트로크→GlassPanelStroke/Width — **HorseTamingFigma302Tests 96행 핀 갱신 [계약 진화 G3]**, 삭제 0). 신규 Assets/Scripts/Tests/EditMode/FigmaG3_RemainingGlassTests.cs.

**양측 일치 구-era 보류 그룹 확정(단일값 통일 시 사용자 지명 대기)**: NPC대화 163:23+187:14(@0.45·@0.300·r9.6) · **월드맵 지역리스트/선택정보 95:188/95:255(@0.80)** — WorldMapWindowUTK 동일값 + WorldMapFigma124Tests:180 핀 = 124차 의도적 계약(코드 핀 테스트 존재가 의도성 증거).

**소급 대상 외 분류(기록)**: 2겹 씬 근사 루트 16종(15:4·63:5/64:2/64:337·69:4·70:4·72:4/80/143·74:4/76:7·83:4·84:4·93:230·160:4·94:6 폐기 — 루트 #000000+구색@0.75~0.88 = 게임씬 근사물, 본체는 내부 패널 이미 글래스) · HUD/지도/아이콘/게이지 도메인(23:6·95:167·40:44·지역마커 3·101:5/110:14·175:65·156:18/172:2) · HUD 주석(315:50/315:64) · 314:2 MCP 테스트.

**검증(부모 게이트)**: 컴파일 error CS **0** · 집중 EditMode **13/13 GREEN, 0 실패**(FigmaG3 신규 + HorseTaming 갱신 + WeeklyTax/Mercenary/DynamicEvent/ArenaResult 인접 계약 무오염). 함정 기록: Figma nodes API 배치 20 → HTTP 500(일시) — 배치 10+백오프 재시도로 해소. **Play 미실행.** · **전수 EditMode 3153/3134/19 — baseline 19건(240차) 이름 집합 1:1, NEW 0/GONE 0** — G1~G3 누적 회귀 0 확증(매트릭스 재판정 병행: 실행 가능 잔여 0 — B1·단일값 통일은 지명 대기, Figma 단독 표기분은 grep 한계 오집계 선례 확인).

**Play 확인 후보(누적)**: 기존 10개 신규 UI + G1 7창 + G2 6창 + G3 5창 글래스 체감 + 원형 상호작용 닫기 + 물결 연출. **B1 WeeklyTax 진입경로·NPC대화/월드맵 패널 단일값 통일 — 사용자 지명 대기.**

     1|## 12-03 23:5x — 251차 — G1 잔여 활성창 크롬 글래스 전환(코드 7창) + G2 Figma 소급 7프레임+코드 6창 (QA GREEN — Play 대기)
     2|