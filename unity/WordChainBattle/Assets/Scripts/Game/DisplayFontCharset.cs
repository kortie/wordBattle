// 꾸밈 글꼴(원주체) 정적 에셋에 넣을 글자를 정하는 순수 함수(제안 ADR-0038 §2, architecture.md §9.7 "빈 글리프가 정하는 규칙").
//   넣는 글자 = 꾸밈 문구 목록(GameText.DisplayStrings)의 글자 ∩ 외곽선 있는 글자 목록(wonju-outlined-chars.txt).
// WordChainBatchBuild.Prepare(에셋 만들기)와 EditMode 시험(F1·F2)이 같이 쓴다.
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WordChainBattle.Game
{
    /// <summary>꾸밈 글꼴의 글자 집합.</summary>
    public static class DisplayFontCharset
    {
        /// <summary>외곽선 있는 글자 목록 파일(프로젝트 기준 경로). 글꼴 파일에서 뽑은 것 — 손으로 고치지 않는다.</summary>
        public const string OutlinedListPath = "Assets/Fonts/Wonju/wonju-outlined-chars.txt";

        /// <summary>원주체 원본(프로젝트 기준 경로). 저장소에 넣지 않는다(.gitignore).</summary>
        public const string SourceFontPath = "Assets/Fonts/Wonju/Wonju-Regular.ttf";

        /// <summary>
        /// 목록 파일 내용 → 글자(코드 포인트) 집합. '#'로 시작하는 줄은 머리말, 공백·줄바꿈은 글자가 아니다.
        /// </summary>
        public static HashSet<int> ParseOutlinedList(string fileText)
        {
            var set = new HashSet<int>();
            if (string.IsNullOrEmpty(fileText))
            {
                return set;
            }

            foreach (var rawLine in fileText.Replace("\r", string.Empty).Split('\n'))
            {
                if (rawLine.StartsWith("#"))
                {
                    continue;
                }

                foreach (var cp in CodePoints(rawLine))
                {
                    if (!IsWhiteSpace(cp))
                    {
                        set.Add(cp);
                    }
                }
            }

            return set;
        }

        /// <summary>
        /// 꾸밈 문구가 쓸 수 있는 글자인가: 한글 완성형 음절 또는 인쇄 가능한 ASCII(공백 포함).
        /// 그 밖의 글자(…, ·, –, →, 그림 문자 등)가 든 문구는 통째로 Noto로 둔다(kid-safety 2026-12-07).
        /// </summary>
        public static bool IsAllowedDisplayChar(int cp)
        {
            return (cp >= 0xAC00 && cp <= 0xD7A3) || (cp >= 0x20 && cp <= 0x7E);
        }

        /// <summary>문구들의 글자(공백 제외, 중복 없이 코드 포인트 순).</summary>
        public static int[] RequiredCodePoints(IEnumerable<string> strings)
        {
            var set = new SortedSet<int>();
            foreach (var s in strings)
            {
                foreach (var cp in CodePoints(s))
                {
                    if (!IsWhiteSpace(cp))
                    {
                        set.Add(cp);
                    }
                }
            }

            return set.ToArray();
        }

        /// <summary>정적 에셋에 넣을 글자 = 문구의 글자 ∩ 외곽선 목록.</summary>
        public static string AtlasCharacters(IEnumerable<string> strings, HashSet<int> outlined)
        {
            var sb = new StringBuilder();
            foreach (var cp in RequiredCodePoints(strings))
            {
                if (outlined.Contains(cp))
                {
                    sb.Append(char.ConvertFromUtf32(cp));
                }
            }

            return sb.ToString();
        }

        /// <summary>문자열의 코드 포인트.</summary>
        public static IEnumerable<int> CodePoints(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                yield break;
            }

            for (var i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    yield return char.ConvertToUtf32(s[i], s[i + 1]);
                    i++;
                }
                else
                {
                    yield return s[i];
                }
            }
        }

        private static bool IsWhiteSpace(int cp)
        {
            return cp <= 0xFFFF && char.IsWhiteSpace((char)cp);
        }
    }
}
