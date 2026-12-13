using UnityEngine;

namespace UnicornRogue
{
    /// <summary>적 세력 하나의 진행 상태.</summary>
    public class FactionProgress
    {
        /// <summary>지금 단계 (0 = 1단계). 단계 수 이상이면 멸망.</summary>
        public int stage;
        /// <summary>이번 단계 점령도 (0 ~ 목표).</summary>
        public int occupation;
    }

    /// <summary>
    /// 천하 지도 한 판의 진행 (점령도 · 단계 · 턴). 씬이 바뀌어도 RunState에 남는다.
    ///   일반 웨이브 승리 → 점령도 +1. 점령도가 목표에 닿으면 다음은 보스 웨이브.
    ///   보스 승리 → 점령도 0, 다음 단계. 마지막 단계 보스까지 이기면 그 세력 멸망.
    /// </summary>
    public class CampaignProgress
    {
        /// <summary>지도로 돌아올 때 회복하는 HP 비율 (쓰러진 유닛도 이만큼으로 돌아온다). 회복소가 생기기 전 임시.</summary>
        public const float MapReturnHeal = 0.3f;

        public readonly CampaignData data;
        public readonly FactionProgress[] factions;
        /// <summary>지금 턴 (웨이브 1번 = 1턴).</summary>
        public int turn = 1;
        /// <summary>지금 싸우러 간 세력 (-1 = 없음).</summary>
        public int attackingFaction = -1;
        /// <summary>지금 싸우러 간 웨이브가 보스 웨이브인가.</summary>
        public bool attackingBoss;

        public CampaignProgress(CampaignData data)
        {
            this.data = data;
            int n = data != null && data.factions != null ? data.factions.Length : 0;
            factions = new FactionProgress[n];
            for (int i = 0; i < n; i++) factions[i] = new FactionProgress();
        }

        public CampaignFaction Faction(int f) =>
            data != null && data.factions != null && f >= 0 && f < data.factions.Length ? data.factions[f] : null;

        public int StageCount(int f)
        {
            var fa = Faction(f);
            return fa != null && fa.stages != null ? fa.stages.Length : 0;
        }

        public int Goal(int f)
        {
            var fa = Faction(f);
            return fa != null ? Mathf.Max(1, fa.occupationGoal) : 1;
        }

        public bool IsDestroyed(int f) => f >= 0 && f < factions.Length && factions[f].stage >= StageCount(f);

        /// <summary>다음에 이 세력을 치면 보스 웨이브인가.</summary>
        public bool IsBossNext(int f) => !IsDestroyed(f) && factions[f].occupation >= Goal(f);

        /// <summary>모든 적 세력 멸망 = 클리어.</summary>
        public bool IsCleared
        {
            get
            {
                if (factions.Length == 0) return false;
                for (int i = 0; i < factions.Length; i++) if (!IsDestroyed(i)) return false;
                return true;
            }
        }

        public CampaignStage CurrentStage(int f)
        {
            var fa = Faction(f);
            if (fa == null || IsDestroyed(f)) return null;
            return fa.stages[factions[f].stage];
        }

        /// <summary>이 세력을 치면 나오는 웨이브.</summary>
        public WaveData NextWave(int f)
        {
            var s = CurrentStage(f);
            if (s == null) return null;
            return IsBossNext(f) ? s.bossWave : s.normalWave;
        }

        /// <summary>출진: 어느 세력의 어떤 웨이브인지 기억해 둔다.</summary>
        public void BeginAttack(int f)
        {
            attackingFaction = f;
            attackingBoss = IsBossNext(f);
        }

        /// <summary>웨이브 승리 처리. 대화창에 붙일 결과 글을 돌려준다.</summary>
        public string OnWaveWon()
        {
            int f = attackingFaction;
            var fa = Faction(f);
            attackingFaction = -1;
            turn++;
            if (fa == null || IsDestroyed(f)) return "";

            var p = factions[f];
            if (!attackingBoss)
            {
                p.occupation = Mathf.Min(p.occupation + 1, Goal(f));
                return p.occupation >= Goal(f)
                    ? $"{fa.factionName} 점령도 {p.occupation} / {Goal(f)}\n보스가 모습을 드러냈다! 지도에서 보스 웨이브에 도전할 수 있다."
                    : $"{fa.factionName} 점령도 {p.occupation} / {Goal(f)}";
            }

            p.stage++;
            p.occupation = 0;
            if (IsDestroyed(f))
                return $"{fa.factionName}이(가) 멸망했다!\n{fa.regionName}이(가) 우리 영토가 되었다.";
            return $"{fa.factionName}의 보스를 쓰러뜨렸다!\n{fa.factionName} 공략 {p.stage + 1}단계로 넘어간다.";
        }

        /// <summary>지도로 돌아올 때: 모두 HP를 조금 회복하고, 쓰러진 유닛도 돌아온다 (회복소 전 임시 규칙).</summary>
        public static void HealOnReturn(SquadState squad)
        {
            if (squad == null) return;
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                m.hpRatio = Mathf.Min(1f, Mathf.Max(0f, m.hpRatio) + MapReturnHeal);
            }
        }
    }
}
