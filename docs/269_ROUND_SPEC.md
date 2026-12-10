# 269차 스펙 — 은신 장비 커버·비네트/파티클 제거·V홀드 막기 쇼크웨이브·폭탄 아이콘 소멸·장비 부착 재진단

> 작성: 감독자 (269차). 사용자 지시 5항목 + 장비 부착 재보고 1건.
> 구현 서브에이전트는 본 문서를 유일한 지시서으로 삼는다. 확정 전 수리 금지 원칙 준수 — F는 진단 우선.
> 검증 규약: 컴파일 error CS=0, 신규 EditMode 실패 0, baseline 19건 이름 1:1 유지.

---

## A. 은신 — 착용 장비까지 은신 피드 적용 (StealthSystem.cs)

**현상(사용자)**: 은신 시 플레이어 본체만 반투명, 착용 장비(투구/갑옷/신발/장갑/방패/무기/홀드 아이템)는 선명 잔존.

**근원(감독자 리컨 확정)**: `StealthSystem.cs`
- `EnsureFeedCache()`(L419~453) — `if (_feedMaterials != null && _feedMaterials.Length > 0) return;` 로 **캐시 1회 수집 후 고정**.
- 장비 비주얼은 전부 플레이어 계층 하위 본에 부착(`ArmorVisualAttachSystem` L661 `Instantiate(bonePrefab, bone)` — 본=플레이어 자손)이므로 계층 커버는 가능하나, **첫 은신 토글 이후 부착된 장비는 캐시에 없어 피드 누락**.

**수리 요구**:
1. 은신 ON 진입(`ToggleStealth`의 ON 전이 + `ForceExitStealth` 제외)마다 캐시를 **강제 재수집**(캐시 필드 null 리셋 후 `EnsureFeedCache`) → 부착 순서 무관 전 렌더러 커버.
2. 은신 유지 중 신규 부착 커버 — 은신 중 0.5~1.0s 주기 리스캔: 신규 머티리얼만 피드 적용, 기존 `_feedOrigBase/_feedOrigColor` 원본 캡처는 절대 덮어쓰지 않음(멱등).
3. OFF 복원 경로 무손상 — 복원은 현재 적용된 머티리얼 전부(캡처 맵 기준) 원복. 리스캔으로 캐시를 갈아끼울 때 **적용 중인 머티리얼의 원복 소실 금지**(캡처 맵은 유지, 복원은 맵 순회로 안전화 권장).
4. `STEALTH_FEED_ALPHA 0.45`·URP `_Surface`/blend 세팅 등 기존 피드 수식 무수정.

**검증(구현)핀**: 신규 테스트 클래스(예: `StealthEquipFeed269Tests`) — ①캐시 재수집 후 신규 렌더러 포함 판정 ②재적용 멱등(원본색 중복 캡처 없음) ③OFF 복원 원본색 일치.

---

## B. 은신 화면 테두리 어두운 사각 제거 (StealthSystem.cs)

**현상(사용자)**: 은신 시 화면 테두리에 어두운 사각(비네트 4면 스트립) 표시 → 제거 요구.

**근원**: `StealthSystem.OnGUI()`(L519~540) — 40px 검정 스트립 4면 드로잉(`_vignetteColor` 알파 0.3).

**수리 요구**:
1. OnGUI 비네트 드로잉 철수 — OnGUI 전체가 비네트 전용이므로 메서드+호출 제거 가능.
2. 연계 필드 정리: `_vignetteColor/_vignetteBorderSize/_vignetteTexture` + `CreateVignetteTexture()`(Start L106 호출 포함) + `OnDestroy`의 텍스처 파괴 분기.
3. HUD 은신 아이콘/발각 게이지(HUD.cs)는 **무손상** — 은신 표시 수단은 HUD가 담당.

**검증핀**: 소스 핀 — OnGUI 비네트 드로잉/`_vignetteTexture` 부재 계약(폐기 주석은 패러프레이즈 — 핀 리터럴 자기 부정 오실패 선례 회피).

---

## C. 은신 초록 파티클 제거 (StealthCloakFX.cs)

**현상(사용자)**: 은신 시 플레이어 주변 초록색 파티클 → 전부 제거 요구.

**근원**: `StealthCloakFX.AttachInternal`(L77~111) — 프리팹 파티클(Resources/FX/Cloak/StealthCloak, 263차 쉘 스파클 후보정) + 절차 폴백 셰이머(L166~229).

**수리 요구**:
1. **파티클 생성 경로 전부 철수** — 프리팹 인스턴스 미생성, 절차 셰이머 생성부 제거. `AttachInternal`은 빈 루트(RootName) + `CloakReanchor` + SFX 루프만 구성.
2. `RetunePrefabParticles` 및 263차 쉘 상수(ShellRadius/SpawnRate/SpawnSize)는 무용화 — 제거 또는 폐기 주석(파러프레이즈).
3. SFX 루프(`AttachLoopSfx`)·60s 재안착(`CloakReanchor`)은 **유지**.
4. 디스크 에셋(Resources/FX/Cloak/StealthCloak.prefab)은 **비수정**(asset-only 계약 — 런타임 경로만 변경).
5. `StealthCloakRetune263Tests` 핀 진화 — "파티클 부재" 계약으로 교체(Attach 후 파티클 시스템 0개/미재생 판정). 핀-코드 교차검증 후 리터럴 일치 확인.

**검증핀**: Attach 후 `StealthCloakFX_Root` 하위 ParticleSystem 0개 + SFX/리앵커 존재.

---

## D. V 홀드 = 지속 막기 상태 + 피격마다 쇼크웨이브 (PlayerCombat.cs + PlayerHealth.cs)

**사용자 확정(clarify)**: **V 홀드 = 계속 막기 상태 — 홀드 중 피격마다 쇼크웨이브.** (GOOD 등급도 쇼크웨이브 — 기존 264차c/267차 지면 FX=Small 에셋 계약 유지)

**현황(리컨)**:
- V 탭 → `TryStartParry()`(L640~671) 0.45s 창. 창 내 피격 = `TryParry()`(L769~838) 성공 → 지면 쇼크웨이브 에셋(Big/Small) + 접촉 FX.
- 개방 큐 링(L657): `ShockwaveRingFX.Spawn(cueP, 0.8f, …)` **절차 원형 링** — 사용자가 보는 "원형링" 후보.
- 창 밖/비패링 타입 피격 = 일반 피격(쇼크웨이브 없음).

**수리 요구**:
1. **V 홀드 추적** — `_parryKey` wasPressedThisFrame → 기존 `TryStartParry()` + 홀드 플래그 ON. 키 이탈(wasReleasedThisFrame/isPressed 폴링) → 홀드 OFF. 기존 0.45s 패막 창·등급 판정(`EvaluateParryGrade`)·데미지 흡수 로직 **무수정**.
2. **홀드 중 블록 자세 지속** — 홀드 유지 중 Parry 상태(Animator 트리거 "Parry", `HumanoidClipDriver` L451~458, `ParryStateShortNameHash` L916/934 참고)가 끝나면 재트리거하여 방패 들기 포즈 유지. `_proceduralAnim` 경로도 동일 정책. 클립 드라이버/프로시저 애니 양쪽 활성 경로 확인 후 적용, 불가능 경로는 보고(무리한 컨트롤러 에셋 수정 금지).
3. **홀드 중 피격마다 쇼크웨이브(등급·성공 무관)** —
   - 창 내 성공 패링 = 기존 FX 그대로.
   - 창 만료 후 홀드 지속 중 피격, 또는 비패링 타입 피격 → `PlayerCombat` 신규 public 메서드(예: `NotifyBlockImpact()`)가 지면 쇼크웨이브 Small 에셋(`ShockwaveRingFX.TrySpawnParryShockwave(groundP, big:false)`, 실패 시 기존 절차 폴백)을 발화. **피해량/흡수 처리는 기존 그대로**(FX 전용).
   - `PlayerHealth` → `PlayerCombat` 호출은 기존 리플렉션 패턴(`TryParryReflection` L299~ 선례) 준용(Core→Systems 제약).
4. **개방 큐 링 쇼크웨이브 교체** — L657 절차 `Spawn` → `TrySpawnParryShockwave(큐 위치 근방 지면, big:false)` 우선 + 로드 실패 시 기존 절차 폴백 행 유지(계약 무손상).
5. 스팸 가드 — 홀드 중 연속 피격에 링 과다 스폰 방지(짧은 쿨다운, 예: 0.25s) 권장. 히트스톱/화이트프레임 등 PERFECT 전용 연출은 성공 패링에만 유지.

**검증핀**: ①큐 링 에셋 경로 핀 ②홀드 피격 FX 경로 핀(창 밖 피격 → TrySpawnParryShockwave 호출) ③등급 판정/흡수 로직 불변 핀. 기존 `PlayerCombatParryInputTests` 등 무손상.

---

## E. 폭탄 전량 소모 시 핫바 아이콘 소멸 (HotbarUIUTK.cs)

**현상(사용자)**: 폭탄 모두 소모 → 핫바 슬롯에 폭탄 아이콘 잔존(카운트 0).

**근원**: `RefreshSlot`(L742~775) — 인벤 조회 실패 시 `PlayerInventory.GetItemById`(정적 정의) 폴백 → 아이콘 재설정. 소진 폭탄은 정의가 존재해 아이콘 잔존. (`BombArmController.ClearQuickslotForBomb` L974~983은 구 QuickSlotManager만 정리 — UTK 핫바 미커버)

**수리 요구**:
1. `RefreshSlot`에서 **폭탄(`item.isBomb`)이고 `GetInventoryCount(itemId) == 0`** → `SetIcon(null)` + `SetCount(0)` + `SetRank("common")` (정적 정의 폴백 차단).
2. 재입수 시 아이콘 자동 복귀(`OnInventoryChanged`→`RefreshAllIcons` 기존 배선 — 무수정).
3. 폭탄 외 아이템(무기/장비/재료) 표시는 **무손상**.

**검증핀**: 소진 폭탄 슬롯 아이콘 null 계약 핀.

---

## F. 장비 부착 재진단 (ArmorVisualAttachSystem.cs — 진단 우선, 수리는 증거 확정 후)

**사용자 보고**: "여전히 장비가 부착이 제대로 안되어있어" — 268차 후속(skinK 본봉투 스팬 정정, vision 3회차 전 슬롯 PASS) 이후 첫 Play 체감 보고.

**절차(확정 전 수리 금지)**:
1. QA 서브에이전트가 Probe260 스타일 프로브를 **신규(프레시) 에디터 세션**에서 실행 — FitDump(전 슬롯 실측 치수/오프셋) + 게임뷰 전신 캡처 + 병사/플레이어 근접 캡처 산출.
2. 부모(감독자)가 캡처 vision 판독 — 268차 통과 기준 스냅샷(docs/268_ROUND_PLAN.md — 방패 ≈0.79m·투구 0.67m·갑옷 0.96m·신발 0.50m) 대조.
3. 판정 분기:
   - 프로브 PASS → 유저 세션 스테일(구버전 코드 실행) 의심 보고 — 재Play 요청.
   - 프로브 결함 → **상수 직접 트림 자가 루프**(사용자 승인 루프) 진입 — 후속 위임으로 트림+재프로브.

---

## 범위 파일 (scope files)

구현:
- `Assets/Scripts/Systems/StealthSystem.cs` (A, B)
- `Assets/Scripts/Systems/StealthCloakFX.cs` (C)
- `Assets/Scripts/Systems/PlayerCombat.cs` (D)
- `Assets/Scripts/Core/PlayerHealth.cs` (D)
- `Assets/Scripts/UI/Toolkit/HotbarUIUTK.cs` (E)

테스트:
- `Assets/Scripts/Tests/EditMode/` — 신규 269 테스트 클래스 + `StealthCloakRetune263Tests.cs` 핀 진화 (A~E)

금지: 위 외 런타임 파일 수정, 에셋/프리팹/머티리얼 파일 수정, 애니 컨트롤러 에셋 수정, F 항목 사전 수리.

## 완료 기준

1. 컴파일 error CS=0 (기존 라운드 컴파일 절차 준용).
2. 집중 EditMode — 신규/진화 핀 GREEN + 기존 관련 클래스(Stealth/Parry/Hotbar 계열) GREEN, 신규 실패 0.
3. diff + 파일 경로 + 컴파일/테스트 산출물 경로 보고.
4. Play 실행 금지(부모 게이트) — 런타임 실증은 QA 서브가 별도 수행.
