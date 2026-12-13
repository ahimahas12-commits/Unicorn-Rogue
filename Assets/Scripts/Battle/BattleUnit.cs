namespace UnicornRogue.Battle
{
    public enum Team { Ally, Enemy }

    /// <summary>전투 중의 유닛 한 명 (현재 HP, 위치, 장착 스킬 등).</summary>
    public class BattleUnit
    {
        public readonly UnitData data;
        public readonly Team team;
        public Row row;
        public int slot; // 0~2 (위에서부터)

        /// <summary>이번 전투에서 쓰는 스킬.</summary>
        public ActiveSkillData active;
        public PassiveSkillData passive;
        /// <summary>플레이어 부대 유닛이면 그 부대원 (전투가 끝나면 HP를 돌려준다). 적은 null.</summary>
        public SquadMember member;

        /// <summary>리더 효과 등을 빼고 원래 최대 HP.</summary>
        public int baseMaxHp;
        public int maxHp;
        public int hp;
        public int passiveUsedThisRound;
        /// <summary>광폭 같은 '맞을수록 공격 상승' 패시브로 쌓인 공격 +% (다음 공격 후 0)</summary>
        public int attackUpPercent;

        public bool IsAlive => hp > 0;
        public bool IsLeader => data.isLeader;
        public float HpRatio => maxHp <= 0 ? 0f : hp / (float)maxHp;
        public bool HasClass(ClassType c) => (data.classTypes & c) != 0;
        public string Name => (team == Team.Ally ? "[아군]" : "[적군]") + (IsLeader ? "★" : "") + data.unitName;

        public BattleUnit(UnitData data, Team team, Row row, int slot, ActiveSkillData active, PassiveSkillData passive,
            SquadMember member, float hpRatio)
        {
            this.data = data;
            this.team = team;
            this.row = row;
            this.slot = slot;
            this.active = active;
            this.passive = passive;
            this.member = member;
            baseMaxHp = UnityEngine.Mathf.Max(1, data.stats.hp);
            maxHp = baseMaxHp;
            hp = hpRatio <= 0f ? 0 : UnityEngine.Mathf.Clamp(UnityEngine.Mathf.RoundToInt(maxHp * hpRatio), 1, maxHp);
        }
    }
}
