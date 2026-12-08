// 한글 단어 입력창 (TMP_InputField — 한글 IME 조합 중인 글자도 보인다. Android는 화면 키보드).
//
// - 판정하지 않는다: 글자를 거르거나 고치지 않고 그대로 넘긴다(정규화·판정은 엔진).
// - 세션이 입력창을 비울 때는 알림 없이 바꾼다(SetTextSilently) — "다음 입력을 시작함"으로 오해하지 않게.
// - 입력창이 좁을 때(세로 360dp에서 '모르겠어요'가 입력 줄에 있으면 88dp — kid-safety 3차 #2) 친 글자가 넘치면 글자의 끝(커서 쪽)을 보인다
//   (오른쪽 맞춤). 아이가 방금 친 글자를 보고 고칠 수 있게. 글자 크기는 줄이지 않는다.
// - 서식 태그는 끈다. 글자 수 상한은 사전의 가장 긴 표제어(22음절, manifest max_syllables)보다 넉넉하게 둔다(ffi-contract §1.5).
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordChainBattle.Visual;

namespace WordChainBattle.Input
{
    /// <summary>단어 입력창.</summary>
    public sealed class WordInputBox : MonoBehaviour
    {
        /// <summary>입력창 글자 수 상한(사전 최장 22음절 + 띄어 쓴 공백 여유).</summary>
        public const int MaxCharacters = 40;

        /// <summary>보통 입력창 글자 칸의 좌우 안쪽 여백.</summary>
        public const float ViewportInset = 20f;

        /// <summary>좁은 입력창(<see cref="KeepEndVisible"/>)의 좌우 안쪽 여백 — 글자 칸을 조금이라도 넓힌다.</summary>
        public const float NarrowViewportInset = 10f;

        private TMP_InputField _field;
        private bool _keepEndVisible;

        /// <summary>아이가 글자를 고쳤다(알림 없이 바꾼 것은 오지 않는다).</summary>
        public event Action<string> Edited;

        /// <summary>엔터·완료를 눌렀다.</summary>
        public event Action<string> Submitted;

        public string Text => _field.text;

        /// <summary>입력창을 만든다. 크기와 자리는 호출자가 정한다.</summary>
        public static WordInputBox Create(Transform parent, string placeholder, float fontSize, int characterLimit = MaxCharacters)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            go.name = "WordInput";
            go.transform.SetParent(parent, false);

            var background = go.GetComponent<Image>();
            background.sprite = ProceduralSprites.Rounded;
            background.type = Image.Type.Sliced;
            background.color = Color.white;

            var field = go.GetComponent<TMP_InputField>();
            field.fontAsset = KoreanFont.Get();
            field.pointSize = Mathf.Max(fontSize, UiSizes.MinInputText);
            field.richText = false;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = characterLimit;
            // 자동 고침(autocorrection)은 끈다: ContentType.Standard → InputType.Standard이면 TMP가
            // TouchScreenKeyboard.Open(..., autocorrection: false, ...)로 연다(Unity 6000.6 TMP_InputField 확인).
            // 키보드의 단어 학습(개인화 학습 끄기·incognito)을 끄는 옵션은 TMP_InputField·TouchScreenKeyboard에 없다.
            // 금지어 입력을 키보드가 배우는지는 실기기에서 확인한다(README §7). 비밀번호 입력(secure)은 글자를 가려서 쓰지 않는다.
            field.contentType = TMP_InputField.ContentType.Standard;
            field.keyboardType = TouchScreenKeyboardType.Default;
            field.restoreOriginalTextOnEscape = false;

            if (field.textComponent != null)
            {
                field.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
                field.textComponent.color = UiColors.Text;
                field.textComponent.richText = false;
            }

            if (field.placeholder is TMP_Text hint)
            {
                hint.text = placeholder ?? string.Empty;
                hint.alignment = TextAlignmentOptions.MidlineLeft;
                hint.fontStyle = FontStyles.Normal;
                hint.color = new Color(0.45f, 0.45f, 0.5f);

                // 안내 글이 입력창 폭을 넘으면 본문 최소(20dp)까지 줄인다(잘려 "써."에서 끊기던 문제 — 기기 점검 F).
                hint.textWrappingMode = TextWrappingModes.NoWrap;
                hint.enableAutoSizing = true;
                hint.fontSizeMin = UiSizes.MinBody;
                hint.fontSizeMax = field.pointSize;
            }

            if (field.textViewport != null)
            {
                Ui.Stretch(field.textViewport, ViewportInset, 6, ViewportInset, 6);
            }

            var box = go.AddComponent<WordInputBox>();
            box._field = field;
            field.onValueChanged.AddListener(box.OnValueChanged);
            field.onSubmit.AddListener(box.OnSubmit);
            return box;
        }

        public RectTransform RectTransform => (RectTransform)transform;

        /// <summary>알림 없이 글자를 바꾼다(세션이 입력창을 비울 때).</summary>
        public void SetTextSilently(string text)
        {
            _field.SetTextWithoutNotify(text ?? string.Empty);
            RefreshTextEnd();
        }

        /// <summary>
        /// 좁은 입력창: 친 글자가 글자 칸보다 길면 끝(커서 쪽)을 보인다(오른쪽 맞춤). 거짓이면 늘 왼쪽 맞춤.
        /// 배치가 정한다(입력창 폭이 글자 4자 칸보다 좁을 때 — BattleScreen).
        /// </summary>
        public bool KeepEndVisible
        {
            get => _keepEndVisible;
            set
            {
                if (_keepEndVisible != value && _field.textViewport != null)
                {
                    var inset = value ? NarrowViewportInset : ViewportInset;
                    Ui.Stretch(_field.textViewport, inset, 6, inset, 6);
                }

                _keepEndVisible = value;
                RefreshTextEnd();
            }
        }

        /// <summary>지금 글자의 끝(커서 쪽)을 보이게 오른쪽으로 맞췄는가.</summary>
        public bool ShowingTextEnd => _field.textComponent != null && _field.textComponent.alignment == TextAlignmentOptions.MidlineRight;

        /// <summary>글자·폭이 바뀐 뒤 맞춤을 다시 정한다(자리를 옮긴 뒤 부른다).</summary>
        public void RefreshTextEnd()
        {
            var text = _field.textComponent;
            if (text == null)
            {
                return;
            }

            var end = _keepEndVisible && Overflows(_field.text);
            var alignment = end ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            if (text.alignment != alignment)
            {
                text.alignment = alignment;
            }
        }

        private bool Overflows(string value)
        {
            if (string.IsNullOrEmpty(value) || _field.textViewport == null)
            {
                return false;
            }

            var room = _field.textViewport.rect.width;
            var width = _field.textComponent.GetPreferredValues(value, float.PositiveInfinity, float.PositiveInfinity).x;
            return width > room + 0.5f;
        }

        /// <summary>글자 크기(입력 글자 최소 32dp 아래로는 내리지 않는다). 회전 배치에서 바꾼다 — 글자·초점은 그대로.</summary>
        public float FontSize
        {
            get => _field.pointSize;
            set
            {
                var size = Mathf.Max(value, UiSizes.MinInputText);
                if (!Mathf.Approximately(_field.pointSize, size))
                {
                    _field.pointSize = size;
                    RefreshTextEnd();
                    if (_field.placeholder is TMP_Text hint)
                    {
                        hint.enableAutoSizing = true;
                        hint.fontSizeMin = UiSizes.MinBody;
                        hint.fontSizeMax = size;
                    }
                }
            }
        }

        public bool Interactable
        {
            get => _field.interactable;
            set => _field.interactable = value;
        }

        /// <summary>입력창에 포커스(화면 키보드를 띄운다).</summary>
        public void Focus()
        {
            if (_field.interactable)
            {
                _field.ActivateInputField();
            }
        }

        /// <summary>포커스를 놓아 화면 키보드를 내린다(확인 창이 뜰 때). 포커스가 없으면 아무 일도 없다.</summary>
        public void Blur()
        {
            if (_field.isFocused)
            {
                _field.DeactivateInputField();
            }
        }

        private void OnValueChanged(string text)
        {
            RefreshTextEnd();
            Edited?.Invoke(text);
        }

        private void OnSubmit(string text)
        {
            Submitted?.Invoke(text);
        }
    }
}
