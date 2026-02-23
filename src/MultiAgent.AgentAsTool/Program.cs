//YouTube video that cover this sample: https://youtu.be/wL4V78s_wI4
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using MultiAgent.AgentAsTool;
using OpenAI;
using OpenAI.Chat;
using Shared;
using Shared.Extensions;
using System.ClientModel;
using System.Text;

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


// String Agent tool, that will be used by the Delegate Agent
AIAgent stringAgent = client
    .GetChatClient(secrets.GitHubModelName)
    .CreateAIAgent(
        name: "StringAgent",
        instructions: "You are string manipulator",
        tools:
        [
            AIFunctionFactory.Create(StringTools.Reverse),
            AIFunctionFactory.Create(StringTools.Uppercase),
            AIFunctionFactory.Create(StringTools.Lowercase)
        ])
    .AsBuilder()
    .Use(FunctionCallMiddleware)
    .Build();

// Number Agent tool, that will be used by the Delegate Agent
AIAgent numberAgent = client
    .GetChatClient(secrets.GitHubModelName)
    .CreateAIAgent(
        name: "NumberAgent",
        instructions: "You are a number expert",
        tools:
        [
            AIFunctionFactory.Create(NumberTools.RandomNumber),
            AIFunctionFactory.Create(NumberTools.AnswerToEverythingNumber)
        ])
    .AsBuilder()
    .Use(FunctionCallMiddleware) //Middleware
    .Build();

Utils.WriteLineGreen("DELEGATE AGENT");

// Delegate Agent, that can delegate string and number tasks to the String Agent and Number Agent tools
AIAgent delegationAgent = client
    .GetChatClient(secrets.GitHubModelName)
    .CreateAIAgent(
        name: "DelegateAgent",
        instructions: "Are a Delegator of String and Number Tasks. Never does such work yourself",
        tools:
        [
            // Wrapping the agents as tools by using the AsAIFunction extension method, this will allow the Delegate Agent to call them as tools and delegate tasks to them
            stringAgent.AsAIFunction(new AIFunctionFactoryOptions
            {
                Name = "StringAgentAsTool"
            }),
            numberAgent.AsAIFunction(new AIFunctionFactoryOptions
            {
                Name = "NumberAgentAsTool"
            })
        ]
    )
    .AsBuilder()
    .Use(FunctionCallMiddleware)
    .Build();

// Running the Delegate Agent, that will delegate the task to the String Agent tool
AgentRunResponse responseFromDelegate = await delegationAgent.RunAsync("Uppercase 'Hello World'");
Console.WriteLine(responseFromDelegate);
responseFromDelegate.Usage.OutputAsInformation();

Utils.Separator();

Utils.WriteLineGreen("JACK OF ALL TRADE AGENT");

// Jack of all trade Agent, that can do string and number tasks by itself without delegation
AIAgent jackOfAllTradesAgent = client
    .GetChatClient(secrets.GitHubModelName)
    .CreateAIAgent(
        name: "JackOfAllTradesAgent",
        instructions: "Are a Agent that can answer questions on strings and numbers",
        tools:
        [
            AIFunctionFactory.Create(StringTools.Reverse),
            AIFunctionFactory.Create(StringTools.Uppercase),
            AIFunctionFactory.Create(StringTools.Lowercase),
            AIFunctionFactory.Create(NumberTools.RandomNumber),
            AIFunctionFactory.Create(NumberTools.AnswerToEverythingNumber)
        ]
    )
    .AsBuilder()
    .Use(FunctionCallMiddleware)
    .Build();

AgentRunResponse responseFromJackOfAllTrade = await jackOfAllTradesAgent.RunAsync("Uppercase 'Hello World'");
Console.WriteLine(responseFromJackOfAllTrade);
responseFromJackOfAllTrade.Usage.OutputAsInformation();

// Middleware to log function calls made by the agents
async ValueTask<object?> FunctionCallMiddleware(AIAgent callingAgent, FunctionInvocationContext context, Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next, CancellationToken cancellationToken)
{
    StringBuilder functionCallDetails = new();
    functionCallDetails.Append($"- Tool Call: '{context.Function.Name}' [Agent: {callingAgent.Name}]");
    if (context.Arguments.Count > 0)
    {
        functionCallDetails.Append($" (Args: {string.Join(",", context.Arguments.Select(x => $"[{x.Key} = {x.Value}]"))}");
    }

    Utils.WriteLineDarkGray(functionCallDetails.ToString());

    return await next(context, cancellationToken);
}