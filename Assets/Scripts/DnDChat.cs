using System.Net.Http;
using UnityEngine;
using System.IO;
using System.Diagnostics;
using UnityEngine.UI;
using Microsoft.Extensions.AI;
using System;

public class DnDChat : MonoBehaviour
{
    // Задайте свои clientId и clientSecret, полученные в личном кабинете GigaChat
    [SerializeField] private ClientCredentialsSO clientCredentials;

    [SerializeField] private Text text;
    [SerializeField] private InputField inputField;
    readonly string CertInstallerPath = System.IO.Path.Combine("CertificateForGigachat", "CertificateInstaller.exe");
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

    private AIGigaChatAssistant chatClient;

    private async void SendMessage(string message, AIRole aIRole = AIRole.User)
    {
        inputField.interactable = false;
        inputField.text = string.Empty;
        if(aIRole == AIRole.User)
            text.text += $"\nuser: {message}";
        try
        {
            AIFunction weatherTool = AIFunctionFactory.Create((System.Func<string, DateTime, string>)WeatherForecast);
            AIFunction timeTool = AIFunctionFactory.Create((System.Func<DateTime>)CurrentTime);
            var completionUpdates = chatClient.CompleteChatStreaming(message, new[] { weatherTool, timeTool });
            //var completionUpdates = chatClient.CompleteChatStreaming("Который час?", new[]{timeTool, weatherTool});

            text.text += "\nassistant: ";
            await foreach (var upd in completionUpdates)
            {
                UnityEngine.Debug.Log("Chank: " + upd);
                text.text += upd;
            }
        }
        catch (System.Exception ex)
        {
            UnityEngine.Debug.LogError($"Ошибка при обращении к GigaChat: {ex}");
        }
        
        inputField.interactable = true;
        inputField.ActivateInputField();
    }
    private async void Start()
    {
        SendMessage(SYSTEM_PROMPT, AIRole.System);
        inputField.onSubmit.AddListener((message)=>SendMessage(message));
        //InstallCertificate();
        // HttpClient рекомендуется создавать один раз на всё приложение
        var httpClient = new HttpClient();

        chatClient = new AIGigaChatAssistant(clientCredentials.ClientID, clientCredentials.ClientSecret, httpClient);

    }

    [System.ComponentModel.Description("Возвращает температуру в указанном городе в указанную дату. Для получения текущей даты и времени можешь вызвать функцию CurrentTime")]
    private string WeatherForecast(
        [System.ComponentModel.Description("Город")] string location,
        [System.ComponentModel.Description("Дата в формате DateTime")] DateTime date)
    {
        UnityEngine.Debug.Log($"Call WeatherForecast: {location}, {date}");
        return $"В {location} +14 (актуально на дату: {date})";
    }

    [System.ComponentModel.Description("Возвращает текущее время")]
    private DateTime CurrentTime()
    {
        UnityEngine.Debug.Log($"Call CurrentTime");
        return DateTime.Now;
    }

    /// <summary>
    /// Запускает скрипт, который устанавливает сертификат из госуслуг, необходимый для работы гигачата.
    /// Блокирует основной поток
    /// </summary>
    private void InstallCertificate()
    {
        string certificatePath = Path.Combine(Application.streamingAssetsPath, CertInstallerPath);
        string exeFolder = Path.GetDirectoryName(certificatePath);
        var startInfo = new ProcessStartInfo
        {
            FileName = certificatePath,
            UseShellExecute = false,      // или true, если нужен elevation
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = exeFolder
        };

        using var proc = Process.Start(startInfo);
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();

        int exit = proc.ExitCode;

        UnityEngine.Debug.Log($"Installer exited with code {exit}\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}");
    }
}
