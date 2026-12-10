# 274차 Phase A 지시서(1) — 아이콘 "셀 꽉참" 갭 레이어 진단 프로브 (수리 금지·진단만)

> 계약 확정 [274차]: 아이콘 = 셀 꽉참(사용자 계약 2026-12-09). 원장 아이콘 래퍼(가방 38.4/81.6·ItemSlot 33.6/76.8·loot 38.4)는 **면제** — 이후 정합 대조에서 아이콘 래퍼 크기는 제외.
> 정책: docs/AGENT_DELEGATION_POLICY.md. 커밋 금지. 런타임 코드 수정 금지(Probe 신설만). 신규 .meta 금지(Unity 생성).

## 배경 (부모 리컨 확정)
- UTKSlot(UTKControls.cs L89): `_iconHost` = flexGrow1 + width/height 100% — **호스트는 이미 셀 내용영역을 채움**(ScaleMode.ScaleToFit — P22-7)
- 224차 인벤/핫바 패턴: iconHost Absolute + inset 4 + 셀−8 — "기본값과 등가"(잠금 목적 블록)
- .utk-slot USS: width/height 64px 고정 + 보더 2px(Theme.uss L160) — 창별 인라인 오버라이드 전제
- **미확정 가설(프로브로 결정할 것)**: 갭의 레이어는 ①아이콘 텍스처 자체에 투명 여백 베이크(컨텐츠 bbox < 텍스처) ②호스트가 셀을 못 채움(USS 마진/패딩 상호작용) ③슬롯 크기≠설계 셀(UTKSlot 64px 기본 잔존)

## Probe274IconFill.cs 요건 (신규, Assets/Editor/)
- 배치 실행 패턴: Probe273ParryFx 선례 준용(`-executeMethod Poison.Editor.Probe274IconFill.Run`, 로그 TestOutput/probe274.log + 요약 TestOutput/probe274_result.txt)
- 측정 3종 × 샘플 아이콘 최소 8종(실제 ItemIconDatabase.GetOrCreateIcon 경유 — 대표 아이템: 재료/음식/물약/무기류):
  1. **텍스처 컨텐츠 bbox** — 픽셀 알파>8의 bbox를 텍스처 전체 대비 %로(GetPixels32 스캔 — 128² 내외 소형이라 무부담)
  2. **호스트 채움률** — UTKSlot 실생성(cell 76.8/81.6/96 3종) + SetIcon 후 resolved layout: iconHost rect vs slot rect 비율(border/패딩 상호작용 포함)
  3. **슬롯 크기 정합** — 크래프트(Cooking/Alchemy/Weapon)·Loot·Inventory·Hotbar 창 코드가 슬롯에 넣는 인라인 size 값 수집(소스 grep 결과도 로그 병기)
- 산출: probe274_result.txt에 레이어별 판정 근거 표(텍스처% 평균/최소 · 호스트% · 셀 정합 표)
- 런타임 파일 무변경 증명(git diff --stat — Probe 신설 파일 외 0)

## 완료 기준
- TestOutput/probe274_result.txt + 캡처(필요시 Probe274_*.png) + 런타임 무변경 증명
- 판정(어느 레이어가 근원인지)은 **부모가 숫자로 확정** — 서브는 수집만
