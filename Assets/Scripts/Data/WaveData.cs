using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>적 부대 한 칸에 들어가는 유닛.</summary>
    [Serializable]
    public class EnemyUnitEntry
    {
        public UnitData unit;
        [Tooltip("장착할 액티브 번호 (배울 수 있는 스킬 목록 0~2)")]
        [Range(0, 2)] public int activeIndex;
        [Tooltip("장착할 패시브 번호 (0~2, -1 = 없음)")]
        [Range(-1, 2)] public int passiveIndex;
        [Tooltip("보스 · 정예: 켤 패시브 번호 여러 개 (비어 있지 않으면 passiveIndex 대신)")]
        public int[] passiveIndices = new int[0];
        [Tooltip("이 전투에서 쓸 수 있는 액티브 번호 (비어 있으면 3개 모두) — 보스별 기술 제한")]
        public int[] activeIndices = new int[0];
        [Tooltip("정예 (12-25): 레벨 +1 · 버팀칸 +1 · 금색 테두리 · 회유 불가 · 유닛의 정예 리더 효과 (UnitData.eliteEffect)")]
        public bool elite;

        /// <summary>정예로 만들고 자신을 돌려준다 (빌드 스크립트용).</summary>
        public EnemyUnitEntry Elite() { elite = true; return this; }

        /// <summary>쓸 수 있는 액티브를 이 번호들로 제한하고 자신을 돌려준다 (빌드 스크립트용).</summary>
        public EnemyUnitEntry Only(params int[] actives) { activeIndices = actives; return this; }

        /// <summary>전투 시작부터 분노(아군이 쓰러질 때 오르는 공격 +%)가 이만큼 차 있다 (하후돈 각성 청주병).</summary>
        public int startRagePercent;

        /// <summary>처음부터 분노 상태로 시작하게 하고 자신을 돌려준다 (빌드 스크립트용).</summary>
        public EnemyUnitEntry Enraged(int percent) { startRagePercent = percent; return this; }

        /// <summary>켤 패시브 번호들.</summary>
        public int[] PassiveIndexList() =>
            passiveIndices != null && passiveIndices.Length > 0 ? passiveIndices : passiveIndex >= 0 ? new[] { passiveIndex } : new int[0];
    }

    /// <summary>보스 각성 (GDD 16.1). 원래는 다른 세력 보스를 쓰러뜨린 수로 정해지지만, 지금은 테스트 스위치.</summary>
    public static class BossAwakening
    {
        private const string Key = "UR_TestBossAwakened";
        /// <summary>메인 화면 테스트 스위치 (저장됨). 켜면 보스전이 각성 편성으로 나온다.</summary>
        public static bool TestAwakened
        {
            get => PlayerPrefs.GetInt(Key, 0) == 1;
            set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }

    /// <summary>미리 짜둔 적 부대 하나 (전열 3 + 후열 3).</summary>
    [Serializable]
    public class EnemyFormation
    {
        [Tooltip("관리용 이름")]
        public string name;
        [Tooltip("이 부대가 나타났을 때 대화창 글")]
        [TextArea(1, 3)] public string appearText = "적군이 나타났다!";
        [Tooltip("0~2 = 전열 (위→아래), 3~5 = 후열 (위→아래)")]
        public EnemyUnitEntry[] slots = new EnemyUnitEntry[6];
        [Tooltip("켜면 이 편성 그대로 (무작위 칸 채우기 없음) — 보스전 고정 편성")]
        public bool fixedSlots;
        [Header("각성 (늦게 만나면 이 편성)")]
        [TextArea(1, 3)] public string awakenedAppearText;
        public EnemyUnitEntry[] awakenedSlots = new EnemyUnitEntry[0];

        /// <summary>Generate로 만든 부대가 각성 편성인가 (보스 각성 컷인)</summary>
        [HideInInspector] public bool awakened;

        public bool HasAwakened => awakenedSlots != null && System.Array.Exists(awakenedSlots, e => e != null && e.unit != null);
    }

    /// <summary>무작위로 뽑힐 수 있는 병과 하나.</summary>
    [Serializable]
    public class RandomUnitEntry
    {
        public UnitData unit;
        [Tooltip("장착할 액티브 번호 (0~2)")]
        [Range(0, 2)] public int activeIndex;
        [Tooltip("장착할 패시브 번호 (0~2, -1 = 없음)")]
        [Range(-1, 2)] public int passiveIndex = -1;
        [Tooltip("잘 나오는 정도 (클수록 자주)")]
        [Min(1)] public int weight = 1;
    }

    /// <summary>
    /// 웨이브의 전투 하나.
    ///   후보 부대 중 하나를 무작위로 고르고, pool이 있으면 빈 칸을 pool 병과로 무작위 채운다 (전체 minUnits~maxUnits명).
    ///   자리: 후열 전용 스킬 = 후열, 전열 전용 = 전열, 나머지 = 전열부터.
    ///   보스처럼 꼭 나와야 하는 유닛은 후보 부대에 넣어 둔다.
    /// </summary>
    [Serializable]
    public class WaveBattle
    {
        public string title = "전투";
        public bool isBoss;
        public EnemyFormation[] candidates = new EnemyFormation[0];

        [Header("칸마다 무작위 (비어 있으면 후보 부대 그대로)")]
        public RandomUnitEntry[] pool = new RandomUnitEntry[0];
        [Range(1, 6)] public int minUnits = 3;
        [Range(1, 6)] public int maxUnits = 4;

        /// <summary>이번 전투에 나올 적 부대를 새로 만든다 (원본 데이터는 바꾸지 않음).</summary>
        public EnemyFormation Generate(System.Random rng) => Generate(rng, null);

        /// <summary>forceAwakened: true/false = 각성 편성을 쓸지 정함 (PR 모드), null = 메인 화면 테스트 스위치.</summary>
        /// <summary>bossPick: 나올 후보 부대 번호 (-1 = 무작위). 지도에서 이번 턴의 보스를 미리 보여줬을 때 쓴다.</summary>
        public EnemyFormation Generate(System.Random rng, bool? forceAwakened, int bossPick = -1)
        {
            var baseF = candidates != null && candidates.Length > 0
                ? candidates[bossPick >= 0 && bossPick < candidates.Length ? bossPick : rng.Next(candidates.Length)] : null;
            bool awakened = baseF != null && (forceAwakened ?? BossAwakening.TestAwakened) && baseF.HasAwakened;
            var src = baseF == null ? null : awakened ? baseF.awakenedSlots : baseF.slots;
            var f = new EnemyFormation
            {
                name = baseF != null ? baseF.name + (awakened ? " (각성)" : "") : title,
                appearText = baseF == null ? "적군이 나타났다!"
                    : awakened && !string.IsNullOrEmpty(baseF.awakenedAppearText) ? baseF.awakenedAppearText : baseF.appearText,
                slots = new EnemyUnitEntry[6],
                fixedSlots = baseF != null && baseF.fixedSlots,
                awakened = awakened,
            };
            int count = 0;
            for (int i = 0; i < 6; i++)
            {
                var e = src != null && i < src.Length ? src[i] : null;
                if (e == null || e.unit == null) continue;
                f.slots[i] = e;
                count++;
            }

            if (f.fixedSlots) return f; // 보스전: 고정 편성
            var valid = new List<RandomUnitEntry>();
            if (pool != null) foreach (var p in pool) if (p != null && p.unit != null && p.weight > 0) valid.Add(p);
            if (valid.Count == 0) return f;

            int lo = Mathf.Clamp(Mathf.Min(minUnits, maxUnits), 1, 6);
            int hi = Mathf.Clamp(Mathf.Max(minUnits, maxUnits), 1, 6);
            int target = rng.Next(lo, hi + 1);
            int total = 0;
            foreach (var p in valid) total += p.weight;

            for (int tries = 0; count < target && tries < 50; tries++)
            {
                int r = rng.Next(total);
                var pick = valid[0];
                foreach (var p in valid) { if (r < p.weight) { pick = p; break; } r -= p.weight; }

                int slot = FreeSlot(f, PreferredRow(pick), rng);
                if (slot < 0) continue; // 그 열이 꽉 참 → 다른 병과로 다시
                f.slots[slot] = new EnemyUnitEntry { unit = pick.unit, activeIndex = pick.activeIndex, passiveIndex = pick.passiveIndex };
                count++;
            }
            return f;
        }

        /// <summary>장착할 액티브의 사용 가능 열.</summary>
        private static RowRestriction PreferredRow(RandomUnitEntry p)
        {
            var list = p.unit.learnableActives;
            var act = list != null && p.activeIndex >= 0 && p.activeIndex < list.Length && list[p.activeIndex] != null
                ? list[p.activeIndex] : p.unit.activeSkill;
            if (p.unit.preferredRow != RowRestriction.Any) return p.unit.preferredRow; // 호표기 = 후열
            return act != null ? act.usableRow : RowRestriction.Any;
        }

        /// <summary>빈 칸 하나 (무작위). 어디서나 쓰는 유닛은 전열부터, 전열이 차면 후열.</summary>
        private static int FreeSlot(EnemyFormation f, RowRestriction row, System.Random rng)
        {
            var front = new List<int>();
            var back = new List<int>();
            for (int i = 0; i < 6; i++)
                if (f.slots[i] == null || f.slots[i].unit == null) (i < 3 ? front : back).Add(i);

            List<int> use;
            if (row == RowRestriction.BackOnly) use = back;
            else if (row == RowRestriction.FrontOnly) use = front;
            else use = front.Count > 0 ? front : back;
            return use.Count > 0 ? use[rng.Next(use.Count)] : -1;
        }
    }

    /// <summary>웨이브 = 이어지는 전투 묶음 (예: 5번, 마지막은 보스).</summary>
    [CreateAssetMenu(menuName = "Unicorn Rogue/Wave", fileName = "Wave_")]
    public class WaveData : ScriptableObject
    {
        public string waveName;
        [Tooltip("웨이브 시작 때 대화창 글")]
        [TextArea(2, 4)] public string introText;
        [Tooltip("모두 이겼을 때 대화창 글")]
        [TextArea(2, 4)] public string clearText = "웨이브를 돌파했다!";
        [Tooltip("배경 (가로로 이어 붙여도 자연스러운 그림)")]
        public Sprite background;
        public WaveBattle[] battles = new WaveBattle[0];

        [HideInInspector] public int builderVersion;
    }
}
