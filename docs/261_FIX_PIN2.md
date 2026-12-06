# [261차] 핀 수리 2 — ArmorAlign261Tests 검색 문자열 정밀화 (1훈크 — 컴파일 금지)

> 전세: CS0019 수리는 완료됐으나 IndexOf가 727행 OR체인(`if (slot == ...Helmet || slot == ...Armor ...`)을 최초 출현으로 잡아 핀 거리 7611 ≥ 200 → 런타임 실패 예정(이전 서브 발견, 부모 소스 실측 일치).
> 정답: 검색 문자열에 `if (` 접두 + `)\n` 접미 — 727행은 Helmet이 먼저라 이 문자열과 불일치, 827행 단독 게이트만 매칭(부모 실측: 827행 `if (slot == EquipmentManager.EquipmentSlot.Armor)` + 828행 호출, 간격 ~60자).

## 수리 (Assets/Scripts/Tests/EditMode/ArmorAlign261Tests.cs — 이 1행만 교체)
현재:
```csharp
            int iArmorIf = normSrc.IndexOf("slot == EquipmentManager.EquipmentSlot.Armor", System.StringComparison.Ordinal);
```
교체:
```csharp
            int iArmorIf = normSrc.IndexOf("if (slot == EquipmentManager.EquipmentSlot.Armor)\n", System.StringComparison.Ordinal);
```
- 그 외 전부 무변경(iAlignCall/Assert/logic 그대로 — 거리 한도 200은 827행 기준 ~60자로 통과).

## 자가검증(컴파일 금지)
- normSrc( LF 정규화)에서 `if (slot == EquipmentManager.EquipmentSlot.Armor)\n` 출현 수 = 1(727행 불매칭 확인) + iAlignCall − iArmorIf < 200 시뮬레이션.

## 산출물
diff 요약 + 시뮬레이션 결과(출현 수·거리) + 범위 준수 선언. 한국어.
