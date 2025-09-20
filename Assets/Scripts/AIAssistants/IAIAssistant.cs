using System.Collections.Generic;

public interface IAIAssistant
{
    IAsyncEnumerable<string> CompleteChatStreaming(string userInput);
}
