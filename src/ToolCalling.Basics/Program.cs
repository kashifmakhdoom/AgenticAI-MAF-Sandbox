//YouTube video that cover this sample
//- Basic: https://youtu.be/gJTodKpv8Ik
//- Advanced: https://youtu.be/dCtojrK8bKk
//- MCP: https://youtu.be/Y5IKdt9vdJM

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using Shared;
using System.ClientModel;
using ToolCalling.Basics;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;


// Get secrets from user secrets or environment variables
Secrets secrets = SecretManager.GetSecrets();

// var gitHubModelName = "openai/gpt-4o-mini";

#region Using AzureOpenAI client using the Azure Foundry Models
// AzureOpenAIClient client = new(new Uri(secrets.AzureOpenAiEndpoint), new ApiKeyCredential(secrets.AzureOpenAiKey));
#endregion

#region Using OpenAI client using the GitHub Models
OpenAIClient client = new(
    new ApiKeyCredential(secrets.GitHubPatToken),
    new OpenAIClientOptions { Endpoint = new Uri(secrets.GitHubOpenAiEndpoint) }
);
#endregion

ChatClient chatClient = client.GetChatClient(secrets.GitHubModelName);

ChatClientAgent agent = chatClient.CreateAIAgent(
    instructions: "You are a Time Expert",
    tools:
    [
        AIFunctionFactory.Create(Tools.CurrentDataAndTime, "current_date_and_time"),
        AIFunctionFactory.Create(Tools.CurrentTimezone, "current_timezone")
    ]
);

AgentThread thread = agent.GetNewThread();

while (true)
{
    Console.Write("> ");
    string? input = Console.ReadLine();
    ChatMessage message = new(ChatRole.User, input);
    AgentRunResponse response = await agent.RunAsync(message, thread);
    Console.WriteLine(response);

    Utils.Separator();
}
