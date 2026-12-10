// ============================================================================
// [273차 B] 이름표 동적 폭 + 병사 명판 승계 — 소스 문자열 순수 판정(§258 룰렛 슬롯 소스핀 선례).
//  · 스펙: docs/273_ROUND_SPEC.md §3 Phase B(B1 병사 승계 / B2 동적 폭).
//  · B2 "긴 이름 → plate 폭 확장 / 짧은 이름 → 91.6 유지"의 EditMode 순수 판정:
//      UTK 실측(worldBound)은 라이브 패널 요구 → 본 파일은 소스계약(HUG + min/max 가드 + nowrap 클립)
//      순수 판정으로 대체. 실행 판정(EditMode 집중/Play 체감)은 QA 서브에이전트 게이트 별도.
//  · B1 병사 승계: BindGuard가 몬스터 명판을 병사에도 표시(이름=g.GuardName / Lv=g.Level) +
//    RefreshGuard 명판 텍스트 피드. 구 이름행(nameRow)은 몬스터와 동일하게 병사도 비표시.
// ============================================================================

using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    public sealed class NameplateDynamicWidth273Tests
    {
        private const string Src = "Assets/Scripts/UI/Toolkit/NameplateOverlayUTK.cs";

        private static string S() => System.IO.File.ReadAllText(Src);

        [Test]
        public void MonsterPlate_FixedWidth_Removed_Dynamic_MinMax()
        {
            var src = S();
            Assert.That(src, Does.Not.Contain("slot.monsterPlate.style.width = MonsterPlateW;"),
                "[273차 B2] 외곽 필 고정폭 91.6 철수 — HUG(auto) 전환(긴 이름 확장의 전제)");
            Assert.That(src, Does.Contain("slot.monsterPlate.style.minWidth = MonsterPlateW;"),
                "[273차 B2] minWidth 91.6(원장 371:2 기본값) — 짧은 이름 폭 유지");
            Assert.That(src, Does.Contain("slot.monsterPlate.style.maxWidth = MonsterPlateMaxW;"),
                "[273차 B2] maxWidth 160 가드 — 긴 이름 확장 상한");
            Assert.That(src, Does.Contain("private const float  MonsterPlateMaxW = 160f;"),
                "[273차 B2] 확장 상한 상수 160 선언");
        }

        [Test]
        public void MonsterLvBadge_TextHug_Min34()
        {
            var src = S();
            Assert.That(src, Does.Not.Contain("slot.monsterLvBadge.style.width = MonsterLvBadgeW;"),
                "[273차 B2] Lv배지 고정폭 34 철수 — 텍스트 HUG 전환");
            Assert.That(src, Does.Contain("slot.monsterLvBadge.style.minWidth = MonsterLvBadgeW;"),
                "[273차 B2] Lv배지 minWidth 34(원장 기본값)");
            Assert.That(src, Does.Contain("slot.monsterNameLabel.style.whiteSpace = WhiteSpace.NoWrap;"),
                "[273차 B2] 이름 라벨 nowrap 유지 — 확장 상한 초과분은 overflow 클립");
        }

        [Test]
        public void Guard_Binds_MonsterPlate_Same_As_Monster()
        {
            var src = S();
            int guardIdx = src.IndexOf("private void BindGuard", System.StringComparison.Ordinal);
            int monsterIdx = src.IndexOf("private void BindMonster", System.StringComparison.Ordinal);
            Assert.That(guardIdx, Is.GreaterThanOrEqualTo(0), "BindGuard 존재");
            Assert.That(monsterIdx, Is.GreaterThan(guardIdx), "BindMonster 순서 확인용");
            string guardBody = src.Substring(guardIdx, monsterIdx - guardIdx);
            Assert.That(guardBody, Does.Contain("slot.monsterPlate.style.display = DisplayStyle.Flex;"),
                "[273차 B1] 병사 — 몬스터와 동일 명판 표시(이름·레벨 신 UI 승계)");
            Assert.That(guardBody, Does.Contain("slot.nameRow.style.display = DisplayStyle.None;"),
                "[273차 B1] 병사 — 구 이름행 비표시(몬스터와 동일)");
            Assert.That(guardBody, Does.Contain("slot.estHeight = MonsterPlateH + BarH + 4f;"),
                "[273차 B1] 병사 estHeight = 명판 기준 승계(앵커 보정 정합)");
        }

        [Test]
        public void RefreshGuard_Feeds_MonsterPlate_Texts()
        {
            var src = S();
            int guardIdx = src.IndexOf("private void RefreshGuard", System.StringComparison.Ordinal);
            int monsterIdx = src.IndexOf("private void RefreshMonster", System.StringComparison.Ordinal);
            Assert.That(guardIdx, Is.GreaterThanOrEqualTo(0), "RefreshGuard 존재");
            Assert.That(monsterIdx, Is.GreaterThan(guardIdx), "RefreshMonster 순서 확인용");
            string body = src.Substring(guardIdx, monsterIdx - guardIdx);
            Assert.That(body, Does.Contain("slot.monsterNameLabel.text = g.GuardName;"),
                "[273차 B1] 병사 명판 이름 = g.GuardName");
            Assert.That(body, Does.Contain("slot.monsterLvBadge.text = \"Lv.\" + g.Level.ToString();"),
                "[273차 B1] 병사 명판 Lv = g.Level(몬스터 배지 텍스트 이원화 계약 동일)");
        }

        [Test]
        public void HpBar_Untouched_And_CenterAligned_Under_Plate_Expand()
        {
            var src = S();
            Assert.That(src, Does.Contain("slot.barWrap.style.width = PlateW;"),
                "[273차 B2] HP바 폭 PlateW 무손상(plate 확장과 무관 — 271차 원장 101:5 계약)");
            Assert.That(src, Does.Contain("slot.root.style.alignItems = Align.Center;"),
                "[273차 B2] 루트 alignItems=Center — plate 확장 시 HP바 중앙 정렬 유지");
        }

        [Test]
        public void NonGuard_NonMonster_Slots_Keep_MonsterPlate_Hidden()
        {
            var src = S();
            int duelistIdx = src.IndexOf("private void BindDuelist", System.StringComparison.Ordinal);
            int ensureIdx = src.IndexOf("private void EnsureElements", System.StringComparison.Ordinal);
            Assert.That(duelistIdx, Is.GreaterThanOrEqualTo(0), "BindDuelist 존재");
            Assert.That(ensureIdx, Is.GreaterThan(duelistIdx), "EnsureElements 순서 확인용");
            string tail = src.Substring(duelistIdx, ensureIdx - duelistIdx);
            Assert.That(CountOf(tail, "slot.monsterPlate.style.display = DisplayStyle.None;"), Is.GreaterThanOrEqualTo(2),
                "[273차 B1] 영주/NPC/결투선수 슬롯은 명판 비표시 유지(최소 변경 계약)");
        }

        private static int CountOf(string src, string token)
        {
            int count = 0, idx = 0;
            while ((idx = src.IndexOf(token, idx, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += token.Length;
            }
            return count;
        }
    }
}
