using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

namespace UI.Chat
{
    public class ChatViewController
    {
        private VisualElement _root;
        private ScrollView _scrollView;
        // private VisualElement _messagesContainer;
        private List<VisualElement> _messagePanels = new List<VisualElement>();
        private TextField _inputField;
        private ProgressBar _healthBar;
        private Label _healthBarLabel;
        private VisualElement _healthNotificationContainer;
        private Button _exitButton;
        private bool _inputLocked = false;
        private bool _pendingScrollToBottom = false;
        private int _pendingScrollTries = 0;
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
            // _messagesContainer = _root.Q<VisualElement>("MessagesContainer");
            _inputField = _root.Q<TextField>("MessageInput");
            _healthBar = _root.Q<ProgressBar>("HealthBar");
            _healthBarLabel = _root.Q<Label>("HealthBarLabel");
            _healthNotificationContainer = _root.Q<VisualElement>("HealthNotificationContainer");
            _exitButton = _root.Q<Button>("ExitButton");
            if (_exitButton != null)
            {
#if UNITY_EDITOR
                _exitButton.clicked += () => UnityEditor.EditorApplication.isPlaying = false;
#else
                _exitButton.clicked += () => Application.Quit();
#endif
            }
            // Явно задать flexGrow для корня и ScrollView
            _root.style.flexGrow = 1;
            _scrollView.style.flexGrow = 1;
            // Кастомная обработка колесика мыши для ускорения прокрутки
            _scrollView.RegisterCallback<WheelEvent>(OnScrollWheel, TrickleDown.TrickleDown);
            if (_inputField != null)
            {
                _inputField.RegisterCallback<KeyDownEvent>(OnInputKeyDown);
            }
            // (GeometryChangedEvent больше не используется)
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
            // bool wasAtBottom = IsScrolledToBottom();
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

            _scrollView.contentContainer.Add(panel);
            _messagePanels.Add(panel);

            // Тест: добавить panel напрямую в contentContainer для проверки ScrollTo
            // _scrollView.contentContainer.Add(panel);

            // Debug: логируем состояние после добавления
            Debug.Log($"[ChatViewController] panel.visible={panel.visible}, scrollView.visible={_scrollView.visible}, contentContainer.childCount={_scrollView.contentContainer.childCount}");

            // Принудительно обновить layout перед ScrollTo
            _scrollView.MarkDirtyRepaint();
            _scrollView.contentContainer.MarkDirtyRepaint();

            // При добавлении нового сообщения всегда скроллим вниз
            // Всегда скроллим вниз
            if (_scrollView != null)
            {
                _scrollView.schedule.Execute(() => _scrollView.ScrollTo(panel)).ExecuteLater(1);
            }
            return panel;
        }

        /// <summary>
        /// Добавить текст к последнему сообщению ассистента (чанками).
        /// Если нет сообщений ассистента — создаёт новое.
        /// </summary>
        public void AppendToLastAssistantMessage(string chunk)
        {
            // bool wasAtBottom = IsScrolledToBottom();
            for (int i = _messagePanels.Count - 1; i >= 0; i--)
            {
                if (_messagePanels[i].ClassListContains("assistant-message"))
                {
                    var label = _messagePanels[i].ElementAt(0) as Label;
                    if (label != null)
                    {
                        label.text += chunk;
                        // Всегда скроллим вниз
                        if (_scrollView != null)
                        {
                            _scrollView.schedule.Execute(() => _scrollView.ScrollTo(_messagePanels[i])).ExecuteLater(1);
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

        // ScrollToBottom и связанные методы больше не нужны

        /// <summary>
        /// Очистить все сообщения.
        /// </summary>
        public void Clear()
        {
            _scrollView.contentContainer.Clear();
            _messagePanels.Clear();
        }

        /// <summary>
        /// Заблокировать/разблокировать input field.
        /// </summary>
        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (_inputField != null)
            {
                _inputField.SetEnabled(!locked);
                if (!locked)
                    _inputField.Focus();
            }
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
        /// Полностью отключить и скрыть input field (невозможно сфокусировать до явного включения)
        /// </summary>
        public void DisableInputField()
        {
            if (_inputField != null)
            {
                _inputField.SetEnabled(false);
                _inputField.style.display = DisplayStyle.None;
            }
        }

        /// <summary>
        /// Включить и показать input field (разблокировать для ввода)
        /// </summary>
        public void EnableInputField()
        {
            if (_inputField != null)
            {
                _inputField.style.display = DisplayStyle.Flex;
                _inputField.SetEnabled(true);
            }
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
            // bool wasAtBottom = IsScrolledToBottom();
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

            _scrollView.contentContainer.Add(panel);
            _messagePanels.Add(panel);

            // Всегда скроллим вниз
            if (_scrollView != null)
            {
                _scrollView.schedule.Execute(() => _scrollView.ScrollTo(panel)).ExecuteLater(1);
            }
        }

        /// <summary>
        /// Установить текущее и максимальное здоровье на полосе здоровья.
        /// </summary>
        public void SetHealth(int current, int max)
        {
            if (_healthBar != null)
            {
                _healthBar.lowValue = 0;
                _healthBar.highValue = max;
                _healthBar.value = Mathf.Clamp(current, 0, max);
            }
            if (_healthBarLabel != null)
            {
                _healthBarLabel.text = $"Здоровье: {current} / {max}";
            }
        }

        /// <summary>
        /// Показать всплывающее уведомление о здоровье (toast).
        /// </summary>
        /// <param name="text">Текст уведомления</param>
        /// <param name="delta">Изменение здоровья (для цвета)</param>
        public void ShowHealthNotification(string text, int delta)
        {
            if (_healthNotificationContainer == null || string.IsNullOrWhiteSpace(text))
                return;

            // Формируем текст: +5, -3, 0
            string prefix = delta > 0 ? $"+{delta}" : delta.ToString();
            string fullText = $"{prefix}: {text}";

            var notification = new Label(fullText);
            notification.AddToClassList("health-notification");
            if (delta > 0)
                notification.AddToClassList("health-notification-positive");
            else if (delta < 0)
                notification.AddToClassList("health-notification-negative");
            else
                notification.AddToClassList("health-notification-neutral");

            // Уведомление должно быть overlay — добавляем только в _healthNotificationContainer
            if (_healthNotificationContainer.style.position != Position.Absolute)
            {
                _healthNotificationContainer.style.position = Position.Absolute;
                _healthNotificationContainer.style.left = 0;
                _healthNotificationContainer.style.right = 0;
                _healthNotificationContainer.style.top = 60;
                _healthNotificationContainer.style.alignItems = Align.Center;
                // pointerEvents и zIndex не поддерживаются напрямую в C# API Unity UI Toolkit
            }
            _healthNotificationContainer.Add(notification);

            // Ограничиваем ширину и переносим длинный текст
            notification.style.maxWidth = 400;
            notification.style.whiteSpace = WhiteSpace.Normal;
            notification.style.unityTextAlign = TextAnchor.MiddleCenter;

            // Анимация исчезновения и удаление через UniTask
            FadeAndRemoveNotificationUniTask(notification, 10f, 2.0f).Forget();
        }

        private async Cysharp.Threading.Tasks.UniTaskVoid FadeAndRemoveNotificationUniTask(Label notification, float showSeconds, float fadeSeconds)
        {
            await Cysharp.Threading.Tasks.UniTask.Delay(System.TimeSpan.FromSeconds(showSeconds));
            notification.style.opacity = 0;
            await Cysharp.Threading.Tasks.UniTask.Delay(System.TimeSpan.FromSeconds(fadeSeconds));
            if (_healthNotificationContainer != null && notification.hierarchy.parent == _healthNotificationContainer)
                _healthNotificationContainer.Remove(notification);
        }
    }
}
