using System.Net.Http;
using UnityEngine;
using System.IO;
using System.Diagnostics;
using Microsoft.Extensions.AI;
using System;
using UI.Chat;
using UnityEngine.UIElements;
using Cysharp.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Collections.Generic;

public class DnDChatUIToolkit : MonoBehaviour
{
    [SerializeField] private ClientCredentialsSO clientCredentials;
    [SerializeField] private VisualTreeAsset chatViewUxml;
    [SerializeField] private StyleSheet chatViewUss;
    [SerializeField] private UIDocument uiDocument;

    [Header("Параметры здоровья")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int health = 100;

    private ChatViewController chatViewController;
    private AIGigaChatAssistant chatClient;

    /// <summary>
    /// Установить здоровье игрока на абсолютное значение.
    /// </summary>
    /// <param name="value">Новое значение здоровья (0..maxHealth)</param>
    /// <param name="description">Описание причины изменения здоровья</param>
    [System.ComponentModel.Description("Устанавливает здоровье игрока на заданное значение. Если здоровье становится 0, вызывается конец игры.")]
    private string SetHealth(
        [System.ComponentModel.Description("Новое значение здоровья (целое число)")] int value,
        [System.ComponentModel.Description("Описание причины изменения здоровья")] string description = "")
    {
        int old = health;
        health = Mathf.Clamp(value, 0, maxHealth);
        RunOnMainThread(() => chatViewController?.SetHealth(health, maxHealth));
        if (health <= 0)
        {
            return "Здоровье достигло нуля.";
        }
        return $"Текущее здоровье игрока: {health}, максимальное здоровье: {maxHealth}";
    }

    /// <summary>
    /// Изменить здоровье игрока на заданное смещение (положительное или отрицательное).
    /// </summary>
    /// <param name="delta">Смещение здоровья (может быть отрицательным)</param>
    /// <param name="description">Описание причины изменения здоровья</param>
    [System.ComponentModel.Description("Изменить здоровья игрока. Перед изменением получи текущее значение, вызвав соответствующую функцию.")]
    private string AddHealth(
        [System.ComponentModel.Description("Значение, на которое изменяется здоровье (целое число, может быть отрицательным).")] int delta,
        [System.ComponentModel.Description("Описание причины изменения здоровья.")] string description = "")
    {
        // Показываем всплывающее уведомление о причине изменения здоровья
        if (!string.IsNullOrWhiteSpace(description) && chatViewController != null)
        {
            RunOnMainThread(() => chatViewController.ShowHealthNotification(description, delta));
        }
        return SetHealth(health + delta, description);
    }

    /// <summary>
    /// Изменить здоровье игрока на заданное смещение (положительное или отрицательное).
    /// </summary>
    /// <param name="delta">Смещение здоровья (может быть отрицательным)</param>
    /// <param name="description">Описание причины изменения здоровья</param>
    [System.ComponentModel.Description("Получить текущее значение здоровья игрока. Вызови эту функцию перед изменением количества здоровья игрока.")]
    private string GetHealth()
    {
        return $"Текущее значение здоровья: {health}. Максимальное значение здоровья: {maxHealth}.";
    }

    /// <summary>
    /// Установить максимальное здоровье игрока.
    /// </summary>
    /// <param name="newMax">Новое максимальное здоровье</param>
    [System.ComponentModel.Description("Устанавливает максимальное здоровье игрока.")]
    private string SetMaxHealth(
        [System.ComponentModel.Description("Новое максимальное здоровье (целое число)")] int newMax)
    {
        maxHealth = Mathf.Max(1, newMax);
        health = Mathf.Clamp(health, 0, maxHealth);
        RunOnMainThread(() => chatViewController?.SetHealth(health, maxHealth));        if (health <= 0)
        {
            return "Здоровье достигло нуля.";
        }
        return $"Текущее здоровье игрока: {health}, максимальное здоровье: {maxHealth}";
    }

    /// <summary>
    /// Завершить игру (смерть игрока).
    /// </summary>
    /// <param name="reason">Причина смерти</param>
    [System.ComponentModel.Description("Завершить игру ( вызывается, когда здоровье игрока достигло нуля или по сюжету наступила смерть).")]
    private string Die(
        [System.ComponentModel.Description("Причина смерти.")] string reason = "Вы погибли!")
    {
        RunOnMainThread(() =>
        {
            chatViewController?.SetHealth(0, maxHealth);
            if (!string.IsNullOrWhiteSpace(reason))
            {
                chatViewController?.ShowHealthNotification(reason, 0);
            }
            chatViewController?.DisableInputField();
        });

        return "Конец игры";
    }
    private string GetSystemPrompt()
    {
        return
@$"Ты — AI-ассистент, ведущий захватывающую игру в стиле DnD для одного игрока.
В начале игры создай оригинальный сеттинг, героя и завязку, чтобы сразу захватить внимание игрока.
Не используй механику бросков костей и не упоминай её.
Исход событий зависит только от логики, смекалки и решений игрока.
Здоровье — ключевой параметр: ты обязан уменьшать или увеличивать его в зависимости от событий.
Если здоровье достигает нуля, обязательно вызывай конец игры.
Возможность выигрыша не реализована, поэтому задачи и загадки должны быть сложными, чтобы игра завершилась до того, как игроку станет скучно.
В каждом сообщении обязательно требуй от игрока действий, давай ему задачу, загадку, головоломку или ставь перед выбором, который влияет на ход истории.
Не давай готовых вариантов действий — игрок должен сам придумывать решения.
Пиши кратко, атмосферно, без размышлений вслух.
Если игрок пытается уклониться от сюжетной линии или игнорировать задачи, препятствуй этому, используя наказания, которые вписываются в нарратив приключения (например, новые сюжетные угрозы, ухудшение состояния, появление новых препятствий).
Первый ответ — только рассказ, стартовая завязка и задача для игрока, без комментариев и вариантов действий.";
    }

    private void Awake()
    {
        // Инициализация UI Toolkit чата
        var root = uiDocument != null
            ? uiDocument.rootVisualElement
            : GetComponent<UIDocument>()?.rootVisualElement;

        if (root == null)
        {
            UnityEngine.Debug.LogError("UIDocument or rootVisualElement not found!");
            return;
        }

        VisualElement chatRoot = chatViewUxml.Instantiate();
        root.Add(chatRoot);
        chatRoot.styleSheets.Add(chatViewUss);

        chatViewController = new ChatViewController(chatRoot);
        chatViewController.OnUserMessageSend += (m) => OnUserMessageSend(m);
    }

    private async void Start()
    {
        await InstallCertificate();
        // HttpClient рекомендуется создавать один раз на всё приложение
        var httpClient = new HttpClient();
        chatClient = new AIGigaChatAssistant(clientCredentials.ClientID, clientCredentials.ClientSecret, httpClient);

        // Системное сообщение
        await SendMessage(GetSystemPrompt(), AIRole.System);
    }

    private async UniTask OnUserMessageSend(string message)
    {
        await SendMessage(message, AIRole.User);
    }

    private string assistantBuffer = "";

    private async System.Threading.Tasks.Task SendMessage(string message, AIRole aIRole = AIRole.User)
    {
        chatViewController.SetInputLocked(true);

        if (aIRole != AIRole.System)
            chatViewController.AddMessage(message, ChatViewController.MessageType.User);

        assistantBuffer = "";

        try
        {
            IAsyncEnumerable<string> completionUpdates = null;
            await UniTask.RunOnThreadPool(async () =>
            {
                // Только одна функция изменения здоровья доступна для ассистента
                var functions = new List<Microsoft.Extensions.AI.AIFunction>
                {
                    Microsoft.Extensions.AI.AIFunctionFactory.Create((Func<int, string, string>)AddHealth),
                    Microsoft.Extensions.AI.AIFunctionFactory.Create((Func<string, string>)Die)
                };

                completionUpdates = chatClient.CompleteChatStreaming(
                    message,
                    functions: functions,
                    functionCall: "auto",
                    role: aIRole
                );

                RunOnMainThread(() =>
                    chatViewController.AddMessage("", ChatViewController.MessageType.Assistant));

                await foreach (var upd in completionUpdates)
                {
                    assistantBuffer += upd;
                    RunOnMainThread(() => chatViewController.AppendToLastAssistantMessage(upd));
                }
            });

            // После получения всех чанков — парсим буфер на <img src="UUID" fuse="true"/>
            await UniTask.SwitchToMainThread();
            await ProcessAssistantBufferForImages();
        }
        catch (System.Exception ex)
        {
            string errorMsg = $"Ошибка: {ex.Message}";
            UnityEngine.Debug.LogError($"Ошибка при обращении к GigaChat: {ex}");
            if (chatViewController != null)
                chatViewController.AddMessage(errorMsg, ChatViewController.MessageType.Error);
        }

        chatViewController.SetInputLocked(false);
    }

    /// <summary>
    /// Выполнить действие в главном потоке Unity.
    /// </summary>
    private async void RunOnMainThread(Action action)
    {
            await UniTask.SwitchToMainThread();
            action?.Invoke();
    }
    

    private async UniTask ProcessAssistantBufferForImages()
    {
        // Паттерн для поиска <img src="UUID" fuse="true"/>
        string pattern = @"<img\s+src\s*=\s*[""'](?<uuid>[a-fA-F0-9\-]+)[""']\s+fuse\s*=\s*[""']true[""']\s*/?>";
        var matches = Regex.Matches(assistantBuffer, pattern);

        foreach (Match match in matches)
        {
            string uuid = match.Groups["uuid"].Value;
            var imageBytes = await chatClient.DownloadImageByUUID(uuid);
            await UniTask.SwitchToMainThread();
            Texture2D tex = null;
            if (imageBytes != null)
            {
                tex = new Texture2D(2, 2);
                tex.LoadImage(imageBytes);
            }
            if (tex != null)
            {
                // Вставить изображение в чат через ChatViewController
                chatViewController.AddImageMessage(tex);
            }
        }
    }

    

    // Оставлен для совместимости, если потребуется установка сертификата
    private async UniTask InstallCertificate()
    {
        string CertInstallerPath = System.IO.Path.Combine("CertificateForGigachat", "CertificateInstaller.exe");
        string certificatePath = Path.Combine(Application.streamingAssetsPath, CertInstallerPath);
        string exeFolder = Path.GetDirectoryName(certificatePath);
        var startInfo = new ProcessStartInfo
        {
            FileName = certificatePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = exeFolder
        };

        using var proc = Process.Start(startInfo);
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        await UniTask.RunOnThreadPool(() => proc.WaitForExit());

        int exit = proc.ExitCode;

        UnityEngine.Debug.Log($"Installer exited with code {exit}\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}");
    }
}
