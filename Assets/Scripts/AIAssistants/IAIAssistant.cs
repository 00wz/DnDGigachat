using System.Collections.Generic;

using Microsoft.Extensions.AI;
using System.Collections.Generic;

public interface IAIAssistant
{
    IAsyncEnumerable<string> CompleteChatStreaming(
        string userInput,
        IEnumerable<AIFunction> functions = null,
        string functionCall = "auto" // "auto", "none" или имя функции
    );
}
