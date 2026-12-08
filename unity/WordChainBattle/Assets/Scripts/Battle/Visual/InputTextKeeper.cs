// 회전 때 입력창 글자 지키기(순수 — 기기 점검 D2, EditMode 시험).
//
// 실기기(갤럭시 폴드 바깥 화면): 키보드를 연 채 화면을 돌리면 Android가 화면 키보드를 다시 만들고, TMP_InputField는 그 빈 키보드 글자를
// 입력창에 옮겨 적는다(text = m_SoftKeyboard.text). 그래서 거절 뒤 남아 있던 "사과"가 지워지고 새로 친 글자만 남았다.
// 화면 크기가 바뀐 뒤 잠깐(WindowSeconds) 동안 들어온 글자 변경이 "이어 쓴 것"이 아니라 "키보드가 비워진 것"으로 보이면
// 돌리기 전 글자(조합 중 글자 포함)를 앞에 되살린다:
//   - 비워짐("")          → 돌리기 전 글자
//   - 관계없는 새 글자("ㄱ") → 돌리기 전 글자 + 새 글자
//   - 앞부분이 같다(이어 쓰기·지우기) → 그대로
// 판정이 아니다(글자를 고치거나 거르지 않는다) — 키보드가 잃어버린 글자를 되돌릴 뿐이다.
namespace WordChainBattle.Visual
{
    /// <summary>회전 직후 입력창 글자가 비워지는 것을 되돌린다.</summary>
    public sealed class InputTextKeeper
    {
        /// <summary>화면 크기가 바뀐 뒤 글자를 지키는 시간(키보드 되살리기 시간 + 여유).</summary>
        public const float WindowSeconds = KeyboardHeightFilter.SettleSeconds + 1f;

        private string _stable = string.Empty;
        private string _saved;
        private float _windowLeft;
        private int _width = -1;
        private int _height = -1;

        /// <summary>지금 지키는 중인가.</summary>
        public bool Guarding => _windowLeft > 0f && !string.IsNullOrEmpty(_saved);

        /// <summary>매 프레임 끝: 지금 입력창 글자와 화면 크기(픽셀)를 알린다.</summary>
        public void OnFrame(string text, int screenWidth, int screenHeight, float deltaSeconds)
        {
            CheckResize(screenWidth, screenHeight);
            if (_windowLeft > 0f)
            {
                _windowLeft -= deltaSeconds < 0f ? 0f : deltaSeconds;
            }

            _stable = text ?? string.Empty;
        }

        /// <summary>
        /// 입력창 글자가 바뀌었다(TMP onValueChanged). 되살려야 하면 고친 글자를, 아니면 받은 글자를 그대로 돌려준다.
        /// 크기가 바뀐 그 프레임(키보드가 먼저 비운 경우)도 여기서 알아챈다.
        /// </summary>
        public string OnEdited(string text, int screenWidth, int screenHeight)
        {
            text = text ?? string.Empty;
            CheckResize(screenWidth, screenHeight);
            if (!Guarding)
            {
                _stable = text;
                return text;
            }

            string result;
            if (text.Length == 0)
            {
                result = _saved;
            }
            else if (text.StartsWith(_saved, System.StringComparison.Ordinal) || _saved.StartsWith(text, System.StringComparison.Ordinal))
            {
                result = text; // 이어 쓰기 또는 지우기
            }
            else
            {
                result = _saved + text; // 비워진 키보드에 새로 친 글자
            }

            _saved = result;
            _stable = result;
            return result;
        }

        /// <summary>세션이 일부러 입력창을 비웠다(낸 뒤, 금지 사유) — 되살리지 않는다.</summary>
        public void Forget(string text)
        {
            _saved = null;
            _windowLeft = 0f;
            _stable = text ?? string.Empty;
        }

        private void CheckResize(int width, int height)
        {
            if (_width < 0)
            {
                _width = width;
                _height = height;
                return;
            }

            if (width == _width && height == _height)
            {
                return;
            }

            _width = width;
            _height = height;
            _saved = _stable;
            _windowLeft = WindowSeconds;
        }
    }
}
