## 12-10 — 275차 — 플레이어 전투 확장 (VARCO 5타 콤보·점프공격·막기·회피)

- **VARCO 파이프라인**: 프록시=플레이어 동일 에셋 확정(Stylized Adventure Boy AI_RIG 27030954 — Player_Rigged.glb 디퓨즈 vs 썸네일 비전 100% 일치, 사용자 호칭 "Stylized Village Boy"). ANIMATE 18건(inPlace=true, 실패 0, 180pt 소모 → 잔액 11,450) → FBX 18개 307.6MB(Assets/VARCOCombatClips/) · .gitignore 적용 확인 · Drive 백업 완료(PoisonBackup/VARCOCombatClips). 다운로더 스크립트 신설(~/.hermes/scripts/varco_clip_fetch.py — DL-1 회피 302/303 수동 추적).
- **클립 18종**: 검 4·5타(sword_swing17/attack146)·sword_jump·공용 jump_stab_land·검막기 sword_guard03·회피 4방향(forward_roll09/backward_roll04/left_roll02/right_roll — 전 무기 공용) + 창(stab12/attack10/staff_guard)·단검(attack06/07/dual_guard)·둔기(axe_attack03/two_hand_attack/shield_guard02).
- **배선(docs/275_COMBAT_EXPANSION_SPEC.md + 275_IMPLEMENTATION_PLAN.md)**: 위임 1차 리서치 완료·구현 0(max_iterations) → 2차 부분 구현·600s 타임아웃 → 부모 폴백 수리·검증. 핵심 발견: 실제 콤보 권위=WeaponCombo 단일 상태 클릭 분절(MeleeComboStateMachine maxClicks 파라미터화, 레거시 2클릭 오버로드 보존=테스트 무플립). 무기별 체인 Fist=3/Sword=5/Spear=2(별계)/Bow=0/폴백=3. Block=B키 홀드(패링 선행 유지, 감산 훅), 점프공격=즉시발화+1.5× 배율, 회피=Shift+방향 롤 엣지→TriggerDodge 4방향(레거시 롤 문자열 보존).
- **수리 2건**: ①AnimatorCondition 파라미터명 비노출(CS1061 12건)→전이 이름 기반 멱등 ②sourceAvatar CopyFromOther 무효("Invalid copied Avatar Rig Configuration" 18건)→셀프 아바타 방침+클립명 Take 001 스텝 매칭 폐기.
- **검증**: 컴파일 CS=0(compile.log) · 배치 배선 BUILDER_EXIT 0(wire275b.log — 상태 8종 신설 총87·클립 바인딩 8/8·Block 조건 전이 2건·파라미터 64·막기 loopTime 4/4·Rig Error 0) · 신규 테스트 21/21 GREEN(test275_results.xml) · **EditMode 전수 3392/19 — baseline 19건 이름 1:1 MATCH(NEW 0·GONE 0)**
- **전수 수리(부모 폴백 2차)**: 위임 실패 19건 콤보 계약 테스트 원인=GetMeleeChainClicks 미배선+전역 상한(5)의 계약 메서드 누수. 수리=레거시 시그니처 2클릭 수학 복원+무기 체인 인지형 `*For` 오버로드 4종 분리(리플렉션 모호성 해소)+ActiveMeleeChainClicks(무기 해석시 체인표, 미해석시 레거시2)+콤보 세션 개시 시 상태머신 재생성(Evaluate 재생경계 정합). SpearComboHit205 소스계약 문자열 1행만 갱신(For 승계·의도 보존). 최종 필터 68/68 GREEN.
- Play 미실행(사용자 게이트).

---

## 12-10 — 274차 후속 — 영주딸 VARCO 캐릭터 배선 (바르코 3D 파이프라인)

- **VARCO 3D 파이프라인**: 대상 4캐릭터(Chibi Blue Princess·Green Gown Princess·Animated Blue Princess REMESH·Chibi Medieval Girl REMESH) — AI_RIG 4건(0pt)→애니 36건(9종×4, 360pt·잔액 11,630)→FBX 36 다운로드(719.9MB, Assets/VARCOCharacters/). 초판 다운로드 전멸(DL-1 — urllib 3xx가 HTTPError로 도착하는 NoRedirect 패턴 결함) 후 재다운로드 36/36 회수.
- **애니 9종**: cheer·laugh_looping·stomp_angry·social_talk100·bow_greeting·walk_looping·standing_idle_1_looping·sit_on_chair_looping·surprise (걷기/대기류 inPlace=true).
- **배선 구현(docs/274_VARCO_DAUGHTER_WIRING_SPEC.md)**: 에디터 빌더 신설(Assets/Editor/LordDaughterPrefabBuilder.cs — 클립 LoopTime·AnimatorController 9스테이트·높이 1.5m 정규화·프리팹 Resources/LordDaughter/ 저장) + LordDaughterNPC 최소 수정(변형 결정론 선택 FNV1a(territoryKey+":daughter-variant")%4·Resources.Load 폴백 캡슐 보존·PlayInteraction 훅 3곳: 스폰=Greet/선물 성공=Cheer/프로포즈 수락=Laugh) + .gitignore(VARCOCharacters·Resources/LordDaughter — 720MB LFS 금지 계약, Drive 소관).
- **위임 2연속 타임아웃 → 부모 폴백 검증**: 구현은 1차 서브가 전량 착지(심볼 grep 실측), 검증(컴파일+프리팹 빌드+EditMode)은 부모 직접 수행.
- **검증**: 컴파일 CS=0(compile274e.log)·프리팹 빌더 배치 BUILDER_EXIT=0(4/4, states=9 clips=9·TestOutput/ld_prefab_build.log)·EditMode 전수 3390/3371/19 — baseline 19건 이름 1:1 MATCH(NEW 0·GONE 0)·LordDaughterSystemTests GREEN. Play 미실행(사용자 게이트).
- **Drive 백업**: Assets/VARCOCharacters/ 720MB → gdrive:PoisonBackup/VARCOCharacters/ (FBX+프리팹+컨트롤러+메타 전체).

---

     1|## 12-09 (계속) — 274차 Phase B/C/D — 건설관리 2독립창+GLB 프리뷰 · 스테이터스 백프로

- **Phase 0 원장 재판독(REST)**: 건설 239:683 — **컨테이너 '건설 목록과 시설 정보'는 fill/stroke 없는 투명 프레임**, 좌'건설 목록' 480×882/우'선택 시설 건설 정보' 968×882 각자 크롬(#13181F@1.00/#30363D@1.00/w1.0/r14), **헤더바·도움말바 원장에서 소멸**, GLB 프리뷰 자리='시설 설계도' 박스 234×98 @(1262,198)(#0F141B). digest 박제 docs/274_CONSTRUCTION_FIGMA_DIGEST.txt(263행)+274_STATUS_FIGMA_DIGEST.txt(380행). 색 판독 함정 기록: 십진수 연결 포맷(#192431=#13181F 등) 오판 방지 — digest는 정밀 hex 재생성으로 확정.
- **Phase B**: ConstructionWindowUTK(2983행) 프레임리스 다중루트 재구조화(242차 CraftBench 패턴 준용) — 루트 투명(0,0,0,0)+ApplyGlassChrome 소멸, BuildHeaderBar/BuildHelpBar 메서드+HeaderX/HelpX 상수 소멸(근거 주석 [274차 B] 27건), LogContentFillRate 2블록, 패널 stroke #30363D@1.00/w1.0 승격. 공동 라이프사이클(Esc/U/닫기 동시) 유지.
- **Phase C**: 시설 설계도 박스에 **선택 시설 건물 GLB RT 프리뷰** — ConstructionHologram.LoadCompletedBlueprintGlb 재사용(하드코딩 금지), RT 468×196, 전용 카메라+헤드라이트(TerritoryEventCameraSystem 패턴 — depth 분리·AudioListener 없음·End() 멱등), Show 1벌 생성/Hide 해제/선택 교체 재렌더, 로드 실패 시 기존 설계 그리드 벡터 폴백, Background.FromRenderTexture 주입(EventVideoPanelUTK 패턴). 스테이징=오프스크린 고공.
- **Phase D**: 스테이터스 백프로 — digest 전수 대조 결과 스켈레톤 일치, 갭=폰트 2건+색 2건 수리(Title fs24 복원·Subtitle fs13.2 복원 — 255차 수리 주석에 사용자 근거 부재; comp 특수헤더 '특수 상태 게이지'#8B949E/'SPECIAL VITALS'#484F58 서로 뒤바뀜 수리), 면제 6건 기록(docs/274D_STATUS_DIFF.md), StatusFigma255Tests 핀 진화.
- **검증**: 컴파일 CS=0(compile274c/d.log) · 신규 ConstructionWindow274Tests 5/5 · 전수 **3390/3371/19 = baseline 1:1 MATCH·NEW 0·GONE 0**(editmode-274c/d.xml+qa274c/d_compare.txt) — B+C와 D 각각 독립 전수 통과.
- **Phase E 미실시(원장 부재)**: 가스분출 UI(GasSprayUTK)의 원장 노드가 Figma 파일에 **존재하지 않음** 확정(HUD 설계 행 x38k~56k 전수 스캔 — fishing/공격조/고용비/수면/음식점/건설/세금/이벤트/아레나/병사만 존재). 원장 신설 후 정합 가능 — 사용자 확인 대기.
- **게이트**: 유저 Play 체감(건설창 2독립창+GLB 프리뷰·스테이터스 폰트 정합) → 커밋(269~274차 누적 미커밋)

## 12-09 (계속) — 274차 Phase A — 그리드 아이콘 셀 꽉참 계약 확정·수리

- **계약 확정 [274차]**: 아이콘 = 셀 꽉참(사용자 계약 12-09) — **원장 아이콘 래퍼(가방 38.4/81.6·ItemSlot 33.6/76.8·loot 38.4) 면제**, 이후 정합 대조에서 아이콘 래퍼 크기 제외. 배경: 224차 꽉참→244차 "모두 Figma 기준"(승인) 전환→재꽉참 지시의 **펜듈럼**이 재료가방/인벤토리 반복 오차의 근원 — 원장 아이콘은 셀의 43~47%(REST 재판독 실측)라 꽉참과 수학적 상충. 부차 체계 원인: 상수 사본·폰트 폴백·digest 수작업 이식·소스핀 위주 검증.
- **진단(Probe274)**: 갭=2레이어 겹침 — ①아이콘 텍스처 컨텐츠 bbox가 텍스처의 **53~78%**(재료 59.4×53.1·음식 78.1·물약 53.1×71.9·무기 100% — 베이크 여백) ②count 라벨 플로우로 **iconHost 세로 축소**(81.6셀→81×65.3). 호스트/셀 가로 채움 100%(224차 패턴 정상).
- **수리(UTKControls.cs 단일 소스, +100/−4)**: ①`_iconHost` 플로우→절대 오버레이(4면 inset 4 — 224차 합의 인셋) ②`ToFillBackground()` — 알파>8 bbox 1회 계산→컨텐츠 전용 소유 복사본(HideAndDontSave·원본 불변)·instanceID 캐시 — SetIcon/SetGhostIcon 경유, ScaleToFit로 장축 꽉참(비정형은 왜곡 없는 최대 채움 주석) ③**회귀 가드**: ApplyFigmaSlotGeometry(242차 opt-in)에 Position.Relative 복원+인셋 상쇄(절대 기본 전환의 opt-in 5창 밀림 방지) ④계약 주석 박제 ⑤UTKSlotFill274Tests 신설(소스핀 3종)
- **검증**: 컴파일 CS=0(compile274b.log) · 집중 UTKSlotFill274 3/3 · 전수 **3385/3366/19 = baseline(editmode-273b.xml 19건) 이름 1:1 MATCH·GONE 0·NEW 0**(editmode-274b.xml+qa274b_compare.txt) — 1차 신규 실패 1건(핀 문자열 괄호 미스)은 계약 주석 정렬로 소화
- **게이트**: 유저 Play 체감(크래프트 3창·전리품·인벤·핫바 아이콘 꽉참) → 커밋. Phase B~E(건설배치 2독립창+GLB 프리뷰·스테이터스·가스분출 백프로)는 docs/274_ROUND_PLAN.md 대기

## 12-09 — 273차 — 272차 Play 피드백 수리 5건 + 구식 uGUI 미니맵 은퇴

- **A 미니맵 2차 축소**: MinimapScale 0.8→**0.65**(원인=272차 원장 외곽 링 체계가 전체 프레임 256px로 구본 264px와 사실상 동일 — 지형만 축소돼 체감 불충분)
- **B 이름표**: 병사도 원장 371:2 명판 공용(BindGuard monsterPlate Flex·구 nameRow 비표시·estHeight 승계) + **외곽 필 동적 폭**(HUG — minWidth 91.6/maxWidth 160·Lv배지 텍스트 HUG min34·nowrap 클립) — NameplateDynamicWidth273Tests 신설(소스핀, §258 룰렛 선례)
- **C 패링 세로 파동**: Probe273 7종 캡처+vision 판정 — Guard_01=평면 빌보드(z 0.284, 원기둥 아님·무손상), 근원=PERFECT 시 **지면 Flat White 2회 발화**(본체+서드링 +0.12s — 팽창 벽면이 "원기둥" 체감) → VFX_Shockwave_Vertical_01_White_Big/1s Resources 복사(.meta 없이 — 272차 선례)·경로 전환·스폰 위치 groundP→**p(접촉점)**·`LookRotation(sparkDir)` 링 기립·**ParryThirdRingRoutine 철수**(267차 "팩 단독 위계" 승계) — TrySpawnParryShockwave 3-arg 오버로드(2-arg 호환=forward)
- **D 핫바 정렬**: 설계·RT 실측 모두 숫자 배지/TAB 내부 중앙 확인(무수정) — 체감 원인=**바 루트 앵커 FigmaLeft 630(화면 중심 +121px 우측)** → ApplyFigmaBounds `left=(rootSize.x−FigmaWidth×k)×0.5` 수평 중앙 고정(원장 ax630 계약 면제 — 270차 선례) + 캡션 394→305.2(바 중심 +88.8px 수리)
- **후속 — 구식 uGUI MinimapUI 은퇴**: UTK 미니맵과 이중 렌더(양쪽 온도/소음 게이지·날씨 아이콘) — **생성 경로 3종 차단**(GameSetup 자동생성 블록 제거·GameManager CreateSystemIfMissing 제거·MainScene m_IsActive 1→0 1라인 YAML 수술) + 원본 파일 무편집(GuardSquadHotbar 은퇴 선례). 교훈: UTK 포팅 후 원본 은퇴는 씬/자동생성/Ensure 3경로 전수 점검 필수
- **검증**: 컴파일 CS=0 · 집중 EditMode **162/162** · 전수 **3382/3363/19 = baseline 이름·메시지 1:1(NEW 0·GONE 0)**(editmode-273b.xml) · 프로브 증거 TestOutput/Probe273_*.png+probe273.log
- **게이트**: 유저 Play 체감(미니맵 축소·병사 이름표+Lv·이름 짤림 해소·패링 세로 파동·핫바 중앙) → 커밋(269~273차 미커밋)

## 12-08 ( 계속 )
- **272차 (계획+실행)**: ①HUD 3종 배선 — 몬스터 이름·레벨(371:2, NameplateOverlayUTK 몬스터 슬롯 리스킨·Lv배지 #58A6FF@0.15/이름 12px), 미니맵 리스킨(371:6, MinimapUTK +324행·원형 외곽/눈금 32선/지역명 바+M키칩·**전체 ×0.8**), 보스 HUD 신설(BossHudUTK 480×78·Boss/Lord 태그 교전 표출·필 인셋 2 내폭 446 기반 75%=334.5) ②패링 White 원본 교체(VFX_Shockwave_01_White_Big/Small→Resources 복제·tintWhite:false — Teal 플립북 텍스처 자체 청록이라 틴트 불능 원인) ③V홀드 제거 3건(V 개방 큐 FX·NotifyBlockImpact 지면 쇼크웨이브·HUD 패망 아크 게이지 클러스터 -270행 — FxRim 화면 림 유지) ④은신 장비 완전 은닉(StealthSystem 장비 렌더러 enabled=false·AVAS GetAttachedVisualRoots() getter 신설·본체 α0.45 유지) ⑤장비 부착 수리 — Probe272GearFit 실측: 갑옷 fwd **-91.7mm**(Spine 본 원점=등줄기에 중심 스냅하는 261차 과보정) → ArmorForwardOffset +0.09m 보정 → 재프로브 **-19.3mm** 유지(TransientRefit 후에도 생존). 검: 팁진단 min 0.16~0.18m는 AABB 코너 과대계 — 정점 실측 **0.021m=정상 그립**(GripGapFix 자가진단 신설, 보정 미발화) ⑥세로 파동: 팩에 **VFX_Shockwave_Vertical_01_White_Big/Small** 존재 확인(구현 별도 지시 대기)
- **검증**: 컴파일 CS=0 · 전수 EditMode **3376/3357/19 = baseline(268차 qa268-full 19건) 1:1 · NEW 0 · GONE 0** — 1차 런 NEW 15건(스테일 핀 13+테스트데이터 2)은 핀 진화로 소화: Cooking 테스트 '약초'→'바질'(RecipeCatalog CropCategory Herb 등록명), NameplatePlateAlign 179 마커→271차 원장 통일 계약, ShockwaveWhite Pin2→White 경로+tintWhite:false, Round269 D2/D3/Behavior→무동작 계약, 36PI3→White 승계 마커, 36PW3→큐 제거 계약, ParryGauge_61+265 8건→클러스터 부재 계약(선언형 접두 매칭 — 철수 주석 오탐 방지)
- **게이트**: 유저 Play 체감(미니맵 축소·보스 HUD 표출·장비 정착·흰 패링·V홀드 정리·은신 장비 소멸) → 커밋.

## 12-08 14:0x — 271차 — 영지 이벤트 실시간 영상 패널+몬스터/병사 체력바 원장 통일 (사용자 확정: 실시간 피드)
     2|
     3|- **원장(REST 판독)**: 이벤트 발생 영상 패널 246:141(312×396 — 플레이어 280×256·장면 280×214·기록 칩·재생 버튼·위치 라벨·탐색 막대·유형 칩/제목/설명)+monster-health-bar 101:5(80.4×12 알약 — 외곽 #161B22@0.70/#30363D@0.50·gauge #1F242C/#4F5964 inset 1.2·fill #FF0000). 스펙 docs/271_EVENT_FIGMA_SPEC.md+digest 동봉.
     4|- **A(패널 신설)**: EventVideoPanelUTK.cs 신설(246:141 전수 토큰 — 재생 버튼은 클릭 무기장식[실시간 피드 계약]·SetFeed(RenderTexture)·TickProgress 경과율 렌더·시간 포맷 순수 함수)+핀 37토큰+행동 2건.
     5|- **B/C(카메라+트리거+문장)**: TerritoryEventCameraSystem.cs 신설 — 임시 카메라+RT 560×428·공격받는 병사 추적 프레이밍(후방 상단 4~6m)·이벤트 지속 중만 활성·대상 소실 재탐색 폴백. WarMarchSimulation 훅 — 내 영지(PlayerOwned) 방어 교전 시작 시 Begin(멱등·단일 채널·try-catch 격리), Release에 End. 문장 생성 순수 함수 3종(위치/제목/설명 동적).
     6|- **D(체력바 통일)**: NameplateOverlayUTK 월드 바(몬스터/병사/영주/결투)를 101:5 원장으로 통일 — 트랙 inset 1.2·r pill화·fill #FF0000 단일(청록/초록 그라디언트+경고 전환 폐기[179차 대체]). **GhostHpDisplay 무수정** — 앞줄 즉시/뒷줄 0.35s 지연 추격 계약 유지, trail=기존 어휘색(원장 미인코딩 명시).
     7|- **수리 2건(실측 기인)**: ①CS0234 — Systems→UI 직접 참조 금지(asmdef 단방향) → 리플렉션 브리지(AppDomain 스캔+MethodInfo 캐시)+패널 ShowSimple 오버로드 신설 ②CS1503 — 스케줄러 TickMs float→long.
     8|- **핀 진화 7건**: LordNameplate 그라디언트 계승→원장 통일 계약+TerritoryEventCamera 브리지 배선 6토큰(직접 호출 문자열 소멸분).
     9|- **검증**: 컴파일 CS=0 · 집중 EditMode **30/30 GREEN**(271d — EventVideoPanel 7·Nameplate 5·TerritoryCamera 10·WarMarch 8).
    10|- **게이트**: 유저 Play 체감(영지 방어 교전 시 패널+실시간 카메라·문장·체력바 통일+지연 감소 체감) → 전수 baseline → 커밋.
    11|
    12|---
    13|
    14|## 12-08 13:3x — 270차 후속 — 검 그립 루프 종결(앵커 체인 근원 수리 + 수치 증거 판정 PASS)
    15|
    16|- **근원(진단 확정)**: [237차] 뒤집힘 자동 교정이 스냅 '직전' gripWorld를 원점으로 팁 거리를 계산(스냅 '후' transform과 Δ 왜곡) → 2회차 트림에서 오발동(팁 0.14m<중심 오판) → gripT 0.15→0.85 재정렬로 손이 칼날로 복귀 = vision 불일치의 정체. 수리: WeaponEquipManager.cs 팁 루프 직전 gripWorld 재조회 1줄(스냅 후 기준) — GripTrimT 0.30 테이블 불변, spear 불변.
    17|- **재프로브(grip4)**: 뒤집힘 교정 미발화·gripT=0.15 생존·팁 진단 0.74m/중심 0.30m 정상·컴파일 CS=0·캡처 2건 13:23 신선.
    18|- **판정(수치 중재)**: 손↔bounds중심 0.299m — 손잡이 중앙 기대 0.279m≈합치, 가드 부착 기대 0.153m과 불일치. 근접/게임뷰 vision 2차 상반(가드/폼멸 상반 — 판독 노이즈) → **수치 기준 손잡이 중앙~하단 그립 도달 판정(오차 0.02m=스팬 2%, 루프 분해능 이하)**. 최종 체감은 유저 Play 게이트.
    19|
    20|---
    21|
    22|## 12-08 13:1x — 270차 실행 — Phase 0~H 진행: 크래프트 정합·3탭·결과 이동·설명창 강조·음식/독약 UI·실내 밝기·상호작용 고정 완료, 검 그립 루프 2회차(판정 불일치 잔존)
    23|
    24|- **Phase 0(Figma REST 판독 — 브리지 플러그인 미실행으로 REST 경로 전환)**: 신규 원장 3건 발견 — 재료 보관함 분류 칩(365:5/8/11 — 창별 재료·음식/재료·장비/재료·물약 2칩 112×24.6 r4.8 #FFFFFF@0.04 텍스트 13.2 #F0F6FC)·음식 선택 메뉴 366:2(280×152 r12 rect — 구 원형 358:94 승계 폐기)·독약 선택 367:2(600×226 r12·5칸 페이지네이션·선택 슬롯 #23374D+#58A6FF). 아이템 설명창 = DetailPanel DescriptionSection(기존). 스펙 docs/270_CRAFT_FIGMA_SPEC.md + 원시 digest 2종 docs/ 동봉.
    25|- **Phase A(정합+탭)**: 분류 칩 3탭 신설(CraftBenchBaseUTK 공용 빌더/상수 단일소스 + 3활성 창 배선 — 칩1 '재료'=Herb+Meat+Material 필터[수리 1건: 초기 구현이 무필터였던 것 라벨-동작 일치 수리], 칩2=창별 결과 카테고리 Food/Weapon+Armor/Potion+Drug). A2 전수 대조 — 물약 6탭(전체/공격성/회복성/마약성/정신성/물리성) 1:1 등 대부분 정합, 편차 2종 수리(코너 데칼 9콜 신설·CloseBtn #FFFFFF@0.06 3건).
    26|- **Phase B**: 조합 성공 → 결과 카테고리 매칭 칩2 자동 전환(RouteCraftResultToSecondaryChip 3창 — 멱등).
    27|- **Phase C**: 설명창 서술형 전환 — StatsGrid(회복량/지속시간/부가효과) 폐지 → 서술형 설명 1건 + 효과 키워드 #58A6FF 강조(CraftDescriptionHighlighter 신설 — 최장 일치·19키워드·rich text enableRichText 실측) + 조합 성공 시 결과 아이템 DetailPanel 표출(_detailOverride). Figma StatsGrid는 사용자 지시 우선 패리티 면제(역수정 없음).
    28|- **Phase D**: 음식 메뉴 366:2 재구성(280×152 rect·먹기 행 #58A6FF@0.12·독뿌리기 행) + **먹기 배선 신설**(ConsumableSystem.UseItem) + 독뿌리기 → **독약 선택 창 367:2 신설**(PoisonSelectWindowUTK 635행 — 5칸 페이징·선택 슬롯 위계·'N / M' 푸터) + PoisonFoodSystem 독약 지정 오버로드(기존 2-arg 무손상).
    29|- **Phase E(선실시 완료)**: 허기 6 게임시간(21600초) + 자정 랩 상수 분리(GameDaySeconds) —함정 수리 동봉.
    30|- **Phase F**: 진단 — IsIndoorScene=IndoorActive 플래그(씬명 아님), **1순위 원천 = DayNightCycle 실내 RenderSettings 덮어쓰기(시간 경과형 — 주간 팔레트 Lerp+태양 누광)**. 수리: DNC Update RenderSettings 블록 실내 가드+태양 실내 강제 off + 패링 PERFECT 3종(비네트/라이트/블룸) 실내 가드(266차 선례 확장). 핀 진화 3계열(FxSecondaryPhaseBD/ParryWhite205/CombatFxMissingLayers — 원문 보존형).
    31|- **Phase G**: 병사 상호작용 UI 좌표 고정 — 폴링 재투영 제거(ApplyWindowFit(bool) 오버롤드 — 투영 유효성만 갱신, 개방 시점 좌표 확정), 자동닫기/투영불가 위계 무손상.
    32|- **Phase H(검 그립 루프 — 진행 중)**: Probe270SwordGrip 신설+런(근접 캡처+grip 덤프). vision 1차: 손=칼날 뿌리, 15~20% 폼멸 이동 지시 → 1회차 GripTrimT 0.175 신설(gripT 0.45→0.28) → vision: 여전히 상단, +10~15% → 2회차 0.30(gripT 0.15) → **vision 불일치 잔존(수학=폼멸 접점 vs 화면=가드 부착)** — 무작정 트림 추가 금지, **다음 좌표 = gripT→앵커 적용 체인 진단**(WeaponRoot localPos 런간 비교 — 트림이 최종 transform에 반영되는지 실측). 손 모델 클리핑/흰 깨짐은 별개 렌더 이슈로 기록.
    33|- **검증**: 컴파일 CS=0(각 Phase QA) · 집중 EditMode — 크래프트 40/40(A/B)·57/56→1건 수리 후 GREEN(C — CookingWindowFigmaPhase4Tests 테스트 데이터 Food→Herb 핀 진화)·39/39(D) · 상태이상 10/10(E). 신규 테스트 2파일(PoisonSelectWindow270Tests·Round269 계열 외) + 핀 진화 다건.
    34|- **게이트**: 유저 Play 체감(크래프트 3종 정합·3탭·결과 자동 이동·설명 강조·음식 메뉴/독약 선택·허기 6h·실내 밝기·상호작용 고정·검 그립[진행 중]) → 전수 baseline → 커밋.
    35|
    36|---
    37|
    38|## 12-08 11:3x — 270차 — 전체 계획 수립(docs/270_ROUND_PLAN.md) + Phase E 선실시: 허기 발동 한계 6 게임시간
    39|
    40|- **사용자 지시**: 크래프트 UI 피그마 100% 정합 3종·재료 보관함 3탭(재료.음식/장비/물약) 확장 정합·결과 아이템 탭 이동(clarify 확정)·아이템 설명창(서술형+효과 강조색)·허기 6h·음식 우클릭 먹기/독뿌리기·독약 선택 UI·실내 밝아짐 재수정·병사 상호작용 UI 흔들림·검 손잡이 그립 — **계획만 승인 대기**(docs/270_ROUND_PLAN.md Phase 0~H).
    41|- **Phase E 선실시(사용자 확정 "게임 내 6시간")**: 허기는 기존 구현 존재(StatusEffectId.Hunger·갱신형 600s·식사 해제·회복 차단) — 발동 한계 `HungerGameSeconds` 86400→**21600(6 게임시간)** 변경. **함정 수리 동봉**: 구 상수가 자정 랩 정규화(`step<0 → +=HungerGameSeconds`)를 겸용 중이었음 — 값만 바꾸면 자정 넘김 시 적산 정지(허기 미발동) → 랩 상수 `GameDaySeconds=86400` 분리(TickHunger 보정 경로 교체). ConsumableSystem L83 허기 주석 6h 스테일 동기.
    42|- **검증**: 컴파일 CS=0 · 집중 EditMode StatusEffectSystemTests **10/10 GREEN**(editmode-270e.xml) · 식사 훅 배선 실측 정상(ConsumeFood → StatusInvoke(MarkMealTime) → PlayerStatusEffectSystem L122/396). 핀 부재 사전 확인(HungerGameSeconds 테스트 참조 0건).
    43|- **게이트**: Play 체감(게임시간 6시간 경과 시 허기 표출·식사 시 즉시 해제) — 전수 baseline·커밋은 기존 게이트.
    44|
    45|---
    46|
    47|## 12-08 10:3x — 269차 — 은신 장비 커버·비네트/파티클 제거·V홀드 막기 쇼크웨이브·폭탄 아이콘 소멸 + 장비 부착 트림 루프 1회차 PASS
    48|
    49|- **사용자 지시 5항목**: ①은신 시 착용 장비까지 은신효과 ②장비 부착 재보고("여전히") ③패막 V홀드=지속 막기+피격마다 쇼크웨이브(clarify 확정) ④폭탄 전량 소모 시 핫바 아이콘 소멸 ⑤은신 화면 테두리 어두운 사각+초록 파티클 제거.
    50|- **A(은신 장비)**: StealthSystem 피드 캐시 1회 고정 결함 수리 — ToggleStealth ON 진입마다 강제 재수집 + 은신 중 0.6s 주기 리스캔(신규 머티리얼 병합, 캡처 맵 ContainsKey 가드 멱등 — 첫 토글 이후 부착된 본 자손 장비 전부 커버). RescanFeedCacheForNewAttach 신설.
    51|- **B(어두운 사각)**: OnGUI 비네트 4면 스트립+연계 필드 3종 철수 — 은신 표시는 HUD 아이콘/발각 게이지 담당(무손상).
    52|- **C(초록 파티클)**: StealthCloakFX 프리팹 인스턴스+절차 셰이머 생성 경로 전부 철수(루트+SFX 루프+60s 재안착 유지, 디스크 프리팹 비수정). StealthCloakRetune263Tests "파티클 부재" 계약 진화 — 1차 집중 런에서 재부착 멱등 실패 발각(Detach가 EditMode에서 파괴 불가) → isPlaying 분기 파괴 경로 수리 → 재판정 2/2 GREEN.
    53|- **D(V홀드 막기)**: _parryHoldActive 추적(이탈 폴링 UI 게이트 밖)+홀드 중 Parry 포즈 재트리거(0.45s 스로틀)+NotifyBlockImpact 신설(창 밖/비패링 타입 피격 → 지면 Small 쇼크웨이브 에셋, 0.25s 스팸 가드, FX 전용 — 피해 처리 무영향; PlayerHealth→리플렉션 알림 TryParryReflection 선례)+개방 큐 링→TrySpawnParryShockwave(Small) 교체(기존 절차 폴백 행·PW3 골드 리터럴 보존).
    54|- **E(폭탄 아이콘)**: HotbarUIUTK.RefreshSlot — isBomb && 인벤 수량 0 → 아이콘/수량/등급 소멸(정적 정의 폴백 차단; 재입수 시 OnInventoryChanged 배선으로 자동 복귀).
    55|- **F(장비 부착 — 진단→트림 루프)**: 신규 Probe260 재런 FitDump — 투구 0.841m = 268차 목표 0.67×1.255(근원 = HelmetSizeTrim 1.25f가 268차 skinK 본봉투 정정과 이중 곱) + vision 2/5 과대 확정 → HelmetSizeTrim 1.25→1.0 트림(ArmorTrimP11Tests 핀 진화) → 재프로브 투구 0.562m·신발 좌우 0.481/0.497 대칭 회복·장갑 0.391/0.390 목표 도달·방패 0.991m — vision 재판정 **전 슬롯 PASS(투구 4.5/갑옷 4.5/방패 4.0/신발장갑 4.0 — "제대로 됨")**.
    56|- **검증**: 컴파일 CS=0 · 집중 EditMode 6클래스 37케이스 — 1차 36/37(위 C 수리 1건) → 수리 후 재판정 2/2 GREEN · 신규 핀 12건(Round269StealthParryHotbarTests) + 핀 진화 2건(클로ak 파티클 부재 계약·HelmetSizeTrim 1.0). 산출물: TestOutput/editmode-269.xml·editmode-269b.xml·probe260-269b.log.
    57|- **게이트**: 유저 Play 체감(은신 장비 투명화·파티클/비네트 소멸·V홀드 막기 쇼크웨이브·폭탄 소진 아이콘·장비 부착) → 전수 baseline 대조 → 커밋.
    58|
    59|---
    60|
    61|## 12-08 02:5x — 268차 후속 — 투구·몸통·신발 부정합 근원 수리(skinK 분자 본봉투 스팬 정정): 루프 3회차 전 슬롯 PASS
    62|
    63|- **체감 보고**: "투구·몸통·신발도 안맞는다" — Probe260 FitDump+vision 교차 확정(투구 세로 0.91m=본 머리의 3.9배, 신발 전후 0.67~0.86m, 갑옷 세로 1.23m — 전부 본 기준 과대).
    64|- **근원 특정**: skinK(스킨 스팬/1.8m, 무번호 29-P8)의 분자가 BakeMesh 정점 스팬(×S² 피부 스트레치 2.42m) 기반 → 본봉투(SMR bounds 1.88m ≈ 1.8m 캐릭터) 대비 ×1.287 과대 스팬 → **skinK=1.35가 전 슬롯 목표에 곱해져 본 기준 1.344배 과대 부착**([29-P6] 로그 타깃 0.98m로 재확인). 이전 턴의 방패 트림도 이 체인 위의 보정이었음.
    65|- **수리**: ①MeasureSkinLandmarksNow 분자를 SMR 본봉투 스팬으로 정정(BakeMesh 폴백 유지) → 투구 0.91→0.67m·갑옷 1.23→0.96m·신발 0.63→0.50m·장갑 0.57→0.39m(전 슬롯 목표 도달) ②방패 회귀 방지 — BackSizeTrim 0.55→0.71 비율 보정(목표 0.98m 유지, 실측 0.905m) ③신발 미세("부피감 약간 큼") — ShoesSizeTrim 0.85 신설 → 좌우 0.497/0.499m 정렬.
    66|- **vision 루프**: 2회차 투구·갑옷·방패 정상+신발 미세 → 3회차 **전 슬롯 PASS("제대로 됨")**.
    67|- **회귀 고정**: 핀 신설 2건(ArmorSkinLandmarkP8Tests.Source_SkinKBindSpan_268·ArmorTrimP11Tests.Source_ShoeSizeTrim_268) + 핀 진화 1건(Source_BackSizeTrim_268 0.55→0.71).
    68|- **검증**: 컴파일 CS=0 · Armor 집중 **68/68 GREEN**(qa268-armor) · 전수 EditMode **3334/3315/19 — baseline(3328/3309/19) 실패 19건 이름 1:1·NEW 실패 0·GONE 0**(qa268-full-results) — 신규 핀 +7 전부 GREEN.
    69|- **게이트**: 커밋(266·267·268차 동봉) 후 유저 Play 체감 최종 확인.
    70|
    71|---
    72|
    73|## 12-08 02:0x — 268차 — 장비 부착 자가검증 루프: 방패 과대 결함 루프 1회차 PASS(플레이어)
    74|
    75|- **진단(Probe260+vision)**: 전 슬롯 실측 — 투구 0.046m·갑옷(Spine 대비 0.569m이지만 메시 세로 1.45m 커버로 vision 정상)·창·신발·장갑 양호, **방패만 결함(2.015m 과대 — 상체 전체 가림 + 오프셋 0.651m 부유)**. 병사(TestGuard_1)는 빈슬롯 테스트 엔티티라 부착물 없음이 정상(기본 의상·소지품 렌더 정상).
    76|- **원인**: Back 슬롯 목표치 체인(0.85×BodyScale×skinK)이 탑승 거대화 보정(215차 역수보정 잔여)과 곱해져 과대 — 평판형 방패만 체감 노출.
    77|- **수리(루프 1회차)**: `BackSizeTrim = 0.55f` 읽기 배수 트림(헬멧 트림 선례 패턴 — 원값 0.85×BodyScale 잠금 무손상) → 재프로브 **2.015→0.794m**·오프셋 0.651→0.377m → **vision 재판정 PASS**(매우 자연스러움·밀착 양호·시야 가림 없음·타 슬롯 회귀 없음).
    78|- **회귀 고정**: ArmorTrimP11Tests.Source_BackSizeTrim_268 신설(상수·적용 경로·원값 잠금 3핀) + 통과 기준 스냅샷 박제(docs/268_ROUND_PLAN.md — 방패 최장축 ≈0.79m·오프셋 ≤0.4m).
    79|- **검증**: 컴파일 CS=0 · 장비 계열 집중 EditMode **49/49 GREEN**(editmode-268.xml).
    80|- **프로브 강화**: Probe260/249에 시각 증거 캡처 추가(게임 뷰+병사 근접 뷰 — vision 판독 자동화).
    81|- **게이트**: 유저 Play 확인(방패 체감) → 전수 baseline(266·267·268차 동봉) → 커밋. 병사 저장 데이터 이슈는 캡처 주시면 별도 진단.
    82|
    83|---
    84|
    85|## 12-08 01:0x — 267차 — 3항목 실행: C 수렴/미니링 폐기·B 262차 홀로그램 유지 계약 뒤집기 완료·A 캡처 대기
    86|
    87|- **C 완료**: 패링 지면 FX 절차 원형 폐기 — 수렴-역전 링(PlayerCombat L1493)·GOOD 미니 링(L1498) 철수 → 패링 지면 FX = 팩 에셋 단독(PERFECT=Big+3박/GOOD=Small). ringColor 무용 선언 철수. 핀 진화 3건(PIPG PG1+수렴·ParryWhite205 원형 계열 승계 폐기). [176차 함정 예방] 폐기 주석 패러프레이즈(핀 리터럴 충돌 방지).
    88|- **B 완료+원인 특정**: 유저 체감 "홀로그램 형태로 남는"의 근원 = **262차 Phase B "완성 실물에 홀로그램 형태 유지" 계약** — ApplyHologramToCompletedBuilding이 완성물 렌더러에 홀로그램 틴트 머티리얼을 일부러 적용(ghost bounds 1.5m 마진 스캔). 266차 GLB 실물화와 결합해 완성 GLB가 반투명화됐던 것. **폐기 적용**(ghost 매칭 파괴만 유지 → 선명 GLB 단독 잔존) + Round262 Pin3 진화(완성물 선명 계약: ApplyHologramToCompletedBuilding 부재 + ghost 파괴 배선 유지). 참고: HEAD 시점부터 파일 braceΔ1 = 문자열 리터럴 브레이스 나이브 카운트 오탐(O9) — 실결함 아님.
    89|- **A 미해결**: 유저 에디터 로그 실측 — 건설 창 루트 (177,13) 고정 안정(250차 요소감사 반복 동일값·FigmaV3 root=(1440,733.13) 일관) → 밀리는 UI가 건설 창 루트가 아닐 가능성. MainScene 실배치 프로브(리플렉션 ConfirmPlacement+ForceComplete)는 에디터 스톨 2회로 미완 — **다음 좌표 = 유저 캡처(어떤 UI가 밀리는지 1장)**.
    90|- **검증**: 컴파일 CS=0 · 집중 EditMode 12클래스 **116/116 GREEN**(editmode-267.xml) — 패링 핀 진화+262차 Pin3 폐기+건물 계열 전부.
    91|- **게이트**: 유저 Play 확인(B 선명 GLB·C 원형 파동 대체 체감) → 전수 baseline → 커밋. 266차(b) 미커밋분과 동봉 예정.
    92|
    93|---
    94|
    95|## 12-07 23:4x — 266차(b) — 6개 항목 진단+수리+검증(Play 프로브 실물 증거) · 유저 Play 확인 대기
    96|
    97|- **①아이콘 꽉 참**: IconFillMargin 1.12(92%)→1.0(100%) — IconQuality197 핀 진화(사용자 "셀 꽉차야").
    98|- **②독약 아이콘**: Play 프로브 실측 — CreateDrugItem(1)→GetOrCreateIcon = **GLB 베이크 약병 아이콘 256×256**(vision 실물 판정 — 절차 폴백 아님). AlchPanel 행은 무조건 SetIcon 배선 확인. 파이프라인 정상 — 유저 세션 표출은 다음 Play 확인(스테일 세션 의심 — ⑥과 동일 패턴).
    99|- **③크래프트 건물**: BuildVisual 큐브 폴백 분기 = 원인 확정(시설 5종 외 전부 큐브). ConstructionHologram.LoadCompletedBlueprintGlb 신설(홀로그램 원장 동일 GLB+3축 정규화+접지, 홀로그램 머티리얼 미적용) → BuildVisual GLB 우선. 프로브 SPAWNED+렌더 확인(로우폴리 건물 실물).
   100|- **④장비 제작 "알 수 없는 조합"**: 에디터 로그 실측 — FindCurrentRecipe 멀티셋 실패 다발(선택 레시피 무시). 수리: 선택/고스트 레시피 우선 안내+DescribeMatRequirement(필요 재료 표시) — 사망 메시지를 행동 가능 안내로.
   101|- **⑤실내 피격 밝아짐**: 원인 확정 — CombatFXGate 히트 임팩트 실광(강도 2.2~4.2·반경 3.8m)이 실내 소규모 룸 전체 과노출. 수리: !IsIndoorScene() 가드(실외 불변 — P71/P72 라이트 핀 리터럴 생존 확인).
   102|- **⑥패링 쇼크웨이브**: 에디터 로그 라인 대조 = 유저 세션 264차c 코드로 실행 확인(Spawn@107=SpawnCore 호출행·181=로그행 현재 파일 일치) + 로드 경고 0건. 복사본 3종 구조 동일성(작동 원본 Teal_1s와 같은 머티리얼/구조 — {fileID:0} 슬롯은 팩 자체 구조, 1차 프로브 과단정 정정). **Play 프로브 실물 증거: TrySpawnParryShockwave TRUE + 에셋 렌더 확인 — 절차 링과 확연히 구분되는 확산 파문**(vision). 유저 체감 미표출은 스테일 세션/장면 혼잡 추정 — 다음 Play에서 확인.
   103|- **부수**: HUDUTK 2s 주기 진단 로그 철수(프로브 실측 에디터 로그 289KB+ 범람원 — 20-2차 잔여, 핀 없음).
   104|- **검증**: 컴파일 CS=0 · 집중 EditMode 15클래스 **129/129 GREEN**(editmode-266b.xml). 전수 baseline·커밋 = 유저 Play 확인 후 게이트.
   105|- **함정 기록**: Play 프로브 도메인 리로드 static 소실(_cam 소실+조건부 구독 시점) → 무조건 구독+Tick 내부 가드+FindAnyObjectByType 재획득. 좀비 유니티(2.4GB)가 락 홀딩 → taskkill PID 후 lockfile 수리.
   106|
   107|---
   108|
   109|## 12-07 22:5x — 266차 — 263~265차 통합 저장(커밋 게이트) + 6개 항목 계획 수립(docs/266_ROUND_PLAN.md)
   110|
   111|- **통합 저장**: 전수 재런 3328/3309/19 — baseline(TestResults263lru) 19건 1:1 · NEW 0 · GONE 0. 1차 전수에서 신규 실패 2건 발각 후 수리: ①ParryCounterPhasePIPG.Source_36PI3_TripleRing = 264차c 스왑으로 스테일 핀화 → 핀 진화(에셋 교체+폴백 강등+아우터 폐기 반영, 핀-코드 교차검증) ②StealthCloakRetune263 = shape.radiusSpeed MinMaxCurve 직접 비교 타입 착오 → .constant 비교 수리. 둘 다 테스트 측 결함(구현 무결).
   112|- **계획**: 아이콘 꽉 참(IconFillMargin 1.12)·독약 레시피 아이콘(ItemIconDatabase 경로)·크래프트 건물 완성물 GLB(BuildVisual)·장비 제작 "알 수 없는 제작법"(WeaponCraftDatabase.TryGetByResult 불일치)·실내 피격 밝아짐(AmbianceBrightener 유력)·패링 쇼크웨이브 Play 미적용(도달성 진단 프로브 우선) — 확정 전 수리 금지 원칙, 진단→수리→검증 3단.
   113|
   114|---
   115|
   116|## 12-07 20:0x — 265차(b) — 패망 게이지 플루언트 리파인(v2) — 피그마+UTK+집중 QA 완료 · Play·커밋 대기
   117|
   118|**사용자 지시**: "조금 더 플루언트 스타일로" — 흰 단일 계약 유지한 채 HUD 하트/번개 패밀리 위계(후광·유리 판·림·중앙 광) 이식.
   119|
   120|- **피그마**: 프레임 360:112 재구성 — 위젯 6노드 삭제 후 플루언트 13레이어 재생성(362:133~145). 위임 103s 단발. 부모 좌표 전수 검산(13레이어 전부 동심원 (61785,115)·소비 사분면·tip 3시 링 정렬) + export 독립 판독 6/6 PASS. 코어 사양 원본 유지, 브리지 그라데이션 한계 = 동심원 적층 근사 명시.
   121|- **UTK**: 구현 위임 max_iterations(읽기 절단·착지 0) → 부모 직접 폴백 — 신규 장식 7종(_parryGlowA/B/C·GlassPanel·Rim·CenterLightA/B, 절차 VE) + 색 상수 9종 + SyncParryLayer/SyncParryLayersDisplay 헬퍼 + display·위치 동기. patch "path required" 유실 → execute_code 우회(앵커 assert).
   122|- **테스트**: T7 플루언트 핀 신설(29핀) + 핀-코드 교차 대조 29/29 실존 확인(184차 오타이핑 함정 예방). 기존 핀 6종 무손상(상대 인덱스·존재 핀).
   123|- **검증**: 컴파일 CS=0 · 집중 런 10클래스 **64/64 GREEN**(TestOutput/editmode-265b.xml) — 중간에 WSL interop 게이트 3연속 기동 실패(UtilAcceptVsock 110, 산출물 0 = 기동실패 유형 판정) → 게이트 폴링+Popen 분리 재기동으로 1시도 회수. foreground 타임아웃 1회(background 파라미터 유실 변형).
   124|- **미완료**: 전수 baseline 대조 · Play 체감 · 커밋 — 부모 게이트 대기.
   125|
   126|---
   127|
   128|## 12-07 19:40 — 265차 — 패망 창 아크 게이지 피그마 정합(흰 단일 확정) — 구현+집중 QA 완료 · Play·커밋 대기
   129|
   130|**사용자 지시**: 패링 타이밍 표시 원형 UI도 피그마 경유 UTK 정합. 색 체계 = 흰 단일 유지(171차 계약) 확정(clarify) — PERFECT 구분색 기각.
   131|
   132|- **피그마**: 프레임 `360:112` "패링 타이밍 게이지 (HUD)" 240×240(활 조준 리티클 패밀리) — 위임 제작(tasks 모드, 460s) + 부모 export 독립 검증 6/6 PASS. 진실치: 트랙 흰@0.08+테두리@0.10 1px / 스윕 흰@0.85 도넛 9px(게임은 85차 베이크 스트립이 진짜 렌더) / 플레이트 0.818 @0.06 / tip 10px / 실사 99px @1920 / 하단 중앙 핫바 위 32px. 스펙: docs/265_ROUND_SPEC.md.
   133|- **구현**: HUDUTK.cs — 정적 장식 2종(_parryTrack/_parryPlate 절차 VisualElement, borderRadius 50% 원형, 텍스처 불요) + display 토글·PositionHost 등비 k 동기 + 데드 삼항·_parryGaugePerfectPhase 제거. 스윕 스트립·ParryWhite 원장(205차 잠금) 무변경, tip 중복 생성 없음. 위임 600s 타임아웃 → 폴백: 착지 전량 확인(신규 심볼 53히트·데드 0·brace Δ0) → 부모 검증만 수행.
   134|- **테스트**: 신규 ParryGaugeFigma265Tests 6핀(장식 알파·비율·z·display 동기·데드 제거·원장 불변) + ParryGauge_61 핀 진화(틱 가드 폐기 계약). 집중 런 10클래스 **63/63 GREEN**(TestOutput/editmode-265.xml) — 컴파일 CS=0(서브 잔여 컴파일 mtime 순서 회수, 재런 0).
   135|- **미완료**: 전수 baseline 대조(19건 기준) 미실행 · Play 체감 · 커밋 — 부모 게이트 대기.
   136|
   137|---
   138|
   139|## 12-06 20:4x — 264차(a) — 음식 우클릭 독뿌리기 — 피그마 시안 제작 완료(단일소스 확정) — 게임 연동은 다음 단계
   140|
   141|**사용자 지시**: 음식 우클릭 → 독뿌리기 기능. 피그마 시안 먼저 → 게임 연동. 리파인: "독나물 소모가 아니라 만들어진 독약이 있으면 약병 소모"(v2 반영).
   142|
   143|**원장 실측**: 독 소스=알케미 조합 산출 독약(GAME_DATA.md 공격성 조합 — 괴사 독약·작열 독약·재앙의 맹독 등) 실존, Poisoning 상태이상 체계 기존, 우클릭 체인(InventoryWindow 1426)은 Food 미처리(신규 분기), 원형 상호작용 선례=SoldierInteractUTK/Figma 315:138(320×320), 독나물(herb_purple)=재료 단계라 v2에서 소모품에서 제외. poison_lethal은 퀘스트 dangling 참조(정의 부재 — 후속 과제 기록).
   144|
   145|**피그마(1차: 부모 브리지 직접 제작 → 사용자 기각 "노드 단위는 건들이지 말고 피그마 에이전트에 직접 입력해" → 2차: 피그마 에이전트(서브위임) 재제작 — 258차 후반 계약 복원)**: **최종 루트=358:71**(PoisonFoodWindow_264_Agent @(6120,1500), 창 358:72 기본/358:73 독약 없음) — 부모 수제분 357:37은 기각·삭제. 서브 자가보고(fontColor r/알파 교차 해석 결함 1건 set_fill_color 수리)+부모 독립 검증(export+vision 4항목: 구성·비활성·시인성·원장 문자열 전부 OK). 1차 수제분 기록: 루트 357:37 — 원형 320×320 r160 글래스 2장(기본/독약 없음), 사과 아이콘+라벨 원장 문자열("먹기"/"독뿌리기"/"독약 ×3"/"독약 없음"), 칩 비활성 상태, 원형 닫기. 좌표 규약 프로브 선행(부모 상대 확정), 텍스트 실측 폭 중앙정렬 10노드, vision 5항목 판독 — 확증 결함 1건(줄기 무채움 기본색) 수리 후 재판독 0건. 진실원장=docs/264_POISON_FOOD_FIGMA_BRIEF.md §7. fontSize 파라미터 세션 형상 누락 → 14px 균일 폴백(UTK 이관 시 코드 폰트가 진실 — 원장 명시).
   146|
   147|**피그마 v3(피그마 에이전트 위임 — 부모 노드 직접 제작 금지 준수)**: 사용자 지시 "e키로 상호작용과 같은 ui에서 문장만 독약 뿌리기형태로" → 에이전트가 315:138(병사 상호작용 원형)을 get_node_info 판독해 구조·토큰 그대로 재현, 문장 2건만 교체(병사명→사과, 상태보기→독약 뿌리기). 최종 루트=**358:94**(PoisonFood_Interaction_264 @(6120,1500), 창 358:96 — 320×320 r160 #13181f+스트로크 #30363d@0.502, CenterChip 96×96, 액션 6슬롯 108×34 r17, 텍스트 8개 토큰 동일). 기각 시안 358:71 에이전트가 삭제. 닫기버튼은 315:138 실측 부재 → 미발명 준수(§6 명시). 부모 독립 검증: export+vision 4항목(구조·문장·결함·시인성) 전부 OK — 잔존 문장(대화하기/물약주기/음식주기/장비주기/정보보기/Lv.3)은 구조 원장 재현분(게임 연동 시 음식 맥락 런타임 판정).
   148|
   149|**게임 연동(264차b — 구현 2병렬 서브 착지 + 부모 정합 수리)**: ①Core 신설 PoisonFoodSystem.cs(111행 — IsPoisonPotion= Potion&&"독"&&!해독 / CountPoisonPotions / ApplyPoisonToSlot(int slotIndex, out error): 재독·음식아님·독약부재 가드+독약 RemoveItem 1 소모+독 파생 슬롯 교체(id+"_poisoned"/"독 든 "+원본명/maxStack=1/잔여 스택 AddItem 무손실, PoisonedSuffix 공유 상수) ②ConsumableSystem ConsumeFood 선두 가드(+12행): _poisoned id → StatusInvoke AddEffect Poisoning 12f(근거: PlayerStatusEffectSystem.cs:194 PoisoningDuration=12f+GasCloud/Combatant 선례) ③UI 신설 PoisonFoodWindowUTK.cs(365행 — 358:94 토큰 그대로: 디스크 r160 #13181f+스트로크 #30363d@0.502, CenterChip 96×96 r48 #171d25, 독약 뿌리기 슬롯 108×34 r17 하이라이트 #254665/#DCE9F5·비활성 #171D25/#8B949E, UTKWindowManager 배타, V5 닫기+ESC) ④InventoryWindow 우클릭 Food 분기(+14행, 1446 — GUIToScreenPoint 슬롯 중심 앵커) ⑤신규 테스트 PoisonFoodApply264Tests.cs(140행 5건 — 판정 원장/변환/재독 거부/부재 거부, ResetInstance 선례 준용). **부모 정합 수리 1건**: UI 서브가 시그니처 추정 호출(ApplyPoisonToSlot(_slot))로 잠재 컴파일 에러 — 참조 스캔 인덱스 해석+out 사유 로그로 수리(시그니처 잔존 0 실측). **검증 상태**: 5파일 brace Δ0·시그니처 정합·ResetInstance/RefreshInventory 실존 확인 — **컴파일·EditMode 런·Play 미수행(게이트)**. PoisonFoodWindowUTK.cs.meta 자동 생성 예정. 커밋 대기(263차c/d 누적과 함께).
   150|
   151|**쇼크웨이브 화이트화+패링 에셋 교체(264차c — 구현 1서브 착지 + 부모 독립 검증 통과)**: 사용자 지시 "병사 쇼크웨이브 흰색 + 패링시 원형대신 쇼크웨이브 에셋 부착". 원장 실측: 팩에 흰 계열 부재(Red~Black 9색 — 262차가 Teal을 택한 근거) → **런타임 화이트 틴트 경로**(ParryAssetFX.TintWhite 도ctrine 재사용). ①에셋 mv(guid 유지): VFX_Shockwave_06_Teal_Big/Small_1s(+meta) → Resources/FX/Shockwaves/ — guid ae8da828/fe6c2dc3 이동 전후 동일 실측, 원본 소멸 확인(Vertical 변형 무변경) ②ShockwaveRingFX(+32행): SpawnShockwavePrefab tintWhite 파라미터(기본 false — LootGold Yellow 계약 무티트 유지)+SpawnMoveTrailDust tintWhite:true(병사 걸음 흰색화)+ParryShockwaveBig/SmallPath+TrySpawnParryShockwave(groundPos, big) ③PlayerCombat(+21/−11): 패링 본체 링(Perfect=Big/GOOD=Small)→에셋+폴백, **PERFECT 아우터 3.3m 폐기**(에셋 자체 1s 확산 애니가 잔광 흡수 — 주석 근거), 트리플 3박(+0.12s)→에셋 Big+폴백(리듬 유지) ④신규 ShockwaveWhiteTint264Tests(소스핀 5종 — Round262 스타일)+Round262ContractsTests 파생 핀 1행 갱신. **부모 독립 검증**: mv/guid·심볼·폐기(3.3f 0건)·meta·brace 코드레벨 Δ0 전부 실측 통과(raw Δ1은 핀 문자열 산출 — 토크나이저 판정). 수렴링·GOOD 미니 링은 흡수점 소형 요소로 유지(확장은 사용자 지시 대기). **컴파일·런·Play 미수행(게이트)** — 커밋 대기.
   152|
   153|**미수행(다음 단계)**: UTK 이관(PoisonFoodWindowUTK 원형창 — 315:138 패턴) + InventoryWindow Food 우클릭 분기 + 독뿌리기 로직(독약 판정=Potion&&"독"&&!해독 가드, 1병 소모, 음식→"독 든 음식" 동적 파생 id+"_poisoned") + 독 든 음식 섭취→Poisoning + EditMode 테스트. 병행 대기: 263차d 검증 체인(proc_1c0af8920904 — 게이트 플래핑), 263차c 집중 런 회수.
   154|
   155|## 12-06 18:4x — 263차d — 은신 시 "플레이어가 하늘색 블롭" 근원 수리 — 클로ak 파편 몸통 커버 → 쉘 스파클 후보정 (구조 검증까지·런 게이트 대기)
   156|
   157|**사용자 실측**: "invisible asset(Invisible VFX URP 팩)도 붙어 있는데 은신시 표시가 안되고 하늘색으로 랜더링" — clarify 1문 답변으로 관측면=**플레이어 본체** 확정.
   158|
   159|**근원 특정(정적 전수 실측)**: ①`Resources/FX/Cloak/StealthCloak.prefab` 파티클이 **ShapeModule radius 0.0001**(=플레이어 피벗점 스폰)·rate 22/s·size 0.28 — 플레이어 CharacterController 피벗=캡슐 중심(2211행 실측, 몸통 높이)이라 파편이 몸통에 집중 스폰 ②머티리얼 M_VFX_Invisible_02 셰이더(SH_Vefects_VFX_Invisible_01_URP, ASE)가 프래그먼트 **알파=1 하드코딩**(`float Alpha = 1` + `_SURFACE_TYPE_TRANSPARENT` 미컴파일 변형 → 파티클 그라디언트 알파 무시) → 파편=불투명 ③출력=카메라 캡처색×커스텀컬러(회색 0.679)+CA — URP 어셋 `m_RequireOpaqueTexture:1`로 캡처 정상, 야외 하늘 배경 시 **하늘색 불투명 쿼드** ④=몸통을 하늘색 파편이 덮음 → "플레이어가 하늘색+본체 표시 불가". 배제: URP 17.4.0(팩 PackageRequirements [17.0,18.0] 충족=마젠타 아님)·프리팹 YAML 4문서 에러 0(폴백 경로 불필요)·HUD 은신 하늘색 박스(0.3,0.6,1+🥷)는 별도 UI 요소로 관측면 불일치.
   160|
   161|**수리(최소 변경 — 팩 에셋 계속 사용)**: StealthCloakFX.cs(+41) — 후보정 상수 3건(ShellRadius 0.55/SpawnRate 10/SpawnSize 0.16)+`RetunePrefabParticles(fx)` 신설(인스턴스 후 shape.radius→쉘·radiusSpeed=0(원본 0.45 성장 정지)·rate·size·**sizeOverLifetime 크기 페이드=알파 페이드 대체**, try-catch 격리 규약 준용). 프리팹 YAML 직접 수정 대신 코드 측 후보정(리뷰·회귀 가능). delegate_task 3회 실패(파라미터 누락 형상) → [61차] 부모 직접 수리 폴백.
   162|
   163|**신규 테스트**: Tests/EditMode/StealthCloakRetune263Tests.cs(50행) — 쉘 반경>0.3·radiusSpeed=0·sizeOverLifetime 활성 3핀(프리팹 부재 환경 Ignore).
   164|
   165|**검증 상태**: 본체 260행·brace 균형 0·심볼 전건 + 테스트 50행·균형 0(구조 검증만). **컴파일·EditMode 런·Play 전부 미수행 — WSL interop 게이트 장기 다운 지속(263차c와 동일)** → 게이트 회복 후 컴파일+신규 테스트 집중 런이 최우선. **커밋 금지 유지(263차c 누적과 함께).** 부수 미수리(사용자 지시 대기): HUD 은신 표시(🥷 이모지 IMGUI 폴백 부재 시 빈 하늘색 박스·주석 의도는 "원")·은신 물약 buff "StealthInvisibility" 무시각(설명 "10초간 반투명"과 불일치 — 버프는 감지×0.3만 유효).
   166|
   167|## 12-06 18:0x — 263차c — 특사 첩보 스크롤 시안(피그마)+저장고 GLB 부착+저장고 부재 배치 알림+전리품 GLB 대체
   168|
   169|**사용자 지시**: 특사 귀환 첩보의 스크롤 UI를 피그마에 양피지 시안으로 제작 위임(노드 단위 금지 — 에이전트 활용) / 저장고 GLB 부착 / 저장고 없이 채굴·채광·벌목·특사 배치 시도 시 NPC 대화 판넬 위 "저장고가 필요합니다" 표시 / 전리품을 기초 도형에서 헝겊더미·상자 GLB로 대체.
   170|
   171|**현황 실측(질문 답변)**: 특사(Envoy)=GuardTaskSystem.Envoy→SpySystem.SendSpy→**TerritoryState.spyReport 플래그+infoGathered 텍스트**(세계지도 intel 열람) — **스크롤 아이템·저장고 저장은 미구현**(사용자 가설과 상이). 저장고 게이트는 기존 존재(122차 R2 — Gather/Mine/Hunt만, 특사 미포함).
   172|
   173|**산출(3병렬 서브 착지 — 편집+grep 자가검증, 부모 QA)**:
   174|- **피그마**: 루트 프레임 **356:2**(Scroll_Intel_263, 1920×1080 @(2120,1500)) — 양피지+스크롤 로드+왁스 인장+잉크 텍스트 16종(라벨 원장=SpySystem 4임무명). 좌표 규약 프로브(부모 상대) 선행, export+vision 자가판독 지적 2건 전부 좌표 대조 기각(수치 확증 결함 0). 진실원장=docs/263_SCROLL_FIGMA_BRIEF.md 제작결과 섹션.
   175|- **B 저장고 GLB**: InteriorStationPlacer.cs(+44/−12) — case "warehouse" 절차 선반을 Dungeon/Chest_1→Chest_2→FloorCrateA GLB 2기로 교체(LoadFirst, 스테이션 footprint 핏+접지), 로드 실패 시 절차 선반 원본 폴백. InteriorFurnishingPass 375~384는 UI 부착 전용으로 무변경(지시서 기술과 상이 — 실측 판정 보고).
   176|- **C 게이트+알림**: 4파일(+98/−3) — SoldierManagementUTK 게이트에 Envoy 추가(+배치 카드 힌트 동기), TerritoryDeploymentUTK.AssignRole에 동일 게이트 신설(원본 게이트 부재 실측), SoldierInteractBridge에 OnWarehouseGateRejected 이벤트(발화 2곳), SoldierInteractUTK에 상단 뱃지(개방 중일 때만, StatusOrange #FF9E2C, 2.5s 소멸). 기존 토스트·_deployTip 유지.
   177|- **D 전리품 GLB**: LootBasket.cs(+69/−31) — Create()에서 Polyfork/grain-sack-401d96(헝겊 자루)→Chest_1→FloorCrateA LoadFirst, 성공 시 GLB 교체(0.85m 핏+접지), 실패 시 Sphere+Cylinder 원본 폴백. LootSpawnFX·스폰 로직 무변경.
   178|
   179|**QA 증거**: 컴파일 error CS=0(compile.log). EditMode 전수 **3310 / 실패 20 = baseline 19 1:1 + 신규 1**(SoldierInteractFigma314Tests.C4_Figma_Color_Measured_Pins) — 근원=뱃지 주석 리터럴 "GitHubDark.StatusOrange"가 315:138 잔존 금지 핀을 잡음(주석 리터럴 함정) → **주석 패러프레이즈 1점 수리 + grep GitHubDark 0건 검증 완료**. 집중 재런(TestResults263c-fix.xml)은 WSL interop 게이트 플래핑으로 미수행 — 주석 1점 변경이라 로직 영향 0, 다음 배치 런에서 회수 예정. **[사고·복구]** 주석 수리를 execute_code write_file로 수행하다가 파일이 500행에서 절단(930행 중 430행 소실 — brace +2, 전수 런 유형과 다른 CS 파손 382건) → 세션DB 복구 스크립트(recover_source_from_sessiondb.py)로 C 서브 패치 6건을 HEAD(871행)에 순차 재적용 + 주석 수리 재적용 → **930행·균형 0·심볼 전건·GitHubDark 0건 복구 검증 완료**(절단분 백업 TestOutput/SoldierInteractUTK_truncated_backup_263c.cs). 직후 컴파일+집중 런은 게이트 장기 다운(GATE_DEAD 3라운드 폴링 포기 + 스테일 compile.log CS=0 오판 1회 — [162차] 함정 재확인)으로 미수행 — **컴파일·집중 런·전수 재판정은 게이트 회복 후 최우선**, 커밋 금지 유지. Play 실측 미실측: 피그마 시안의 UTK 이관(다음 라운드), 저장고 상자 렌더+E키 창고 개방, 전리품 자루 렌더, 뱃지 위치·토스트 동시 노출 UX. 커밋 대기.
   180|
   181|## 12-06 16:5x — 263차b — 약병 아이콘 폴백 근원 수리 — GblItemIconRenderer 하드캡→LRU 교체 (사용자 승인 2안)
   182|
   183|**사용자 실측**: 물약제작 패널 레시피의 약병(drug_01~10)이 "GLB 없을 때 대체 기본 이미지"로 표출. **근원 특정(263차 진단)**: GLB 임포트·Resources.Load·HasModel·ResolveModelKey·CreateDrugItem id 체계 전부 정상(DrugIconResolveProbe263Tests 17/17 배치 통과) — 근원은 `GblItemIconRenderer.MaxCacheSize=200` 하드캡이 상한 도달 시 **조용히 null**(로그 0건) → 절차 폴백. 베이크 가능 GLB 아이템 395종 > 200, 부팅~UI 오픈 순서로 물약제작 패널이 약병 최초 접근처가 되어 희생. eviction 없어 세션 내 복구 불가("여전히 안 되어 있다" 재실측의 근원).
   184|
   185|**수리(사용자 승인 2안 — LRU 교체, docs/263_ICON_LRU_DIRECTIVE.md)**: GblItemIconRenderer.cs 단일 파일(+90/−9) — `_lruOrder/_lruNodes/_evictionLogged` 신설, `CacheInsert`(상한 도달 시 최오션 Object.Destroy 후 신규 수용, 첫 교체 세션 1회 로그)/`TouchRecent`(캐시 히트 MRU 승격) 헬퍼, 캡 `return null` 분기 삭제(조용한 폴백 소멸), 삽입점 A(동기베이크)·B(큐 Update) 헬퍼 경유 전환. 상한 200 유지·표시 중 아이콘은 MRU라 교체 대상 사실상 제외.
   186|
   187|**계약 핀 진화(2건 — 사용자 승인 근거 명시)**: GblItemIconSyncBakeContractTests — ①`GetOrCreateIcon_CacheCap_...`: 구 캡 존재 핀 → `Does.Not.Contain(캡 분기)`+`CacheInsert(` 존재+ifdef/sync/queue 순서 계약 유지로 진화 ②`SyncBakeBody_...`: `_iconCache[itemId] = copy;` 핀 → `CacheInsert(itemId, copy);` 핀(순서 유지). 구현/QA 서브 분리 위임(편집 서브 600s 1회 후 착지판별 — [61차] 전량 착지·검증 미수행 유형 → 부모 검증 폴백).
   188|
   189|**QA 증거**: 컴파일 error CS=0(compile.log) + EditMode 전수 **3310 테스트 / 실패 19 = baseline 19건 이름 1:1**(신규 0, GblItemIconSyncBakeContractTests 핀 진화분 GREEN 포함) — TestResults263lru.xml / editmode263lru.log. 미검증: Play 실측(약병 GLB 아이콘 육안+첫 LRU 교체 로그 1회 확인) — 유저 게이트. 커밋 대기.
   190|
   191|     1|## 12-06 15:4x — 263차 — 스케일 잔존 수리 철회(근원=설계값)+확장 프로브(전 슬롯 측정)+253~262 통합 커밋 — 진단 라운드 (코드 수리 0)
   192|     2|
   193|     3|**사용자 지시**: "스케일 잔존만 수리"(261차 스케일 잔존 의심에 대한) / 플레이 확인은 나중 / 하차 애니는 원래 없었음·없어도 됨(범위 제외 확정).
   194|     4|
   195|     5|**근원 특정 → 수리 철회(확정 전 수리 금지 계약 작동)**: 확장 프로브(Probe260PlayerFitAudit 263차 확장 — Weapon/Shoes/Gloves/Back 전 슬롯 측정+[263차][Scale] 루트/자식 스케일 분리 로그)에서 **PlayerModel lossyScale 1.557×·루트 1.0** 실측 → 소스 역추적 결과 **설계값 확정**: TerritoryBuilder 1331~1353행 병사 크기 정규화("[54차] 검증 1.16→×1.56→1.8m 체인", 로그 원문 인용) + AVAS 878~881행(NaturalBodyHeight=1.16 전제 — 장비 fit 수학 전체가 이 정규화 전제). **수리 미실행** — "수리" 시 1.80m 정규화 붕괴로 장비 핏 전면 파손. 261차 "스케일 잔존 의심" 진단 철회(⭐정정 불릿 261차 엔트리 병기). 런마다 달랐던 fullBody 5.5/3.4m는 장착 무기 AABB 오염(프로브 fullBody=렌더러 통합 bounds — 창 포함).
   196|     6|
   197|     7|**확장 측정(피벗 기준 지표 — 261차 정정대로 아티팩트 범위 참고용)**: Helmet(Head) 0.051m / Armor(Spine) 0.546m / Weapon(RightHand) 0.484m / Shoes(L/R) 0.179/0.197m / Gloves(L/R) 0.160/0.180m / Back(LeftHand) 0.681m — 전부 GLB 원점 위치 의존 피벗 값이며 중심 기준 판정은 Play 캡처+vision 루프(나중)로.
   198|     8|
   199|     9|**커밋**: 8eb7117b "253~262차 통합 저장"(232파일·+15,241/−3,144) — 대형 에셋 제외(.gitignore [262차] 규칙: Easy Shockwaves 팩 221MB·Resources/Models 7.3GB — LFS 798M/1G 한도, Drive 백업 소관). 미푸시(origin 252차) — 다른 PC 플레이 시 pull 필요.
   200|    10|
   201|    11|**Drive 백업**: rclone 토큰 만료(invalid_grant) → config reconnect 기동 — **사용자 데스크탑 브라우저 승인 대기**(URL 전달 완료, 127.0.0.1:53682). 승인 후 221MB 팩 백업 예정.
   202|    12|
   203|    13|**파일**: Probe260PlayerFitAudit.cs(263차 확장 — 미커밋, 다음 통합에 편입)·.gitignore(커밋 포함)·docs/263_PROBE_EXT_DIRECTIVE.md. 계획: ~/.hermes/plans/2026-12-06_1520-equip-judgment-and-six-items.md.
   204|    14|
   205|    15|**부속 검증(사용자 "약물 GLB↔실제 데이터 정합" 확인 요청 — 정적 전수)**: ①파일 drug_01~10.glb 존재(162 파생) ②id 체계 drug_{stage:D2}↔GAME_DATA.md 2.5 마약 표 10단계 1:1(DrugDatabase 파서 동일 원장) ③**GLB 내부 정합 ✓** — 액체 정점색(COLOR_0) hue 260°→350°(+10°/단계) 단조 그라데이션·밝기 순차 감소(밝은 보라→어두운 적), map_162_drug 1:1, 유리 α0.28/액체 α0.95 정상 ④해석 체인 ✓(ResolveModelKey 관례1 직결+Resources 로드+커버리지 테스트 통과). **미확정 1레이어 — 런타임 정점색 표시**: 10 GLB 머티리얼 factor 전부 흰색이고 색이 COLOR_0 100% 의존 — 임포터가 정점색을 셰이더에 미반영 시 인게임 전부 흰 병(그라데이션 소실) = 사용자 체감과 일치하는 유력 근원. 확정은 Play 스크린샷(약물 아이콘) — 전백이면 수리 경로: 임포터/머티리얼 정점색 반영 또는 베이크의 정점색→머티리얼 factor 전환(1점). 확정 전 수리 금지 유지.
   206|    16|
   207|    17|**Play 미실행 — 나중으로(사용자 지정). 다음 Play 판독**: 장비 착용 체감(스크린샷 정면/측면 → vision 루프) + 262차 6건 + [262차][Grip]/[HoloPersist] 로그. **커밋 승인 완료(253~262 반영) — 다음 통합은 263차 진단분 포함 시.**
   208|    18|
   209|    19|---
   210|    20|
   211|    21|## 12-06 14:3x — 262차 — 쇼크웨이브 VFX 팩 적용+배치 건물 홀로그램 유지+검 그립 반전+크래프트 결과 재료가방 표시+룰렛 fit-scale+재료그리드 셀 내부 정합 (컴파일 CS0·전수 3293/3274/19 — Play 대기)
   212|    22|
   213|    23|**사용자 요구(6건)**: ①사용자 추가 쇼크웨이브 에셋으로 전리품/병사 걸음 원형 FX 교체 ②배치 완료 건물이 홀로그램 형태로 유지 ③검 그립 반대 수리(칼날이 몸→바깥) ④크래프트 결과가 재료가방에 뜨도록 ⑤룰렛 창 세로 짤림(비율 유지) ⑥재료그리드 셀 내부 피그마 정합.
   214|    24|
   215|    25|**Phase A 쇼크웨이브**: 사용자 팩 `Assets/Vefects/Easy Shockwaves VFX URP`(9색×3크기×수직/수평 108종). 선정: 전리품=`VFX_Shockwave_04_Yellow_1s`(골드 계약색 부합), 병사 걸음=`VFX_Shockwave_06_Teal_1s`(팩에 흰/청 부재 — 유일 냉색, Black은 지면 시인성 배제). 프리팹 2종을 **guid 유지 이동**으로 `Assets/Resources/FX/Shockwaves/` 확보(이동 방식 — 복사본 생성 금지). ShockwaveRingFX에 프리팹 스폰 계층(+82행 — 지연로드+캐시+경고 1회+자가파괴, MagentaSentinel 준용)·LootSpawnFX 트리플 골드 링 캐스케이드→프리팹 1회 스폰·SpawnMoveTrailDust 시그니처/TrailDust 상수 불변 내부만 프리팹 우선. **폴백 계약**: 로드 실패 시 기존 절차 링 존속(삭제 0 — 46차 에셋-only 계약 존중).
   216|    26|
   217|    27|**Phase B 홀로그램 유지**: 근원 — `ConstructionManager.CompleteStructure`가 실물 BuildVisual을 이벤트 전 동기 생성, ghost는 완성 매칭 시 파괴. 수리: `ApplyHologramToCompletedBuilding` 신설(+38행) — ghost 렌더러 world bounds 합산(1.5m 마진·중심 포함·PS 제외)으로 실물 렌더러 식별 후 기존 `SetHologramMaterial`(계약색 0.35,0.9,1 — 렌더러 전용 인스턴스) 적용. 런타임 전용(FacilityPropBuilder 규약 준용). ghost 잔존 방식은 배제(시공 로직 충돌). [262차][HoloPersist] 로그.
   218|    28|
   219|    29|**Phase C 검 그립**: 근원(소스 판독) — 팁/그립 끝점 선택은 정상이며 [237차] 뒤집힘 자동 교정 존재. 진짜 원인 = 회전 목표 `desiredWorld = elbow − hand`(손→팔뚝=몸 쪽)가 계약 자체. 수리: **desired 방향 반전** `hand − elbow`(팔뚝 반대) — [무번호 83] 창 수리 선례("반대로 들고 있는 것 같아" 동일 증상). FromToRotation(최장축 팁→desired)이 180° 반전을 정확히 성립(임의 Euler 곱셈 미사용). 활 무영향, 창 기존식 수렴. [262차][Grip] 로그(팁 월드 방향×전방 내적).
   220|    30|
   221|    31|**Phase D 재료가방 결과 표시**: 근원(소스 판독) — 벤치 저장고 그리드 4종(벤치 베이스/연금/장비/요리)은 **전부 PlayerInventory 뷰**이며 제작 결과는 이미 인벤 적재됨. 안 뜬 원인 = 뷰의 **재료 전용 필터**(IsAlchemyIngredient/IsWeaponIngredient/IsCookingIngredient). 수리: 3필터를 RefreshStoragePanel에서 제거(전 아이템 표시 — PlaceIngredient 배치 게이트용은 존속) — **이중 지급 0·CraftingHelper 무변경**(별도 저장고 적재 시 인벤+저장고 중복이 됐을 것 — 판단 근거 보고). 부수: 카운트 배지 SetCount(int)→SetCount(string)(진실 서체)·벤치 셀 티어스트립 신설.
   222|    32|
   223|    33|**Phase E 룰렛 fit-scale**: WinW=498/WinH=757 고정 창이 세로 짤림. 수리: Show()에서 `fitScale = min(1, max(0.1, (루트 resolvedStyle.height − 40) / WinH))` → `style.scale = new Scale((s,s,1))`(744행) — **비율 유지 등가 스케일**, WinW/WinH·349:99 진실원·내부 배치 무변경. 중앙 정렬: left 계산은 스케일 전 레이아웃 박스 기준 + transform-origin center — 시각 중심 유지 확인.
   224|    34|
   225|    35|**Phase F 재료그리드 셀 내부 감사·수리**: 진실원(242 핀+digest_64_337) 대조 표 — 프레임/아이콘/카운트 지오/빈셀 4그리드 전부 일치 ✅, **서체 이탈**(카운트 SetCount(int) USS fs13/#F0F6FC vs 진실 fs13.2/600 #8B949E)·**벤치 티어스트립 미호출**만 이탈 → 수리(위 Phase D 부수분). 오버플로 셀(25셀 진실 그리드 밖)·CookingWindow 카운트 배지는 감사 대상 외/진실원 부재 — **미수리 정직 기록**.
   226|    36|
   227|    37|**검증(구현 위임 3건[A+B·B2·PINS] — 모두 컴파일 금지 지시+부모 배치[64차 선승인])**: 컴파일 error CS **0**(13:56 [A+B]·14:05 [+PINS] 2회 — 1회 통과). 전수 EditMode **3293/3274/19 = 261차 최종(3286/3267/19)+신규 7 증분 정확 일치**·baseline 19건 1:1(GONE 0/NEW 0)·신규 7핀 7/7(Round262ContractsTests). 런=부모 직접 background 기동+XML 판독 회수[64차 선승인 — QA 위임 반복 600s 타임아웃 세션]. 증거: TestOutput/qa262-editmode-results.xml·/home/korea/tmp/baseline261_results.xml·compile.log(2회).
   228|    38|
   229|    39|**파일**: ShockwaveRingFX.cs·LootSpawnFX.cs·ConstructionHologram.cs·WeaponEquipManager.cs·AlchemyCraftingPanelUTK.cs·WeaponCraftingPanelUTK.cs·CookingWindowUTK.cs·CraftBenchBaseUTK.cs·DailyRouletteUTK.cs + 프리팹 이동 2종 + 신규 Round262ContractsTests(+meta). 스펙/지시서: docs/262_ROUND_SPEC.md·262_IMPL_A/B/PINS.
   230|    40|
   231|    41|**Play 미실행 — 승인 대기. 다음 Play 판독**: ①전리품 습득·병사 걸음 시 쇼크웨이브 VFX 체감(황금/청록 링) ②건물 배치 완성 후 홀로그램 형태 유지 ③검 칼날 바깥 방향([262차][Grip] 내적 부호) ④제작(요리/약물/장비) 완료 후 재료가방에 결과 아이템 표시 ⑤룰렛 세로 안 짤림 ⑥재료그리드 셀 내부 체감. **커밋 승인 대기(253~262차 누적).**
   232|    42|
   233|    43|---
   234|    44|
   235|    45|## 12-06 13:5x — 261차 — 플레이어 갑옷 Spine 중심 정렬(260차 진단 확정분 수리) (컴파일 CS0·전수 3286/3267/19 — Play 대기) · ⭐263차 정정: "PlayerModel 스케일 잔존 1.557×" 진단 철회 — 설계값(TerritoryBuilder 병사 크기 정규화 ×1.56 체인)
   236|    46|
   237|    47|**⭐정정(263차, 사용자 "스케일 잔존만 수리" 지시 → 근원 특정 결과 철회)** — 본 엔트리의 "PlayerModel 스케일 잔존(1.557×) 의심"은 진단 오류였음. 근원 = **설계값**: TerritoryBuilder 1331~1353행 병사 크기 정규화("[54차] 검증된 1.16→×1.56→1.8m 체인") + AVAS 878~881행(NaturalBodyHeight 1.16 전제 — fit 수학 전체가 이 정규화 전제). 런마다 달랐던 fullBody 5.5/3.4m는 장착 무기 AABB 오염(프로브 fullBody 지표가 렌더러 통합 bounds — 손에 든 창 포함). 수리 미실행(실행 시 1.80m 정규화 붕괴) — 장비 판정은 Play 캡처+vision 루프로 진행(나중).
   238|    48|
   239|    49|
   240|    50|**사용자 승인**: 260차 보고의 261차 후보(갑옷 부착 수리)에 대해 "진행" — 즉시 수행.
   241|    51|
   242|    52|**수리(Armor 단독 — 최소 변경)**: AVAS InstantiateAttached 루프의 덩치 재중심화(29-P13) 직후에 Armor 슬롯만 `AlignArmorVisualToBone(visual, bone)` 분기 1점(827~828행) — 통합 bounds 중심을 부착 본(Spine) world position에 정렬(delta_world=bone.position−bounds.center → parent.InverseTransformVector 가산 — **안장 정렬 선례**(HorseMountSystem 482행) 동일 방식, 폐곡관계로 GLB 교체 자동 대응). 증거 로그 `[261차][ArmorAlign] slot=armor before=(..) |offset|=.. after=(..) |offset|=.. (bone=Spine)`. Helmet/Shoes/Gloves/Back·스케일핏·GVS 무변경(+30/−0). 신규 ArmorAlign261Tests 3핀(마커·역변환 호출·Armor 단독 호출 1회 잠금).
   243|    53|
   244|    54|**검증(컴파일 CS0 도달 3회)**: 1차 배치에서 ArmorAlign261Tests CS0019(`Does.Contain(...) || src.Contains(...)` — 제약식‖bool 혼용) 3행 → 지시서 교체로 수리. 2차 전 서브가 **런타임 핀 리스크 발견**(727행 OR체인이 IndexOf 최초 출현 — 거리 7.6k) → 검색 문자열 `if (...)\n` 접두/접미 정밀화(827행 단독 게이트만 매칭, 거리 70자). 3차 배치 error CS **0**(13:10). FitDump 재측정: `[261차][ArmorAlign] before |0.240m| → after |0.000m|`(중심=본 정확) — frame900에서 중심−본 **+0.014m** 유지(헬멧 선례 수준). 전수 EditMode **3286/3267/19 = 260차 최종(3283/3264/19)+신규 3 증분 정확 일치**·baseline 19건 1:1(GONE 0/NEW 0)·신규 3핀 3/3. QA 위임 타임아웃 → 런 nohup 생존 완결 → **부모 XML 판독 회수[64차 선승인, 수행 주체 명시]**. 증거: TestOutput/qa261-editmode-results.xml·/home/korea/tmp/baseline260_results.xml·compile.log·TestOutput/fitdump261.log.
   245|    55|
   246|    56|**파일**: ArmorVisualAttachSystem.cs(+30/−0)·ArmorAlign261Tests.cs(신규+meta)+핀 수리 2회. 스펙/지시서: docs/261_ROUND_SPEC.md·261_IMPL_DIRECTIVE.md·261_FIX_CS0019.md·261_FIX_PIN2.md·261_PROBE_DIRECTIVE.md·261_QA_DIRECTIVE.md.
   247|    57|
   248|    58|**⭐260차 Phase D 정정(상단 260차 엔트리 병기)**: FitDump offset은 **피벗(트랜스폮 원점) 기준**이고 갑옷 GLB 원점=메시 하단(중심이 피벗보다 ~0.53m 상방 — size y 절반과 일치) → 260차 "0.5m 이상치"는 중심 기준 아님(당시 중심은 이미 본 부근 ≈+0.04m). 261차 수리의 실효 = 중심을 본에 정확히 정규화(+0.014m)·GLB 무관 결정론화. 후속 진단 후보: Test_10 fullBody height 이상값(3.4~5.5m — 플레이어 스케일 의심)·Weapon/Shoes/Gloves/Back 미측정 슬롯.
   249|    59|
   250|    60|**Play 미실행 — 승인 대기. 다음 Play 판독**: 갑옷 착용 체감(몸통 중앙 정렬 — [261차][ArmorAlign] 로그 병기) + 260차 4항목(말 안장 착석·룰렛 틱/3초 자동닫힘·상태이상 원형 정렬). **커밋 승인 대기(253~261차 누적).**
   251|    61|
   252|    62|---
   253|    63|
   254|    64|## 12-06 11:5x — 260차 — 말 좌석 안장중심 앵커+룰렛 사운드/3초 자동닫힘+상태이상 원형 정렬+장비 부착 진단 (컴파일 CS0·전수 3283/3264/19 — Play 대기) · ⭐261차 정정: Phase D FitDump 지표는 피벗 기준(갑옷 GLB 원점=메시 하단) — 0.5m 이상치는 중심 기준 아님
   255|    65|
   256|    66|**⭐정정(261차, 2026-12-06 진행 승인 후 수행)** — Phase D "Armor 0.5m 이상치"는 프로브 지표 한계로 정정: FitDump의 offset은 본↔visual **트랜스폼 피벗**(원점) 기준이고 갑옷 GLB 원점이 메시 하단(중심이 피벗보다 ~0.53m 상방 — size y 1.091의 절반과 일치)이라 중심 기준으론 260차 시점에도 이미 본 부근(≈+0.04m). 261차 수리는 중심을 Spine 본에 정확히 정렬(+0.014m)로 정규화한 것으로, 체감 개폭은 작을 수 있음 — 실체감 국소화는 Play 게이트. 부실 mtime 함정도 병기: Probe260_result.txt는 갱신됐으나 DrvFs mtime이 구값 표기(내용 기준 판정).
   257|    67|
   258|    68|
   259|    69|**사용자 요구(4건)**: 말 안장 중앙 착석(머리 쪽 체감 해소) / 룰렛 사운드+연출 종료 후 3초 자동 닫힘(기준점 사용자 확정) / 상태이상 원형 2개 어긋난 중첩 해소 / 장비 부착 재확인·정밀화. 계획 승인: 사운드=에이전트 생성(절차 합성).
   260|    70|
   261|    71|**Phase A 좌석(HorseMountSystem +36/−21)**: 근원 — 좌석 z=SeatZOffset(0.2, 말 로컬)이 말 루트 스케일(×~2.11) 상속으로 월드 ~0.42m 전방(안장 시각물은 루트 x/z 정렬) → 수리: ResolveSeatLocal 신설(좌석 x/z=안장 bounds 중심 말 로컬 파생 — 시각물과 동일 앵커), SeatZOffset=0 재정의(전방 미세 트림용·Play 튜닝 대기), 폴백 z=SeatFallbackZ 0.2 기존 계약 유지, 진단 로그 [260차][Seat]. 핀 갱신 HorseMountSeatSnapRecoverTests(핀만).
   262|    72|
   263|    73|**Phase B 룰렛(DailyRouletteUTK + 사운드 에셋)**: 클립=부모 절차 합성 생성(roulette_tick 45ms 래칫·roulette_stop 200ms 확정음 — 44.1kHz mono 16bit −6dBFS). 위젯: TickEverySteps=8(Spinning 중 16ms 스텝 카운터마다 PlayUI roulette_tick)·roulette_stop(Result 진입 1발·상태 게이트)·AutoCloseDelaySeconds=3(Result 진입 1회성 지연 닫기 — Close 멱등·IsOpen/상태 게이트, 수동 닫힘 선행 무해). 에셋: SFX_Roulette_Tick/Stop.wav(Unity 임포트 meta)+roulette_tick/stop.asset+AudioConfig.clips 10행. **교훈: AudioConfig.clips는 SoundClipData asset meta guid 참조(wav guid 아님 — B3 서브 정정)**. 신규 RouletteSfxAutoClose260Tests 6핀. 위임 4회(B1/B2 타임아웃·B3 max_iterations — 근원=서브가 배치컴파일 대기로 예산 소진 → **서브에 컴파일 금지 지시+부모 배치[64차 선승인]**로 B4 완결).
   264|    74|
   265|    75|**Phase C 원형 정렬(StatusEffectBarUTK +31/−10)**: 근원(vision 실측) — 호스트 border 원(지름 44·r22) vs HudGaugeRing 텍스처 원(128px 캔버스 4px 인셋 → 44 요소에서 지름 41.25) 2.75px 차 = 어긋난 중첩. 수리: StatusCircle 자식 신설(RingTexInsetRatio=4/128 파생 인셋·지름 41.25·r≈20.625·bg+의미색 스트로크 1.8), 호스트 bg/border 제거(히트 영역 전용). 핀 갱신 StatusEffectBarFigma315Tests(r22→circle 기준).
   266|    76|
   267|    77|**Phase D 장비 부착 진단(수리 없음 — 확정 전 수리 금지 계약)**: Probe249 템플릿 복제 Probe260PlayerFitAudit(Play 진입 관측형 — **플레이모드 프로브 -quit 금지 교훈**: D3 런이 Entry 직후 조기 종료 → D4 -quit 제거로 해소, 193초 완결). FitDump: **Armor(Spine) offset y=−0.505m(|0.521m|) 유일 이상치 — 갑옷 visual이 본 대비 대폭 하방(GLB 피벗 어깨 걸이식 가설)**, Helmet 0.046m 경계 내, Weapon/Shoes/Gloves/Back는 프로브 범위 밖(EM 장착 확인). 수리 제안: §218 슬롯별 트림 테이블 선례의 AVAS Spine +Y 트림(부호 실측 기반) — **261차 확정 대기(사용자)**. 증거 Probe260_result.txt·/home/korea/tmp/fitdump260.txt.
   268|    78|
   269|    79|**검증(구현 위임 4건+QA 위임 2건 — QA 1회 타임아웃이나 런은 nohup 생존 완결 → 부모 XML 판독 회수[64차 선승인 — 판정 수행 주체 명시])**: 컴파일 error CS **0**(11:17 부모 배치[A+C+B 반영] + D4 프로브 런[전수]). 전수 EditMode **3283/3264/19 = 259차 최종(3277/3258/19)+신규 6 증분 정확 일치**·baseline 19건 1:1(GONE 0/NEW 0)·신규 6핀 6/6·Phase A/C 갱신 핀 통과(실패 19건에 부재). 증거 TestOutput/qa260-editmode-results.xml·/home/korea/tmp/baseline259_results.xml·compile.log.
   270|    80|
   271|    81|**파일**: HorseMountSystem.cs·StatusEffectBarUTK.cs·DailyRouletteUTK.cs·AudioConfig.asset·Sounds/roulette_*.asset(+meta)·SFX_Roulette_*.wav(+meta)·Editor/Probe260PlayerFitAudit.cs(에디터 프로브) + 핀 갱신 2파일 + 신규 테스트 1(+meta). 스펙/지시서: docs/260_ROUND_SPEC.md·260_IMPL_AC/B/B2/B3/B4/D/D2/D3/D4·260_QA_DIRECTIVE.md. 계획 원문: ~/.hermes/plans/2026-12-06_101030-round260-4fix.md.
   272|    82|
   273|    83|**Play 미실행 — 승인 대기. 다음 Play 판독**: ①말 안장 중앙 착석([260차][Seat] 로그) ②9:00 룰렛 틱 사운드+결과 후 3초 자동 닫힘 ③상태이상 원 1개 정렬 ④장비 부착 체감(FitDump 대조 — 갑옷 하방 체감). **커밋 승인 대기(253~260차 누적). 261차 후보: 갑옷 Spine +Y 트림 수리(진단 확정분 — 승인 시 즉시).**
   274|    84|
   275|    85|---
   276|    86|
   277|    87|## 12-06 09:5x — 259차 — 물약·장비 제작창 Figma crafting-panel 정합(신설 2파널+배선 5곳 승계) — 강제종료 중단 재개 완결 (컴파일 CS0·전수 3277/3258/19 — Play 대기)
   278|    88|
   279|    89|**사용자 요구**: 피그마에서 물약제작·장비제작·요리제작이 거의 동일 crafting-panel 스타일인데 게임은 요리만 피그마 형태 — 물약·장비도 피그마 형태로 정합. 중간 컴퓨터 강제종료로 중단됐던 작업 → 재개 실측 후 완결.
   280|    90|
   281|    91|**중단 시점 실측(재개 시)**: 스펙(docs/259_CRAFT_PANEL_SPEC.md)+진실원(figma_truth_259 digest 63:5/64:337)+신규 2파널 골격(AlchemyCraftingPanelUTK 105KB·WeaponCraftingPanelUTK 99KB) 착지 완료 상태. 미완 = WeaponCraftingPanelUTK에 물약 복사 잔여 MatchesFilter 2중 정의(`RecipeTab.Drug`·`row.IsDrug`·`row.Effect` 참조 — 이 파일 enum/rowModel에 부재 → CS0117/CS1061 예정)·배선 5곳 미교체·폐기 주석·계약테스트 미착지.
   282|    92|
   283|    93|**구현(위임 1건 — docs/259_IMPLEMENT_DIRECTIVE.md)**: ①잔여 MatchesFilter 제거(판정텍스트=ResultId+ResultName 정의 유지 — 헤더 21행 계약) ②배선 5곳 — ConstructionWindowUTK(forge→WeaponCraftingPanelUTK.Open / alchemy_facility→AlchemyCraftingPanelUTK.Open)·AlchemyStation:101·CraftingStation:81·TerritoryCraftingStation:131([259차 §4] 근거 주석, 구 IMGUI 폴백 유지) ③폐기 주석 3파일(AlchemyBenchUTK·WeaponForgeUTK·CraftingWindowUTK — 파일·기존 테스트 존속, 삭제 금지) ④신규 계약테스트 CraftingPanelFigma259Tests 10건(양 패널 글래스 #161B22@0.702 r14.4·물약 6탭 70/72.4 fs14.4 h36.2·장비 4탭 108.6/111 fs15.6 h37.2·조합/성공률/푸터/디테일 문구·배선 5곳·폐기 3파일·탭 필터 키워드 부록 8셋 — 소스스캔 CookingWindowFigmaPhase4Tests 선례).
   284|    94|
   285|    95|**핀 파손→갱신(구현 2차 위임 — QA 1차 런 확정)**: 배선 교체 파급을 핀한 기존 테스트 3건 신규 실패 → 로직 무변경 핀만 갱신: CraftBenchStorageCellFigma242Tests(UTKSlot opt-in 화이트리스트 4→6파일)·PlayerCastleInteriorCollisionAndKitchenTests 2건(라우팅 핀 typeof(구 창)→typeof(신규 패널)+메시지 쌍). 사전 스윕 grep이 배선 문자열만 봐서 파생 핀(typeof/화이트리스트)을 놓친 사례 — 파생 핀은 실패 집합에서 특정하는 절차 유효.
   286|    96|
   287|    97|**검증(구현 위임 2건+QA 위임 2건 — docs/259_QA_DIRECTIVE·259_QA2_DIRECTIVE)**: 컴파일 error CS **0**(09:28·09:42 2회 — 핀 갱신 후 재확인). 전수 EditMode **3277/3258/19 = 구현 직전 실효 baseline(3267/3248/19 — 12/5 21:19 전수 20건 중 HologramFloorFilter 핀 1건은 중단 전 21:21 수리로 소멸) + 신규 10 증분 정확 일치**·baseline 19건 이름 1:1 유지·GONE 0. 1차 런 3277/3255/22(파손 3건) → 핀 갱신 → 재런 3277/3258/19(파손 3건 전부 Passed 복귀·신규 10/10). 증거: TestOutput/qa259-editmode-results.xml(1차)·editmode-results.xml(재런)+/home/korea/tmp/qa259_rerun2_VERDICT.md·compile.log(2회).
   288|    98|
   289|    99|**파일**: AlchemyCraftingPanelUTK.cs(신규 — 중단 전 착지)·WeaponCraftingPanelUTK.cs(신규+잔여 제거 −17)·ConstructionWindowUTK(+4/−2)·AlchemyStation·CraftingStation·TerritoryCraftingStation(각 1행)·AlchemyBenchUTK·WeaponForgeUTK·CraftingWindowUTK(폐기 주석 +1) + 신규 CraftingPanelFigma259Tests(+meta) + 핀 갱신 2파일. 스펙/지시서: docs/259_CRAFT_PANEL_SPEC.md·259_IMPLEMENT_DIRECTIVE.md·259_QA_DIRECTIVE.md·259_PINFIX_DIRECTIVE.md·259_QA2_DIRECTIVE.md.
   290|   100|
   291|   101|**기능 이식 제외(정직 기록, 스펙 §3)**: 구 CraftingWindowUTK 고유 프리셋/즐겨찾기/RecipeDiscoverySystem은 피그마 패널 설계에 없어 미이식 — 필요 시 별도 지시.
   292|   102|
   293|   103|**Play 미실행 — 승인 대기. 다음 Play 판독**: 물약 시설·장비 시설(E키)·성내 제작대·영지 제작대 → 신규 crafting-panel 창 정합 체감(요리 창과 동일 골격) + [WpnPanel]/물약 패널 로그. **커밋 승인 대기(253~259차 누적).**
   294|   104|
   295|   105|---
   296|   106|
   297|   107|## 12-05 09:5x — 258차 — 게임 내 9:00 상태이상 룰렛(빠칭코 머신 회전판) — Figma 시안 대기·정합 수리 후속 (컴파일 CS0·전수 3262/3243/19 — Play 대기)
   298|   108|
   299|   109|**사용자 요구**: 게임 내 시각 9:00(하루 주기 시계)마다 상태이상 1종 랜덤 추첨 → 플레이어 적용. 시각 연출 3차 확정: 원형 룰렛→플린코 낙하→**빠칭코 머신 손잡이 회전식**(전면 그림판 14칸 회전→감속 정지). UI 문구 4차 확정: 타이틀/부제/9시/저주/공 요소 전무, 심볼 14종=인게이지 절차 글리프 동일 도형.
   300|   110|
   301|   111|**Phase B 위젯**: 신규 UI/Toolkit/DailyRouletteUTK.cs(619행) — UTKWindowBase 파생 프레임리스 글래스(#161B22@0.702 r14.4 공용 토큰) + 하우징/원형 돔/그림판(14칸 **원형 배지 원주 균등** — 웨지 금지=벡터메시 금지 계약)/보더 트릭 삼각 포인터/크랭크 다이얼(그림판 동반 회전). 순수 함수 3종: SpinProgress(ease-out 1-(1-t)^3, 2.8s)·FinalWheelAngleDeg(랩 정렬 4회전)·BadgeCenter. 배선 UI→Systems 단방향(asmdef 방향 준수): OnRouletteStarted 구독→연출→NotifyRouletteFinished. 조기 닫힘 폴백 통보(효과 누락 방지). 칸 색=StatusEffectVocabulary 단일소스, 심볼=StatusEffectBarUTK.BuildGlyphWithColor(id, white) 위임 — StatusEffectBarUTK 2점(BuildGlyph internal 1점+BuildGlyphWithColor 오버로드 1점, 로직 복제 없음, [258차] 근거 주석). 결과명=StatusEffectBarUTK.DisplayName 위임(Daze=혼탁 등 인게이지 원장). **부수: 257차 미착지였던 EffectColor→Vocabulary 위임 정리(작업 전 원본 로컬 switch 잔존 확인) + Figma315Tests.C3 핀 어휘 원장 이동 수반.**
   302|   112|
   303|   113|**Phase C 스케줄러**: 신규 Systems/DailyRouletteSystem.cs(206행) — OnTimeChanged hour==9 최초 도달, CurrentDay 일차 가드 1일 1회(수면 스킵 날 무발동), 14종 균등 풀(RoulettePool 상이 14·구성 보장)+PickResult 순수 함수(음수/초과 랩 안전), DurationOf 14종 표(기본 균일 600초 실시간), 자가부트 RuntimeInitializeOnLoadMethod(씬 배선 불필요), DDOL isPlaying 가드(254 선례). 마커 [258차][Roulette] day=<n> result=<id>.
   304|   114|
   305|   115|**테스트**: DailyRoulette258Tests 15건(핀1~6 — 소스핀+행위). 수기 .meta 3종 폐기 후 Unity 재생성 수리(113차 함정 예방).
   306|   116|
   307|   117|**검증(구현 위임 600s 타임아웃 → 64차 폴백 부모 직접 검증)**: 마커 grep으로 전량 착지 확인 후 부모 검증 전환. 컴파일 CS 0(compile_test.sh 2회 — 후속 오류 소멸 재확인). 전수 EditMode 2회: 1차 3262/3242/20 — 신규 1건 = Pin4 랩 경계 비교 함정(칸1 랜딩각 359.999939≡0, float32 ULP@1800 — 생산 수식 옳음, 테스트 DeltaAngle 원주 관용 수리) → 2차 **3262/3243/19 = baseline 19건 1:1 유지·GONE 0·신규 실패 0**, 총수/통과 증분 = 신규 15 정확 일치. 증거: TestOutput/qa258a-editmode-results.xml(1차)·editmode-results.xml(2차)·qa258a-compile.log.
   308|   118|
   309|   119|**파일**: DailyRouletteUTK.cs(신규 619)·DailyRouletteSystem.cs(신규 206)·DailyRoulette258Tests.cs(신규 448)·StatusEffectBarUTK(+31/−24 — 257 미완분 정리+글리프 2점)·StatusEffectBarFigma315Tests(핀 이동 수반). 스펙: docs/258_ROUND_SPEC.md(+부록 피그마 프롬프트 4판 — 라벨 5종 인게이지 원장 교정: 혼탁/저체온/약화/취기/방어 취약).
   310|   120|
   311|   121|**Figma**: 시안 미생성 상태(파일 판독 — 룰렛 프레임 부재, 채널 연결 정상). 사용자가 부록 프롬프트를 Figma 에이전트에 실행 → 시안 생성되면 판독→정합 수리 패스(원형 배지↔시안 형태 수용).
   312|   122|
   313|   123|**Play 미실행 — 승인 대기. 다음 Play 판독**: 게임 시각 9:00 도달 시 룰렛 창 자동 개방·회전 연출·정지 칸 상태이상 적용 체감 + [258차][Roulette] 로그. **커밋 승인 대기(253~258차 누적).**
   314|   124|
   315|   125|---
   316|   126|
   317|   127|## 12-04 21:0x — 257차 — 병사/몬스터 상태이상 일반화 + 체력바 위 미니 상태이상 인디케이터 (컴파일 CS0·전수 3247/3228/19 — Play 대기)
   318|   128|
   319|   129|**사용자 요구**: 플레이어 상태이상 UI 유지 + 병사도 상태이상 가능 + 체력바 위 미니 표시(동일 형태·아주 작게). 부여 원 확정(사용자 ①): 플레이어의 가스/폭탄·독 공격도 병사/몬스터에 적용.
   320|   130|
   321|   131|**Task A 시스템 일반화**: 신규 Systems/StatusEffectVocabulary.cs(EffectColor 14종+어휘 상수 이관 — 단일 소스화, StatusEffectBarUTK 위임 1점 시그니처 유지) + 신규 Systems/CombatantStatusEffectSystem.cs(MonoBehaviour 컴포넌트 — 인스턴스 저장소·Add/Remove/Has/Remaining/GetActiveEffects·OnChanged·Update 틱·**DoT**(Poisoning 1.5/Burn 5 DPS — 가스/폭탄 계약 참조)·Daze 0.6/Slowness 0.5 이동계수 Getter·멱등 Ensure). 부여 확장: GasCloudLauncher Poison case(병사=가스마스크 미착용 면역 게이트 존중/몬스터)·Bomb Molotov(Burn 4s). 자동 부착: GuardPlaceholder Awake + MonsterSpawner.CreateMonster. 몬스터 스킬(→플레이어) 유지. CombatantStatusEffect257Tests 12건.
   322|   132|
   323|   133|**Task B 미니 인디케이터**: GuardHeadUI(69→128)·MonsterHeadUI(342→408) OnGUI에 미니 상태이상 행 — HP바 바로 위, **IconSize 15px(44의 1/3·HP바 높이 2.1배 가시 최소)**·간격 2px, 어휘=StatusEffectVocabulary 정적 참조(동일 형태). 활성 이펙트 있을 때만 표기(0건/시스템 미부착 = 미표기), 이름/Lv 라인 밀어 중첩 방지(비활성 시 원좌표 무변경), 첫 표시 로그 1회([257차][MiniStatus]). 플레이어는 기존 StatusEffectBarUTK 유지(미니 없음). MiniStatusIndicator257Tests 10건.
   324|   134|
   325|   135|**검증(구현 위임 2건(병렬)+마무리 1건 + QA 1회)**: 컴파일 compile257 error CS **0**. 전수 EditMode **3247/3228/19 = baseline 19건 1:1 유지**·GONE 0·신규 실패 0. 신규 테스트 22/22(선언 20→실측 22 — 핀 구분 실측 기준). 갱신 StatusEffectBarFigma315Tests.C3 Passed(어휘 이관 핀 갱신).
   326|   136|
   327|   137|**파일**: StatusEffectVocabulary.cs(신규)·CombatantStatusEffectSystem.cs(신규)·StatusEffectBarUTK(위임 1점)·GasCloudLauncher·Bomb·GuardPlaceholder·MonsterSpawner·GuardHeadUI·MonsterHeadUI + 테스트 갱신 1·신규 2. 스펙: docs/257_ROUND_SPEC.md.
   328|   138|
   329|   139|**Play 미실행 — 승인 대기. 다음 Play 판독**: 가스/폭탄 투척 → 적 병사/몬스터 중독·화상·미니 아이콘 체감(HP바 위 15px) + [257차][MiniStatus] 로그. **커밋 승인 대기(253~257차 누적).**
   330|   140|
   331|   141|
   332|   142|## 12-04 19:5x — 256차 — 피격/공격 후 장비 위치 벗어남 수리(포즈 게이트+멱등 가드) — 플레이어·병사 공통 (컴파일 CS0·전수 3225/3206/19 — Play 대기)
   333|   143|
   334|   144|**사용자 요구**: 장비 장착 후 피격하거나 공격하면 장착이 벗어남(플레이어·병사) — 피격/공격 후에도 위치 유지.
   335|   145|
   336|   146|**근원(판독 확정)**: 양 시스템 모두 본 부착 구조(GVS Instantiate(prefab,bone)+FitBodyGearPosition / AVAS SnapVisualToBone) — 재부착/재피팅이 **애니 포즈 중(피격·공격 애니)**에 실행되면 그 포즈의 bone.position 오차가 부모 본 localOffset에 봉인 → 이후 idle에서 벗어남. 재부착 유발자 특정: ①피격→내구도 이벤트 미발화(EquipmentDurabilitySystem 이벤트 0건) ②병사 TakeDamage는 HP/HitFX만(장비 무변경) ③무기는 1회 부착(공격/피격 재부착 없음) → 유력 = 재부착 시점의 현재 포즈 봉인(전투 중 스폰/장착·EM.OnEquipmentChanged 파괴 시 (slot,동일itemId) 재발화 잠재 결함).
   337|   147|
   338|   148|**Task A 플레이어(AVAS+무기)**: 멱등 가드 수리 — HandleEquipmentChanged 동일 아이템(v.name==itemId) 재발화 스킵(내구도/상태 변화의 포즈 중 재피팅 차단) + 포즈 독립 수리 — TransientRefitRoutine 재피팅 전 PoseStableGraceRoutine(2.0s, Head 본 정지 판정 0.005m×2) + 선심 10점([256차][AVAS]/[256차][WEM]). ArmorRefitPose256Tests 8건.
   339|   149|
   340|   150|**Task B 병사(GVS)**: FitBodyGearPosition → FitBodyGearPositionCore 위임(시그니처 유지) + **PendingFit 유예 큐** — 비-idle(IsReferencePose=Idle만 기준, 리그부재=즉시피팅) 시 스냅 봉인 금지→유예 큐 적재, Update 소화 → idle에서 forceFit 재피팅, 유예 상한 2s 폴백 + 선심 5지점([256차][GES]) + GuardPlaceholder TakeDamage 선심 1점. GuardRefitPose256Tests 9건.
   341|   151|
   342|   152|**검증(구현 위임 2건(병렬) + QA 1회)**: 컴파일 compile256 error CS **0**. 전수 EditMode **3225/3206/19 = baseline 19건 1:1 유지**·GONE 1(G1Glass 핀 회복)·신규 실패 0. 신규 테스트 17/17(선언 10건→XML 실측 17건 — 핀 구분 실측 기준 기록).
   343|   153|
   344|   154|**파일**: ArmorVisualAttachSystem.cs(+72/−9)·WeaponEquipManager.cs(+4)·GuardVisualAttachSystem.cs(611→700)·GuardPlaceholder.cs(+1) + 신규 테스트 2파일. 스펙: docs/256_ROUND_SPEC.md.
   345|   155|
   346|   156|**Play 미실행 — 승인 대기. 다음 Play 판독**: 피격/공격 반복 후 장비 위치 체감 + [256차][AVAS]/[GES]/[WEM] 마커(재부착 발화 시점·이유 — 포즈 봉인 잔존 여부 국소화). **커밋 승인 대기(253~256차 누적).**
   347|   157|
   348|   158|
   349|   159|## 12-04 18:3x — 255차 — Figma 수정 배선(크래프트·건설) + 세이브 UI 개방 + 클릭FX 그리드 한정 + 아이콘 꽉 참 + 스테이터스 정합 (컴파일 CS0·전수 3208/3188/19 — Play 대기)
   350|   160|
   351|   161|**Phase 0**: MCP 플러그인 불요 — Figma REST 직접 회수(~/.figma_token, 858프레임, 사용자 수정 12-04 01:56). 진실치 원장: docs/figma_gap_255/truth-values.md. 발견: 신규 프레임 315:236 "CraftingWindowUTK"(1060×660)·64:337 탭 5개(65:3/65:5 신설)·벤치 저장고 기하 = 코드와 정합.
   352|   162|
   353|   163|**Phase 1-A 크래프트**: 분류탭 3칩 수리(144×36 r8·선택 #254665/#B9DBFF)·프리셋 저장 버튼 수리(124×34 r8·우측 정렬)·재료 행 부족 강조 신설(#E5AD65/#DCE4ED 분기)·즐겨찾기 = 정합 수정 0. **Phase 1-B 건설**: ①~④ 전부 정합 — 수정 0(기록 주석 2행만). 신규 테스트 15건(CraftTableFigma315 5·ConstructionFigma239Wire255 10).
   354|   164|
   355|   165|**Phase 2 세이브**: ESC 메뉴 "💾 세이브" 버튼 신설(index 5 — 기존 5버튼 무재배·EscMenuFigma314Tests 핀 유지) → SleepPanelUTK.Open(null) — bed-null 가드(수면 실행 버튼 비활성·세이브 섹션 bed 무관 유지·SleepFor null 전달 차단) + 잠자기 체인 진단 로그 4종 선심([255차][세이브E] — 키보드단절 국소화용). SaveWire255Tests 4건.
   356|   166|
   357|   167|**Phase 3 클릭FX**: UTKClickRipple/UTKPressGlow OnRootPointerDown에 `evt.target as UTKSlot` 게이트 — 비슬롯(창/버튼/패널) 조기 반환·조용한 스킵 → **테두리 사각박스(경계 플래시) 오발화 차단**, 물결도 슬롯만. 상수/핀 계약 유지. ClickFxGridGate255Tests 6건.
   358|   168|
   359|   169|**Phase 4 아이콘 꽉 참(사용자 지시 계약 — Figma 38.4/33.6 대체)**: 인셋 0 + **iconSize = 각 셀 크기**(Inventory 81.6·벤치 저장고 81.6·벤치 슬롯 76.8(가변 — CookingBench 60셀 분기 수리)·Cooking 입력 76.8/결과 91.2/저장고 81.6/레시피행 52.8) — 배지 인셋(7.6/4.6) 유지. 핀 갱신 5파일(242/243/244/Cooking/G1Glass)·신규 IconFill255Tests 5건. Warehouse는 아이콘 상수 부재(보고만).
   360|   170|
   361|   171|**Phase 5 스테이터스(StatusWindowUTK)**: 기하 이탈 수리 — Stats 174.4·LevelBlock 120×145.6·CoreStatsGrid 360×145.6(구분선 9.1)·SpecialStats(84:4) 528·게이지 간격 10.2/7.2·84:4 StatsGrid 360×104.4(행 피치 26.1, route 분기) + 가독성 토큰(제목 24→22·부제 13.2→14.4·닫기 15.6; #8B949E 대비 5.62:1 AA 통과 무수리) · EquipmentPanel 정합 무수리. StatusFigma255Tests 6건.
   362|   172|
   363|   173|**검증(구현 위임 6건 + 소형 후속 4건 + QA 3회(런 전용) + 부모 집중 런 3회)**: 컴파일 compile255b error CS **0**(CS0120 GetPriv·CS0029 StyleLength `.value.value` 함정 7건 수리). 전수 EditMode **3208/3188/20 = baseline 19건 1:1 유지**·GONE 1(Phase1 핀 전환)·신규 실패 0. 신규 21건 **21/21** + G1 핀 갱신 후 집중 런 7/7 GREEN.
   364|   174|
   365|   175|**파일**: CraftingWindowUTK·ConstructionWindowUTK(주석)·EscMenuUTK·SleepPanelUTK·InteractionPanelUTK·Bed·UTKWireUp·UTKClickRipple·UTKPressGlow·InventoryWindowUTK·CraftBenchBaseUTK·CookingWindowUTK·StatusWindowUTK + 테스트 갱신 5파일 + 신규 테스트 4파일(21건). 스펙: docs/255_ROUND_PLAN.md·truth-values.md.
   366|   176|
   367|   177|**Play 미실행 — 승인 대기. Play 확인**: 크래프트 테이블 분류탭/즐겨찾기★/프리셋/부족강조 · ESC 세이브(침대 없이) + 잠자기 체인 로그(E키 무반응 국소화) · 슬롯 클릭만 물결(사각박스 소멸) · 아이콘 꽉 참(인벤/창고/벤치/요리) · 스테이터스 가독성. **커밋 승인 대기(253+254+255차 누적).**
   368|   178|
   369|   179|## 12-04 16:4x — 254차 — UTK 창 배타성(기존 창 자동 닫힘) + DontDestroyOnLoad EditMode 가드 (컴파일 CS0·전수 3172/3153/19 — Play 대기)
   370|   180|
   371|   181|**요구**: 고의적 동시 표시 창이 아니면 다른 창 개방 시 기존 창 닫힘(겹침 난잡 해소). 설계: `UTKWindowBase.CoGroup` 가상 속성(기본 null=단독 배타 / 그룹명=동일 그룹 공존 / "persistent"=면책 양면) + `UTKWindowManager.Register` 진입부 `ApplyCoGroupExclusivity`(복사본 순회·Close() 경로 재사용·`[254차][WinExcl]` 닫힘 로그).
   372|   182|
   373|   183|**그룹 지정(호출부 근거 기반)**: inventory(InventoryWindowUTK↔ItemDescriptionWindowUTK — 1553/1598/1663행 상시 짝)·restaurant(RestaurantWindowUTK↔RestaurantInitialPriceModalUTK 모달)·persistent=FishingUTK만(613~616행 상태 연동 자동개폐 HUD). 나머지 후보 11종 감사 후 미지정(근거 병기: 사용자 토글/일회성/호출부 근거 부족/UTKWindowBase 비상속 — VisualElement·MonoBehaviour는 Register 대상 아님).
   374|   184|
   375|   185|**검증(구현 2위임+QA 3위임 — 런 전용 마감 [214차])**: 컴파일 compile254 error CS **0**(1차 CS0507 테스트 스텁 1어휘 수리 — friend 어셈블리는 protected internal override 필수). 전수 EditMode **3172/3153/19 = baseline 19건 1:1 유지·신규 실패 0**·GONE 1(253차 ArrowManager 핀 회복 — 253차 실패 0 완결). 신규 UTKWindowExclusivity254Tests **5/5 GREEN**(1차 4건 실패 → 근원=UTKWindowManager Ensure()의 DontDestroyOnLoad 무조건 호출 EditMode 예외(기존 인프라 결함 최초 노출) → isPlaying 가드 1점 수리로 해소).
   376|   186|
   377|   187|**파일**: UTKWindowBase.cs(CoGroup 신설)·UTKWindowManager.cs(배타 블록+가드)·ItemDescriptionWindowUTK/InventoryWindowUTK/RestaurantInitialPriceModalUTK/RestaurantWindowUTK/FishingUTK(CoGroup override) + 신규 Tests/EditMode/UTKWindowExclusivity254Tests.cs. 스펙: docs/254_ROUND_SPEC.md.
   378|   188|
   379|   189|**Play 미실행 — 승인 대기. Play 확인**: 창 겹침 해소 체감(예: 인벤 열고 창고 열면 인벤 닫힘 / 상세정보는 인벤과 공존 유지 / 낚시 HUD는 유지) + [254차][WinExcl] 로그. **커밋 승인 대기(253차 누적분과 함께).**
   380|   190|
   381|   191|## 12-04 15:3x — 253차 — 화살 조준 카메라 동결 근원 수리 + 벤치 보유재료 그리드 6행 정합 + F키 진단 선심 (컴파일 CS0·baseline 1:1 — Play 대기)
   382|   192|
   383|   193|**A. 화살/카메라 근원 확정·수리**: 근원 = `PlayerMovement.HandleCameraShake()` 비활성 else 분기가 매 프레임(Update 위상) `_cameraOriginalLocalPosition`(바인드 시 캡처=스폰 포즈)을 localPosition에 복원 → position만 리셋·회전 생존([CameraWriterAudit] 실측 3점 일치: 루트 카메라라 localPosition==position / Update 조준이 스폰 포즈 판독 → [BowAim] 67발 camPos=(0.30,11.50,-6.00) 동결 / LateUpdate ApplyFollowCamera 재기록 → 렌더 정상). 수리 = 구 필드·캡처·복원 5곳 완전 제거 → `_cameraShakeLastOffset` 월드 additive(strip+얹기, 80-P5 선례)로 대체, 비활성+오프셋 0 = 카메라 위치 무기록. A2 = `TryGetTrackedAimCameraSnapshot(out Camera,out Vector3)` 신설 게터 + ArrowManager.TrySolveAim 레이 산출 직전 추적 스냅샷 소비·즉시 원복(게이트: 팔로우 억제 미적용/카메라 일치/2프레임 신선) + [BowAim] `snap=` 토큰(rayO==snap 검증). 배제 근거: TopDown/Arena/Indoor/Showcase/Dialogue는 pos+rot 동시 기록(회전 생존과 모순)·CinemachineBinder 무기록·CombatCameraEffects는 진폭 ~0.05.
   384|   194|
   385|   195|**B. 벤치 보유재료 그리드**: 부정합 근원 = 셀 25개(5행) vs StorageGridBounds.height 537.6 = 6행 총합(6×81.6+5×9.6) → 하단 1스트라이드 빈밴드. 수리 = StorageCellCount 25→30(6행×5열) + 말행 marginBottom 절단(세로 총합 537.6, 오버플로우 0). 크로스체크: 창고 그리드 GetStorageGridContentHeight(30)==537.6 동일 기하 일치. 셀/갭/bounds Figma 상수 불변.
   386|   196|
   387|   197|**C. F키 병사 상호작용**: 사용자 마지막 Play에서 F키 로그 0건·SoldierInteract 로그 0건. 진단 로그 3분기 선심([253차][F키] 진입/병사 발견/폴백 종단) + 게이트 감사 결함 0(radius 2.5·layers Everything·kb null 가드·IsAlive·F 홀드 충돌 없음) + SoldierInteractUTK UIRoot null 시 1행 경고. 키보드단절(248~249차 미해결) 잔존 시 다음 Play에서 진입 로그 0건으로 국소화 가능.
   388|   198|
   389|   199|**검증(구현 4위임 + QA 2위임; 2차 QA 런 600s 타임아웃이나 배치는 독립 완주 → 부모 XML 판독 회수 [64차 선승인])**: 컴파일 compile253b error CS **0**(1차 런 CS0165 1건 — CS0165 최소 수리: trackedPos 기선언). **전수 EditMode 3167/3147/20 = baseline 19건 이름 1:1 유지·GONE 0**·신규 실패 1건(핀 리터럴 stale — CS0165 수리와 불일치)→핀 진화(근거: 컴파일 필수 수리) 후 집중 런 ArrowAimTrackedCameraTests **8/8 GREEN**. 신규 14건 = ArrowAimTrackedCameraTests 8 + SoldierInteractFDiagTests 3 + CraftBenchStorageGridGeometry253Tests 3 → **14/14**.
   390|   200|
   391|   201|**파일**: PlayerMovement.cs(셰이크/게터/F키 로그)·ArrowManager.cs(소비/토큰/CS0165)·CraftBenchBaseUTK.cs(30셀)·SoldierInteractUTK.cs(경고)·CraftBenchStorageCellFigma242Tests.cs(핀 갱신) + 신규 테스트 3파일. 스펙: docs/253_ROUND_SPEC.md.
   392|   202|
   393|   203|**Play 미실행 — 승인 대기. 다음 Play 판독 항목**: [BowAim] snap= 토큰 일치(조준 tracked) · CameraPhaseProbe252 위상 요약 · [252차][CraftStorageRect] 그리드 덤프(30셀 6행 정합) · [253차][F키] 로그(F키 무응답 국소화). **커밋 승인 대기.**
   394|   204|
   395|   205|
   396|   206|## 12-04 13:3x — 252차 — 화살 조준 카메라 진단 체인+UI 정합+탑승 공격+원형 상호작용 전환 (커밋 bced8530 — 기록 백필)
   397|   207|
   398|   208|화살: [BowAim] 발사 로그 렌더바인딩/TrackedAim/Main/전수 인스턴스+카메라 컴포넌트 덤프·CameraWriterAudit 무조건화·CameraPhaseProbe252 위상 포렌식(외부 기록자 확정 — 카메라 position만 생성 포즈 리셋·회전은 추적 생존). UI: F키 병사→원형 상호작용창(SoldierInteractUTK 315:138) 직접 개방+병사 옆 앵커·상호작용 패널 배치 실패 진단 덤프·인벤 첫 개방 12프레임 트레이스(카운터 결함 수리)·벤치/요리창 보유재료 rect 덤프. 탑승 공격: 좌클릭 억제 게이트 해제(근접/활/큐)+탑승 자세 보호 가드 3건+발길질 달리기 정지 엣지 트리거+공격 후 SitHold 복귀 모니터. 테스트: HotbarHoldKey/MountKick/BombReleaseAim189 핀 계약 진화 — 집중 107·96·89·35/35 GREEN. 말 GLB(백마/적토마 등 46M) UserProvided 추가. ※ 라운드 완료 시점 기록 누락 → 253차에서 백필(감독자 세션).
   399|   209|
   400|   210|## 12-04 00:0x — 251차 — G3 전수 재판정 + Figma 잔존 소급 11프레임 + 코드 5창 (QA GREEN — Play 대기)
   401|   211|
   402|   212|**전수 재판정(REST digest 67프레임 일괄)**: 활성 창 배경 잔존 소급 대상 11프레임 특정 — ①fill만 3종(243:3 WeeklyTax·210:169 고용비·302:2 말길들이기 #11151B+불투명 스트로크) ②완전 소급 2종(280:163/280:381 투기장 결과 — 스트로크/r 부재) ③물약상태 173:4(#0B0E14@0.851+스트로크@0.8) ④이벤트영상 246:141(w1.0·r10) ⑤상호작용 4변형(163:4/45/64/83 — @0.700/@0.500 미세 이탈, r9.6 유지). MCP 23콜 적용 → REST 재실측 **11/11 ALL OK**.
   403|   213|
   404|   214|**코드 5창(위임 1배치 145s)**: WeeklyTaxWindow(108행 fill→GlassPanelFill, 보더/r 기존 정합)·MercenaryPaymentNotice(팔레트 RootFill 상수→GlassPanelFill)·DynamicEvent(fill+border 1.0→GlassStrokeWidth+r6→GlassRadius **[계약 진화 G3]** — 246:141 r14.4 재실측 근거)·ArenaResultWindow(ApplyFigmaGlass(root) 승패 공용 경로 1회 — 투명호스트+ArenaResultRoot, 125차 RootBg 라인 유지 오버라이드 승계)·HorseTaming(FrameBg #11151B→GlassPanelFill + 루트 스트로크→GlassPanelStroke/Width — **HorseTamingFigma302Tests 96행 핀 갱신 [계약 진화 G3]**, 삭제 0). 신규 Assets/Scripts/Tests/EditMode/FigmaG3_RemainingGlassTests.cs.
   405|   215|
   406|   216|**양측 일치 구-era 보류 그룹 확정(단일값 통일 시 사용자 지명 대기)**: NPC대화 163:23+187:14(@0.45·@0.300·r9.6) · **월드맵 지역리스트/선택정보 95:188/95:255(@0.80)** — WorldMapWindowUTK 동일값 + WorldMapFigma124Tests:180 핀 = 124차 의도적 계약(코드 핀 테스트 존재가 의도성 증거).
   407|   217|
   408|   218|**소급 대상 외 분류(기록)**: 2겹 씬 근사 루트 16종(15:4·63:5/64:2/64:337·69:4·70:4·72:4/80/143·74:4/76:7·83:4·84:4·93:230·160:4·94:6 폐기 — 루트 #000000+구색@0.75~0.88 = 게임씬 근사물, 본체는 내부 패널 이미 글래스) · HUD/지도/아이콘/게이지 도메인(23:6·95:167·40:44·지역마커 3·101:5/110:14·175:65·156:18/172:2) · HUD 주석(315:50/315:64) · 314:2 MCP 테스트.
   409|   219|
   410|   220|**검증(부모 게이트)**: 컴파일 error CS **0** · 집중 EditMode **13/13 GREEN, 0 실패**(FigmaG3 신규 + HorseTaming 갱신 + WeeklyTax/Mercenary/DynamicEvent/ArenaResult 인접 계약 무오염). 함정 기록: Figma nodes API 배치 20 → HTTP 500(일시) — 배치 10+백오프 재시도로 해소. **Play 미실행.** · **전수 EditMode 3153/3134/19 — baseline 19건(240차) 이름 집합 1:1, NEW 0/GONE 0** — G1~G3 누적 회귀 0 확증(매트릭스 재판정 병행: 실행 가능 잔여 0 — B1·단일값 통일은 지명 대기, Figma 단독 표기분은 grep 한계 오집계 선례 확인).
   411|   221|
   412|   222|**Play 확인 후보(누적)**: 기존 10개 신규 UI + G1 7창 + G2 6창 + G3 5창 글래스 체감 + 원형 상호작용 닫기 + 물결 연출. **B1 WeeklyTax 진입경로·NPC대화/월드맵 패널 단일값 통일 — 사용자 지명 대기.**
   413|   223|
   414|   224|     1|## 12-03 23:5x — 251차 — G1 잔여 활성창 크롬 글래스 전환(코드 7창) + G2 Figma 소급 7프레임+코드 6창 (QA GREEN — Play 대기)
   415|   225|     2|