// 무대 위 "이번 판 단어" 한 줄: "2번째 판   … → 기차 → 차표". 넘치면 **오래된 쪽**을 잘라 가장 최근 단어가 늘 보이게 한다
// (kid-safety 2026-12-04 #10 — 끝을 "…"로 자르면 방금 나온 단어가 사라졌다). 단어는 엔진이 받아 준 그대로(거절된 단어는 없다).
using System;
using System.Collections.Generic;

namespace WordChainBattle.Game
{
    /// <summary>최근 단어 줄 만들기(순수 — 폭은 화면이 재는 함수로 받는다).</summary>
    public static class RecentWordsTrail
    {
        public const string Arrow = " → ";
        public const string Ellipsis = "…";

        /// <summary>앞에 붙이는 판 표시와 단어 사이.</summary>
        public const string PrefixGap = "   ";

        /// <param name="prefix">앞에 붙일 글(예: "2번째 판"). 없으면 null/빈 문자열.</param>
        /// <param name="words">이번 판 단어(오래된 것부터).</param>
        /// <param name="maxWidth">줄 폭(dp).</param>
        /// <param name="measure">글 → 한 줄 폭(dp).</param>
        /// <param name="maxWords">많아도 이만큼만(최근 것부터).</param>
        public static string Build(string prefix, IReadOnlyList<string> words, float maxWidth, Func<string, float> measure, int maxWords = 6)
        {
            var head = string.IsNullOrEmpty(prefix) ? string.Empty : prefix + PrefixGap;
            if (words == null || words.Count == 0)
            {
                return head.TrimEnd();
            }

            // 최근 단어부터 하나씩 앞에 붙여 보고, 넘치기 직전까지 쓴다. 가장 최근 단어 하나는 넘쳐도 남긴다.
            var count = 1;
            var best = Compose(head, words, 1);
            for (var n = 2; n <= Math.Min(words.Count, Math.Max(1, maxWords)); n++)
            {
                var candidate = Compose(head, words, n);
                if (measure(candidate) > maxWidth)
                {
                    break;
                }

                best = candidate;
                count = n;
            }

            if (count == 1 && measure(best) > maxWidth && head.Length > 0)
            {
                // 판 표시까지 넣으면 넘친다 → 판 표시를 빼고 최근 단어만.
                best = Compose(string.Empty, words, 1);
            }

            return best;
        }

        private static string Compose(string head, IReadOnlyList<string> words, int recent)
        {
            var start = words.Count - recent;
            var parts = new List<string>();
            if (start > 0)
            {
                parts.Add(Ellipsis);
            }

            for (var i = start; i < words.Count; i++)
            {
                parts.Add(words[i]);
            }

            return head + string.Join(Arrow, parts);
        }
    }
}
