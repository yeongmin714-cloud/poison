using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [255차 P3-FX] 클릭 효과(물결·글로우) 그리드 슬롯 한정 게이트 계약테스트 — 소스핀 + 행위 핀.
    /// 사용자 요구 "클릭 효과는 그리드(슬롯)에만" — 창/버튼/패널 대형 요소의 경계 플래시 사각박스 오발화 차단.
    ///  ① 트리거 게이트 소스핀 — OnRootPointerDown에서 evt.target as UTKSlot 판별 문장 존재(ClickRipple/PressGlow 양파일)
    ///  ② 게이트 위치 핀 — UI 가드(evt.target == _hookRoot) 이후, 발화(SpawnRipple/앵커 상승) 이전 조기 반환
    ///  ③ 기존 상수 불변 핀 — RippleLifeSeconds 0.45f·RippleDiameter 64f·GlowLifeSeconds 0.22f 등 소스계약 핀 유지
    ///  ④ 슬롯 판별 행위 핀 — as UTKSlot 캐스팅: UTKSlot/파생 슬롯은 통과, 비슬롯 VisualElement는 null(조용히 스킵)
    ///  ⑤ 슬롯 판별 대상 핀 — UTKSlot은 UTKControls.cs(편집 금지)에서 그대로 선언 유지
    ///  ⑥ 조용한 스킵 핀 — 신규 발화 로그 없음(슬롯 외 클릭은 로그 없이 통과)
    /// 실제 PointerDown 라우팅/렌더는 Play 영역 — EditMode는 소스계약+순수 캐스팅 행위만(기존 관례 동일).
    /// </summary>
    public class ClickFxGridGate255Tests
    {
        private const string RippleSrc = "Assets/Scripts/UI/Toolkit/UTKClickRipple.cs";
        private const string GlowSrc = "Assets/Scripts/UI/Toolkit/UTKPressGlow.cs";
        private const string ControlsSrc = "Assets/Scripts/UI/Toolkit/UTKControls.cs";

        private static string Read(string path) => System.IO.File.ReadAllText(path);

        // ───────────────────────── ① 트리거 게이트 소스핀 ─────────────────────────

        [Test]
        public void FxGridGate_SourcePin_SlotDiscriminatorInBothPointerDownHooks()
        {
            string gate = "if (evt.target as UTKSlot == null) return;";
            Assert.That(Read(RippleSrc), Does.Contain(gate),
                "물결 게이트 — evt.target as UTKSlot 판별 문장 존재([255차 P3-FX] 그리드 슬롯 한정).");
            Assert.That(Read(GlowSrc), Does.Contain(gate),
                "글로우 게이트 — evt.target as UTKSlot 판별 문장 존재(동일 패턴).");
        }

        // ───────────────────────── ② 게이트 위치 핀(비슬롯 조기 반환) ─────────────────────────

        [Test]
        public void FxGridGate_Order_AfterUiGuard_BeforeFire_EarlyReturnForNonSlots()
        {
            // 물결 — UI 가드 이후 / SpawnRipple 발화 이전에 게이트 배치
            string ripple = Read(RippleSrc);
            int rippleGuard = ripple.IndexOf("evt.target == _hookRoot", System.StringComparison.Ordinal);
            int rippleGate = ripple.IndexOf("if (evt.target as UTKSlot == null) return;", System.StringComparison.Ordinal);
            int rippleFire = ripple.IndexOf("SpawnRipple(this.WorldToLocal", System.StringComparison.Ordinal);
            Assert.That(rippleGuard, Is.GreaterThanOrEqualTo(0), "물결 UI 가드 존재(기존 계약 유지).");
            Assert.That(rippleGate, Is.GreaterThan(rippleGuard), "물결 게이트는 UI 가드 이후 — 기존 가드 우선 유지.");
            Assert.That(rippleFire, Is.GreaterThan(rippleGate),
                "물결 발화는 게이트 통과 후 — 비슬롯 클릭은 SpawnRipple 도달 전 조기 반환.");

            // 글로우 — UI 가드 이후 / 앵커 상승(SpawnGlow) 이전에 게이트 배치
            string glow = Read(GlowSrc);
            int glowGuard = glow.IndexOf("evt.target == _hookRoot", System.StringComparison.Ordinal);
            int glowGate = glow.IndexOf("if (evt.target as UTKSlot == null) return;", System.StringComparison.Ordinal);
            int glowAnchor = glow.IndexOf("var anchor = evt.target as VisualElement;", System.StringComparison.Ordinal);
            Assert.That(glowGuard, Is.GreaterThanOrEqualTo(0), "글로우 UI 가드 존재(기존 계약 유지).");
            Assert.That(glowGate, Is.GreaterThan(glowGuard), "글로우 게이트는 UI 가드 이후 — 기존 가드 우선 유지.");
            Assert.That(glowAnchor, Is.GreaterThan(glowGate),
                "글로우 앵커 상승은 게이트 통과 후 — 비슬롯 클릭은 앵커/SpawnGlow 도달 전 조기 반환.");
        }

        // ───────────────────────── ③ 기존 상수 불변 핀 ─────────────────────────

        [Test]
        public void FxGridGate_ConstantsUnchanged_ExistingSourceContractPinsIntact()
        {
            string ripple = Read(RippleSrc);
            Assert.That(ripple, Does.Contain("internal const float RippleLifeSeconds = 0.45f;"),
                "물결 수명 0.45s — 기존 소스계약 핀 불변.");
            Assert.That(ripple, Does.Contain("internal const float RippleDiameter = 64f;"),
                "물결 지름 64px — [185차] 사용자 요구 핀 불변.");
            Assert.That(ripple, Does.Contain("internal const int MaxRipples = 6;"),
                "동시 물결 예산 6 — 기존 핀 불변.");
            Assert.That(ripple, Does.Contain("internal const float RipplePeakOpacity = 0.85f;"),
                "물결 피크 알파 0.85 — 기존 핀 불변.");

            string glow = Read(GlowSrc);
            Assert.That(glow, Does.Contain("internal const float GlowLifeSeconds = 0.22f;"),
                "글로우 수명 0.22s — 기존 소스계약 핀 불변.");
            Assert.That(glow, Does.Contain("internal const float GlowPeakOpacity = 0.55f;"),
                "글로우 피크 알파 0.55 — 기존 핀 불변.");
            Assert.That(glow, Does.Contain("internal const float GlowRadius = 8f;"),
                "글로우 모서리 반경 8f — 기존 핀 불변.");
            Assert.That(glow, Does.Contain("internal const int MaxClimbLevels = 4;"),
                "앵커 상승 상한 4층 — 기존 핀 불변.");
        }

        // ───────────────────────── ④ 슬롯 판별 행위 핀(as 캐스팅 의미론) ─────────────────────────

        [Test]
        public void FxGridGate_CastSemantics_SlotsAndDerivedPass_NonSlotsAreNull()
        {
            // 게이트와 동일한 판별식(`as UTKSlot`)의 런타임 의미론 검증 — 파생 클래스 자동 수용 확인.
            var slot = new UTKSlot();
            var derived = new TestSlotDerived255();
            var nonSlot = new VisualElement();

            Assert.That(slot as UTKSlot, Is.Not.Null, "UTKSlot — 게이트 통과(물결/글로우 발화).");
            Assert.That(derived as UTKSlot, Is.Not.Null, "UTKSlot 파생 — as 판정으로 자동 수용(게이트 통과).");
            Assert.That(nonSlot as UTKSlot, Is.Null,
                "비슬롯 VisualElement — 판별 null → 조기 반환(창/버튼/패널 무효과).");
        }

        private sealed class TestSlotDerived255 : UTKSlot { }   // 파생 수용 검증 전용

        // ───────────────────────── ⑤ 슬롯 판별 대상 핀(UTKControls 편집 금지) ─────────────────────────

        [Test]
        public void FxGridGate_SlotClassUnmodified_StillDeclaredInUtkControls()
        {
            Assert.That(Read(ControlsSrc), Does.Contain("public class UTKSlot : VisualElement"),
                "UTKSlot 선언 위치 불변 — UTKControls.cs 편집 금지 계약(판별만 수행).");
        }

        // ───────────────────────── ⑥ 조용한 스킵 핀(신규 로그 없음) ─────────────────────────

        [Test]
        public void FxGridGate_QuietSkip_NoNewFireLogAdded()
        {
            // 슬롯 외 클릭은 로그 없이 조용히 스킵 — 게이트 도입으로 신규 발화 로그 1행도 추가 금지.
            Assert.That(Read(RippleSrc), Does.Not.Contain("[255차][FX]"),
                "물결 — 신규 발화 로그 없음(기존 부착 로그만 유지).");
            Assert.That(Read(GlowSrc), Does.Not.Contain("[255차][FX]"),
                "글로우 — 신규 발화 로그 없음(기존 부착 로그만 유지).");
        }
    }
}
