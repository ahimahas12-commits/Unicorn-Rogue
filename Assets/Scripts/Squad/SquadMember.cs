using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>회복소에서 무엇을 하는 중인가.</summary>
    public enum RecoveryKind
    {
        None,
        Revive, // 부활 (쓰러진 유닛)
        Heal,   // 치료 (다친 유닛)
    }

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
        /// <summary>패시브 0~2를 각각 켰나. 켠 패시브는 모두 발동하고, 단점(자신 능력치 -%)도 모두 받는다.</summary>
        public bool[] passiveOn = new bool[3];
        /// <summary>특성 (개체마다 무작위, 최대 3개). 한 판을 시작할 때 (천하 지도로 들어갈 때) 정해진다.</summary>
        public readonly List<TraitId> traits = new List<TraitId>();
        /// <summary>남은 HP 비율 (1 = 가득, 0 = 쓰러짐). 전투 · 웨이브가 끝나도 이어진다 (회복소 · 상점으로만 회복).</summary>
        public float hpRatio = 1f;

        /// <summary>리더 상처: 1개마다 최대 HP -10%, 3개면 게임 오버.</summary>
        public const int MaxWounds = 3;
        public const int WoundHpPercent = 10;
        public int wounds;

        /// <summary>회복소에서 하는 일 (None = 회복소에 없음). 그동안 출진 못 하고 대기 칸에 잠긴다.</summary>
        public RecoveryKind recovery;
        /// <summary>회복소에서 나오기까지 남은 턴 (웨이브 1번 = 1턴).</summary>
        public int recoveryTurns;
        /// <summary>회복소에 넣은 턴 (같은 턴 안에는 빼면 돈을 돌려받는다).</summary>
        public int recoveryStartTurn;
        /// <summary>회복소에 낸 군자금 (뺄 때 돌려준다).</summary>
        public int recoveryPaid;

        public SquadMember(UnitData data, int level, int exp)
        {
            this.data = data;
            this.level = Mathf.Clamp(level, 1, 25);
            this.exp = Mathf.Clamp(exp, 0, ExpToNext);
            equippedActive = IsActiveLearned(0) ? 0 : -1;
            passiveOn[0] = IsPassiveLearned(0);
        }

        public float ExpRatio => (float)exp / ExpToNext;
        public bool IsLeader => data != null && data.isLeader;
        public bool IsDead => hpRatio <= 0f;
        public bool IsRecovering => recovery != RecoveryKind.None;
        /// <summary>출진할 수 있나 (살아 있고 회복소에 없음).</summary>
        public bool CanFight => !IsDead && !IsRecovering;
        /// <summary>최대 HP (상처만큼 줄어든다).</summary>
        public int MaxHp => data != null
            ? Mathf.Max(1, Mathf.RoundToInt(data.stats.hp * TraitHpFactor * Mathf.Max(0f, 1f - wounds * WoundHpPercent / 100f))) : 1;
        /// <summary>특성(강골 · 거구 · 허약)으로 바뀐 최대 HP 배율.</summary>
        public float TraitHpFactor
        {
            get
            {
                TraitTable.StaticStat(traits, TraitTable.HP, null, out int pct, out _);
                return Mathf.Max(0.1f, 1f + pct / 100f);
            }
        }
        /// <summary>남은 HP (화면 표시용).</summary>
        public int CurrentHp => IsDead ? 0 : Mathf.Max(1, Mathf.RoundToInt(MaxHp * hpRatio));

        private const string TestUnlockKey = "UR_TestUnlockAllSkills";

        /// <summary>테스트용: 켜면 레벨과 상관없이 모든 액티브 · 패시브를 배운 것으로 본다. (메인 화면 스위치, 저장됨)</summary>
        public static bool TestUnlockAllSkills
        {
            get => PlayerPrefs.GetInt(TestUnlockKey, 1) == 1;
            set { PlayerPrefs.SetInt(TestUnlockKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        private const string TestTraitKey = "UR_TestUnlockAllTraits";

        /// <summary>테스트용: 켜면 한 판을 시작할 때 레벨과 상관없이 특성 3개를 모두 받는다. (메인 화면 스위치, 저장됨)</summary>
        public static bool TestUnlockAllTraits
        {
            get => PlayerPrefs.GetInt(TestTraitKey, 1) == 1;
            set { PlayerPrefs.SetInt(TestTraitKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>특성을 새로 뽑는다: 테스트 스위치가 켜져 있으면 3개, 아니면 레벨만큼 (처음 1 + Lv15 + Lv30).</summary>
        public void RollTraits(System.Random rng)
        {
            traits.Clear();
            int count = TestUnlockAllTraits ? TraitTable.MaxTraits : TraitTable.CountForLevel(level);
            for (int k = 0; k < count; k++)
            {
                var t = TraitTable.RollOne(traits, rng);
                if (t == TraitId.None) break;
                traits.Add(t);
            }
        }

        public bool HasTrait(TraitId id) => traits.Contains(id);

        public bool IsActiveLearned(int i) =>
            i >= 0 && i < UnitData.ActiveLearnLevels.Length && (TestUnlockAllSkills || level >= UnitData.ActiveLearnLevels[i]);

        public bool IsPassiveLearned(int i) =>
            i >= 0 && i < UnitData.PassiveLearnLevels.Length && (TestUnlockAllSkills || level >= UnitData.PassiveLearnLevels[i]);

        /// <summary>배우지 않은 스킬이 장착 · 켜짐 상태면 정리한다 (테스트 스위치를 끌 때).</summary>
        public void ClampToLearned()
        {
            if (!IsActiveLearned(equippedActive)) equippedActive = IsActiveLearned(0) ? 0 : -1;
            for (int k = 0; k < passiveOn.Length; k++) if (!IsPassiveLearned(k)) passiveOn[k] = false;
        }

        public ActiveSkillData GetActive(int i) =>
            data != null && data.learnableActives != null && i >= 0 && i < data.learnableActives.Length ? data.learnableActives[i] : null;

        public PassiveSkillData GetPassive(int i) =>
            data != null && data.learnablePassives != null && i >= 0 && i < data.learnablePassives.Length ? data.learnablePassives[i] : null;

        public ActiveSkillData EquippedActive => GetActive(equippedActive);
        /// <summary>이 패시브가 켜져 있나 (스킬이 있어야 함).</summary>
        public bool IsPassiveOn(int i) => i >= 0 && i < passiveOn.Length && passiveOn[i] && GetPassive(i) != null;

        /// <summary>배운 패시브를 켜거나 끈다.</summary>
        public void TogglePassive(int i)
        {
            if (i < 0 || i >= passiveOn.Length || !IsPassiveLearned(i) || GetPassive(i) == null) return;
            passiveOn[i] = !passiveOn[i];
        }

        /// <summary>이 패시브 하나만 켠다 (-1 = 모두 끔). 적 부대처럼 데이터로 정할 때.</summary>
        public void SetOnlyPassive(int i)
        {
            for (int k = 0; k < passiveOn.Length; k++) passiveOn[k] = k == i;
        }

        /// <summary>켜진 패시브 목록.</summary>
        public List<PassiveSkillData> OnPassives
        {
            get
            {
                var list = new List<PassiveSkillData>();
                for (int i = 0; i < passiveOn.Length; i++) if (IsPassiveOn(i)) list.Add(GetPassive(i));
                return list;
            }
        }
    }
}
