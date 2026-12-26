namespace UnicornRogue
{
    /// <summary>화면 글의 조사 고르기.</summary>
    public static class Korean
    {
        /// <summary>낱말에 조사를 붙인다. 받침이 있으면 a (이 · 을 · 은), 없으면 b (가 · 를 · 는).</summary>
        public static string With(string word, string a, string b) => word + (HasBatchim(word) ? a : b);

        /// <summary>'으로' / '로' (받침이 없거나 ㄹ이면 '로').</summary>
        public static string To(string word)
        {
            bool rieul = !string.IsNullOrEmpty(word) && Last(word) % 28 == 8;
            return word + (HasBatchim(word) && !rieul ? "으로" : "로");
        }

        private static bool HasBatchim(string word) => !string.IsNullOrEmpty(word) && Last(word) % 28 > 0;

        /// <summary>마지막 글자의 한글 번호 (한글이 아니면 0 = 받침 없음).</summary>
        private static int Last(string word)
        {
            char c = word[word.Length - 1];
            return c >= 0xAC00 && c <= 0xD7A3 ? c - 0xAC00 : 0;
        }
    }
}
