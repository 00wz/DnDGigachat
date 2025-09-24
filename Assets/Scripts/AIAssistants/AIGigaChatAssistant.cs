using UnityEngine;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Threading.Tasks;
using System;
using System.Linq;

public class AIGigaChatAssistant : IAIAssistant
{
    private const string SCOPE = "GIGACHAT_API_PERS";
    private List<Dictionary<string, string>> _history = new();

    // Максимальное количество символов в контексте (эвристика, можно заменить на подсчет токенов)
    private const int MAX_CONTEXT_CHARS = 12000;

    /// <summary>
    /// Асинхронное суммирование истории сообщений через GigaChat
    /// </summary>
    private async Task<string> SummarizeHistoryAsync(List<Dictionary<string, string>> messagesToSummarize)
    {
        // Собираем текст для суммаризации
        var sb = new System.Text.StringBuilder();
        foreach (var msg in messagesToSummarize)
        {
            sb.AppendLine($"[{msg["role"]}]: {msg["content"]}");
        }
        string prompt = @$"# ЗАДАЧА
Сверни историю диалога ниже, уложившись строго в 1000 символов. Это системное сообщение для продолжения диалога.

# КРИТЕРИИ СЖАТИЯ
1.  **Приоритет №1:** Дословно сохрани ВСЕ системные сообщения (от Ассистента/System). Они критически важны.
2.  **Приоритет №2:** Максимально точно сохрани суть самых последних реплик пользователя и ассистента.
3.  **Приоритет №3:** Сохрани ключевые детали из более ранних реплик, если останется место (имена, ключевые решения, контекст).
4.  **Стиль:** Изложение должно быть связным, кратким и фактологическим. Используй местоимения, опускай несущественные детали.
5.  **Формат:** Начни сводку сразу, без вводных слов типа 'Свернутый контекст:'.

# ДЛЯ СВОДКИ:
{sb.ToString()}";

        // Минимальный prompt для GigaChat
        var reqBody = new
        {
            model = "GigaChat",
            messages = new[]
            {
                new Dictionary<string, string>
                {
                    { "role", "user" },
                    { "content", prompt }
                }
            },
            stream = false
        };

        await EnsureToken();

        var request = new HttpRequestMessage(HttpMethod.Post, "https://gigachat.devices.sberbank.ru/api/v1/chat/completions")
        {
            Content = new StringContent(JsonConvert.SerializeObject(reqBody), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        request.Headers.Add("X-Session-ID", _sessionId);

        using var response = await _httpClient.SendAsync(request).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            UnityEngine.Debug.LogError($"GigaChat summary error: {(int)response.StatusCode} {response.StatusCode}\n{body}");
            response.EnsureSuccessStatusCode();
        }

        var jObj = JObject.Parse(body);
        var summary = jObj["choices"]?[0]?["message"]?["content"]?.ToString();
        return summary ?? "";
    }

    /// <summary>
    /// Автоматическое сжатие истории сообщений: оставляет system prompt, summary старых сообщений (через GigaChat) и последние N сообщений
    /// </summary>
    private async Task CompressHistoryAsync()
    {
        int totalChars;
        while ((totalChars = _history.Sum(m => m["content"].Length)) > MAX_CONTEXT_CHARS)
        {
            int index = _history.FindIndex(m => m["role"] != "system");
            if (index < 0) throw new Exception("Field to compress history");
            _history.RemoveAt(index);
        }
        UnityEngine.Debug.Log($"Total chars count = {totalChars}");
        /*

        if (_history.Count == 0)
        {
            return;
        }

        int totalChars = _history.Sum(m => m["content"].Length);
        UnityEngine.Debug.Log($"Total context chars: {totalChars}");
        if (totalChars <= MAX_CONTEXT_CHARS)
        {
            return;
        }
        
        var result = new List<Dictionary<string, string>>();

        var messagesToSummarize = new List<Dictionary<string, string>>();
        
        string summary = await SummarizeHistoryAsync(_history);

        result.Add(new Dictionary<string, string>
        {
            { "role", "system" },
            { "content", summary }
        });

        //TODO: check result total histoty chars

        _history = result;
        */
    }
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

        var resp = await _httpClient.SendAsync(req).ConfigureAwait(false);
        var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        var jObj = JObject.Parse(body);
        _accessToken = jObj["access_token"]?.ToString();
        long expiresAtMs = jObj["expires_at"]?.ToObject<long>() ?? 0;
        var expireDt = DateTimeOffset.FromUnixTimeMilliseconds(expiresAtMs).UtcDateTime;
        //  
        _tokenExpire = expireDt.AddSeconds(-60);
    }

    public async IAsyncEnumerable<string> CompleteChatStreaming(
        string userInput,
        IEnumerable<Microsoft.Extensions.AI.AIFunction> functions = null,
        string functionCall = "auto",
        AIRole role = AIRole.User
    )
    {
        // Добавляем сообщение с выбранной ролью (user/system) в историю
        string roleStr = role == AIRole.User ? "user" : "system";
        _history.Add(new Dictionary<string, string>
    {
        { "role", roleStr },
        { "content", userInput }
    });

        await EnsureToken();

        // Сжимаем историю, если превышен лимит
        await CompressHistoryAsync();

        // Формируем functions для GigaChat API
        object[] functionsArray = null;
        if (functions != null)
        {
            var list = new List<object>();
            foreach (var f in functions)
            {
                // GigaChat требует: name, description, parameters (JSON Schema), return_parameters (JSON Schema)
                // Корректная сериализация JSON Schema для GigaChat
                object parametersObj = null;
                object returnParametersObj = null;
                //if (f.JsonSchema != null)
                {
                    if (f.JsonSchema is System.Text.Json.JsonElement je)
                        parametersObj = JObject.Parse(je.GetRawText());
                    else
                        parametersObj = f.JsonSchema;
                }
                if (f.ReturnJsonSchema != null)
                {
                    if (f.ReturnJsonSchema is System.Text.Json.JsonElement je2)
                        returnParametersObj = JObject.Parse(je2.GetRawText());
                    else
                        returnParametersObj = f.ReturnJsonSchema;
                    // GigaChat требует, чтобы return_parameters содержал поле properties
                    if (returnParametersObj is JObject jRet && jRet["properties"] == null)
                        jRet["properties"] = new JObject();
                }
                list.Add(new
                {
                    name = f.Name,
                    description = f.Description,
                    parameters = parametersObj,
                    return_parameters = returnParametersObj
                });
            }
            list.Add(new { name = "text2image" });//костыль, что бы гигачат отправлял картинки
            functionsArray = list.ToArray();
        }

        // Формируем function_call для GigaChat API
        object functionCallObj = null;
        if (functionCall == "auto" || functionCall == "none")
            functionCallObj = functionCall;
        else if (!string.IsNullOrWhiteSpace(functionCall))
            functionCallObj = new { name = functionCall };

        // Основной цикл function calling
        // Используем object вместо string для поддержки вложенных объектов (function_call)
        var localHistory = new List<Dictionary<string, object>>();
        foreach (var msg in _history)
            localHistory.Add(msg.ToDictionary(kv => kv.Key, kv => (object)kv.Value));
        bool functionCallLoop = true;
        while (functionCallLoop)
        {
            var requestBody = new
            {
                model = "GigaChat",
                messages = localHistory,
                stream = true,
                functions = functionsArray,
                function_call = functionCallObj
            };

            // Логируем тело запроса для отладки
            UnityEngine.Debug.Log("GigaChat requestBody:\n" + JsonConvert.SerializeObject(requestBody, Formatting.Indented));

            var request = new HttpRequestMessage(HttpMethod.Post, "https://gigachat.devices.sberbank.ru/api/v1/chat/completions")
            {
                Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
            request.Headers.Add("X-Session-ID", _sessionId);

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                UnityEngine.Debug.LogError($"GigaChat API error: {(int)response.StatusCode} {response.StatusCode}\n{errorContent}");
                response.EnsureSuccessStatusCode();
            }

            using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var reader = new System.IO.StreamReader(stream);

            var assistantMessage = "";
            var functionCallName = "";
            var functionCallArgsBuilder = new StringBuilder();
            bool isFunctionCall = false;

            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(line))
                {
                    if (line.StartsWith("data:"))
                    {
                        var json = line.Substring(5).Trim();
                        if (json == "[DONE]")
                            break;

                        if (string.IsNullOrWhiteSpace(json))
                            continue;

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

                        var delta = jObj["choices"]?[0]?["delta"];
                        var content = delta?["content"]?.ToString();
                        var functionCallToken = delta?["function_call"];

                        // Если приходит обычный контент — выводим
                        if (!string.IsNullOrEmpty(content))
                        {
                            assistantMessage += content;
                            yield return content;
                        }

                        // Если приходит function_call — собираем по частям
                        if (functionCallToken != null)
                        {
                            isFunctionCall = true;
                            var name = functionCallToken["name"]?.ToString();
                            var argumentsChunk = functionCallToken["arguments"]?.ToString();

                            if (!string.IsNullOrEmpty(name))
                                functionCallName = name;
                            if (!string.IsNullOrEmpty(argumentsChunk))
                                functionCallArgsBuilder.Append(argumentsChunk);
                        }
                    }
                }
            }

            // Если был function_call — вызываем функцию и отправляем результат обратно в LLM
            if (isFunctionCall && !string.IsNullOrEmpty(functionCallName))
            {
                string functionResult = null;
                try
                {
                    var argsJson = functionCallArgsBuilder.ToString();
                    var argsObj = JsonConvert.DeserializeObject<Dictionary<string, object>>(argsJson);

                    // Найти функцию по имени
                    var func = functions?.FirstOrDefault(f => f.Name == functionCallName);
                    if (func == null)
                        throw new Exception($"Функция '{functionCallName}' не найдена в коллекции functions.");

                    // Вызвать функцию асинхронно
                    var aiArgs = new Microsoft.Extensions.AI.AIFunctionArguments();
                    if (argsObj != null)
                    {
                        foreach (var kv in argsObj)
                            aiArgs[kv.Key] = kv.Value;
                    }
                    var result = await func.InvokeAsync(aiArgs, default).ConfigureAwait(false);
                    // Корректная сериализация результата функции для GigaChat
                    if (result is System.Text.Json.JsonElement je)
                        functionResult = je.GetRawText();
                    else
                        functionResult = JsonConvert.SerializeObject(result);
                }
                catch (Exception ex)
                {
                    functionResult = JsonConvert.SerializeObject(new { error = ex.Message });
                }

                // Сначала assistant function call (role: "assistant", function_call)
                object argumentsObj;
                try
                {
                    argumentsObj = string.IsNullOrWhiteSpace(functionCallArgsBuilder.ToString())
                        ? new JObject()
                        : JsonConvert.DeserializeObject<object>(functionCallArgsBuilder.ToString());
                }
                catch
                {
                    argumentsObj = functionCallArgsBuilder.ToString();
                }
                var assistantFunctionCall = new Dictionary<string, object>
            {
                { "role", "assistant" },
                { "function_call", new Dictionary<string, object>
                    {
                        { "name", functionCallName },
                        { "arguments", argumentsObj }
                    }
                }
            };
                // Добавляем assistant function call как объект, а не как строку
                localHistory.Add(assistantFunctionCall.ToDictionary(kv => kv.Key, kv => kv.Value));

                // Затем сообщение с результатом функции
                var functionMessage = new Dictionary<string, object>
            {
                { "role", "function" },
                { "name", functionCallName },
                { "content", functionResult }
            };
                localHistory.Add(functionMessage);

                continue;
            }
            else
            {
                // Если не было function_call — обычный вывод, завершаем цикл
                if (!string.IsNullOrEmpty(assistantMessage))
                {
                    // Добавляем финальное ассистентское сообщение в глобальную историю
                    _history.Add(new Dictionary<string, string>
                {
                    { "role", "assistant" },
                    { "content", assistantMessage }
                });
                }
                functionCallLoop = false;
            }
        }
    }
    // Старый вариант для обратной совместимости
    public async IAsyncEnumerable<string> CompleteChatStreaming(string userInput)
    {
        await foreach (var chunk in CompleteChatStreaming(userInput, null, "auto", AIRole.User).ConfigureAwait(false))
            yield return chunk;
    }

    /// <summary>
    /// Скачивает изображение по UUID через GigaChat API и возвращает byte[] (сырые данные).
    /// Texture2D должен создаваться на главном потоке!
    /// </summary>
    public async Task<byte[]> DownloadImageByUUID(string uuid)
    {
        await EnsureToken();
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://gigachat.devices.sberbank.ru/api/v1/files/{uuid}/content");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/jpeg"));

            using var response = await _httpClient.SendAsync(request).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var headers = string.Join("\n", response.Headers.Select(h => $"{h.Key}: {string.Join(",", h.Value)}"));
                UnityEngine.Debug.LogError(
                    $"Ошибка при загрузке изображения {uuid}:\n" +
                    $"Status: {(int)response.StatusCode} {response.StatusCode}\n" +
                    $"Headers:\n{headers}\n" +
                    $"Body:\n{errorBody}\n" +
                    $"Request: {request.RequestUri}\n" +
                    $"X-Client-ID: {_clientId}\n" +
                    $"Authorization: Bearer {(_accessToken?.Substring(0, 8) ?? "")}... (скрыто)"
                );
                response.EnsureSuccessStatusCode();
            }
            var imageBytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            return imageBytes;
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError($"Ошибка при загрузке изображения {uuid}: {ex}");
            return null;
        }
    }
}
