//YouTube video that cover this sample: https://youtu.be/VInKZ45YKAM

using Azure.AI.OpenAI;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using Shared;
using System.ClientModel;
using System.Text.Json;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

Secrets secrets = SecretManager.GetSecrets();

var gitHubModelName = "openai/gpt-4.1";

#region Using AzureOpenAI client using the Azure Foundry Models
// AzureOpenAIClient client = new(new Uri(secrets.AzureOpenAiEndpoint), new ApiKeyCredential(secrets.AzureOpenAiKey));
#endregion

#region Using OpenAI client using the GitHub Models
OpenAIClient client = new(
    new ApiKeyCredential(secrets.GitHubPatToken),
    new OpenAIClientOptions { Endpoint = new Uri(secrets.GitHubOpenAiEndpoint) }
);
#endregion

ChatClientAgent intentAgent = client.GetChatClient(secrets.GitHubModelName).CreateAIAgent(name: "IntentAgent", instructions: "Determine what type of question was asked. Never answer yourself");

// Create two agents, one for movie questions and another for music questions
ChatClientAgent movieNerd = client.GetChatClient(gitHubModelName).CreateAIAgent(name: "MovieNerd", instructions: "You are a Movie Nerd");
ChatClientAgent musicNerd = client.GetChatClient(gitHubModelName).CreateAIAgent(name: "MusicNerd", instructions: "You are a Music Nerd");

// Build a workflow with handoffs between the intent agent and the two nerd agents. The intent agent will determine the type of question and handoff to the right nerd agent, then the nerd agent will answer and handoff back to the intent agent to determine if there is a follow up question and repeat the process.
while (true)
{
    List<ChatMessage> messages = [];
    Workflow workflow = AgentWorkflowBuilder.CreateHandoffBuilderWith(intentAgent)
        .WithHandoffs(intentAgent, [movieNerd, musicNerd])
        .WithHandoffs([movieNerd, musicNerd], intentAgent)
        .Build();
    Console.Write("> ");
    messages.Add(new(ChatRole.User, Console.ReadLine()!));
    messages.AddRange(await RunWorkflowAsync(workflow, messages));
}

// This method runs the workflow in streaming mode and prints the output of each agent as it comes, it also returns the final messages from the workflow once it finishes
static async Task<List<ChatMessage>> RunWorkflowAsync(Workflow workflow, List<ChatMessage> messages)
{
    string? lastExecutorId = null;

    StreamingRun run = await InProcessExecution.StreamAsync(workflow, messages);
    await run.TrySendMessageAsync(new TurnToken(emitEvents: true));
    await foreach (WorkflowEvent @event in run.WatchStreamAsync())
    {
        switch (@event)
        {
            case AgentRunUpdateEvent e:
            {
                if (e.ExecutorId != lastExecutorId)
                {
                    lastExecutorId = e.ExecutorId;
                    Console.WriteLine();
                    Utils.WriteLineGreen(e.Update.AuthorName ?? e.ExecutorId);
                }

                Console.Write(e.Update.Text);
                if (e.Update.Contents.OfType<FunctionCallContent>().FirstOrDefault() is FunctionCallContent call)
                {
                    Console.WriteLine();
                    Utils.WriteLineDarkGray($"Call '{call.Name}' with arguments: {JsonSerializer.Serialize(call.Arguments)}]");
                }

                break;
            }
            case WorkflowOutputEvent output:
                Utils.Separator();
                return output.As<List<ChatMessage>>()!;
            case ExecutorFailedEvent failedEvent:
                if (failedEvent.Data is Exception ex)
                {
                    Utils.WriteLineRed($"Error in agent {failedEvent.ExecutorId}: " + ex);
                }

                break;
        }
    }

    return [];
}