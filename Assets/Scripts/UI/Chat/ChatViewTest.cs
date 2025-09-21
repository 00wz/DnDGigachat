using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Chat
{
    public class ChatViewTest : MonoBehaviour
    {
        [SerializeField] private VisualTreeAsset chatViewUxml;
        [SerializeField] private StyleSheet chatViewUss;

        private ChatViewController _controller;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>()?.rootVisualElement;
            if (root == null) return;

            // Загружаем UXML
            VisualElement chatRoot = chatViewUxml.Instantiate();
            root.Add(chatRoot);

            // Применяем USS
            chatRoot.styleSheets.Add(chatViewUss);

            // Создаём контроллер
            _controller = new ChatViewController(chatRoot);

            // Подписка на отправку сообщения пользователем
            _controller.OnUserMessageSend += OnUserMessageSend;
        }

        private async void OnUserMessageSend(string userText)
        {
            // Добавить сообщение пользователя
            _controller.AddMessage(userText, ChatViewController.MessageType.User);

            // Заблокировать input
            _controller.SetInputLocked(true);

            // Имитация "обработки" ассистентом (например, 2 секунды)
            await UniTask.Delay(2000);

            // Добавить ответ ассистента (можно заменить на реальный вызов)
            _controller.AddMessage("Ассистент: " + userText, ChatViewController.MessageType.Assistant);

            // Разблокировать input
            _controller.SetInputLocked(false);
        }
    }
}
