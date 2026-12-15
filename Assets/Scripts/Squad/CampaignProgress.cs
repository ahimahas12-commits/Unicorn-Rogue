using System.Collections.Generic;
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
    /// 천하 지도 한 판의 진행 (점령도 · 단계 · 턴 · 군자금 · 회복소). 씬이 바뀌어도 RunState에 남는다.
    ///   일반 웨이브 승리 → 점령도 +1. 점령도가 목표에 닿으면 다음은 보스 웨이브.
    ///   보스 승리 → 점령도 0, 다음 단계. 마지막 단계 보스까지 이기면 그 세력 멸망.
    ///   웨이브가 끝날 때: 군자금 받기, 회복소 남은 턴 -1 (0이면 HP 100%로 복귀),
    ///   쓰러졌던 리더는 HP 1로 돌아오고 상처 +1 (3개면 게임 오버).
    /// 지도로 돌아오면 살아 있는 유닛은 모두 HP 100% (12-15). 쓰러진 유닛은 회복소 부활로만.
    /// </summary>
    public class CampaignProgress
    {
        // ── 군자금 (임시 수치) ──
        public const int StartGold = 200;
        public const int NormalWinGold = 120;
        public const int BossWinGold = 300;
        /// <summary>내 영토 산적 토벌 승리</summary>
        public const int HomeWinGold = 60;
        /// <summary>attackingFaction 값: 내 영토 산적 토벌</summary>
        public const int HomeAttack = -2;

        // ── 회복소 (임시 수치) ──
        public const int ReviveSlotCount = 2;
        public const int HealSlotCount = 0; // 12-15: 치료 칸 없앰 (지도로 돌아오면 살아 있는 유닛은 모두 HP 100%)
        /// <summary>부활 비용 = 유닛 코스트 × 이 값</summary>
        public const int ReviveCostPerUnitCost = 40;
        public const int ReviveTurns = 1;
        public const int HealTurns = 1;
        public const int WoundCureCost = 250;

        public readonly CampaignData data;
        public readonly FactionProgress[] factions;
        /// <summary>지금 턴 (웨이브 1번 = 1턴).</summary>
        public int turn = 1;
        public int gold = StartGold;
        /// <summary>지금 싸우러 간 세력 (-1 = 없음).</summary>
        public int attackingFaction = -1;
        /// <summary>지금 싸우러 간 웨이브가 보스 웨이브인가.</summary>
        public bool attackingBoss;
        /// <summary>산적 토벌 단계 (0 = 1단계). 이길 때마다 +1, 마지막 단계에서 멈춘다.</summary>
        public int homeLevel;
        /// <summary>리더 상처가 3개가 되어 게임 오버.</summary>
        public bool IsGameOver { get; private set; }

        /// <summary>회복소 부활 칸 · 치료 칸 (null = 빈 칸).</summary>
        public readonly SquadMember[] reviveSlots = new SquadMember[ReviveSlotCount];
        public readonly SquadMember[] healSlots = new SquadMember[HealSlotCount];

        public CampaignProgress(CampaignData data)
        {
            this.data = data;
            int n = data != null && data.factions != null ? data.factions.Length : 0;
            factions = new FactionProgress[n];
            for (int i = 0; i < n; i++) factions[i] = new FactionProgress();
        }

        // ─────────────────────────────────────────────────────
        // 세력 · 점령
        // ─────────────────────────────────────────────────────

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

        /// <summary>내 영토 산적 토벌 웨이브 (없으면 null).</summary>
        public WaveData HomeWave
        {
            get
            {
                int n = HomeLevelCount;
                return n > 0 ? data.homeWaves[Mathf.Clamp(homeLevel, 0, n - 1)] : null;
            }
        }

        /// <summary>산적 토벌 단계 수.</summary>
        public int HomeLevelCount => data != null && data.homeWaves != null ? data.homeWaves.Length : 0;

        /// <summary>출진: 내 영토 산적 토벌 (점령도와 상관없음, 반복 가능).</summary>
        public void BeginHomeAttack()
        {
            attackingFaction = HomeAttack;
            attackingBoss = false;
        }

        /// <summary>출진: 어느 세력의 어떤 웨이브인지 기억해 둔다.</summary>
        public void BeginAttack(int f)
        {
            attackingFaction = f;
            attackingBoss = IsBossNext(f);
        }

        /// <summary>
        /// 웨이브 승리 처리 (군자금 · 회복소 · 리더 상처 · 점령도). 대화창에 차례로 보여줄 글들을 돌려준다.
        /// 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public List<string> OnWaveWon(SquadState squad)
        {
            var lines = new List<string>();
            int f = attackingFaction;
            var fa = Faction(f);
            bool boss = attackingBoss;
            bool home = f == HomeAttack;
            attackingFaction = -1;
            turn++;

            if (home)
            {
                lines.Add("영토 안이 다시 평화로워졌다. (점령도는 그대로)");
                if (homeLevel < HomeLevelCount - 1)
                {
                    homeLevel++;
                    lines.Add($"산적들이 더 크게 무리를 짓는다… 산적 토벌 {homeLevel + 1}단계 / {HomeLevelCount}");
                }
            }

            // 점령도 · 단계
            if (fa != null && !IsDestroyed(f))
            {
                var p = factions[f];
                if (!boss)
                {
                    p.occupation = Mathf.Min(p.occupation + 1, Goal(f));
                    lines.Add(p.occupation >= Goal(f)
                        ? $"{fa.factionName} 점령도 {p.occupation} / {Goal(f)}\n보스가 모습을 드러냈다! 지도에서 보스 웨이브에 도전할 수 있다."
                        : $"{fa.factionName} 점령도 {p.occupation} / {Goal(f)}");
                }
                else
                {
                    p.stage++;
                    p.occupation = 0;
                    lines.Add(IsDestroyed(f)
                        ? $"{fa.factionName}이(가) 멸망했다!\n{fa.regionName}이(가) 우리 영토가 되었다."
                        : $"{fa.factionName}의 보스를 쓰러뜨렸다!\n{fa.factionName} 공략 {p.stage + 1}단계로 넘어간다.");
                }
            }

            // 군자금
            int reward = home ? HomeWinGold : boss ? BossWinGold : NormalWinGold;
            gold += reward;
            lines.Add($"군자금 {reward}을 얻었다. (보유 {gold})");

            // 회복소
            var back = new List<string>();
            TickRecovery(reviveSlots, back);
            TickRecovery(healSlots, back);
            if (back.Count > 0) lines.Add("회복소에서 돌아왔다: " + string.Join(", ", back));

            // 리더 상처
            int ls = squad != null ? squad.LeaderSlot : -1;
            if (ls >= 0 && squad.slots[ls].IsDead) WoundLeader(squad.slots[ls], lines);
            HealAllAlive(squad, lines);
            return lines;
        }

        /// <summary>
        /// 웨이브 전멸 = 지도로 퇴각. 턴은 지나가고 (회복소 진행) 군자금 · 점령도는 그대로.
        /// 리더는 쓰러졌든 대기 칸에 있었든 상처 +1 (쓰러졌으면 HP 1). 일반 유닛은 쓰러진 채 (회복소에서 부활).
        /// 끝난 뒤 IsGameOver면 게임 오버.
        /// </summary>
        public List<string> OnWaveLost(SquadState squad)
        {
            var lines = new List<string>();
            attackingFaction = -1;
            turn++;

            var back = new List<string>();
            TickRecovery(reviveSlots, back);
            TickRecovery(healSlots, back);
            if (back.Count > 0) lines.Add("회복소에서 돌아왔다: " + string.Join(", ", back));

            int ls = squad != null ? squad.LeaderSlot : -1;
            if (ls >= 0) WoundLeader(squad.slots[ls], lines);
            if (!IsGameOver)
            {
                HealAllAlive(squad, lines);
                lines.Add("쓰러진 유닛은 회복소에서 부활시킬 수 있다.");
            }
            return lines;
        }

        /// <summary>지도로 돌아올 때: 살아 있는 유닛(돌아온 리더 포함)은 모두 HP 100%. 쓰러진 유닛은 그대로.</summary>
        private static void HealAllAlive(SquadState squad, List<string> lines)
        {
            if (squad == null) return;
            bool any = false;
            for (int i = 0; i < SquadState.TotalSlots; i++)
            {
                if (squad.IsEmpty(i)) continue;
                var m = squad.slots[i];
                if (m.IsDead || m.IsRecovering || m.hpRatio >= 1f) continue;
                m.hpRatio = 1f;
                any = true;
            }
            if (any) lines.Add("지도로 돌아와 쉬면서 살아 있는 유닛의 HP가 모두 회복되었다.");
        }

        /// <summary>리더 상처 +1 (쓰러져 있었으면 HP 1로). 3개면 게임 오버.</summary>
        private void WoundLeader(SquadMember leader, List<string> lines)
        {
            leader.wounds++;
            if (leader.IsDead) leader.hpRatio = 1f / leader.MaxHp; // 살아 돌아옴 (지도로 오면 HP 100%로 회복)
            if (leader.wounds >= SquadMember.MaxWounds)
            {
                IsGameOver = true;
                lines.Add($"{leader.data.unitName}이(가) 세 번째 상처를 입었다…\n더는 싸울 수 없다. 게임 오버.");
            }
            else
                lines.Add($"{leader.data.unitName}이(가) 상처를 입고 겨우 돌아왔다. (상처 {leader.wounds} / {SquadMember.MaxWounds})\n상처 1개마다 최대 HP가 {SquadMember.WoundHpPercent}% 줄어든다.");
        }

        /// <summary>회복소 칸들의 남은 턴을 줄이고, 다 된 유닛은 HP 100%로 내보낸다.</summary>
        private static void TickRecovery(SquadMember[] slots, List<string> back)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var m = slots[i];
                if (m == null) continue;
                m.recoveryTurns--;
                if (m.recoveryTurns > 0) continue;
                m.hpRatio = 1f;
                m.recovery = RecoveryKind.None;
                m.recoveryTurns = 0;
                m.recoveryPaid = 0;
                slots[i] = null;
                back.Add(m.data.unitName);
            }
        }

        // ─────────────────────────────────────────────────────
        // 회복소
        // ─────────────────────────────────────────────────────

        public SquadMember[] RecoverySlots(bool revive) => revive ? reviveSlots : healSlots;

        public static int ReviveCost(SquadMember m) => m != null && m.data != null ? m.data.cost * ReviveCostPerUnitCost : 0;
        public static int RecoveryCost(SquadMember m, bool revive) => revive ? ReviveCost(m) : 0;

        /// <summary>이 칸에 넣을 수 있는 유닛인가 (돈은 따로 확인). 부활 = 쓰러진 유닛, 치료 = HP가 깎인 살아 있는 유닛.</summary>
        public static bool IsRecoveryCandidate(SquadMember m, bool revive)
        {
            if (m == null || m.data == null || m.IsRecovering) return false;
            return revive ? m.IsDead : !m.IsDead && m.hpRatio < 1f;
        }

        /// <summary>회복소 칸에 넣는다: 돈을 내고, 대기 칸으로 옮겨 잠근다.</summary>
        public bool PutInRecovery(SquadState squad, SquadMember m, bool revive, int slot)
        {
            var slots = RecoverySlots(revive);
            if (slot < 0 || slot >= slots.Length || slots[slot] != null || !IsRecoveryCandidate(m, revive)) return false;
            int cost = RecoveryCost(m, revive);
            if (gold < cost) return false;
            int at = squad.IndexOf(m);
            if (at < 0 || squad.MoveToReserve(at) < 0) return false;

            gold -= cost;
            m.recovery = revive ? RecoveryKind.Revive : RecoveryKind.Heal;
            m.recoveryTurns = revive ? ReviveTurns : HealTurns;
            m.recoveryStartTurn = turn;
            m.recoveryPaid = cost;
            slots[slot] = m;
            return true;
        }

        /// <summary>넣은 그 턴 안이면 뺄 수 있다 (낸 돈을 돌려받음).</summary>
        public bool CanRemoveFromRecovery(bool revive, int slot)
        {
            var slots = RecoverySlots(revive);
            return slot >= 0 && slot < slots.Length && slots[slot] != null && slots[slot].recoveryStartTurn == turn;
        }

        public bool RemoveFromRecovery(bool revive, int slot)
        {
            if (!CanRemoveFromRecovery(revive, slot)) return false;
            var slots = RecoverySlots(revive);
            var m = slots[slot];
            gold += m.recoveryPaid;
            m.recovery = RecoveryKind.None;
            m.recoveryTurns = 0;
            m.recoveryPaid = 0;
            slots[slot] = null;
            return true;
        }

        public bool CanCureWound(SquadMember leader) => leader != null && leader.wounds > 0 && gold >= WoundCureCost;

        /// <summary>리더 상처 1개 치료 (바로 적용).</summary>
        public bool CureWound(SquadMember leader)
        {
            if (!CanCureWound(leader)) return false;
            gold -= WoundCureCost;
            leader.wounds--;
            return true;
        }
    }
}
