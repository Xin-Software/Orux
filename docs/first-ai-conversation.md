[Documentation](README.md)

# Create a meeting notes assistant

Create an assistant that turns short meeting notes into a plan. You will choose a model, give the assistant instructions and ask a follow-up in the same session.

You need a [connected Orux workstation](getting-started.md) and an AI-enabled server. If your administrator already supplied a provider connection and model, go straight to [create the assistant](#create-the-assistant).

## Connect a model provider

A **provider** is a service your Orux server can ask to generate a reply. A **model** is the specific AI you choose from that service. A provider connection gives your workflow a name to use for the service, such as `openai` or `local`.

### Set up a provider in Orux Web

1. Select **Use local workstation** in **Connections** on the machine running your AI server.
2. Open **Resources → Providers**.
3. Select **Add OpenAI or a compatible service** or **Add Ollama**.
4. Enter a connection name and check the endpoint. Only use a service you trust with your prompts and credentials.
5. Enter your API key for OpenAI or a compatible service. Ollama requires no key.
6. Select **Add provider**.
7. Return to **Resources → Providers**. Select **Discover models** to check the connection.

![The local provider form shows the connection name, endpoint and empty API key field.](images/provider.png)

Use **Replace API key** to update a saved credential. Changes affect all connections that share that credential.
For a remote server, ask its administrator to use the terminal instructions below.

![The saved provider offers key replacement and deletion controls.](images/manage-provider.png)

### Use OpenAI from the terminal

You need an OpenAI API key and an API project with access to a chat model. Create or retrieve a key from your [OpenAI API keys page](https://platform.openai.com/api-keys). The provider may charge for requests. Orux sends your instructions and messages to the selected provider. Use sample notes for this walkthrough.

On the machine running your Orux server, open a terminal under the account that installed it. Run these commands one at a time. The first saves the connection. The second asks you to enter the key at a hidden prompt. The third checks whether the connection can list models.

```bash
"$HOME/.local/bin/orux" provider add openai openai
"$HOME/.local/bin/orux" auth login openai
"$HOME/.local/bin/orux" provider test openai
```

If the connection already exists, start at `auth login` when you need to set or replace its key. For a failed test, check the key and API project's access. Keep the key on the server and out of workflow fields.

### Use an existing local Ollama installation

If Ollama is already running on your Orux server and has a chat model installed, run the following in a terminal on that server. These commands save and check a connection named `local` using Ollama's default local address.

```bash
"$HOME/.local/bin/orux" provider add local ollama
"$HOME/.local/bin/orux" provider test local
```

## Create the assistant

1. Open **Workflows**.
2. Select **Create workflow**.
3. Enter `notes-assistant` in **Workflow ID**.
4. Enter `Meeting notes assistant` in **Title**.
5. Select **Conversational agent** under **Template**.
6. Select **Create draft**.

![The new workflow form places Template below Title. Choose Conversational agent for this example.](images/assistant-template.png)

7. Select **Assistant** on the canvas.
8. Choose your **Provider connection**.
9. Select **Discover models**.
10. Choose an available chat model in **Model identifier**.
11. Enter `Summarise meeting notes in plain English. Use only the details I give you.` in **Instructions**.
12. Keep **Conversation history** on.

![The Assistant settings show the example provider, model, instructions and conversation history.](images/assistant.png)

The screenshots use a test provider and sample replies. Use your own provider and model.
If discovery fails, enter the exact model identifier from your administrator.

13. Open **Inference settings**.
14. Leave **Maximum output tokens** empty for **Automatic**.

![The empty field shows Automatic with the limits reported by this model.](images/automatic.png)

Orux applies [model and execution limits](capacity.md#automatic-output-length).
You can assign [tools](tools.md#add-the-tool-to-a-workflow) later.

15. Select **Validate**.
16. Wait for **Validated**.
17. Select **Publish**.
18. Confirm publication.

## Send your first message

1. Open **Sessions**.
2. Select **New Session**.
3. Select **Continue** without an environment.
4. Select `notes-assistant` under **Published workflow**.
5. Select **Create session**.

![The second step of New Session shows notes-assistant.](images/assistant-session.png)

6. Enter `We agreed to draft the agenda on Monday and review it on Wednesday. Summarise the plan in two bullets.`
7. Press Enter.
8. Wait for the green check mark.
9. Enter `Which task is due on Wednesday?` in the same session.
10. Press Enter again.

![The assistant uses the earlier notes to identify the Wednesday review.](images/conversation.png)

The wording can vary. The assistant should identify the agenda review.
History belongs to this session, workflow revision and activity.
If a call fails, open **Execution details** beside the status icon.
[Check the model connection](troubleshooting.md#models-and-executions).

Next, [review requests and execution details](operations.md) or [change and test your assistant](workflows.md).
