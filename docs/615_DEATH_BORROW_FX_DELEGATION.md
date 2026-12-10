# 위임 지시서 — [615차] death 클립 차용 + 러지 타격 FX 소비처 (구현 서브에이전트용)

> **중간 서술 없이 즉시 편집 실행. 최종 요약 10줄 이내.**
> **Unity 배치(컴파일/테스트/임포트) 절대 실행 금지 — 부모가 검증한다.** 편집+grep 자가검증만.
> 이 지시서 본문이 진짜 — 별도 파일 탐색 금지. 아래 앵커는 부모가 실측 확정한 값이다.

## Task A — deer 소스 리타깃에 사망 차용 (올리게이터·토끼 Death)

파일: `Assets/Editor/MonsterAnimImportBatch.cs`

**배경**: deer 소스(BabyFawn)에는 카탈로그 death 키가 부재(QUADRUPED_ACTION deer_*에 사망 없음) →
Swamp_Alligator/Fantasy_Rabbit 컨트롤러에 Death 상태가 생략됐다. RETARGET_MAP.json 실측(39본 deer/horse
동일 명명·체인)이므로 horse 소스(BabyBoar)의 horse_death_front를 동일 리바인드로 차용 가능.

**편집 1** — L982~993 블록을 아래로 **문자 단위 교체**:
```csharp
                // 소스 세트: BabyBoar(horse 신규 4키) / BabyFawn(deer 신규 2키) — 각 대상의 매핑표 source_fbx_prefix 기준.
                // [615차] deer 소스에 사망 키 부재(QUADRUPED_ACTION deer_* 사망 없음) → horse 소스(BabyBoar) 차용 —
                // RETARGET_MAP 실측(39본 deer/horse 동일 명명·체인)으로 리바인드 동일 성립.
                var srcPrefix = rt.source_fbx_prefix;
                var wanted = srcPrefix == "BabyBoar"
                    ? new[]
                    {
                        ("BabyBoar", "horse_death_front",   "Death", false),
                        ("BabyBoar", "horse_startled_left", "Hit",   false),
                        ("BabyBoar", "horse_idle_1",        "Idle",  true),
                        ("BabyBoar", "horse_rear_up",       "Roar",  false),
                    }
                    : new[]
                    {
                        ("BabyFawn", "deer_idle_1",        "Idle", true),
                        ("BabyFawn", "deer_startled_left", "Hit",  false),
                        ("BabyBoar", "horse_death_front",  "Death", false), // [615차] 사망 horse 소스 차용
                    };
```

**편집 2** — 직후 루프(L997~999)의 튜플 분해와 BuildRetargetClip 인자 교체:
```csharp
                foreach (var (srcPfx, src, suffix, loop) in wanted)
                {
                    var clip = BuildRetargetClip(rt.monster, src, srcPfx, leafMap, modelPaths, softFail: true);
```
(기존 `foreach (var (src, suffix, loop) in wanted)` + `BuildRetargetClip(rt.monster, src, srcPrefix, ...)` 대체.
`srcPrefix` 변수는 상단 삼항 조건에 계속 사용되므로 삭제 금지.)

자가검증: `grep -c 'srcPfx' Assets/Editor/MonsterAnimImportBatch.cs` ≥ 2, `grep -c 'horse_death_front' Assets/Editor/MonsterAnimImportBatch.cs` ≥ 3(기존 horse 분기+소스 추출 목록+신규).

## Task B — 러지 타격 임팩트 FX (LungeStrike 소비처)

파일: `Assets/Scripts/Systems/Animation/Procedural/SpecialCreatureAnimator.cs`

**편집 3** — `AdvanceLunge` 내 타격 블록(L621~625, 아래 원문):
```csharp
            if (CreatureAttackMath.IsStrikeMoment(phase01) && !_strikeFired)
            {
                _strikeFired = true;
                LungeStrike?.Invoke();
            }
```
→ 아래로 교체:
```csharp
            if (CreatureAttackMath.IsStrikeMoment(phase01) && !_strikeFired)
            {
                _strikeFired = true;
                LungeStrike?.Invoke();
                if (Application.isPlaying) SpawnStrikeFx(); // [615차] EditMode 시임 오염 방지(126차 함정) — FX는 Play 전용
            }
```

**편집 4** — `AdvanceLunge` 메서드 닫는 중괄호 직후(파일의 `// ════════════════════════ 캐싱 / 정리` 구분선 앞)에 신규 메서드 추가:
```csharp
        /// <summary>[615차] 러지 타격 임팩트 FX — ShockwaveRingFX 재사용(프리미티브 계약, 벡터메시 금지).
        /// 은은한 착지 링+전방 스파크(과장 금지 — 은신 라운드 FX 절제 방침 준용).
        /// EditMode 금지 — Application.isPlaying 가드는 호출부(AdvanceLunge) 소유.</summary>
        void SpawnStrikeFx()
        {
            Vector3 origin = transform.position + transform.forward * 0.5f + Vector3.up * 0.15f;
            var tint = new Color(1f, 0.85f, 0.55f); // 흙먼지 톤
            ShockwaveRingFX.Spawn(origin, 0.7f, tint, 0.28f);
            ShockwaveRingFX.SpawnDirectionalSpark(origin, transform.forward, tint, 0.22f);
        }
```
(ShockwaveRingFX는 `Assets/Scripts/Systems/ShockwaveRingFX.cs` — `public static void Spawn(Vector3, float, Color, float)` /
`SpawnDirectionalSpark(Vector3, Vector3, Color, float = 0.3f)`. 동일 어셈블리 — using 추가 불요(바깥 네임스페이스 탐색).)

자가검증: `grep -c 'SpawnStrikeFx' <파일>` = 3(호출+정의+주석), `grep -c 'Application.isPlaying' <파일>` ≥ 1.

## Task C — 소스계약 핀 2건 (테스트)

파일: `Assets/Scripts/Tests/EditMode/MonsterClipAnimatorTests.cs` — 기존 PhaseE 테스트 근처에 추가.
- 핀 1: `MonsterAnimImportBatch` 소스에 `"horse_death_front"`과 `"deer_startled_left"`가 **동시 존재**(deer 분기 차용 계약) — 전체 파일 소스 어서션(176차 스코프 오판 회피).
- 핀 2: `SpecialCreatureAnimator` 소스에 `"if (Application.isPlaying) SpawnStrikeFx()"` 존재 — EditMode 안전 가드 계약(도달성 핀: 가드 문자열까지 포함).
- 테스트명: `PhaseE615_DeerSourceDeathBorrow_SourcePinned` / `PhaseE615_StrikeFx_PlayOnlyGuard_SourcePinned`. 차수 표기 [615차] 통일.

자가검증: 파일 괄호 균형(python count), 신규 핀 문자열이 실제 구현 소스에 존재하는지 grep 사전검증(184차 핀-코드 불일치 예방).

## 보고 양식
파일별 편집 요약(줄 수) / 자가검증 grep 결과 / 미해결 없음 여부. 컴파일·배치 실행 금지 준수 명시.
