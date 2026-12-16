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

Use **Replace API key** to update a saved credential. Changes affect all connections that share that credential.
For a remote server, ask its administrator to use the terminal instructions below.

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

1. Open **Workflows**. Select **Create workflow**.
2. Enter `notes-assistant` as the **Workflow ID** and `Meeting notes assistant` as the **Title**. Choose **Conversational agent** under **Template**, then **Create draft**.
3. Select the **Assistant** block on the canvas. In **Provider connection**, select a saved connection, such as `openai` or `local`. If the connection does not appear, check the AI profile and provider permissions.
4. Select **Discover models**. Choose or type an available chat model in **Model identifier**. If discovery is unavailable, ask your administrator for the exact model identifier and enter it manually.
5. In **Instructions**, enter `Summarise meeting notes in plain English. Use only the details I give you.` Leave the other template settings as they are. Select **Validate** and wait for **Validated**. Select **Publish** and confirm.

The template uses a **Managed Agent** activity with conversation history enabled. It gives the model your instructions and input and can use earlier turns from the same session. You can later grant it access to selected [tools](tools.md).

## Send your first message

1. Return to **Connections**, select **Open workspace** for the same server, then open **Sessions**. Select **New Session**. Select **Continue**. Select `notes-assistant` under **Published workflow**. Select **Create session**.
2. In the input box, enter `We agreed to draft the agenda on Monday and review it on Wednesday. Summarise the plan in two bullets.` Select the **Start workflow** arrow. A green check mark shows that the workflow finished successfully. Look for the two agreed actions and days. The exact wording depends on the model.
3. In the same session, enter `Which task is due on Wednesday?` and select the **Start workflow** arrow again. The assistant should be able to use the earlier turn to answer that the review is due Wednesday.
4. If the execution fails, open **Execution details** from the session and look for the failed activity or model call. [Troubleshoot a model connection](troubleshooting.md#models-and-executions).

Next, [review requests and execution details](operations.md) or [change and test your assistant](workflows.md).
