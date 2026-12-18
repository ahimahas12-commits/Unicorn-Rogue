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
        /// <summary>Lv1 → 2에 필요한 경험치 (메인 화면 미리보기용). 레벨마다 ExpStep씩 늘어난다 (ExpNeeded).</summary>
        public const int ExpToNext = 80;
        public const int ExpStep = 20;
        public const int MaxLevel = 30;

        /// <summary>이 레벨에서 다음 레벨까지 필요한 경험치 (임시: 80 + 20 × (Lv − 1)).</summary>
        public static int ExpNeeded(int level) => ExpToNext + ExpStep * Mathf.Max(0, level - 1);

        /// <summary>지금 레벨에서 다음 레벨까지 필요한 경험치.</summary>
        public int ExpNeed => ExpNeeded(level);

        /// <summary>웨이브 동안 모은 경험치 (웨이브 결과 화면에서 한꺼번에 반영 → 레벨업).</summary>
        public int pendingExp;

        /// <summary>레벨업으로 오른 능력치 (HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도 순서): % 와 더하기.</summary>
        public readonly int[] growthPercent = new int[7];
        public readonly int[] growthFlat = new int[7];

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
            this.level = Mathf.Clamp(level, 1, MaxLevel);
            this.exp = Mathf.Clamp(exp, 0, ExpNeeded(this.level));
            equippedActive = IsActiveLearned(0) ? 0 : -1;
            passiveOn[0] = IsPassiveLearned(0);
        }

        public float ExpRatio => level >= MaxLevel ? 1f : (float)exp / ExpNeed;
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
                pct += growthPercent[TraitTable.HP]; // 레벨업 성장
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

        /// <summary>특성 + 레벨업 성장으로 바뀐 능력치 (% · 더하기). row = 출진 칸의 열 (모르면 null).</summary>
        public void StatBonus(int stat, Row? row, out int percent, out int flat)
        {
            TraitTable.StaticStat(traits, stat, row, out percent, out flat);
            if (stat < 0 || stat >= growthPercent.Length) return;
            percent += growthPercent[stat];
            flat += growthFlat[stat];
        }

        // ─────────────────────────────────────────────────────
        // 경험치 · 레벨업 (12-18)
        //   경험치는 웨이브 동안 pendingExp에 모였다가, 웨이브 결과 화면에서 한꺼번에 반영된다.
        //   레벨업마다: HP +3% + 다른 능력치 2개 무작위 (공격 · 방어 · 속도 +2%, 명중 · 회피 +2, 치명 +1)
        //   Lv5 · 10 · 15 · 20 · 25 스킬, Lv15 · 30 특성 (테스트 스위치가 꺼져 있을 때)
        // ─────────────────────────────────────────────────────

        public const int LevelHpPercent = 3;
        private static readonly string[] StatNames = { "HP", "공격", "방어", "명중", "회피", "치명", "속도" };

        /// <summary>레벨업 한 번의 결과 (결과 화면 표시용).</summary>
        public class LevelUp
        {
            public int newLevel;
            /// <summary>오른 능력치 (예: "HP +3% · 공격 +2% · 회피 +2")</summary>
            public string gains;
            /// <summary>새로 쓸 수 있게 된 기술 · 특성 (예: "새 기술: 방패 치기")</summary>
            public readonly List<string> unlocks = new List<string>();
        }

        /// <summary>경험치 반영 결과: 시작 레벨 · 경험치, 받은 양, 레벨업 목록.</summary>
        public class ExpResult
        {
            public int startLevel, startExp, gained;
            public readonly List<LevelUp> levelUps = new List<LevelUp>();
        }

        /// <summary>모아 둔 경험치(pendingExp)를 반영한다. 넘친 경험치는 다음 레벨로 넘어간다.</summary>
        public ExpResult ApplyPendingExp(System.Random rng)
        {
            var r = new ExpResult { startLevel = level, startExp = exp, gained = pendingExp };
            exp += pendingExp;
            pendingExp = 0;
            while (level < MaxLevel && exp >= ExpNeed)
            {
                exp -= ExpNeed;
                level++;
                r.levelUps.Add(GrowOneLevel(rng));
            }
            if (level >= MaxLevel) exp = 0;
            return r;
        }

        private LevelUp GrowOneLevel(System.Random rng)
        {
            var lu = new LevelUp { newLevel = level };
            var parts = new List<string>();
            growthPercent[TraitTable.HP] += LevelHpPercent;
            parts.Add($"HP +{LevelHpPercent}%");
            // HP 말고 6개 중 2개 무작위
            var pool = new List<int> { TraitTable.ATK, TraitTable.DEF, TraitTable.ACC, TraitTable.EVA, TraitTable.CRIT, TraitTable.SPD };
            for (int k = 0; k < 2 && pool.Count > 0; k++)
            {
                int stat = pool[rng.Next(pool.Count)];
                pool.Remove(stat);
                if (stat == TraitTable.ACC || stat == TraitTable.EVA) { growthFlat[stat] += 2; parts.Add($"{StatNames[stat]} +2"); }
                else if (stat == TraitTable.CRIT) { growthFlat[stat] += 1; parts.Add($"{StatNames[stat]} +1"); }
                else { growthPercent[stat] += 2; parts.Add($"{StatNames[stat]} +2%"); }
            }
            lu.gains = string.Join(" · ", parts);

            // 이 레벨에서 열리는 기술 (테스트 스위치로 이미 다 열려 있으면 알리지 않음)
            if (!TestUnlockAllSkills)
            {
                for (int i = 0; i < UnitData.ActiveLearnLevels.Length; i++)
                    if (UnitData.ActiveLearnLevels[i] == level && GetActive(i) != null) lu.unlocks.Add($"새 기술: {GetActive(i).skillName}");
                for (int i = 0; i < UnitData.PassiveLearnLevels.Length; i++)
                    if (UnitData.PassiveLearnLevels[i] == level && GetPassive(i) != null)
                    {
                        passiveOn[i] = true; // 새 패시브는 켠 채로 (편성에서 끌 수 있다)
                        lu.unlocks.Add($"새 패시브: {GetPassive(i).skillName}");
                    }
            }
            // 특성 (Lv15 · 30)
            if (!TestUnlockAllTraits)
                while (traits.Count < TraitTable.CountForLevel(level))
                {
                    var t = TraitTable.RollOne(traits, rng);
                    if (t == TraitId.None) break;
                    traits.Add(t);
                    var info = TraitTable.Get(t);
                    lu.unlocks.Add($"새 특성: {(info != null ? info.name : t.ToString())}");
                }
            return lu;
        }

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
