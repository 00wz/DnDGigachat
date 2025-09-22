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
        private bool _pendingScrollToBottom = false;
        public System.Action<string> OnUserMessageSend;

        public enum MessageType
        {
            User,
            Assistant,
            Error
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
            // Кастомная обработка колесика мыши для ускорения прокрутки
            _scrollView.RegisterCallback<WheelEvent>(OnScrollWheel, TrickleDown.TrickleDown);
            if (_inputField != null)
            {
                _inputField.RegisterCallback<KeyDownEvent>(OnInputKeyDown);
            }
            // Подписка на событие изменения геометрии контейнера сообщений
            if (_messagesContainer != null)
            {
                _messagesContainer.RegisterCallback<GeometryChangedEvent>(OnMessagesContainerGeometryChanged);
            }
        }

        /// <summary>
        /// Кастомная обработка колесика мыши для ускорения прокрутки
        /// </summary>
        private void OnScrollWheel(WheelEvent evt)
        {
            if (_scrollView == null || _scrollView.verticalScroller == null) return;
            // evt.delta.y > 0 — вниз, < 0 — вверх
            float step = 800f;
            _scrollView.verticalScroller.value += evt.delta.y * step;
            evt.StopPropagation();
        }

        /// <summary>
        /// Добавить новое сообщение (или начать новое чанковое).
        /// </summary>
        public VisualElement AddMessage(string text, MessageType type)
        {
            bool wasAtBottom = IsScrolledToBottom();
            var panel = new VisualElement();
            panel.AddToClassList("message-panel");
            if (type == MessageType.User)
                panel.AddToClassList("user-message");
            else if (type == MessageType.Assistant)
                panel.AddToClassList("assistant-message");
            else if (type == MessageType.Error)
                panel.AddToClassList("error-message");

            var label = new Label(text);
            label.AddToClassList("chat-message-label");
            label.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(label);

            _messagesContainer.Add(panel);
            _messagePanels.Add(panel);

            // При добавлении нового сообщения всегда скроллим вниз
            if (wasAtBottom)
            {
                ScrollToBottom();
            }
            return panel;
        }

        /// <summary>
        /// Добавить текст к последнему сообщению ассистента (чанками).
        /// Если нет сообщений ассистента — создаёт новое.
        /// </summary>
        public void AppendToLastAssistantMessage(string chunk)
        {
            bool wasAtBottom = IsScrolledToBottom();
            for (int i = _messagePanels.Count - 1; i >= 0; i--)
            {
                if (_messagePanels[i].ClassListContains("assistant-message"))
                {
                    var label = _messagePanels[i].ElementAt(0) as Label;
                    if (label != null)
                    {
                        label.text += chunk;
                        // Скроллим только если пользователь был внизу
                        if (wasAtBottom)
                        {
                            ScrollToBottom();
                        }
                        return;
                    }
                }
            }
            // Если не найдено — создать новое
            AddMessage(chunk, MessageType.Assistant);
        }

        /// <summary>
        /// Проверить, находится ли скроллбар внизу
        /// </summary>
        private bool IsScrolledToBottom()
        {
            if (_scrollView == null || _scrollView.verticalScroller == null)
                return true;
            // Если скроллбар отсутствует или неактивен — считаем, что внизу
            float value = _scrollView.verticalScroller.value;
            float high = _scrollView.verticalScroller.highValue;
            // Epsilon для float сравнения
            return Mathf.Abs(value - high) < 10.0f;
        }

        /// <summary>
        /// Прокрутить вниз (отложенно, через событие GeometryChangedEvent)
        /// </summary>
        private void ScrollToBottom()
        {
            if (_scrollView == null || _scrollView.verticalScroller == null) return;
            _pendingScrollToBottom = true;
        }

        /// <summary>
        /// Обработчик события изменения геометрии контейнера сообщений
        /// </summary>
        private void OnMessagesContainerGeometryChanged(GeometryChangedEvent evt)
        {
            if (_pendingScrollToBottom && _scrollView != null && _scrollView.verticalScroller != null)
            {
                _scrollView.verticalScroller.value = _scrollView.verticalScroller.highValue;
                _pendingScrollToBottom = false;
            }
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

        /// <summary>
        /// Добавить изображение как отдельное сообщение ассистента.
        /// </summary>
        public void AddImageMessage(Texture2D tex)
        {
            bool wasAtBottom = IsScrolledToBottom();
            var panel = new VisualElement();
            panel.AddToClassList("message-panel");
            panel.AddToClassList("assistant-message");

            var image = new UnityEngine.UIElements.Image();
            image.image = tex;
            image.scaleMode = ScaleMode.ScaleToFit;
            image.style.width = new Length(100, LengthUnit.Percent);
            image.style.height = StyleKeyword.Auto;
            image.AddToClassList("chat-image");
            panel.Add(image);

            _messagesContainer.Add(panel);
            _messagePanels.Add(panel);

            if (wasAtBottom)
            {
                ScrollToBottom();
            }
        }
    }
}
