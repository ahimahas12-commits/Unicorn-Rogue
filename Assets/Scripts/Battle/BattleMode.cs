namespace UnicornRogue.Battle
{
    /// <summary>
    /// 전투 모드 (웨이브 · 테스트 씬 공통).
    ///   수동: 아군 차례마다 플레이어가 스킬과 대상을 고른다 (적은 규칙대로). 라운드 사이에 멈추지 않는다.
    ///   자동: 아군도 규칙대로 (장착 스킬). 라운드 사이에 [계속]으로 한 라운드씩, [연속 진행]을 켜면 멈추지 않음.
    /// 게임을 켤 때마다 수동으로 시작하고, 바꾸면 게임을 끌 때까지 유지된다.
    /// </summary>
    public static class BattleMode
    {
        public static bool Manual = true;

        public static string Label => Manual ? "모드: 수동" : "모드: 자동";
    }
}
