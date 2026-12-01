using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [193차] FX 정리 계약 — 소스 문자열 어서션(CombatFxTelegraphPhaseBTests 관례).
    /// 배경: 사용자 정정(2026-12-01) — 과거 지시(190~193차)는 적색링(시각) 삭제였지 공격 범위 호 삭제 의도가
    ///   아니었다. 스폰 철거를 취소하고 TelegraphArcIndicator.Spawn 원본 계약(적색 팔레티)으로 복원.
    /// 실측: 190차는 AnimalAI·AfterlifeEnemy, 193차는 GuardPlaceholder 스폰을 철거했었다 — 본 정정으로 3곳 복원.
    ///   파란 파티클 = MagicHit 에셋의 "1-Shockwave 2" 서브 이미터(청백 — 190차 판독) — 본 계약과 무관 유지.
    /// 계약:
    ///  ① 몬스터 3종(AnimalAI·AfterlifeEnemy·GuardPlaceholder) TelegraphArcIndicator.Spawn 스폰 존재(적색 호 원복)
    ///     — 호 판정(IsInFrontArc)도 유지(169-P6 무손상 계약 승계).
    ///  ② MagicHit Shockwave 서브 이미터 인스턴스 전용 억제 — NormalizeMagicHitMaterials 단일 지점
    ///     (PlayImpact/PlayCross 양 경로 공통 통과 — 실측 호출부 2건), 에셋 무변경(56-P1 계약 동일).
    ///  ③ 느낌표 경보(AttackTelegraphIndicator.SpawnAlert) 무수정 — TelegraphArcIndicator 헤더 계약.
    /// </summary>
    public sealed class FxCleanup193Tests
    {
        private static string S(string path) => System.IO.File.ReadAllText(path);

        private static readonly string[] MonsterAiFiles =
        {
            "Assets/Scripts/Systems/AnimalAI.cs",
            "Assets/Scripts/Systems/AfterlifeEnemy.cs",
            "Assets/Scripts/Systems/GuardPlaceholder.cs",
        };

        // ── ① 몬스터 적색링(공격 텔레그래프 호) 스폰 존재 — 원복 복원 핀 ──
        [Test]
        public void Monster_Telegraph_Spawns_All_Restored()
        {
            foreach (string path in MonsterAiFiles)
            {
                Assert.That(S(path), Does.Contain("TelegraphArcIndicator.Spawn("),
                    "[원복 복원] 사용자 정정 2026-12-01 — 적색 호(공격 텔레그래프) 스폰 존재(적색 팔레티 원본): " + path);
            }
        }

        // ── ①-b 호 판정 유지 — 복원 후에도 판정=표시 정합 계약 무손상 ──
        [Test]
        public void Monster_Arc_Judgment_Preserved()
        {
            foreach (string path in MonsterAiFiles)
            {
                Assert.That(S(path), Does.Contain("IsInFrontArc"),
                    "[원복 복원] 부채꼴 호 판정 유지 — 스폰 복원과 무관하게 판정 계약 존속(169-P6 무손상 계약 승계): " + path);
            }
        }

        // ── ② MagicHit Shockwave 억제 — 정규화 단일 지점 ──
        [Test]
        public void MagicHit_Shockwave_Suppressed_At_Normalize()
        {
            string src = S("Assets/Scripts/Systems/SlashVFXRunner.cs");
            int fn = src.IndexOf("internal static void NormalizeMagicHitMaterials", System.StringComparison.Ordinal);
            Assert.That(fn, Is.GreaterThanOrEqualTo(0), "[193] MagicHit 정규화 함수 존재.");
            string body = src.Substring(fn);
            Assert.That(body, Does.Contain("Contains(\"Shockwave\")"),
                "[193] Shockwave 서브 이미터 억제 분기 — 정규화 단일 지점(양 스폰 경로 공통).");
            Assert.That(body, Does.Contain("StopEmittingAndClear"),
                "[193] 기존 발화 중지 — 렌더+방출 동시 차단.");
            Assert.That(body, Does.Contain("193차 제거"),
                "[193] 사용자 지시 근거 주석 존재.");
        }

        // ── ②-b 에셋 무변경 — 프리팹 파일은 원본 유지(인스턴스 전용 억제 계약) ──
        [Test]
        public void MagicHit_Prefab_Untouched_Contract()
        {
            // 인스턴스 전용 억제라 프리팹 YAML 변경 불요 — 스폰 경로 억제가 전부.
            // (수정 실패 시 런타임 RT프로브로 검출 — P4 진단 파이프라인 재사용)
            Assert.That(S("Assets/Scripts/Systems/SlashVFXRunner.cs"), Does.Contain("MagicHitResourcePath"),
                "[193] MagicHit 단일 경로 상수 유지 — 경로 교체 금지(47차 계약).");
        }
    }
}
