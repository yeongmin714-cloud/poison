using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// 몬스터 이름표 2행화 근거(소스 문자열 어서션) — 부가 스탯 UI 제거 후 병사 동형 계약 유지 검증.
    /// ①몬스터 슬롯 = 이름+레벨 배지 행 / 체력바 행 (병사와 동형 2행).
    /// ②estHeight = 병사 2행 기준 정합.
    /// ③몬스터 갱신 메서드 존재·선언 순서 유지(기존 순서 핀과 공존 — 기존 파일 구조 변경 없음).
    /// </summary>
    public sealed class MonsterPlateStatsRemovedTests
    {
        private const string Src = "Assets/Scripts/UI/Toolkit/NameplateOverlayUTK.cs";

        private static string S() => System.IO.File.ReadAllText(Src);

        [Test]
        public void Monster_Slot_Extra_Stat_Ui_Fully_Removed()
        {
            var src = S();
            Assert.That(src, Does.Not.Contain("BuildStatItem"),
                "몬스터 슬롯 부가 스탯 행 생성기 잔존 금지");
            Assert.That(src, Does.Not.Contain("statPanel"),
                "몬스터 슬롯 부가 스탯 패널 요소 잔존 금지");
            Assert.That(src, Does.Not.Contain("StatPanelStroke"),
                "부가 스탯 패널 전용 스트로크 상수 잔존 금지");
            Assert.That(src, Does.Not.Contain("hpStatVal"), "HP 스탯 값 피드 잔존 금지");
            Assert.That(src, Does.Not.Contain("atkStatVal"), "공격 스탯 값 피드 잔존 금지");
            Assert.That(src, Does.Not.Contain("spdStatVal"), "의약 스탯 값 피드 잔존 금지");
        }

        [Test]
        public void Monster_Slot_Keeps_Name_LevelBadge_Bar_TwoRows()
        {
            var src = S();
            Assert.That(src, Does.Contain("slot.levelBadge.style.display = DisplayStyle.Flex;"),
                "몬스터 레벨 배지(티어색) 유지");
            Assert.That(src, Does.Contain("slot.barWrap.style.display = DisplayStyle.Flex;"),
                "몬스터 체력바 행 유지");
            Assert.That(src, Does.Contain("slot.nameLabel.style.width = PlateW - NameBadgeReserve;"),
                "몬스터 이름 행 배지 예약 폭 유지");
        }

        [Test]
        public void Monster_EstHeight_Matches_Guard_TwoRow_Standard()
        {
            var src = S();
            int guardIdx = src.IndexOf("private void BindGuard", System.StringComparison.Ordinal);
            int monsterIdx = src.IndexOf("private void BindMonster", System.StringComparison.Ordinal);
            int duelistIdx = src.IndexOf("private void BindDuelist", System.StringComparison.Ordinal);
            Assert.That(guardIdx, Is.GreaterThanOrEqualTo(0), "BindGuard 존재");
            Assert.That(monsterIdx, Is.GreaterThan(guardIdx), "BindMonster 존재(병사 뒤)");
            Assert.That(duelistIdx, Is.GreaterThan(monsterIdx), "BindDuelist 존재");

            string guardBody = src.Substring(guardIdx, monsterIdx - guardIdx);
            string monsterBody = src.Substring(monsterIdx, duelistIdx - monsterIdx);
            // [273차 B1 핀 진화] 병사도 몬스터 명판(원장 371:2) 승계 — estHeight가 병사 2행(NameH 기준)에서
            //   명판 기준(MonsterPlateH + BarH + 4f)으로 승계. BindGuard/BindMonster가 동일 수식 공유.
            //   구 [80차] 병사 2행 기준 수식(NameH + BarH + 4f)은 제거계약으로 승계(근거: 스펙 docs/273_ROUND_SPEC.md §3).
            Assert.That(guardBody, Does.Contain("slot.estHeight = MonsterPlateH + BarH + 4f;"),
                "[273차 B1] 병사 estHeight = 몬스터 명판 기준 승계(구 NameH 2행 기준 폐지)");
            Assert.That(monsterBody, Does.Contain("slot.estHeight = MonsterPlateH + BarH + 4f;"),
                "몬스터 estHeight = 명판 기준(기존 핀 승계)");
            Assert.That(monsterBody, Does.Not.Contain("+ 60f"),
                "부가 스탯 행 확장 여유 잔존 금지");
        }

        [Test]
        public void RefreshMonster_Method_Exists_Before_RefreshNpc()
        {
            var src = S();
            int monsterIdx = src.IndexOf("private void RefreshMonster", System.StringComparison.Ordinal);
            int npcIdx = src.IndexOf("private void RefreshNpc", System.StringComparison.Ordinal);
            Assert.That(monsterIdx, Is.GreaterThanOrEqualTo(0), "몬스터 갱신 메서드 존재 유지");
            Assert.That(npcIdx, Is.GreaterThan(monsterIdx), "기존 선언 순서 유지(순서 핀 공존)");
        }
    }
}
