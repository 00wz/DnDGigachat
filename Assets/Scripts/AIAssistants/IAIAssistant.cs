using System.Collections.Generic;

using Microsoft.Extensions.AI;
using System.Collections.Generic;

public enum AIRole
{
    User,
    System
}

public interface IAIAssistant
{
    IAsyncEnumerable<string> CompleteChatStreaming(
        string userInput,
        IEnumerable<AIFunction> functions = null,
        string functionCall = "auto", // "auto", "none" или имя функции
        AIRole role = AIRole.User
    );
}
