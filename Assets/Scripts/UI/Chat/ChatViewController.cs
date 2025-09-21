using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

namespace UI.Chat
{
    public class ChatViewController
    {
        private VisualElement _root;
        private ScrollView _scrollView;
        private VisualElement _messagesContainer;
        private List<VisualElement> _messagePanels = new List<VisualElement>();
        private TextField _inputField;
        private bool _inputLocked = false;
        public System.Action<string> OnUserMessageSend;

        public enum MessageType
        {
            User,
            Assistant
        }

        public ChatViewController(VisualElement root)
        {
            _root = root;
            _scrollView = _root.Q<ScrollView>("MessagesScroll");
            _messagesContainer = _root.Q<VisualElement>("MessagesContainer");
            _inputField = _root.Q<TextField>("MessageInput");
            // Явно задать flexGrow для корня и ScrollView
            _root.style.flexGrow = 1;
            _scrollView.style.flexGrow = 1;
            if (_inputField != null)
            {
                _inputField.RegisterCallback<KeyDownEvent>(OnInputKeyDown);
            }
        }

        /// <summary>
        /// Добавить новое сообщение (или начать новое чанковое).
        /// </summary>
        public VisualElement AddMessage(string text, MessageType type)
        {
            var panel = new VisualElement();
            panel.AddToClassList("message-panel");
            panel.AddToClassList(type == MessageType.User ? "user-message" : "assistant-message");

            var label = new Label(text);
            label.AddToClassList("chat-message-label");
            label.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(label);

            _messagesContainer.Add(panel);
            _messagePanels.Add(panel);

            ScrollToBottom();
            return panel;
        }

        /// <summary>
        /// Добавить текст к последнему сообщению ассистента (чанками).
        /// Если нет сообщений ассистента — создаёт новое.
        /// </summary>
        public void AppendToLastAssistantMessage(string chunk)
        {
            for (int i = _messagePanels.Count - 1; i >= 0; i--)
            {
                if (_messagePanels[i].ClassListContains("assistant-message"))
                {
                    var label = _messagePanels[i].ElementAt(0) as Label;
                    if (label != null)
                    {
                        label.text += chunk;
                        ScrollToBottom();
                        return;
                    }
                }
            }
            // Если не найдено — создать новое
            AddMessage(chunk, MessageType.Assistant);
        }

        /// <summary>
        /// Прокрутить вниз.
        /// </summary>
        private void ScrollToBottom()
        {
            _scrollView?.ScrollTo(_messagesContainer);
        }

        /// <summary>
        /// Очистить все сообщения.
        /// </summary>
        public void Clear()
        {
            _messagesContainer.Clear();
            _messagePanels.Clear();
        }

        /// <summary>
        /// Заблокировать/разблокировать input field.
        /// </summary>
        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (_inputField != null)
                _inputField.SetEnabled(!locked);
        }

        /// <summary>
        /// Очистить input field.
        /// </summary>
        public void ClearInput()
        {
            if (_inputField != null)
                _inputField.value = "";
        }

        /// <summary>
        /// Внутренняя обработка Enter.
        /// </summary>
        private void OnInputKeyDown(KeyDownEvent evt)
        {
            if (_inputLocked || _inputField == null)
                return;
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                string text = _inputField.value;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    OnUserMessageSend?.Invoke(text);
                    ClearInput();
                    evt.StopPropagation();
                }
            }
        }
    }
}
