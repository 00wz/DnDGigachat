
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Threading.Tasks;
using System;

public class AIGigaChatAssistant : IAIAssistant
{
    private const string SCOPE = "GIGACHAT_API_PERS";
    private readonly List<Dictionary<string, string>> _history = new();
    private string _sessionId;
    private readonly HttpClient _httpClient;
    static string _accessToken = null;
    static DateTime _tokenExpire = DateTime.MinValue;
    readonly string _clientId;
    readonly string _clientSecret;

    public AIGigaChatAssistant(string ClientId, string ClientSecret, HttpClient httpClient = null)
    {
        _httpClient = httpClient ?? new();
        _clientId = ClientId;
        _clientSecret = ClientSecret;
        _sessionId = Guid.NewGuid().ToString();
    }



    /// <summary>
    /// ��������� ���������� ������ � ��� ������������� ���������
    /// </summary>
    /// <param name="client"></param>
    /// <returns></returns>
    async Task EnsureToken()
    {
        if (_accessToken != null && DateTime.UtcNow < _tokenExpire) return;

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_clientId}:{_clientSecret}"));
        var req = new HttpRequestMessage(HttpMethod.Post,
            "https://ngw.devices.sberbank.ru:9443/api/v2/oauth")
        {
            Content = new StringContent($"grant_type=client_credentials&scope={SCOPE}",
                Encoding.UTF8, "application/x-www-form-urlencoded")
        };
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", basic);
        req.Headers.Add("RqUID", Guid.NewGuid().ToString());

        var resp = await _httpClient.SendAsync(req);
        var body = await resp.Content.ReadAsStringAsync();
        resp.EnsureSuccessStatusCode();

        var jObj = JObject.Parse(body);
        _accessToken = jObj["access_token"]?.ToString();
        long expiresAtMs = jObj["expires_at"]?.ToObject<long>() ?? 0;
        var expireDt = DateTimeOffset.FromUnixTimeMilliseconds(expiresAtMs).UtcDateTime;
        //  
        _tokenExpire = expireDt.AddSeconds(-60);
    }

    public async IAsyncEnumerable<string> CompleteChatStreaming(string userInput)
    {
        // Добавляем сообщение пользователя в историю
        _history.Add(new Dictionary<string, string>
        {
            { "role", "user" },
            { "content", userInput }
        });

        await EnsureToken();

        var requestBody = new
        {
            model = "GigaChat",
            messages = _history,
            // temperature = 1,
            // top_p = 0.1,
            // n = 1,
            stream = true,
            // max_tokens = 512,
            // repetition_penalty = 1,
        };

        var request = new HttpRequestMessage(HttpMethod.Post, "https://gigachat.devices.sberbank.ru/api/v1/chat/completions")
        {
            Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        request.Headers.Add("X-Session-ID", _sessionId);

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        // Чтение потока (streaming)
        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new System.IO.StreamReader(stream);

        var assistantMessage = "";
        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (!string.IsNullOrWhiteSpace(line))
            {
                // Обычно стриминг-ответы идут как "data: {json}"
                if (line.StartsWith("data:"))
                {
                    var json = line.Substring(5).Trim();
                    if (json == "[DONE]")
                        break;

                    if (string.IsNullOrWhiteSpace(json))
                        continue;

                    // Проверяем, что json начинается с '{' (объект), иначе выбрасываем исключение
                    if (!json.StartsWith("{"))
                        throw new JsonReaderException($"Ожидался JSON-объект, но получено: {json}");

                    JObject jObj;
                    try
                    {
                        jObj = JObject.Parse(json);
                    }
                    catch (JsonReaderException ex)
                    {
                        throw new JsonReaderException($"Ошибка парсинга JSON-объекта: {json}", ex);
                    }
                    var content = jObj["choices"]?[0]?["delta"]?["content"]?.ToString();
                    if (!string.IsNullOrEmpty(content))
                    {
                        assistantMessage += content;
                        yield return content;
                    }
                }
            }
        }
        // Сохраняем ответ ассистента в историю для контекста
        if (!string.IsNullOrEmpty(assistantMessage))
        {
            _history.Add(new Dictionary<string, string>
            {
                { "role", "assistant" },
                { "content", assistantMessage }
            });
        }
    }
}
