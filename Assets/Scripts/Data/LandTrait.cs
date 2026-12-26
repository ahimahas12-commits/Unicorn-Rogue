using System;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 땅 특성 (12-26, GDD 12.20): 그 땅에서 싸울 때 적과 나에게 똑같이 걸린다. 땅마다 하나 (없는 땅도 있다).
    /// 값은 2번 메뉴 (URWaveDataBuilder)가 채운다. 새 종류의 효과는 여기에 값을 더하고 BattleSimulator에서 쓴다.
    /// </summary>
    [Serializable]
    public class LandTrait
    {
        [Tooltip("특성 이름 (비어 있으면 특성 없음)")]
        public string traitName = "";
        [Tooltip("효과 한 줄")]
        public string effectText = "";
        [Tooltip("모든 유닛의 명중 · 회피 +")]
        public int accuracy, evasion;
        [Tooltip("후열 유닛의 공격 +%")]
        public int backAttackPercent;
        [Tooltip("기병의 공격 · 속도 +%")]
        public int cavalryAttackPercent, cavalrySpeedPercent;
        [Tooltip("보병의 방어 +%")]
        public int infantryDefensePercent;
        [Tooltip("디버프를 걸 확률 +%p")]
        public int debuffChance;
        [Tooltip("모든 회복량 +% (전투 중 기술 · 아이템, 전투 사이 가방 아이템)")]
        public int healPercent;

        public bool IsNone => string.IsNullOrEmpty(traitName);
        /// <summary>"좁은 산길: 보병 방어 +20%"</summary>
        public string Line => $"{traitName}: {effectText}";
        public float HealFactor => Mathf.Max(0f, 1f + healPercent / 100f);
    }
}
