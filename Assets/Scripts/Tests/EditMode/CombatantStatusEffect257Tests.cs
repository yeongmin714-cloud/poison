// ============================================================================
// [257차 P-A 후속] 전투원 상태이상(CombatantStatusEffectSystem) EditMode 테스트
//  · 대상: Assets/Scripts/Systems/CombatantStatusEffectSystem.cs (인스턴스 저장소 + Tick(dt) + DoT + 계약 헬퍼)
//  · EditMode 제약(63-B 선례): Time.deltaTime=0 / AddComponent-Awake 미호출 →
//    행위 테스트는 internal Tick(float dt) 순수 주입 경유(원장 TickCore 선례 승계).
//  · DoT 수치(Poisoning 1.5 / Burn 5 DPS)는 private const → 소스 어서션 핀(ParryGauge_61Tests 선례).
//  · 부여 확장/자동 부착 경로는 소스핀(문자열 핀) — 런타임 씬 의존 배제.
// ============================================================================

using System.IO;
using NUnit.Framework;
using ProjectName.Systems;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [257차 P-A 후속] CombatantStatusEffect257Tests —
    /// ① AddEffect/RemoveEffect ② 만료(Tick 주입) ③ DoT 강틱 수치 핀 ④ 가스/폭탄 부여 확장 소스핀
    /// ⑤ MonsterSpawner/GuardPlaceholder Ensure 자동 부착 소스핀.
    /// </summary>
    public static class CombatantStatusEffect257Tests
    {
        private static string Read(string path)
        {
            var full = Path.Combine(Application.dataPath, path.Replace("Assets/", ""));
            return File.Exists(full) ? File.ReadAllText(full) : "";
        }

        private static CombatantStatusEffectSystem NewFx()
        {
            var go = new GameObject("CombatantFx257_Test");
            var fx = go.AddComponent<CombatantStatusEffectSystem>(); // EditMode — Awake 미호출 규약
            fx.ResetForTest(); // 상태 격리(필드 초기자 자립 확인 겸용)
            return fx;
        }

        [TearDown]
        public static void Teardown()
        {
            foreach (var go in Object.FindObjectsOfType<GameObject>())
                if (go.name == "CombatantFx257_Test") Object.DestroyImmediate(go);
        }

        // ── ① AddEffect / RemoveEffect ──

        [Test]
        public static void AddEffect_Activates_AndRemoveEffect_Removes()
        {
            var fx = NewFx();
            Assert.That(fx.HasEffect(StatusEffectId.Poisoning), Is.False, "초기 비활성.");

            fx.AddEffect(StatusEffectId.Poisoning, 12f);
            Assert.That(fx.HasEffect(StatusEffectId.Poisoning), Is.True, "AddEffect 후 활성.");
            Assert.That(fx.GetDurationSeconds(StatusEffectId.Poisoning),
                Is.EqualTo(12f).Within(1e-4), "duration=12(가스 계약 수치).");
            Assert.That(fx.GetActiveEffects(), Has.Count.EqualTo(1), "활성 목록 1개.");

            fx.RemoveEffect(StatusEffectId.Poisoning);
            Assert.That(fx.HasEffect(StatusEffectId.Poisoning), Is.False, "RemoveEffect 후 비활성.");
            fx.RemoveEffect(StatusEffectId.Poisoning); // 비활성 해제 — 멱등 무시
            Assert.That(fx.GetActiveEffects(), Has.Count.EqualTo(0), "중복 Remove 무해.");
        }

        [Test]
        public static void AddEffect_IsIdempotent_RefreshResetsDuration()
        {
            var fx = NewFx();
            fx.AddEffect(StatusEffectId.Burn, 4f);
            fx.AddEffect(StatusEffectId.Burn, 2f); // 중복 Add — 중첩 아님, remaining/duration 갱신

            Assert.That(fx.GetActiveEffects(), Has.Count.EqualTo(1), "[257차 P-A] 멱등 갱신 — 목록 1개.");
            Assert.That(fx.GetRemainingSeconds(StatusEffectId.Burn),
                Is.EqualTo(2f).Within(1e-4), "remaining=duration 갱신.");
        }

        // ── ② 만료 — internal Tick(float dt) 직접 주입(원장 TickCore 선례) ──

        [Test]
        public static void Tick_Inject_Expire_AutoRemoves()
        {
            var fx = NewFx();
            int changed = 0;
            System.Action handler = () => changed++;
            fx.OnChanged += handler;

            fx.AddEffect(StatusEffectId.Daze, 8f);
            fx.Tick(1f); // 남은 7 — 만료 아님
            Assert.That(fx.HasEffect(StatusEffectId.Daze), Is.True, "8초 지속 1초 경과 — 유지.");
            fx.Tick(7f); // 누적 8 — 만료
            Assert.That(fx.HasEffect(StatusEffectId.Daze), Is.False, "만료 자동 해제.");
            Assert.That(changed, Is.EqualTo(2), "OnChanged = 추가 1 + 만료 해제 1(갱신 구독 계약).");
        }

        [Test]
        public static void MoveSpeed_Multiplier_MinOfDazeSlowness()
        {
            var fx = NewFx();
            Assert.That(fx.GetMoveSpeedMultiplier(), Is.EqualTo(1f), "비활성 계수 1.");

            fx.AddEffect(StatusEffectId.Daze, 8f);
            Assert.That(fx.GetMoveSpeedMultiplier(), Is.EqualTo(0.6f).Within(1e-4),
                "[257차 P-A] Daze 0.6 계수(Play 후 트림 대상).");

            fx.AddEffect(StatusEffectId.Slowness, 6f);
            Assert.That(fx.GetMoveSpeedMultiplier(), Is.EqualTo(0.5f).Within(1e-4),
                "[257차 P-A] 다중 활성 시 최소값 — Slowness 0.5.");
        }

        // ── ③ DoT 강틱 수치 핀 — Poisoning 1.5 / Burn 5 DPS(원장 §2 DOT) ──

        [Test]
        public static void Dot_Constants_ArePinned_InSource()
        {
            string src = Read("Assets/Scripts/Systems/CombatantStatusEffectSystem.cs");
            Assert.That(src, Does.Contain("PoisoningDps = 1.5f"),
                "[257차 P-A] Poisoning 1.5 DPS — PlayerStatusEffectSystem §2 원장.");
            Assert.That(src, Does.Contain("BurnDps = 5f"),
                "[257차 P-A] Burn 5 DPS — 폭탄 화상 계약 수치 체계.");
            Assert.That(src, Does.Contain("DazeMoveMultiplier = 0.6f"),
                "[257차 P-A] Daze 이동 계수 0.6.");
            Assert.That(src, Does.Contain("SlownessMoveMultiplier = 0.5f"),
                "[257차 P-A] Slowness 이동 계수 0.5(BuffManager 선례).");
        }

        [Test]
        public static void Dot_Tick_OneSecondForcePeriod()
        {
            string src = Read("Assets/Scripts/Systems/CombatantStatusEffectSystem.cs");
            Assert.That(src, Does.Contain("state.DotTimer >= 1f"),
                "[257차 P-A] DoT 1초 주기 강틱 — 원장(§1 DOT 틱 규약) 선례 승계.");
            Assert.That(src, Does.Contain("\"status\""),
                "[257차 P-A] DotWeaponType \"status\" — GasHitHelper 미일치 경직 재발화 없음.");
        }

        // ── ④ 가스/폭탄 부여 확장 소스핀 — 병사(GuardPlaceholder)/몬스터(AnimalAI) 분기 ──

        [Test]
        public static void GasCloudLauncher_Combatant_Poison_Expansion_Pinned()
        {
            string src = Read("Assets/Scripts/Systems/GasCloudLauncher.cs");
            Assert.That(src, Does.Contain("Ensure(guard.gameObject).AddPoisonGasContract()"),
                "[257차 P-A] 가스 독 — 병사 부여 확장(계약 헬퍼 단일 소스).");
            Assert.That(src, Does.Contain("Ensure(combatantAi.gameObject).AddPoisonGasContract()"),
                "[257차 P-A] 가스 독 — 몬스터 부여 확장.");
        }

        [Test]
        public static void Bomb_Combatant_Burn_Expansion_Pinned()
        {
            string src = Read("Assets/Scripts/Systems/Bomb.cs");
            Assert.That(src, Does.Contain("Ensure(fireGuard.gameObject).AddBurnBombContract()"),
                "[257차 P-A] 폭탄 화상 — 병사 부여 확장(계약 헬퍼 단일 소스).");
            Assert.That(src, Does.Contain("Ensure(fireAi.gameObject).AddBurnBombContract()"),
                "[257차 P-A] 폭탄 화상 — 몬스터 부여 확장.");
        }

        [Test]
        public static void Contract_Helpers_Values_Pinned()
        {
            string src = Read("Assets/Scripts/Systems/CombatantStatusEffectSystem.cs");
            Assert.That(src, Does.Contain("AddEffect(StatusEffectId.Poisoning, 12f)"),
                "[257차 P-A] 가스 계약 = Poisoning 12s(플레이어 분기 원장 동일 수치).");
            Assert.That(src, Does.Contain("AddEffect(StatusEffectId.Daze, 8f)"),
                "[257차 P-A] 가스 계약 = Daze 8s.");
            Assert.That(src, Does.Contain("AddEffect(StatusEffectId.Burn, 4f)"),
                "[257차 P-A] 폭탄 계약 = Burn 4s.");
        }

        // ── ⑤ 자동 부착 소스핀 — MonsterSpawner.CreateMonster + GuardPlaceholder.Awake ──

        [Test]
        public static void MonsterSpawner_Ensure_Pinned()
        {
            string src = Read("Assets/Scripts/Systems/MonsterSpawner.cs");
            Assert.That(src, Does.Contain("CombatantStatusEffectSystem.Ensure(go)"),
                "[257차 P-A 후속] CreateMonster 몬스터 스폰 유일 funnel — 자동 부착 Ensure.");
        }

        [Test]
        public static void GuardPlaceholder_Ensure_Pinned()
        {
            string src = Read("Assets/Scripts/Systems/GuardPlaceholder.cs");
            Assert.That(src, Does.Contain("CombatantStatusEffectSystem.Ensure(gameObject)"),
                "[257차 P-A] GuardPlaceholder.Awake 스폰 전 수렴 — 병사 자동 부착 Ensure.");
        }

        [Test]
        public static void Ensure_IsIdempotent_OnGameObject()
        {
            var go = new GameObject("EnsureIdem257_Test");
            try
            {
                var a = CombatantStatusEffectSystem.Ensure(go);
                Assert.That(a, Is.Not.Null, "Ensure 신규 부착.");
                var b = CombatantStatusEffectSystem.Ensure(go);
                Assert.That(b, Is.EqualTo(a), "[257차 P-A] 멱등 — 기존 컴포넌트 재사용.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
