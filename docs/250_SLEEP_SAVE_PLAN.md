# 250차 수면·세이브 시스템 패널 구현 계획 (Figma 227:262 진실치 동봉)

> 승인: 사용자 "진행" (2026-12-03). Figma=단일소스 계약 — 본 문서가 227:262의 진실치 캡처.
> 정책: docs/AGENT_DELEGATION_POLICY.md — 구현/QA 서브 분리, Unity 배치는 QA 소관, git add/commit 금지.

## 1. 범위
- **P1** 신규 UTK 창 `SleepSystemPanelUTK` — Figma "수면 시스템 패널"(227:262, 624×1101) 정합. 스크롤 필요(세이브 슬롯 5개로 본문이 뷰포트 초과).
- **P2** 배선 전환: `Bed.OnInteract`(Bed.cs:109-115)가 `SleepUI.Instance.Show(this)` 대신 신규 패널 Open. 구 IMGUI SleepUI(SleepUI.cs 379행)는 은퇴(삭제 아님 — 호출부만 교체, 파일 유지).
- **P3** 세이브 배선: ①자동 저장 토글(수면 시작 시 AutoSave) ②수동 슬롯 5개 "지금 저장"(SaveManager 슬롯 API — **구현 전 SaveManager.cs:113-140 + SaveSlotUI.cs로 슬롯 API 실측 필수**) ③"저장 후 수면 시작" 대형 버튼 = 저장→TimeManager 수면 실행.
- **P4** 병사 장비 세이브 연동: `SaveData`(SaveManager.cs:113)에 `guardLoadouts` 필드 추가 + `GuardLoadoutHistory.ExportSaveData()/ImportSaveData()` 신설(249차 레지스트리 — key: 씬/이름, value: 6슬롯 ItemData 직렬화. ItemData 직렬화 가능 형태로 변환 필요 — 기존 horses/soldierWage Export 패턴 준용).
- **P5** QA: 컴파일 CS=0 + 집중 EditMode.

## 2. Figma 진실치 (227:262 — 624×1101, bg #13181f, border #30363d 50%, cornerRadius 14)
- **패널 제목행**(576×48, y27): moon 24아이콘 + "수면 시스템"(Noto Sans KR Bold 22 #f0f6fc) + 보조 "휴식 및 진행 상황 저장"(12 #8b949e) + 닫기 버튼(30×30, X 16).
- **수면 설정**(576 폭):
  - 휴식 장소 카드(576×70, y95, r10): 아이콘호스트 42×42(#1c232c r7, bed-double 22) + "전초기지 · 개인 숙소"(Bold 14) + "안전한 침대에서 충분한 휴식을 취합니다."(12 #8b949e) + 안전 배지(82×22 #58a6ff 8%bg, shield-check 14 + "안전 지역" 12 #58a6ff).
  - 수면 시간 헤더: "수면 시간"(Bold 16) + 우측 "24일차 · 밤"(12 #8b949e — TimeManager 실측 바인딩).
  - 기상 미리보기 카드(576×92, #58a6ff 8%bg r10): 현재 시간 32px Geist Mono(라벨 "현재" 12) | 중앙 "8시간 수면"(12 #58a6ff + arrow-right) | 기상 시간 32px #58a6ff(라벨 "기상 예정 · 25일차").
  - 시간 선택 3버튼(각 188×58 r7, 열간격 6? — x 45838/46032/46226 = 194 간격): 2시간/짧은 휴식, 4시간/가벼운 수면, 8시간/충분한 수면. 미선택=투명bg+보더, 선택=#58a6ff 채움+텍스트 #0b0e14.
- **회복 예상**(576×149): 헤더 "회복 예상"(Bold 16) + "8시간 수면 기준"(12). 카드 2개(각 283×92 r10): ①heart 16+"체력"(14)+"+36"(12 #58a6ff, Geist Mono) + 현재64→예상100(18px, 현재 #8b949e/예상 Bold #f0f6fc) + 게이지(255×4, track #58a6ff 8%, fill #58a6ff) ②zap+"기력" "+72" 28→100.
- **수면 안내**: info 14 + "수면 중에는 게임 시간이 흐르며, 부대원의 임무는 계속됩니다."(12 #8b949e).
- **세이브 섹션**(576×403, y567): 헤더 save 18+"세이브"(Bold 16)+"현재 진행 상황을 안전하게 보관"(12).
  - 자동 저장 카드(576×63 r10): "수면 전 자동 저장"(Medium 14)+"수면을 시작하면 자동 저장 슬롯에 기록합니다."(12)+토글 38×22 r11(#58a6ff 켬, 손잡이 ellipse 16 #0b0e14).
  - 수동 저장 목록: 헤더 "수동 저장 슬롯"(Bold 14)+"5개 슬롯"(12) → **5개 슬롯 카드**(556×81 r10, 행간 91): 슬롯아이콘 40×44(#1c232c r5, file-check-2 20) + "수동 저장 01~05"(Bold 14) + 상태("최근 저장"/"N시간 전" 11 #8b949e) + "전초기지 · 24일차 18:30"(12) + "PLAY TIME 12:48:06"(Geist Mono 11) + "지금 저장" 버튼(83×36 r7, #58a6ff 8%bg+보더 25%, 텍스트 14 Bold #58a6ff).
- **수면 실행**(576×90): 취소(124×46 r7 투명bg) + **"저장 후 수면 시작"**(440×46 r7 #58a6ff 채움, moon 18 + 텍스트 Bold 14 #0b0e14) + "Enter 확인 · Esc 닫기"(12 중앙).
- 스크롤바 8×248(thumb #58a6ff r999).

## 3. 아키텍처/계약
- 창 규약: 기존 UTK 창 선례 준용(UTKWindowBase 계열 — 구현 전 InventoryWindowUTK/CraftingWindowUTK의 창 골격·열기/닫기·Figma 1920 스케일 패턴 read 후 적용). 생성/부착은 UIToolkitBootstrap 패턴.
- 배선: `Bed.OnInteract`(Bed.cs:109-115) → `SleepSystemPanelUTK.Open(bed)` 신설. 구 SleepUI 호출부만 교체 — TimeManager.IsSleeping 폴백(SleepUI.cs:88-93) 로직은 신규 패널로 이관.
- 세이브: 자동 저장=수면 시작 시 `SaveManager.AutoSave()`(기존). 수동 5슬롯=SaveManager 슬롯 API(실측 후 배선). 저장 후 수면 시작=저장 실행→TimeManager.SleepFor(선택 시간).
- 병사 장비: SaveManager.cs:113 SaveData에 `guardLoadouts` 추가 — GuardLoadoutHistory.ExportSaveData()(키+6슬롯 id/rarity/count 직렬화)/ImportSaveData()(로드 후 리스폰 병사가 TryApply로 복원 — 249차 체인 재사용). 로드 타이밍: SaveManager 로드 완료 후 Import → 이후 스폰분 복원.
- 잠자기 버그 수리 완료분(250차 선행): IndoorFurniturePlacer.CreateBed에 Bed 컴포넌트+트리거 콜라이더 부착됨 — 재수정 금지.

## 4. 화이트리스트
- 신규: `Assets/Scripts/UI/Toolkit/SleepSystemPanelUTK.cs`(+meta 자동), `Assets/Scripts/Tests/EditMode/SleepSystemPanel250Tests.cs`(선택).
- 수정: `Assets/Scripts/Systems/Bed.cs`(호출부 교체만), `Assets/Scripts/Systems/SaveManager.cs`(SaveData 필드+import/export 호출만), `Assets/Scripts/Systems/GuardLoadoutHistory.cs`(Export/Import 신설만 — 기존 메서드 무변경).
- 금지: SleepUI.cs 삭제/대규모 수정, TimeManager, GES, 249차 수리부 재편집.

## 5. 검증 기준
- 컴파일 error CS=0 / E 잠자기 → 신규 패널 개방(Play) / 슬롯 저장→재시작 복원(Play) / 집중 EditMode GREEN.
