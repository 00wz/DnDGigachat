using System.Net.Http;
using UnityEngine;
using System.IO;
using System.Diagnostics;
using UnityEngine.UI;
using Microsoft.Extensions.AI;
using System;

public class GigaChatExample : MonoBehaviour
{
    // Задайте свои clientId и clientSecret, полученные в личном кабинете GigaChat
    [SerializeField] private ClientCredentialsSO clientCredentials;

    [SerializeField] private Text text;
    readonly string CertInstallerPath = System.IO.Path.Combine("CertificateForGigachat", "CertificateInstaller.exe");

    private AIGigaChatAssistant  chatClient;

    private async void Start()
    {
        //InstallCertificate();
        
        // HttpClient рекомендуется создавать один раз на всё приложение
        var httpClient = new HttpClient();

        chatClient = new AIGigaChatAssistant(clientCredentials.ClientID, clientCredentials.ClientSecret, httpClient);

        try
        {
            AIFunction  weatherTool = AIFunctionFactory.Create((System.Func<string, int, string>)WeatherForecast);
            AIFunction  timeTool = AIFunctionFactory.Create((System.Func<DateTime>)CurrentTime);
            var completionUpdates = chatClient.CompleteChatStreaming("Какая погода будет в следующие 3 дня в москве?", new[]{weatherTool});
            //var completionUpdates = chatClient.CompleteChatStreaming("Который час?", new[]{timeTool});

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
    }

    [System.ComponentModel.Description("Возвращает температуру в городе на заданный период")]
    private string WeatherForecast(
        [System.ComponentModel.Description("Город")] string location,
        [System.ComponentModel.Description("Период (дней)")] int num_days)
    {
        UnityEngine.Debug.Log($"Call WeatherForecast: {location}, {num_days}");
        return $"В {location} +13, +15, +14 (на {num_days} дня)";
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
