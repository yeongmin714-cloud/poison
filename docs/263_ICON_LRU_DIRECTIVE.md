# [263차] 아이콘 캐시 LRU 교체 지시서 — GblItemIconRenderer 하드캡 조용한 폴백 수리

> 정책: docs/AGENT_DELEGATION_POLICY.md 준수. **커밋/add 금지.** 구현 서브 전용.

## 배경 (사용자 실측 + 263차 진단 확정)
- 물약제작 패널의 약병(drug_01~10)이 GLB 없을 때의 대체 기본 이미지(절차 아이콘)로 표출.
- 263차 배치 프로브(DrugIconResolveProbe263Tests, 17/17 통과)로 GLB 임포트·Resources.Load·HasModel·ResolveModelKey·CreateDrugItem id 체계 전부 정상 확인.
- 근원: `GblItemIconRenderer.MaxCacheSize=200` 하드캡 — 초과 시 **조용히 null 반환**(로그 0건) → 절차 폴백.
  프로젝트 베이크 가능 GLB 아이템 395종 > 200 — 부팅~UI 오픈 순서로 먼저 200개가 채워지면
  물약제작 패널에서 최초 접근하는 약병이 희생. eviction 없어 세션 내 복구 불가.
- 사용자 승인 수리안: **2번 — LRU 교체 도입** (상한 200 유지, 최오션 아이콘 파기 후 신규 수용).

## Scope files (이 파일만)
- `Assets/Scripts/UI/GblItemIconRenderer.cs`

**테스트 코드 수정 금지.** 기존 테스트가 구 하드캡 계약("상한 초과 시 null")을 핀하면 수정하지 말고
보고서에 파일·테스트명·라인만 열거(감독자 판정 대기).

## 설계 (최소 변경 — 구조 신설 최소화)
현행 구조(263차 기준, 라인 번호는 ±):
- `private const int MaxCacheSize = 200;` (~152행, 주석 "초과 시 새 베이크 중단")
- `private static readonly Dictionary<string, Texture2D> _iconCache;` (~158행)
- 캐시 히트 경로 GetOrCreateIcon ~199-204행: TryGetValue → null이면 Remove → return cached
- 캡 검사 ~230-233행: `if (_iconCache.Count >= MaxCacheSize) return null;`  ← **제거 대상**
- 삽입점 A (동기 베이크) ~663행: `_iconCache[itemId] = copy;`
- 삽입점 B (큐 경로 Update) ~319행: `_iconCache[job.itemId] = tex;`

변경:
1. LRU 보조 자료구조 신설(정적):
   - `private static readonly LinkedList<string> _lruOrder;` (front=최근, back=최오션)
   - `private static readonly Dictionary<string, LinkedListNode<string>> _lruNodes;`
   - `private static bool _evictionLogged;` (세션 1회 로그 플래그)
2. 헬퍼 2개 신설:
   - `CacheInsert(string itemId, Texture2D tex)` — 기존 노드 있으면 노드 제거+구텍스처 파기;
     `Count >= MaxCacheSize`면 최오션(back) 제거: `Object.Destroy(tex)` + `_iconCache.Remove` + 노드 제거;
     첫 교체 시 1회 로그: `[GblItemIconRenderer] 아이콘 캐시 상한 200 도달 — LRU 교체 개시 (교체: <evictedId>)`;
     이후 `_iconCache[itemId]=tex;` + 노드 AddFirst.
   - `TouchRecent(string itemId)` — 노드 있으면 AddFirst로 이동(값 갱신 없음).
3. 캡 검사(`return null` 분기) **삭제** — LRU가 자리를 만들어 주므로 상한 도달로 인한 null 소멸.
4. 캐시 히트 경로: `return cached` 직전 `TouchRecent(item.id)`. 파괴 텍스처 경로(Remove)에 노드 정리 추가.
5. 삽입점 A·B를 `CacheInsert(...)`로 교체(값이 이미 있던 재삽입 케이스 포함 — 헬퍼가 처리).
6. MaxCacheSize 주석 갱신: "초과 시 최오션 LRU 교체(조용한 폴백 폐지 — 263차)".
7. OnDestroy/CleanupQueue 무변경(캐시 유지 계약 유지). `_knownMissing` 무변경.

## 안전 근거 (보고서에 명시)
- 표시 중 아이콘은 직전 `GetOrCreateIcon` 호출로 터치(MRU)되므로 교체 대상에서 사실상 제외.
- 교체 대상 파기 시 `Object.Destroy`(HideAndDontSave 텍스처 전례 준수). DestroyImmediate 금지(레이어 규약).
- 모든 호출 메인스레드 단정(Unity API — 병행 처리 없음).

## 완료 기준
1. `Assets/Scripts/UI/GblItemIconRenderer.cs` 외 파일 무변경(git status로 증명).
2. 컴파일 CS0 — 배치 컴파일 증거(로그 경로).
3. 변경 diff 전문 제출(git diff -- {파일}).
4. 구 하드캡 계약 핀 테스트 유무 열거(수정 금지 — 보고만).

## 산출물
한국어 보고: 변경 요약 + diff 경로 + 컴파일 증거 경로 + 핀 테스트 조사 결과 + 미검증 항목 열거.
