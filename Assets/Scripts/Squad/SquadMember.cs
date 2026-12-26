using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>회복소에서 무엇을 하는 중인가.</summary>
    public enum RecoveryKind
    {
        None,
        Revive, // 부활 (쓰러진 유닛)
        Cure,   // 상처 치료 (12-26: 병상에서 1턴)
    }

    /// <summary>
    /// 부대에 들어간 유닛 하나 (런 동안의 상태). 같은 UnitData로 여러 명을 만들 수 있다.
    /// </summary>
    public class SquadMember
    {
        /// <summary>Lv1 → 2에 필요한 경험치 (메인 화면 미리보기용). 레벨마다 ExpStep씩 늘어난다 (ExpNeeded).</summary>
        public const int ExpToNext = 80;
        public const int ExpStep = 20;
        public const int MaxLevel = 20;
        /// <summary>적의 최대 레벨 (보스 전투는 아군 최대보다 조금 높을 수 있다).</summary>
        public const int MaxEnemyLevel = 22;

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
        /// <summary>특성 (개체마다 무작위, 최대 3개). 한 판을 시작할 때 (천하 지도로 들어갈 때) 정해진다.</summary>
        public readonly List<TraitId> traits = new List<TraitId>();
        /// <summary>남은 HP 비율 (1 = 가득, 0 = 쓰러짐). 전투 · 웨이브가 끝나도 이어진다 (회복소 · 상점으로만 회복).</summary>
        public float hpRatio = 1f;

        /// <summary>상처 (캠페인): 1개마다 최대 HP -10%. 3개면 장수 = 게임 오버, 일반 유닛 = 전사.</summary>
        public const int MaxWounds = 3;
        public const int WoundHpPercent = 10;
        public int wounds;
        /// <summary>상처가 하나만 더 생기면 끝인가 (장수 = 게임 오버, 일반 유닛 = 전사)</summary>
        public bool IsCritical => wounds == MaxWounds - 1;
        /// <summary>상처가 다 차서 전사했나</summary>
        public bool IsKilled => wounds >= MaxWounds;
        /// <summary>상처 점 글: ●●○</summary>
        public string WoundDots => new string('●', Mathf.Clamp(wounds, 0, MaxWounds)) + new string('○', Mathf.Clamp(MaxWounds - wounds, 0, MaxWounds));

        /// <summary>장착 아이템 (유닛마다 하나, 없으면 null). 캠페인에서만 쓴다. 바꾸는 것은 CampaignProgress.Equip.</summary>
        public GearItem gear;
        /// <summary>회복소에서 하는 일 (None = 회복소에 없음). 그동안 출진 못 하고 대기 칸에 잠긴다.</summary>
        public RecoveryKind recovery;
        /// <summary>회복소에서 나오기까지 남은 턴.</summary>
        public int recoveryTurns;
        /// <summary>회복소에 넣은 턴 (같은 턴 안에는 빼면 돈을 돌려받는다).</summary>
        public int recoveryStartTurn;
        /// <summary>회복소에 낸 군자금 (뺄 때 돌려준다).</summary>
        public int recoveryPaid;
        /// <summary>회복소에 넣기 전의 부대 칸 (나올 때 그 칸이 비어 있으면 돌아간다, -1 = 없음).</summary>
        public int recoveryFromSlot = -1;

        public SquadMember(UnitData data, int level, int exp)
        {
            this.data = data;
            this.level = Mathf.Clamp(level, 1, MaxEnemyLevel); // 적 보기용은 22까지
            this.exp = Mathf.Clamp(exp, 0, ExpNeeded(this.level));
            equippedActive = IsActiveLearned(0) ? 0 : -1;
        }

        public float ExpRatio => level >= MaxLevel ? 1f : (float)exp / ExpNeed;
        public bool IsLeader => data != null && data.isLeader;
        public bool IsDead => hpRatio <= 0f;
        public bool IsRecovering => recovery != RecoveryKind.None;
        /// <summary>출진할 수 있나 (살아 있고 회복소에 없음).</summary>
        public bool CanFight => !IsDead && !IsRecovering;
        /// <summary>적 보기용: 보스로 나올 때 최대 HP % (BossGimmickData.bossHpPercent, 0 = 그대로).</summary>
        [System.NonSerialized] public int enemyHpPercent;
        /// <summary>적 보기용: 정예 (이름 · 정예 리더 효과를 보여준다).</summary>
        [System.NonSerialized] public bool enemyElite;
        /// <summary>최대 HP (상처만큼 줄어든다).</summary>
        public int MaxHp => data != null
            ? Mathf.Max(1, Mathf.RoundToInt(data.stats.hp * TraitHpFactor * Mathf.Max(0f, 1f - wounds * WoundHpPercent / 100f)
                * (enemyHpPercent > 0 ? enemyHpPercent / 100f : 1f))) : 1;
        /// <summary>특성(강골 · 거구 · 허약)으로 바뀐 최대 HP 배율.</summary>
        public float TraitHpFactor
        {
            get
            {
                TraitTable.StaticStat(traits, TraitTable.HP, null, out int pct, out _);
                // 레벨업 성장 · 만렙 포인트는 특성과 따로 곱한다 (12-24: 성장폭이 커져도 특성 값어치가 그대로이게)
                return Mathf.Max(0.1f, 1f + pct / 100f) * (1f + growthPercent[TraitTable.HP] / 100f);
            }
        }
        /// <summary>남은 HP (화면 표시용).</summary>
        public int CurrentHp => IsDead ? 0 : Mathf.Max(1, Mathf.RoundToInt(MaxHp * hpRatio));

        private const string TestUnlockKey = "UR_TestUnlockAllSkills";

        /// <summary>테스트용: 켜면 숙련도와 상관없이 모든 액티브를 배운 것으로 본다 (강화는 안 됨). (메인 화면 스위치, 저장됨)</summary>
        public static bool TestUnlockAllSkills
        {
            get => PlayerPrefs.GetInt(TestUnlockKey, 0) == 1;
            set { PlayerPrefs.SetInt(TestUnlockKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        private const string TestTraitKey = "UR_TestUnlockAllTraits";

        /// <summary>테스트용: 켜면 한 판을 시작할 때 레벨과 상관없이 특성 3개를 모두 받는다. (메인 화면 스위치, 저장됨)</summary>
        public static bool TestUnlockAllTraits
        {
            get => PlayerPrefs.GetInt(TestTraitKey, 0) == 1;
            set { PlayerPrefs.SetInt(TestTraitKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>특성을 새로 뽑는다: 테스트 스위치가 켜져 있으면 3개, 아니면 레벨만큼 (Lv5 · 10 · 15).</summary>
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
            if (stat == TraitTable.HP) percent = Mathf.RoundToInt(((1f + percent / 100f) * (1f + growthPercent[stat] / 100f) - 1f) * 100f); // TraitHpFactor와 같게
            else percent += growthPercent[stat];
            flat += growthFlat[stat];
        }

        // ─────────────────────────────────────────────────────
        // 경험치 · 레벨업 (12-18)
        //   경험치는 웨이브 동안 pendingExp에 모였다가, 웨이브 결과 화면에서 한꺼번에 반영된다.
        //   레벨업마다 (12-24): Lv1 기본 능력치의 공격 · 방어 +10%, HP +12% (적도 같음) + 무작위 포인트 3개
        //   같은 비율로 자라므로 피해 (공격 − 방어)도 같은 비율로 커진다: 경보병끼리 Lv1 24 → Lv20 약 70
        // ─────────────────────────────────────────────────────

        public const int LevelHpPercent = 12;
        /// <summary>레벨업마다 오르는 공격 · 방어 (Lv1 기본 능력치의 %, 12-24)</summary>
        public const int LevelAttackPercent = 10, LevelDefensePercent = 10;

        /// <summary>레벨업을 ups번 했을 때 기본으로 오른 공격 · 방어 (다른 능력치는 0). 아군 · 적이 함께 쓴다.</summary>
        public static int BaseGrowth(UnitData d, int stat, int ups)
        {
            if (d == null || ups <= 0) return 0;
            if (stat == TraitTable.ATK) return Mathf.RoundToInt(d.stats.attack * LevelAttackPercent * ups / 100f);
            if (stat == TraitTable.DEF) return Mathf.RoundToInt(d.stats.defense * LevelDefensePercent * ups / 100f);
            return 0;
        }
        /// <summary>레벨업 1번에 받는 포인트 수 (12-21)</summary>
        public const int LevelPoints = 3;
        /// <summary>포인트가 갈 수 있는 능력치와 뽑힐 무게 (치명은 절반)</summary>
        public static readonly int[] LevelPointStats = { TraitTable.ATK, TraitTable.DEF, TraitTable.ACC, TraitTable.EVA, TraitTable.CRIT };
        public static readonly int[] LevelPointWeights = { 2, 2, 2, 2, 1 };
        /// <summary>포인트 하나에 오르는 양 (HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도 순서)</summary>
        public static readonly int[] LevelPointMin = { 0, 1, 1, 1, 1, 1, 0 };
        public static readonly int[] LevelPointMax = { 0, 2, 2, 3, 3, 1, 0 };

        /// <summary>레벨업 1번에 이 능력치가 평균 얼마나 오르나 (적 레벨 성장용)</summary>
        public static float AverageGainPerLevel(int stat)
        {
            int total = 0, w = 0;
            for (int i = 0; i < LevelPointStats.Length; i++) { total += LevelPointWeights[i]; if (LevelPointStats[i] == stat) w = LevelPointWeights[i]; }
            if (total == 0 || w == 0) return 0f;
            return LevelPoints * (float)w / total * (LevelPointMin[stat] + LevelPointMax[stat]) * 0.5f;
        }
        private static readonly string[] StatNames = { "HP", "공격", "방어", "명중", "회피", "치명", "속도" };

        /// <summary>레벨업 한 번의 결과 (결과 화면 표시용).</summary>
        public class LevelUp
        {
            public int newLevel;
            /// <summary>오른 능력치 (예: "HP +13 · 공격 +5 · 방어 +2 · 회피 +2")</summary>
            public string gains;
            /// <summary>새로 쓸 수 있게 된 기술 · 특성 (예: "새 기술: 방패 치기")</summary>
            public readonly List<string> unlocks = new List<string>();
            /// <summary>실제로 오른 능력치 (HP · 공격 · 방어 · 명중 · 회피 · 치명 · 속도, PR 모드 레벨업 문장용)</summary>
            public readonly float[] statDelta = new float[7];
            /// <summary>새 액티브 · 특성 이름 (PR 모드 레벨업 문장용)</summary>
            public readonly List<string> newActives = new List<string>();
            public readonly List<string> newTraits = new List<string>();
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
                var before = new float[7];
                for (int k = 0; k < 7; k++) before[k] = EffectiveStat(k);
                level++;
                var lu = GrowOneLevel(rng);
                for (int k = 0; k < 7; k++) lu.statDelta[k] = EffectiveStat(k) - before[k];
                r.levelUps.Add(lu);
            }
            if (level >= MaxLevel) exp = 0;
            return r;
        }

        /// <summary>테스트용 자동 부대 (12-23): 이 레벨까지 실제 레벨업과 같게 키운다 (능력치 무작위). 특성은 RollTraits로 따로 뽑는다.</summary>
        public void GrowTo(int target, System.Random rng)
        {
            while (level < Mathf.Min(target, MaxLevel)) { level++; GrowOneLevel(rng); }
            exp = 0;
        }

        private LevelUp GrowOneLevel(System.Random rng)
        {
            var lu = new LevelUp { newLevel = level };
            var parts = new List<string>();
            int hpBefore = MaxHp;
            growthPercent[TraitTable.HP] += LevelHpPercent;
            parts.Add($"HP +{MaxHp - hpBefore}");
            // 12-21 (사용자): 포인트 3개를 실제 수치로. 한 포인트 = 무작위 능력치 하나 (겹쳐도 됨, 치명은 절반만 뽑힘)
            //   공격 · 방어 +1~2, 명중 · 회피 +1~3, 치명 +1. 속도는 오르지 않는다 (12-20)
            var gained = new int[7];
            // 기본 성장 (12-24): 공격 · 방어가 Lv1 능력치의 10%씩
            for (int s = TraitTable.ATK; s <= TraitTable.DEF; s++)
            {
                int up = BaseGrowth(data, s, level - 1) - BaseGrowth(data, s, level - 2);
                growthFlat[s] += up;
                gained[s] += up;
            }
            int totalW = 0;
            foreach (int w in LevelPointWeights) totalW += w;
            for (int k = 0; k < LevelPoints; k++)
            {
                int r = rng.Next(totalW), stat = TraitTable.ATK;
                for (int i = 0; i < LevelPointStats.Length; i++)
                {
                    if (r < LevelPointWeights[i]) { stat = LevelPointStats[i]; break; }
                    r -= LevelPointWeights[i];
                }
                int amount = rng.Next(LevelPointMin[stat], LevelPointMax[stat] + 1);
                growthFlat[stat] += amount;
                gained[stat] += amount;
            }
            for (int s = 1; s < 7; s++)
                if (gained[s] > 0) parts.Add($"{StatNames[s]} +{gained[s]}" + (s == TraitTable.CRIT ? "%" : ""));
            lu.gains = string.Join(" · ", parts);

            // 기술은 레벨로 열리지 않는다 (12-22: 아군은 숙련도로만) → 레벨업은 능력치 · 특성만
            // 특성 (Lv5 · 10 · 15)
            if (!TestUnlockAllTraits)
                while (traits.Count < TraitTable.CountForLevel(level))
                {
                    var t = TraitTable.RollOne(traits, rng);
                    if (t == TraitId.None) break;
                    traits.Add(t);
                    var info = TraitTable.Get(t);
                    lu.unlocks.Add($"새 특성: {(info != null ? info.name : t.ToString())}");
                    lu.newTraits.Add(info != null ? info.name : t.ToString());
                }
            return lu;
        }

        /// <summary>
        /// 지금 능력치 (특성 · 레벨업 성장 포함, 리더 효과 · 패시브 · 열 위치 특성 제외). 0 HP · 1 공격 · 2 방어 · 3 명중 · 4 회피 · 5 치명 · 6 속도.
        /// </summary>
        public float EffectiveStat(int stat)
        {
            if (data == null) return 0f;
            if (stat == TraitTable.HP) return MaxHp;
            float b;
            switch (stat)
            {
                case 1: b = data.stats.attack; break;
                case 2: b = data.stats.defense; break;
                case 3: b = data.stats.accuracy; break;
                case 4: b = data.stats.evasion; break;
                case 5: b = data.stats.critRate; break;
                case 6: b = data.stats.speed; break;
                default: return 0f;
            }
            StatBonus(stat, null, out int pct, out int flat);
            return b * (1f + pct / 100f) + flat;
        }

        public bool IsActiveLearned(int i) =>
            i >= 0 && i < UnitData.ActiveLearnLevels.Length
            && (enemyActives != null ? i < enemyActives.Length && enemyActives[i] : SkillOpen(data, i));

        /// <summary>패시브를 갖고 있나: 고유 패시브는 처음부터 늘. 보스 장수를 적으로 볼 때만 이번 전투에서 쓰는 것으로 가린다.</summary>
        public bool IsPassiveLearned(int i) =>
            GetPassive(i) != null && (enemyPassives == null || (i < enemyPassives.Length && enemyPassives[i]));

        /// <summary>
        /// 아군 액티브가 열렸나 (12-22): 테스트 스위치 '스킬 전부 열림'이 켜져 있으면 모두,
        /// 아니면 병법서로 해금한 기술만 (첫 기술은 처음부터). 레벨과 상관없다.
        /// </summary>
        public static bool SkillOpen(UnitData data, int i)
        {
            if (TestUnlockAllSkills) return true;
            return MetaProgress.SkillLevel(data, i) >= 1;
        }

        /// <summary>아군 액티브가 강화되었나 (숙련도, 12-25)</summary>
        public static bool SkillEnhanced(UnitData data, int i)
        {
            return MetaProgress.SkillLevel(data, i) >= MetaProgress.MaxSkillLevel;
        }

        /// <summary>이 유닛 종류의 액티브 (아군: 숙련도로 강화되었으면 강화된 것). 없으면 null.</summary>
        public static ActiveSkillData ActiveOf(UnitData data, int i)
        {
            var a = data != null && data.learnableActives != null && i >= 0 && i < data.learnableActives.Length ? data.learnableActives[i] : null;
            return a != null && SkillEnhanced(data, i) ? a.Enhanced() : a;
        }

        // ─────────────────────────────────────────────────────
        // 만렙 포인트 (12-23): Lv20이 되면 플레이어가 직접 3개를 나눠 준다 (같은 곳에 겹쳐도 됨)
        // ─────────────────────────────────────────────────────

        public const int MaxLevelPoints = 3;
        /// <summary>포인트를 줄 수 있는 능력치와 한 포인트의 값 (HP만 %, 나머지는 더하기)</summary>
        public static readonly int[] PointStats = { TraitTable.ATK, TraitTable.DEF, TraitTable.ACC, TraitTable.EVA, TraitTable.CRIT, TraitTable.HP };
        public static readonly int[] PointValues = { 9, 9, 5, 5, 3, 5 }; // 공격 · 방어 3 → 9 (12-24, Lv20 능력치에 맞게)
        public bool maxPointsSpent;

        /// <summary>만렙이 되었는데 아직 포인트를 나누지 않았나.</summary>
        public bool NeedsMaxPoints => level >= MaxLevel && !maxPointsSpent;

        /// <summary>포인트를 나눠 준다. counts = PointStats 순서로 몇 개씩.</summary>
        public void ApplyMaxPoints(int[] counts)
        {
            if (!NeedsMaxPoints || counts == null) return;
            for (int i = 0; i < PointStats.Length && i < counts.Length; i++)
            {
                int stat = PointStats[i], amount = PointValues[i] * counts[i];
                if (stat == TraitTable.HP) growthPercent[stat] += Mathf.RoundToInt((100 + growthPercent[stat]) * amount / 100f); // 지금 최대 HP의 %
                else growthFlat[stat] += amount;
            }
            maxPointsSpent = true;
        }

        // ─────────────────────────────────────────────────────
        // 적 보기용 (편성 화면의 [적군], 12-20): 그 적이 이번 전투에서 실제로 쓰는 기술만 '배움'으로 보인다
        // ─────────────────────────────────────────────────────

        /// <summary>적 보기용: 액티브 0~2를 이번 전투에서 쓰나 (null = 보통 규칙 = 레벨 · 테스트 스위치).</summary>
        public bool[] enemyActives;
        /// <summary>적 보기용: 보스 장수가 패시브 0~2를 쓰나 (null = 보통 규칙 = 고유 패시브).</summary>
        public bool[] enemyPassives;

        /// <summary>
        /// 적 보기용: 적 레벨의 평균 성장을 능력치에 넣는다 (BattleUnit.SetEnemyLevel · TraitStat과 같은 값).
        /// HP +12% · 공격 · 방어 +10% (Lv1 기준) + 무작위 포인트의 평균 (AverageGainPerLevel, 실제 수치).
        /// </summary>
        public void SetEnemyGrowth()
        {
            System.Array.Clear(growthPercent, 0, growthPercent.Length);
            System.Array.Clear(growthFlat, 0, growthFlat.Length);
            int ups = level - 1;
            if (ups <= 0) return;
            growthPercent[TraitTable.HP] = LevelHpPercent * ups;
            // 레벨업 평균 (포인트 3개, 12-21): 공격 · 방어 +1, 명중 · 회피 +1.33, 치명 +0.33 (속도는 안 오름)
            foreach (int s in LevelPointStats) growthFlat[s] = BaseGrowth(data, s, ups) + Mathf.RoundToInt(ups * AverageGainPerLevel(s));
        }

        /// <summary>배우지 않은 스킬이 장착 상태면 정리한다 (테스트 스위치를 끌 때).</summary>
        public void ClampToLearned()
        {
            if (!IsActiveLearned(equippedActive)) equippedActive = IsActiveLearned(0) ? 0 : -1;
        }

        /// <summary>액티브 (아군은 숙련도로 강화되었으면 강화된 것, 적은 늘 원본).</summary>
        public ActiveSkillData GetActive(int i)
        {
            if (enemyActives == null) return ActiveOf(data, i);
            return data != null && data.learnableActives != null && i >= 0 && i < data.learnableActives.Length ? data.learnableActives[i] : null;
        }

        public PassiveSkillData GetPassive(int i)
        {
            var list = data != null ? data.Passives : null;
            return list != null && i >= 0 && i < list.Length ? list[i] : null;
        }

        public ActiveSkillData EquippedActive => GetActive(equippedActive);
        /// <summary>지금 쓰는 패시브 목록 (고유 패시브, 보스 장수는 여러 개) + 장착 아이템의 효과.</summary>
        public List<PassiveSkillData> OnPassives
        {
            get
            {
                var list = new List<PassiveSkillData>();
                for (int i = 0; i < 3; i++) if (IsPassiveLearned(i)) list.Add(GetPassive(i));
                if (gear != null) GearTable.AddTo(list, gear);
                return list;
            }
        }
    }
}
