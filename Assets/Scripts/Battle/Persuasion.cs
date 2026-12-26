using UnityEngine;

namespace UnicornRogue.Battle
{
    /// <summary>
    /// 회유 확률 (GDD 19장, ★ 임시 수치). 리더 차례에 [회유]로 적 하나를 골라 대화한다.
    ///   기본 10% + 깎인 HP 비율 × 60% + (리더 Lv − 적 Lv) × 5% (최대 +25%) + 무너진 상태 +15%, 5% ~ 90%.
    ///   적 레벨이 리더보다 높으면 1 차이마다 −10%p (12-22: 막지 않고 확률만 깎음).
    ///   대화에서 고른 답이 +25%p / 0 / −25%p.
    ///   장수 (리더 · 보스) · 정예와 보스전은 회유 불가.
    /// </summary>
    public static class Persuasion
    {
        public const int BaseChance = 10;
        public const int MissingHpChance = 60;
        public const int PerLevelChance = 5;
        /// <summary>적 레벨이 리더보다 높을 때 1 차이마다 깎는 확률 (12-22)</summary>
        public const int HigherLevelPenalty = 10;
        public const int MaxLevelBonus = 25;
        public const int BrokenChance = 15;
        public const int MinChance = 5;
        public const int MaxChance = 90;

        public static int LevelOf(BattleUnit u) => u == null ? 1 : u.member != null ? u.member.level : u.level;

        /// <summary>지금 전투가 보스전인가 (12-22: 보스전에서는 보스 · 일반 유닛 모두 회유 불가). WaveController가 전투마다 넣는다.</summary>
        public static bool BossBattle;

        /// <summary>회유를 할 수 없는 이유 (할 수 있으면 null).</summary>
        public static string Blocked(BattleUnit leader, BattleUnit target)
        {
            if (BossBattle) return "보스전에서는 회유 불가";
            if (leader == null || target == null || !target.IsAlive || target.team == leader.team) return "회유 불가";
            if (target.IsLeader) return "장수는 회유 불가";
            if (target.elite) return "정예는 회유 불가";
            return null;
        }

        /// <summary>대화 전 기본 확률 (%). 회유할 수 없으면 -1.</summary>
        public static int Chance(BattleUnit leader, BattleUnit target)
        {
            if (Blocked(leader, target) != null) return -1;
            float c = BaseChance;
            c += (1f - Mathf.Clamp01(target.HpRatio)) * MissingHpChance;
            int gap = LevelOf(leader) - LevelOf(target);
            c += gap >= 0 ? Mathf.Min(gap * PerLevelChance, MaxLevelBonus) : gap * HigherLevelPenalty; // 적이 높으면 −10%p씩
            if (target.broken) c += BrokenChance;
            return Mathf.Clamp(Mathf.RoundToInt(c), MinChance, MaxChance);
        }

        /// <summary>대화 답을 더한 최종 확률 (%).</summary>
        public static int WithAnswer(int chance, int answerEffect) => Mathf.Clamp(chance + answerEffect, MinChance, MaxChance);
    }
}
