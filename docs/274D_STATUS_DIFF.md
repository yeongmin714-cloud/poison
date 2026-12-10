# 274차 Phase D — StatusWindowUTK × 274_STATUS_FIGMA_DIGEST 전문 대조

- 진실원(단일 진실): `docs/274_STATUS_FIGMA_DIGEST.txt` (83:4 character-status-panel / 84:4 equipment-inventory-panel 전문)
- 대조 대상: `Assets/Scripts/UI/Toolkit/StatusWindowUTK.cs` (Figma255 상수 + 렌더 인라인) · `Assets/Scripts/Tests/EditMode/StatusFigma255Tests.cs`
- 전제: 스켈레톤(패널/섹션 박스·데칼·색)은 부모 대조에서 이미 일치 확인됨 — 본 문서는 값(fs/웨이트/색·기하 파생) 계층만 다룬다.
- 규칙: 주석에 사용자 지시 근거가 명시된 편차는 유지·면제 기록. [255차 수리] 주석에 사용자 근거가 없으면 원장(digest)으로 복원.

## 1. 수리 (4건)

| # | 항목 | 코드(수리 전) | 원장(digest) | 근거 |
|---|------|--------------|--------------|------|
| ① | `Figma255.FontTitleFluent` | 22 ([255차 수리] 24→22 — "251차 플루언트 제목 토큰 역산", 사용자 근거 부재) | **fs24.0/700** | 83:21·103 '상태 정보', 84:175 '장착 장비' |
| ② | `Figma255.FontSubtitleFluent` | 14.4 ([255차 수리] 13.2→14.4 — "부제 토큰", 사용자 근거 부재) | **fs13.2/500** | 83:22·104 'CHARACTER STATUS', 84:176 'LOADOUT MATRIX' |
| ③ | comp route 특수헤더 좌 '특수 상태 게이지' 색 | `GitHubDark.TextMain`(#F0F6FC) | **#8B949E** fs14.4/700 | 83:60·84:137 (statusOnly route [144차 #41]은 이미 정합 — comp route만 이탈) |
| ④ | comp route 특수헤더 우 'SPECIAL VITALS' 색 | `GitHubDark.TextSub`(#8B949E) | **#484F58** fs12/400 | 83:61·84:138 (statusOnly route [144차 #41]은 이미 정합 — comp route만 이탈) |

- ①②는 255차 수리 주석이 "사용자 근거"가 아닌 251차 토큰 역산에 근거 → 원장 복원. UTKTheme 공용 토큰(`FontTitleLarge=24`, `FontSubtitle=13.2`)과도 재정합.
- ③④는 274D 전문 대조에서 신규 발견 — comp route(StatusSpecialVitalsFigmaHeader)만 statusOnly route(SpecialVitalsHeader)와 색이 서로 뒤바뀌어 있었음. 원장 준닮음 수리.
- 수리 후 표기 주석: `[274차 D]` 근거(digest 노드 좌표) 인라인 병기.

## 2. 면제 (6건 — 유지, 기록만)

| # | 항목 | 코드 | 원장 | 면제 사유 |
|---|------|------|------|----------|
| 1 | `Figma255.FontButtonFluent` = 15.6 | 15.6 | 텍스트 fs 진실치 부재 | 원장 CloseBtn(83:23-26)은 `x-circle` 벡터 아이콘 — '×' 텍스트 fs 원장 값이 없어 복원 불가. 255차 가독성치 유지(면제) |
| 2 | CharacterName '코드네임: 아르테미스' fs26.4/700 생략 | 없음 | 83:31·112 fs26.4/700 #F0F6FC | 실데이터 소스 부재 — 데이터 위조 금지 계약(주석 L461 "No character-name source exists") 유지 |
| 3 | TelemetryOverlay 부재 | 없음 | 83:3-5·84:85-87 fs14.4/400 #484F58 ('SYSTEM_STATUS…'·'SECTOR…') | 프레임(1920×1080) 레벨 오버레이로 CSP/EP 패널 외부 요소 — UTK 창은 패널 2개만 렌더(배경·텔레메트리 스코프 밖). 구조 신설은 274D 범위 외(기록) |
| 4 | 특수 게이지 값/도트/필 색 | 허기=Accent(#58A6FF), 중독도=RankEpic(#A371F7) | 호감도 #BC8CFF / 중독도 #F2C94C (83:65-71·84:142-158) | [O10] 치환 계약(호감도→허기 실데이터) — 게임 데이터 매핑 사용자 확정 승계(주석 L613·L1279·L1318) |
| 5 | 게이지 서브라벨 '(신뢰 단계)'/'(안정 상태)' fs13.2/400 생략 | 없음 | 83:69·79 fs13.2/400 #8B949E | 상태 문자열 실데이터 소스 부재(주석 #45 기록) — 위조 금지 |
| 6 | Portrait 오버레이 텍스트 '3D 미리보기'/'-' | 플레이스홀더 | 83:35-36 'SYS_SCAN_ACTIVE'/'HP 100%' fs12/400 #58A6FF | fs·색(#58A6FF 12)은 정합 — 텍스트만 실데이터 정책 플레이스홀더(위조 금지) |

## 3. 노트 (원장 내 상이 — 코드 핀 유지)

- RarityText '전설적인 에이전트 (LEGENDARY)'·ClassType '클래스: 뱅가드' fs: 83:4 원장 **14.4**, 84:4 원장 **15.6** — 원장 두 프레임이 서로 상이. 코드는 83:4 진실치 14.4 핀([144차 #15/#16]) 유지 → 84:4 쪽은 원장 자체 불일치로 수리 대상 아님(기록).
- 'SPECIAL VITALS' fs: 코드 `FontFooterFluent=12` = 원장 fs12.0/400 정합(색만 ④로 수리).
- 'SYS_EQ_STABLE' fs12/400 #56E39F = 원장 84:177 정합(`UTKTheme.FontBadge=12`).

## 4. 일치 확인 (값 계층 — 전문 대조 결과 이탈 없음)

- 타이틀 그룹: PanelHeader 528×52.8 · TitleGroup 234×28 · CloseBtn 31.2×31.2 r7.2
- Identity: 528×84 r9.6 pad14.4(=Figma255.IdentityHeight) · Rarity 14.4/700 #BC8CFF · Class 14.4/400 #8B949E
- Portrait: 528×312 r9.6(=PortraitHeight) · HudOverlay 44.8 · 힌트/HP 12 #58A6FF
- Stats(83:4): 528×174.4 · LevelBlock 120×145.6 r7.2 · LEVEL 13.2/500 #8B949E · '85' 38.4/800 #58A6FF · EXP 12/400 #56E39F · 그리드 360×145.6 행22 · 라벨 15.6/500 #8B949E · 값 16.8/700 (ATK #58A6FF/DEF #F0F6FC/HP #FF7B72/AGI #F2C94C) · 구분선 #30363D 1.2 + 행간 9.1×2(합 145.6)
- Stats(84:4 분기): 528×157.8 · StatsGrid 360×104.4 · 행 26.1×4 · 구분선 없음(=CompStats* 핀)
- SpecialStats: 528×157 r9.6 pad16.8 · 헤더 17 · 라벨 15.6/700 #F0F6FC · 값 16.8/700 · 도트 7.2 · BarBg 7.2 r3.6 gap 7.2/10.2 · 카드 간격 y708.4(=84:135 local)
- EquipmentPanel: 531.6×936 · 헤더 52.8 · '장착 중인 장비' 19.2/700 #58A6FF · EquippedSection 483.6×230.4 · EquipGrid 427.2×172.8(5×2, gap 4.8/9.6) · ItemSlot 81.6 #21262D r9.6 · EQ 배지 22.6×15.8 #58A6FF, 'EQ' 9.6/700 #0B0E14 · TierStrip 81.6×3.6 · 아이콘 38.4 · 슬롯명 9.6/500 #8B949E · SidebarHeader 58.2 · '전술 배낭' 19.2/700 #F0F6FC · 'TACTICAL PACK' 12/400 #8B949E · InventoryGrid 445.2×465.6(행갭 14.4) · 카운트 13.2/500 #8B949E · SYS_EQ_STABLE 12/400 #56E39F

## 5. 테스트 핀 진화 ([274차 D])

- `StatusFigma255Tests.Figma255Constants_MatchTruthValues`: FontTitleFluent **24** · FontSubtitleFluent **13.2** 재핀(+[274차 D] 근거 주석), FontButtonFluent 면제 사유 주석.
- `CompositionReadability_FluentTokenPins`: 신규 `AssertLabelColors` 헬퍼로 특수헤더 색 핀(#8B949E / #484F58) 추가 — digest 84:137/138.
- 소스 계약: Figma255 상수 경유 유지, '상태 정보' 24f 리터럴 인라인 금지 유지.
