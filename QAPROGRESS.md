## 12-04 00:0x — 251차 — G3 전수 재판정 + Figma 잔존 소급 11프레임 + 코드 5창 (QA GREEN — Play 대기)

**전수 재판정(REST digest 67프레임 일괄)**: 활성 창 배경 잔존 소급 대상 11프레임 특정 — ①fill만 3종(243:3 WeeklyTax·210:169 고용비·302:2 말길들이기 #11151B+불투명 스트로크) ②완전 소급 2종(280:163/280:381 투기장 결과 — 스트로크/r 부재) ③물약상태 173:4(#0B0E14@0.851+스트로크@0.8) ④이벤트영상 246:141(w1.0·r10) ⑤상호작용 4변형(163:4/45/64/83 — @0.700/@0.500 미세 이탈, r9.6 유지). MCP 23콜 적용 → REST 재실측 **11/11 ALL OK**.

**코드 5창(위임 1배치 145s)**: WeeklyTaxWindow(108행 fill→GlassPanelFill, 보더/r 기존 정합)·MercenaryPaymentNotice(팔레트 RootFill 상수→GlassPanelFill)·DynamicEvent(fill+border 1.0→GlassStrokeWidth+r6→GlassRadius **[계약 진화 G3]** — 246:141 r14.4 재실측 근거)·ArenaResultWindow(ApplyFigmaGlass(root) 승패 공용 경로 1회 — 투명호스트+ArenaResultRoot, 125차 RootBg 라인 유지 오버라이드 승계)·HorseTaming(FrameBg #11151B→GlassPanelFill + 루트 스트로크→GlassPanelStroke/Width — **HorseTamingFigma302Tests 96행 핀 갱신 [계약 진화 G3]**, 삭제 0). 신규 Assets/Scripts/Tests/EditMode/FigmaG3_RemainingGlassTests.cs.

**양측 일치 구-era 보류 그룹 확정(단일값 통일 시 사용자 지명 대기)**: NPC대화 163:23+187:14(@0.45·@0.300·r9.6) · **월드맵 지역리스트/선택정보 95:188/95:255(@0.80)** — WorldMapWindowUTK 동일값 + WorldMapFigma124Tests:180 핀 = 124차 의도적 계약(코드 핀 테스트 존재가 의도성 증거).

**소급 대상 외 분류(기록)**: 2겹 씬 근사 루트 16종(15:4·63:5/64:2/64:337·69:4·70:4·72:4/80/143·74:4/76:7·83:4·84:4·93:230·160:4·94:6 폐기 — 루트 #000000+구색@0.75~0.88 = 게임씬 근사물, 본체는 내부 패널 이미 글래스) · HUD/지도/아이콘/게이지 도메인(23:6·95:167·40:44·지역마커 3·101:5/110:14·175:65·156:18/172:2) · HUD 주석(315:50/315:64) · 314:2 MCP 테스트.

**검증(부모 게이트)**: 컴파일 error CS **0** · 집중 EditMode **13/13 GREEN, 0 실패**(FigmaG3 신규 + HorseTaming 갱신 + WeeklyTax/Mercenary/DynamicEvent/ArenaResult 인접 계약 무오염). 함정 기록: Figma nodes API 배치 20 → HTTP 500(일시) — 배치 10+백오프 재시도로 해소. **Play 미실행.** · **전수 EditMode 3153/3134/19 — baseline 19건(240차) 이름 집합 1:1, NEW 0/GONE 0** — G1~G3 누적 회귀 0 확증(매트릭스 재판정 병행: 실행 가능 잔여 0 — B1·단일값 통일은 지명 대기, Figma 단독 표기분은 grep 한계 오집계 선례 확인).

**Play 확인 후보(누적)**: 기존 10개 신규 UI + G1 7창 + G2 6창 + G3 5창 글래스 체감 + 원형 상호작용 닫기 + 물결 연출. **B1 WeeklyTax 진입경로·NPC대화/월드맵 패널 단일값 통일 — 사용자 지명 대기.**

     1|## 12-03 23:5x — 251차 — G1 잔여 활성창 크롬 글래스 전환(코드 7창) + G2 Figma 소급 7프레임+코드 6창 (QA GREEN — Play 대기)
     2|