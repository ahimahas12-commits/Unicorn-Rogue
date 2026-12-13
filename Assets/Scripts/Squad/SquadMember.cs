using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 부대에 들어간 유닛 하나 (런 동안의 상태). 같은 UnitData로 여러 명을 만들 수 있다.
    /// </summary>
    public class SquadMember
    {
        /// <summary>다음 레벨까지 필요한 경험치 (임시 고정값).</summary>
        public const int ExpToNext = 100;

        public UnitData data;
        public int level;
        public int exp;
        /// <summary>장착한 액티브 번호 (0~2). -1 = 없음.</summary>
        public int equippedActive;
        /// <summary>장착한 패시브 번호 (0~2). -1 = 없음 (Lv.5 전).</summary>
        public int equippedPassive;
        /// <summary>웨이브 동안 남은 HP 비율 (1 = 가득, 0 = 쓰러짐). 전투가 끝나도 이어진다.</summary>
        public float hpRatio = 1f;

        public SquadMember(UnitData data, int level, int exp)
        {
            this.data = data;
            this.level = Mathf.Clamp(level, 1, 25);
            this.exp = Mathf.Clamp(exp, 0, ExpToNext);
            equippedActive = IsActiveLearned(0) ? 0 : -1;
            equippedPassive = IsPassiveLearned(0) ? 0 : -1;
        }

        public float ExpRatio => (float)exp / ExpToNext;
        public bool IsLeader => data != null && data.isLeader;
        public bool IsDead => hpRatio <= 0f;
        public int MaxHp => data != null ? Mathf.Max(1, data.stats.hp) : 1;
        /// <summary>남은 HP (화면 표시용).</summary>
        public int CurrentHp => IsDead ? 0 : Mathf.Max(1, Mathf.RoundToInt(MaxHp * hpRatio));

        public bool IsActiveLearned(int i) =>
            i >= 0 && i < UnitData.ActiveLearnLevels.Length && level >= UnitData.ActiveLearnLevels[i];

        public bool IsPassiveLearned(int i) =>
            i >= 0 && i < UnitData.PassiveLearnLevels.Length && level >= UnitData.PassiveLearnLevels[i];

        public ActiveSkillData GetActive(int i) =>
            data != null && data.learnableActives != null && i >= 0 && i < data.learnableActives.Length ? data.learnableActives[i] : null;

        public PassiveSkillData GetPassive(int i) =>
            data != null && data.learnablePassives != null && i >= 0 && i < data.learnablePassives.Length ? data.learnablePassives[i] : null;

        public ActiveSkillData EquippedActive => GetActive(equippedActive);
        public PassiveSkillData EquippedPassive => GetPassive(equippedPassive);
    }
}
