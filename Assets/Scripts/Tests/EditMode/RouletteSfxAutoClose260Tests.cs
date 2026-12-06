using System;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [260차] 룰렛 사운드·자동 닫힘 소스핀 — DailyRouletteUTK 배선 계약(CookingWindowFigmaPhase4Tests 소스스캔 선례).
    /// 컴파일/런타임 개입 없음 — 소스 문자열 핀만(컴파일 게이트는 부모 에이전트 담당).
    /// </summary>
    public class RouletteSfxAutoClose260Tests
    {
        private const string SourcePath = "Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs";

        private static string Source() => System.IO.File.ReadAllText(SourcePath);

        [Test]
        public void Pin1_TuningConstants_AreDeclaredWith260Values()
        {
            string src = Source();
            Assert.That(src, Does.Contain("internal const int TickEverySteps = 8;"),
                "[260차] 틱 간격 상수 — 틱≈8발/초 튜닝 상수(16ms 스텝 × 8 ≈ 7.8발/초).");
            Assert.That(src, Does.Contain("internal const float AutoCloseDelaySeconds = 3f;"),
                "[260차] 자동 닫힘 지연 상수 — 사용자 확정: 연출 종료·결과 표시 후 3초.");
        }

        [Test]
        public void Pin2_SfxIds_UseRouletteTickAndRouletteStop()
        {
            string src = Source();
            Assert.That(src, Does.Contain("\"roulette_tick\""), "[260차] 릴 틱음 id.");
            Assert.That(src, Does.Contain("\"roulette_stop\""), "[260차] 릴 정지음 id.");
        }

        [Test]
        public void Pin3_SoundManagerCall_UsesNullConditionalOperatorPrecedent()
        {
            // CraftingWindowUTK 738행 선례 연산자 형식 — SoundManager.Instance?.PlayUI(
            string src = Source();
            Assert.That(src, Does.Contain("SoundManager.Instance?.PlayUI("),
                "[260차] SoundManager UI 채널 호출 — 널 조건부 연산자 선례 형식.");
        }

        [Test]
        public void Pin4_AutoCloseSchedule_UsesStartingInMillisecondsConversion()
        {
            string src = Source();
            Assert.That(src, Does.Contain("private void ScheduleAutoClose()"),
                "[260차] 자동 닫힘 스케줄 메서드 존재.");
            Assert.That(src, Does.Contain("schedule.Execute(AutoCloseCallback).StartingIn((long)(AutoCloseDelaySeconds * 1000))"),
                "[260차] 자동 닫힘 스케줄 — 3초(ms 환산) StartingIn.");
            Assert.That(src, Does.Contain("private void AutoCloseCallback()"),
                "[260차] 자동 닫힘 콜백 메서드 존재.");
        }

        [Test]
        public void Pin5_AutoCloseCallback_GatesOnIsOpenAndResultStateBeforeClose()
        {
            string src = Source();
            int callback = src.IndexOf("private void AutoCloseCallback()", StringComparison.Ordinal);
            Assert.That(callback, Is.GreaterThanOrEqualTo(0), "AutoCloseCallback 선언 존재.");
            int gate = src.IndexOf("if (!IsOpen || _state != SpinState.Result)", callback, StringComparison.Ordinal);
            Assert.That(gate, Is.GreaterThan(callback),
                "[260차] 콜백 선두에 IsOpen·결과확정 게이트 존재.");
            int close = src.IndexOf("Close();", gate, StringComparison.Ordinal);
            Assert.That(close, Is.GreaterThan(gate),
                "[260차] 게이트 통과 시에만 Close(UTKWindowBase.Close 멱등 — B3 실측 `if (!_isOpen) return;`).");
        }

        [Test]
        public void Pin6_FinishSpin_StopSoundGatePrecedesResultAndAutoCloseFollowsNotify()
        {
            // FinishSpin 내부 순서 계약: 정지음 상태 게이트(최상단) → 기존 결과확정 전이 → 통보 1회 → 자동 닫힘 스케줄.
            string src = Source();
            int finish = src.IndexOf("private void FinishSpin()", StringComparison.Ordinal);
            Assert.That(finish, Is.GreaterThanOrEqualTo(0), "FinishSpin 선언 존재.");
            int gate = src.IndexOf(
                "if (_state != SpinState.Result) SoundManager.Instance?.PlayUI(\"roulette_stop\");",
                finish, StringComparison.Ordinal);
            Assert.That(gate, Is.GreaterThan(finish),
                "[260차] 정지음 상태 게이트 — FinishSpin 최상단.");
            int assign = src.IndexOf("_state = SpinState.Result;", gate, StringComparison.Ordinal);
            Assert.That(assign, Is.GreaterThan(gate),
                "[260차] 게이트 후 기존 결과확정 전이 유지.");
            int notify = src.IndexOf("NotifyFinishedOnce();", assign, StringComparison.Ordinal);
            Assert.That(notify, Is.GreaterThan(assign),
                "[260차] 연출 종료 통보(1회 보장) 유지.");
            int schedule = src.IndexOf("ScheduleAutoClose();", notify, StringComparison.Ordinal);
            Assert.That(schedule, Is.GreaterThan(notify),
                "[260차] NotifyFinishedOnce 뒤 ScheduleAutoClose 배치.");
        }
    }
}
