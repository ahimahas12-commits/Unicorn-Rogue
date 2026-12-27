using System.Collections.Generic;
using UnityEngine;

namespace UnicornRogue
{
    /// <summary>가방 아이템 종류 (GDD 20장, 12-21).</summary>
    public enum ItemKind { None, Book, HealSmall, HealMedium, HealLarge, Revive, WarDrum, Wine, HealRow }

    /// <summary>가방 한 칸: 종류 (병법서는 계열까지) + 개수 (병법서만 여러 개).</summary>
    public class BagItem
    {
        public ItemKind kind;
        public ClassType bookClass;
        public int count = 1;
        /// <summary>캠페인: 이번 웨이브에서 얻은 것 (전멸하면 잃는다, 12-25)</summary>
        public bool fromThisWave;

        public string Name => ItemInfo.Name(kind, bookClass);
    }

    /// <summary>전투 뒤 보상 고르기의 한 장 (군자금은 12-23에 뺌).</summary>
    public class RewardOption
    {
        public ItemKind kind;
        public ClassType bookClass;

        public string Name => ItemInfo.Name(kind, bookClass);
        public string Desc => ItemInfo.Desc(kind, bookClass);
        public string Icon => ItemInfo.Icon(kind, bookClass);
        public Color Color => ItemInfo.ColorOf(kind);
    }

    /// <summary>아이템 이름 · 설명 · 수치 (★ 임시 수치).</summary>
    public static class ItemInfo
    {
        /// <summary>약초: 최대 HP의 % (12-24: 성장폭이 커져 실제 수치 30에서 바꿈)</summary>
        public const int HealSmallPercent = 30;
        /// <summary>주먹밥: 고른 아군이 있는 열의 아군마다 회복하는 최대 HP의 % (12-24: 실제 수치 15에서 바꿈, 약초보다 낮게)</summary>
        public const int HealRowPercent = 15;
        public const int HealMediumPercent = 50, HealLargePercent = 100;
        public const int RevivePercent = 30;
        public const int WarDrumMorale = 1;
        public const int WinePercent = 10;

        public static string Name(ItemKind k, ClassType c)
        {
            switch (k)
            {
                case ItemKind.Book: return CampaignProgress.ClassShort(c) + "병서";
                case ItemKind.HealSmall: return "약초";
                case ItemKind.HealRow: return "주먹밥";
                case ItemKind.HealMedium: return "탕약";
                case ItemKind.HealLarge: return "화타의 비약";
                case ItemKind.Revive: return "환혼단";
                case ItemKind.WarDrum: return "전고";
                case ItemKind.Wine: return "탁주";
                default: return "";
            }
        }

        /// <summary>네모 아이콘 안 한 글자</summary>
        public static string Icon(ItemKind k, ClassType c)
        {
            switch (k)
            {
                case ItemKind.Book: return CampaignProgress.ClassShort(c);
                case ItemKind.HealSmall: return "약";
                case ItemKind.HealRow: return "밥";
                case ItemKind.HealMedium: return "탕";
                case ItemKind.HealLarge: return "비";
                case ItemKind.Revive: return "환";
                case ItemKind.WarDrum: return "북";
                case ItemKind.Wine: return "술";
                default: return "";
            }
        }

        public static string Desc(ItemKind k, ClassType c)
        {
            switch (k)
            {
                case ItemKind.Book: return $"{CampaignProgress.ClassShort(c)} 유닛의 숙련도를 올리는 책. " + (RunState.InCampaign ? "지도의 [연구소]에서 쓴다." : $"메인 화면에서 쓴다. (최대 {Bag.BookStack}권)");
                case ItemKind.HealSmall: return $"아군 한 명의 HP를 최대 HP의 {HealSmallPercent}% 회복한다.";
                case ItemKind.HealRow: return $"전열이나 후열 중 한 열의 아군 모두 HP를 최대 HP의 {HealRowPercent}%씩 회복한다.";
                case ItemKind.HealMedium: return $"아군 한 명의 HP를 최대 HP의 {HealMediumPercent}% 회복한다.";
                case ItemKind.HealLarge: return "아군 한 명의 HP를 모두 회복한다.";
                case ItemKind.Revive: return $"쓰러진 아군 한 명을 HP {RevivePercent}%로 일으킨다.";
                case ItemKind.WarDrum: return $"다음 전투를 시작할 때 사기 +{WarDrumMorale}.";
                case ItemKind.Wine: return $"다음 전투 동안 아군 모두 공격 +{WinePercent}%.";
                default: return "";
            }
        }

        /// <summary>카드 맨 아래 한마디 (자세한 설명은 Desc)</summary>
        public static string Word(ItemKind k, ClassType c)
        {
            switch (k)
            {
                case ItemKind.Book: return $"{CampaignProgress.ClassShort(c)}병 숙련도";
                case ItemKind.HealSmall: return $"HP {HealSmallPercent}% 회복";
                case ItemKind.HealRow: return $"한 줄 {HealRowPercent}% 회복";
                case ItemKind.HealMedium: return $"HP {HealMediumPercent}% 회복";
                case ItemKind.HealLarge: return "HP 모두 회복";
                case ItemKind.Revive: return "쓰러진 아군 부활";
                case ItemKind.WarDrum: return $"사기 +{WarDrumMorale}";
                case ItemKind.Wine: return $"공격 +{WinePercent}%";
                default: return "";
            }
        }

        /// <summary>아이템 그림 파일 (Assets/Art/Icons/Items/UR_Item_*.png). 순서 = PictureIndex</summary>
        public static readonly string[] PictureFiles =
            { "BookInfantry", "BookArcher", "BookCavalry", "Herb", "Rice", "Potion", "Elixir", "Revive", "Drum", "Wine" };

        /// <summary>아이템 그림 번호 (없으면 -1)</summary>
        public static int PictureIndex(ItemKind k, ClassType c)
        {
            switch (k)
            {
                case ItemKind.Book: return c == ClassType.Archer ? 1 : c == ClassType.Cavalry ? 2 : 0;
                case ItemKind.HealSmall: return 3;
                case ItemKind.HealRow: return 4;
                case ItemKind.HealMedium: return 5;
                case ItemKind.HealLarge: return 6;
                case ItemKind.Revive: return 7;
                case ItemKind.WarDrum: return 8;
                case ItemKind.Wine: return 9;
                default: return -1;
            }
        }

        /// <summary>빌드 스크립트가 넣어 둔 그림들에서 이 아이템의 그림을 고른다.</summary>
        public static Sprite Picture(Sprite[] pictures, ItemKind k, ClassType c)
        {
            int i = PictureIndex(k, c);
            return pictures != null && i >= 0 && i < pictures.Length ? pictures[i] : null;
        }

        public static Color ColorOf(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Book: return new Color(0.35f, 0.5f, 0.85f);
                case ItemKind.HealSmall:
                case ItemKind.HealRow:
                case ItemKind.HealMedium:
                case ItemKind.HealLarge: return new Color(0.3f, 0.7f, 0.35f);
                case ItemKind.Revive: return new Color(0.8f, 0.4f, 0.75f);
                case ItemKind.WarDrum: return new Color(0.85f, 0.35f, 0.25f);
                case ItemKind.Wine: return new Color(0.75f, 0.55f, 0.25f);
                default: return Color.gray;
            }
        }

        public static bool IsHeal(ItemKind k) => k == ItemKind.HealSmall || k == ItemKind.HealRow || k == ItemKind.HealMedium || k == ItemKind.HealLarge;

        /// <summary>이 유닛에게 쓰면 차오르는 HP 비율 (최대 HP의 %).</summary>
        public static float HealRatio(ItemKind k, SquadMember m)
        {
            switch (k)
            {
                case ItemKind.HealSmall: return HealSmallPercent / 100f;
                case ItemKind.HealRow: return HealRowPercent / 100f;
                case ItemKind.HealMedium: return HealMediumPercent / 100f;
                case ItemKind.HealLarge: return HealLargePercent / 100f;
                default: return 0f;
            }
        }

        /// <summary>아군 한 명을 골라 쓰는 아이템인가 (회복 · 부활)</summary>
        public static bool NeedsTarget(ItemKind k) => IsHeal(k) || k == ItemKind.Revive;

        /// <summary>이 유닛에게 쓸 수 있나</summary>
        public static bool CanUseOn(ItemKind k, SquadMember m)
        {
            if (m == null || m.data == null || m.IsRecovering) return false;
            if (k == ItemKind.Revive) return m.IsDead;
            if (IsHeal(k)) return !m.IsDead && m.hpRatio < 0.999f;
            return false;
        }
    }

    /// <summary>
    /// 가방 (GDD 20장, 12-21): 아이템을 서로 다른 종류 Capacity개까지. 같은 종류는 1개뿐, 병법서만 같은 책을 BookStack권까지.
    /// (계열이 다른 병법서는 다른 종류) 칸은 공적 상점에서 5칸까지 늘린다 (12-23).
    /// </summary>
    public class Bag
    {
        public const int BaseCapacity = 3;
        /// <summary>공적 상점에서 모두 늘렸을 때 (화면에 만들어 두는 칸 수)</summary>
        public const int MaxCapacity = 5;
        /// <summary>지금 쓸 수 있는 칸 수. 캠페인은 PR의 공적 상점과 상관없이 처음 칸 수 (12-25)</summary>
        public static int Capacity => RunState.InCampaign ? BaseCapacity : Mathf.Min(MaxCapacity, BaseCapacity + MetaProgress.BagExtra);
        public const int BookStack = 5;

        public readonly List<BagItem> items = new List<BagItem>();

        public bool IsFull => items.Count >= Capacity;

        public BagItem Find(ItemKind k, ClassType c) =>
            items.Find(x => x.kind == k && (k != ItemKind.Book || x.bookClass == c));

        /// <summary>이미 가진 종류라 더 받을 수 없나 (병법서는 5권이 찼을 때)</summary>
        public bool IsMaxed(ItemKind k, ClassType c)
        {
            var it = Find(k, c);
            return it != null && (k != ItemKind.Book || it.count >= BookStack);
        }

        /// <summary>버리지 않고 바로 넣을 수 있나</summary>
        public bool CanAdd(ItemKind k, ClassType c)
        {
            var it = Find(k, c);
            if (it != null) return k == ItemKind.Book && it.count < BookStack;
            return !IsFull;
        }

        public bool Add(ItemKind k, ClassType c)
        {
            if (!CanAdd(k, c)) return false;
            var it = Find(k, c);
            if (it != null) it.count++;
            else items.Add(new BagItem { kind = k, bookClass = c, count = 1 });
            return true;
        }

        /// <summary>하나 쓴다 (다 쓰면 칸이 빈다)</summary>
        public void UseOne(BagItem it)
        {
            if (it == null) return;
            it.count--;
            if (it.count <= 0) items.Remove(it);
        }

        /// <summary>칸째로 버린다</summary>
        public void Discard(BagItem it)
        {
            if (it != null) items.Remove(it);
        }
    }
}
