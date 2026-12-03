using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// [241차 전 크래프트 물결 연출] 크래프트 계열 전 창 공용 완료/실패 연출 플레이어.
    /// CraftBenchBaseUTK(연금/대장) 전용이던 3페이즈 성공 연출을 추출·일반화하여
    /// CraftingWindowUTK(⚒ 제작하기)/CookingWindowUTK(요리) 등 UTKWindowBase 직속 창에도 배선한다.
    ///
    /// 계약(기존 제작완료 연출 계약 승계):
    ///  · 순수 장식 — 로직 결합 금지(호출부는 로직 전부 반영 후 호출).
    ///  · 드라이버: scheduleHost.schedule.Execute().Every(16ms) — 진행도 기반 순수함수 업데이트.
    ///  · 종료 가드: 호스트/플래시 호스트 탈착(panel==null) 시 조기 종료 — 스케줄러 미구동 환경(EditMode/배치)에서도 무해.
    ///  · 종료 시 오버레이 제거 + 결과 요소 scale 원복(1,1) / 재연출·재창 멱등(시작 시 이전 오버레이 제거).
    ///  · 오버레이 pickingMode Ignore — 입력 무시(장식 전용).
    ///  · 벡터메시 금지(84차 계약) — 일반 VisualElement+스타일만.
    ///
    /// 세대 토큰: 플레이어 인스턴스별 _generation — 연속 재연출 시 이전 세션 정리가 신규 세션 요소를
    /// 조기 제거하는 레이스를 방지한다(구 베이스 _craftFxGeneration 의미 승계).
    /// </summary>
    public sealed class CraftCompletionFxPlayer
    {
        // ── 3페이즈 성공 연출 상수(단일 진실원) ──
        // A 빛 차오름(왼→오 골드 물결) → B 번쩍(화이트 플래시) → C 조합품 등장(스케일 팝+골드 글로우)
        public const float GlowStaggerSec = 0.12f;     // 페이즈 A — 슬롯당 스태거 (s)
        public const float GlowInOutSec = 0.3f;        // 페이즈 A — 슬롯당 글로우 인/아웃 (s)
        public const float FlashStartSec = 0.72f;      // 페이즈 B — 번쩍 시작 시점 (s)
        public const float FlashFadeSec = 0.35f;       // 페이즈 B — 플래시 페이드아웃 (s)
        public const float FlashPeakAlpha = 0.85f;     // 페이즈 B — 플래시 알파 스파이크
        public const float ResultStartSec = 0.84f;     // 페이즈 C — 결과 등장 시점 (s)
        public const float ResultPopSec = 0.25f;       // 페이즈 C — 결과 스케일업 시간 (s)
        public const float ResultPopFromScale = 0.6f;  // 페이즈 C — 팝 시작 스케일(→1.0)
        public const float GlowPeakAlpha = 0.8f;       // 재료 슬롯 글로우 피크 알파
        public const float ResultGlowPeakAlpha = 0.9f; // 결과 슬롯 글로우 피크 알파
        public const long TickMs = 16L;                // 애니메이션 드라이버 틱 (16ms)

        /// <summary>프로젝트 골드 #D4AF37 — 재료/결과 슬롯 글로우 색.</summary>
        public static readonly Color GoldColor = new Color(0xD4 / 255f, 0xAF / 255f, 0x37 / 255f, 1f);

        // ── 실패 연출 3변형 상수(단일 페이즈 간결형 — 골드 아님) ──
        // 제네릭 bool 실패(타입 없는 경로)는 앰버(MaterialPreserved급) 변형 사용.
        public enum CraftFailVariant
        {
            MaterialPreserved,   // 재료 보존(약한 피드백) — 앰버
            MaterialDestroyed,   // 일부 소멸 — 레드
            Burned               // 전소(강한 피드백) — 짙은 레드
        }

        public const float FailPreservedFlashSec = 0.25f;   // 앰버 플래시 1회
        public const float FailPreservedPeakAlpha = 0.5f;   // 앰버 — 약한 피드백
        public const float FailDestroyedFlashSec = 0.3f;    // 레드 플래시
        public const float FailDestroyedPeakAlpha = 0.85f;  // 레드 — 중간 피드백
        public const float FailBurnedFlashSec = 0.4f;       // 짙은 레드 플래시+긴 페이드
        public const float FailBurnedPeakAlpha = 0.9f;      // 짙은 레드 — 강한 피드백

        public static readonly Color FailPreservedColor = new Color(0xD4 / 255f, 0xA0 / 255f, 0x17 / 255f, 1f);   // 앰버 #D4A017
        public static readonly Color FailDestroyedColor = new Color(0xCC / 255f, 0x33 / 255f, 0x33 / 255f, 1f);   // 레드 #CC3333
        public static readonly Color FailBurnedColor = new Color(0x99 / 255f, 0x11 / 255f, 0x11 / 255f, 1f);      // 짙은 레드 #991111

        private long _generation;   // 세대 토큰 — 신규 세션 선점 시 증가, 종료 정리는 동일 세대에서만 수행

        // =====================================================================
        //  성공 연출 — 3페이즈(스케줄 호스트 + 선택 요소 조합)
        //  재료 슬롯 배열 null/빈 배열 → 페이즈 A 생략 / 결과 요소 null → 페이즈 C 생략 /
        //  플래시 호스트 null → 페이즈 B 생략(각 창 구조에 맞는 부분 연출 허용).
        // =====================================================================
        public void PlaySuccess(VisualElement scheduleHost, VisualElement[] materialSlots, VisualElement panelContainer, VisualElement resultElement)
        {
            if (scheduleHost == null) return;
            long generation = ++_generation;
            RemoveFxElements(materialSlots, panelContainer, resultElement);   // 재연출 방어 — 잔여 연출 요소 제거 후 시작

            // 페이즈 A — 재료 슬롯 글로우 오버레이(연출 시작 시에만 생성 → 기존 창 렌더 무변화)
            VisualElement[] glows = null;
            if (materialSlots != null && materialSlots.Length > 0)
            {
                glows = new VisualElement[materialSlots.Length];
                for (int i = 0; i < materialSlots.Length; i++)
                    glows[i] = CreateGlowOverlay(materialSlots[i], GoldColor);
            }

            // 페이즈 B — 조합/제작 패널 절대좌표 풀사이즈 화이트 플래시 오버레이
            VisualElement flash = CreateFlashOverlay(panelContainer, Color.white);   // 플래시 순백

            // 페이즈 C — 결과 요소 팝 + 골드 글로우(팝과 함께 페이드)
            VisualElement resultGlow = CreateGlowOverlay(resultElement, GoldColor);

            // 드라이버 — 16ms 틱, 진행도 기반 순수함수 업데이트
            long tick = 0L;
            IVisualElementScheduledItem task = null;
            task = scheduleHost.schedule.Execute(() =>
            {
                // 조기 종료 가드 — 창 닫힘/파괴(탈착) 시 연출 중단(게임 로직은 이미 반영 완료)
                if (scheduleHost.panel == null || (panelContainer != null && panelContainer.panel == null))
                {
                    task.Pause();
                    return;
                }
                tick += TickMs;
                float t = tick / 1000f;
                bool done = true;

                // 페이즈 A — 왼쪽→오른쪽 글로우 물결(스태거 · 인/아웃 삼각파)
                if (glows != null)
                {
                    float glowHalf = GlowInOutSec * 0.5f;
                    for (int i = 0; i < glows.Length; i++)
                    {
                        var glow = glows[i];
                        if (glow == null) continue;
                        float local = t - i * GlowStaggerSec;
                        float a = local <= 0f || local >= GlowInOutSec ? 0f
                            : local < glowHalf ? local / glowHalf
                            : 1f - (local - glowHalf) / glowHalf;
                        if (glow.panel != null) glow.style.opacity = a * GlowPeakAlpha;
                        if (local < GlowInOutSec) done = false;
                    }
                }

                // 페이즈 B — 화이트 플래시(스파이크 → 페이드아웃)
                if (flash != null)
                {
                    float flashLocal = t - FlashStartSec;
                    float flashAlpha = flashLocal < 0f || flashLocal >= FlashFadeSec ? 0f
                        : FlashPeakAlpha * (1f - flashLocal / FlashFadeSec);
                    if (flash.panel != null) flash.style.opacity = flashAlpha;
                    if (flashLocal < FlashFadeSec) done = false;
                }

                // 페이즈 C — 결과 팝(EaseOutQuad 스케일업) + 결과 글로우 페이드
                if (resultElement != null)
                {
                    float popLocal = t - ResultStartSec;
                    if (popLocal < 0f)
                    {
                        done = false;
                    }
                    else if (popLocal <= ResultPopSec)
                    {
                        float u = popLocal / ResultPopSec;
                        float ease = 1f - (1f - u) * (1f - u);   // EaseOutQuad
                        float s = ResultPopFromScale + (1f - ResultPopFromScale) * ease;
                        if (resultElement.panel != null) resultElement.style.scale = new Scale(new Vector2(s, s));
                        if (resultGlow != null && resultGlow.panel != null)
                            resultGlow.style.opacity = ResultGlowPeakAlpha * (1f - u);
                        done = false;
                    }
                    else if (resultGlow != null && resultGlow.panel != null)
                    {
                        resultGlow.style.opacity = 0f;
                    }
                }

                if (done)
                {
                    if (generation == _generation)
                    {
                        RemoveFxElements(materialSlots, panelContainer, resultElement);   // 페이드 후 제거(신규 세션 없을 때만)
                        if (resultElement != null)
                            resultElement.style.scale = new Scale(new Vector2(1f, 1f));   // 원복(1,1)
                    }
                    task.Pause();
                }
            }).Every(TickMs);
        }

        // =====================================================================
        //  실패 연출 — 단일 페이즈 간결형 3변형(골드 아님)
        //  스파이크 1회 후 지속 시간에 걸쳐 선형 페이드아웃. Burned가 가장 길고 강하다.
        // =====================================================================
        public void PlayFailure(VisualElement scheduleHost, CraftFailVariant variant, VisualElement panelContainer)
        {
            if (scheduleHost == null || panelContainer == null) return;
            long generation = ++_generation;
            RemoveFxElements(null, panelContainer, null);   // 재연출 방어 — 잔여 연출 요소 제거 후 시작

            Color color;
            float duration;
            float peak;
            switch (variant)
            {
                case CraftFailVariant.MaterialDestroyed:
                    color = FailDestroyedColor; duration = FailDestroyedFlashSec; peak = FailDestroyedPeakAlpha; break;
                case CraftFailVariant.Burned:
                    color = FailBurnedColor; duration = FailBurnedFlashSec; peak = FailBurnedPeakAlpha; break;
                default:   // MaterialPreserved 및 제네릭 bool 실패 기본값 — 앰버
                    color = FailPreservedColor; duration = FailPreservedFlashSec; peak = FailPreservedPeakAlpha; break;
            }

            var flash = CreateFlashOverlay(panelContainer, color);
            long tick = 0L;
            IVisualElementScheduledItem task = null;
            task = scheduleHost.schedule.Execute(() =>
            {
                // 조기 종료 가드 — 창 닫힘/파괴(탈착) 시 연출 중단
                if (scheduleHost.panel == null || panelContainer.panel == null)
                {
                    task.Pause();
                    return;
                }
                tick += TickMs;
                float t = tick / 1000f;
                float alpha = t >= duration ? 0f : peak * (1f - t / duration);   // 스파이크 → 선형 페이드
                if (flash != null && flash.panel != null) flash.style.opacity = alpha;

                if (t >= duration)
                {
                    if (generation == _generation)
                        RemoveFxElements(null, panelContainer, null);   // 페이드 후 제거(신규 세션 없을 때만)
                    task.Pause();
                }
            }).Every(TickMs);
        }

        // =====================================================================
        //  정리 — 창 닫힘(OnWindowClosed) 위임 경로. 진행 중 세션 무효화 + 잔여 요소 제거 + scale 원복.
        // =====================================================================
        public void Cleanup(VisualElement[] materialSlots, VisualElement panelContainer, VisualElement resultElement)
        {
            _generation++;   // 진행 세션 무효화 — 이후 종료 정리가 재실행되지 않도록 선점
            RemoveFxElements(materialSlots, panelContainer, resultElement);
            if (resultElement != null)
                resultElement.style.scale = new Scale(new Vector2(1f, 1f));
        }

        /// <summary>슬롯에 절대좌표 풀사이즈 글로우 오버레이 부착 — 호출 시에만 생성(파라미터 없는 기본 렌더 무변화).</summary>
        private static VisualElement CreateGlowOverlay(VisualElement host, Color color)
        {
            if (host == null) return null;
            var glow = new VisualElement { name = "CraftGlowOverlay", pickingMode = PickingMode.Ignore };
            glow.style.position = Position.Absolute;
            glow.style.left = glow.style.top = 0f;
            glow.style.width = glow.style.height = new Length(100f, LengthUnit.Percent);
            glow.style.backgroundColor = new StyleColor(color);
            glow.style.opacity = 0f;   // 개별 opacity 제어
            host.Add(glow);
            return glow;
        }

        /// <summary>패널에 절대좌표 풀사이즈 플래시 오버레이 부착 — 호출 시에만 생성(파라미터 없는 기본 렌더 무변화).</summary>
        private static VisualElement CreateFlashOverlay(VisualElement host, Color color)
        {
            if (host == null) return null;
            var flash = new VisualElement { name = "CraftFlashOverlay", pickingMode = PickingMode.Ignore };
            flash.style.position = Position.Absolute;
            flash.style.left = flash.style.top = 0f;
            flash.style.width = flash.style.height = new Length(100f, LengthUnit.Percent);
            flash.style.backgroundColor = new StyleColor(color);
            flash.style.opacity = 0f;   // 개별 opacity 제어
            host.Add(flash);
            return flash;
        }

        /// <summary>잔여 연출 요소 제거 — 재연출/재창 멱등(연출 요소는 연출 시작 시에만 존재).</summary>
        private static void RemoveFxElements(VisualElement[] materialSlots, VisualElement panelContainer, VisualElement resultElement)
        {
            if (materialSlots != null)
            {
                for (int i = 0; i < materialSlots.Length; i++)
                {
                    if (materialSlots[i] != null) RemoveFxChildren(materialSlots[i]);
                }
            }
            if (resultElement != null) RemoveFxChildren(resultElement);
            if (panelContainer != null) RemoveFxChildren(panelContainer);
        }

        private static void RemoveFxChildren(VisualElement host)
        {
            for (int i = host.childCount - 1; i >= 0; i--)
            {
                var child = host[i];
                if (child != null && (child.name == "CraftGlowOverlay" || child.name == "CraftFlashOverlay"))
                    child.RemoveFromHierarchy();
            }
        }
    }
}
