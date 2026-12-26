using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 적 레벨 (12-20, GDD 19장 · 12.5).
    ///   캠페인 = 땅마다 정해진 레벨 (12-25, RollRegion). 아래는 PR과 테스트 웨이브:
    ///   "아군이 지금쯤 될 레벨 (예상 레벨)"을 기준으로, 그 언저리.
    ///   예상 레벨 = 그 전투까지 한 사람이 받았을 경험치로 계산한 레벨
    ///   적 하나하나 = 예상 레벨 + (−2 ~ +1 무작위, −1 · 0이 잘 나옴). 12-24: 레벨 하나의 차이가 커져서 1씩 낮춤
    ///   보스 전투 +1, 정예 +1. 1 ~ 20 (보스 전투는 22까지).
    /// 회유는 리더보다 레벨이 높은 적에게 못 쓰므로, 일부러 '같거나 낮은 적'도 섞이게 한다.
    /// </summary>
    public static class EnemyLevels
    {
        /// <summary>예상 레벨에 더하는 무작위 폭 (가중치: −2 = 1, −1 = 2, 0 = 2, +1 = 1)</summary>
        public static readonly int[] BandOffsets = { -2, -1, 0, 1 };
        public static readonly int[] BandWeights = { 1, 2, 2, 1 };
        public const int BossBattleBonus = 1; // 12-24: 2 → 1 (레벨 하나의 차이가 커져서)
        public const int EliteBonus = 1; // 12-25: 3 → 1 (정예의 강함은 리더 효과 · 버팀칸으로)

        /// <summary>Lv1에서 경험치를 exp만큼 받으면 몇 레벨이 되나.</summary>
        public static int LevelFromExp(int exp)
        {
            int lv = 1;
            exp = Mathf.Max(0, exp);
            while (lv < SquadMember.MaxLevel && exp >= SquadMember.ExpNeeded(lv))
            {
                exp -= SquadMember.ExpNeeded(lv);
                lv++;
            }
            return lv;
        }

        /// <summary>PR 모드: battleNumber번째 전투를 시작할 때 아군 한 사람이 평균적으로 받았을 경험치로 본 레벨.</summary>
        public static int PrExpected(int battleNumber)
        {
            int exp = 0;
            for (int k = 1; k < battleNumber; k++)
                exp += PrRun.AverageExp(k, k % PrRun.BattlesPerSegment == 0);
            return LevelFromExp(exp);
        }

        // ── 캠페인 (12-25, 사용자): 내 레벨을 보지 않는다. 땅의 적 레벨 (CampaignProgress.EnemyLevel) ──

        /// <summary>캠페인 일반 적의 레벨 폭 (가중치: −1 = 1, 0 = 2, +1 = 1). 보스전 부하 = −1 · 0, 보스 = 지도에 보이는 레벨 그대로</summary>
        public static readonly int[] RegionBandOffsets = { -1, 0, 0, 1 };

        /// <summary>캠페인 적 하나의 레벨. regionLevel = 지도에 보이는 적 레벨.</summary>
        public static int RollRegion(int regionLevel, bool bossBattle, bool leader, bool elite, System.Random rng)
        {
            int lv = regionLevel;
            if (!leader) lv += RegionBandOffsets[rng != null ? rng.Next(bossBattle ? RegionBandOffsets.Length - 1 : RegionBandOffsets.Length) : 1];
            if (elite) lv += EliteBonus;
            return Mathf.Clamp(lv, 1, bossBattle ? SquadMember.MaxEnemyLevel : SquadMember.MaxLevel);
        }

        /// <summary>지도 · PR 없이 웨이브만 할 때 (테스트): 출진 유닛 평균 레벨.</summary>
        public static int SquadAverage(SquadState squad)
        {
            if (squad == null) return 1;
            int sum = 0, n = 0;
            for (int i = 0; i < SquadState.BattleSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                sum += squad.slots[i].level;
                n++;
            }
            return n > 0 ? Mathf.Max(1, Mathf.RoundToInt((float)sum / n)) : 1;
        }

        /// <summary>적 하나의 레벨: 예상 레벨 + 무작위 폭 (+ 보스 전투 · 정예).</summary>
        public static int Roll(int expected, bool bossBattle, bool elite, System.Random rng)
        {
            int total = 0;
            foreach (int w in BandWeights) total += w;
            int r = rng != null ? rng.Next(total) : 0;
            int offset = BandOffsets[0];
            for (int i = 0; i < BandWeights.Length; i++)
            {
                if (r < BandWeights[i]) { offset = BandOffsets[i]; break; }
                r -= BandWeights[i];
            }
            int lv = expected + offset;
            if (bossBattle) lv += BossBattleBonus;
            if (elite) lv += EliteBonus;
            return Mathf.Clamp(lv, 1, bossBattle ? SquadMember.MaxEnemyLevel : SquadMember.MaxLevel);
        }
    }
}
