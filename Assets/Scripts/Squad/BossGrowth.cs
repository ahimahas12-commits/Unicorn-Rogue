using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>
    /// 이긴 횟수로 강해지는 보스 (12-23, GDD 19장, ★ 임시 수치). PR 모드 보스전만.
    /// 그 보스를 이긴 횟수 (MetaProgress.BossKills)가 늘면 쓰는 기술이 늘고 보상도 커진다. 능력치는 그대로.
    /// 표에 없는 보스는 웨이브 데이터 · 레벨 규칙 그대로.
    /// </summary>
    public static class BossGrowth
    {
        /// <summary>0단계 = 첫 만남. 1 · 2단계가 되는 데 필요한 이긴 횟수.</summary>
        public static readonly int[] KillsForStep = { 0, 2, 5 };
        public const int MaxStep = 2;

        private class Kit
        {
            /// <summary>단계마다 새로 더해지는 기술 번호 (유닛의 배울 수 있는 기술 칸 0~2)</summary>
            public int[][] actives, passives;
        }

        private static Kit K(int[] a0, int[] p0, int[] a1, int[] p1, int[] a2, int[] p2) =>
            new Kit { actives = new[] { a0, a1, a2 }, passives = new[] { p0, p1, p2 } };
        private static int[] N(params int[] i) => i;

        private static readonly Dictionary<string, Kit> Kits = new Dictionary<string, Kit>
        {
            // 산적두목: 사냥감 노리기 · 광폭 → 도끼 내려찍기 → 도끼 회전 · 부하 방패
            { "Unit_BanditChief", K(N(0), N(0), N(1), N(), N(2), N(2)) },
            // 진응: 비차 던지기 · 비차 휘두르기 · 사냥꾼의 눈 → 숨통 끊기 · 비차 되던지기 → 몰린 맹수
            { "Unit_ChenYing", K(N(0, 1), N(1), N(2), N(0), N(), N(2)) },
            // 장임: 사격 신호 · 꿰뚫는 창 · 버티는 창 → 퇴로 차단 · 백전노장 → 독전
            { "Unit_ZhangRen", K(N(0, 1), N(0), N(2), N(1), N(), N(2)) },
            // 엄안: 투구 깨기 · 버티며 찌르기 · 노익장 → 노장의 도발 · 매서운 눈 → 노장의 분노
            { "Unit_YanYan", K(N(1, 2), N(0), N(0), N(1), N(), N(2)) },
            // 황권: 방책 지시 · 냉정한 판단 · 관문 → 지형 활용 · 책사의 눈 → 호위 사수
            { "Unit_HuangQuan", K(N(0, 2), N(0), N(1), N(1), N(), N(2)) },
            // 유순: 성벽 사격 · 독려 · 젊은 패기 → 결사 돌격 · 농성 경험 → 부친의 명
            { "Unit_LiuXun", K(N(0, 2), N(0), N(1), N(1), N(), N(2)) },
        };

        private const string TestKey = "UR_TestBossStep";
        /// <summary>메인 화면 테스트 스위치 (저장됨): -1 = 실제 기록대로, 0~2 = 모든 보스를 이 단계로.</summary>
        public static int TestStep
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(TestKey, -1), -1, MaxStep);
            set { PlayerPrefs.SetInt(TestKey, value); PlayerPrefs.Save(); }
        }

        public static bool Has(UnitData boss) => boss != null && Kits.ContainsKey(boss.name);

        public static int StepFor(int kills)
        {
            int step = 0;
            for (int i = 1; i < KillsForStep.Length; i++) if (kills >= KillsForStep[i]) step = i;
            return step;
        }

        /// <summary>지금 만나면 몇 단계인가 (표에 없는 보스는 0).</summary>
        public static int Step(UnitData boss)
        {
            if (!Has(boss)) return 0;
            int test = TestStep;
            return test >= 0 ? test : StepFor(MetaProgress.BossKills(boss.name));
        }

        /// <summary>그 단계까지 열린 기술 번호를 담는다.</summary>
        public static void Skills(UnitData boss, int step, List<int> actives, List<int> passives)
        {
            if (!Has(boss)) return;
            var k = Kits[boss.name];
            for (int s = 0; s <= step && s <= MaxStep; s++)
            {
                actives.AddRange(k.actives[s]);
                passives.AddRange(k.passives[s]);
            }
            actives.Sort();
            passives.Sort();
        }

        /// <summary>제목 줄 글자</summary>
        public static string Title(int step) => step >= MaxStep ? "최강 보스" : step == 1 ? "강해진 보스" : "보스";

        // ── 보상 (★ 임시): 뒤 구간 보스일수록 더 많이 오른다 ──

        /// <summary>강해진 만큼 더 주는 공적. segment = 이야기의 몇 번째 구간 (0부터).</summary>
        public static int BonusMerit(int step, int segment) => step * (2 + Mathf.Max(0, segment));

        /// <summary>강해진 만큼 더 주는 병법서 권수</summary>
        public static int BonusBooks(int step) => step;
    }
}
