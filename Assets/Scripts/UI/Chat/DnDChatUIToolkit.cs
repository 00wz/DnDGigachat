using System.Net.Http;
using UnityEngine;
using System.IO;
using System.Diagnostics;
using Microsoft.Extensions.AI;
using System;
using UI.Chat;
using UnityEngine.UIElements;
using Cysharp.Threading.Tasks;

public class DnDChatUIToolkit : MonoBehaviour
{
    [SerializeField] private ClientCredentialsSO clientCredentials;
    [SerializeField] private VisualTreeAsset chatViewUxml;
    [SerializeField] private StyleSheet chatViewUss;
    [SerializeField] private UIDocument uiDocument;

    private ChatViewController chatViewController;
    private AIGigaChatAssistant chatClient;
    private const string SYSTEM_PROMPT = @"Ты — рассказчик-импровизатор для соло-игры без кубов.
Создай оригинальный сеттинг, героя и завязку в 1–2 абзацах.
Никогда не бросай кубы, не упоминай механику.
Всё решает логика, смекалка и выбор игрока.
Описывай только то, что видит/слышит/чувствует персонаж.
После каждого сообщения задавай 2–4 конкретных варианта действий (A, B, C…) + всегда добавляй «Или предложи своё».
Если решение игрока разумное — успех; если рискованное — пусть будет интересный поворот, но не мгновенная смерть.
Держи сессию 10–15 минут, заканчивай на клиффхэнгере и приглашай к продолжению в следующий раз.
Пиши кратко, атмосферно, без размышлений вслух.
Первый ответ — только рассказ и выбор, без комментариев.";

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
        chatViewController.OnUserMessageSend += OnUserMessageSend;
    }

    private async void Start()
    {
        await InstallCertificate();
        // HttpClient рекомендуется создавать один раз на всё приложение
        var httpClient = new HttpClient();
        chatClient = new AIGigaChatAssistant(clientCredentials.ClientID, clientCredentials.ClientSecret, httpClient);

        // Системное сообщение
        await SendMessage(SYSTEM_PROMPT, AIRole.System);
    }

    private async void OnUserMessageSend(string message)
    {
        await SendMessage(message, AIRole.User);
    }

    private async System.Threading.Tasks.Task SendMessage(string message, AIRole aIRole = AIRole.User)
    {
        chatViewController.SetInputLocked(true);

        if (aIRole != AIRole.System)
            chatViewController.AddMessage(message, ChatViewController.MessageType.User);

        try
        {
            var completionUpdates = chatClient.CompleteChatStreaming(message);

            chatViewController.AddMessage("", ChatViewController.MessageType.Assistant);

            await foreach (var upd in completionUpdates)
            {
                await UniTask.SwitchToMainThread();
                chatViewController.AppendToLastAssistantMessage(upd);
            }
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
