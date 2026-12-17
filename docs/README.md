# Orux documentation

## Quickstart

### Linux

Run these commands to install the latest Orux server and web client.

```bash
curl -fsSL https://github.com/Xin-Software/Orux/releases/latest/download/install.sh | bash
curl -fsSL https://github.com/Xin-Software/Orux/releases/latest/download/install-web.sh | bash
```

### Windows

Use **PowerShell 7** with a Linux distribution in **Windows Subsystem for Linux (WSL)**.
These commands install the server and web client inside WSL.

```powershell
wsl.exe bash -c 'curl -fsSL https://github.com/Xin-Software/Orux/releases/latest/download/install.sh | bash'
wsl.exe bash -c 'curl -fsSL https://github.com/Xin-Software/Orux/releases/latest/download/install-web.sh | bash'
```

## Start here

1. [Get started with Orux](getting-started.md) to set up or connect, then create and run a meeting agenda review without an AI account.
2. [Create a meeting notes assistant](first-ai-conversation.md) to choose a model, give the assistant instructions and continue a conversation.

![Recent sessions shows the latest workflow and state for each session.](images/sessions.png)

## Use the workspace

- [Work with sessions and requests](operations.md) to find previous work, answer a request or see what happened in an execution.
- [Build and edit workflows](workflows.md) to connect activities, test a draft and publish a revision.
- [Check which activity supplies a result](workflows.md#check-which-value-a-workflow-returns) in Default and Advanced modes.
- [Reuse a workflow](workflow-invocation.md) or [give a workflow a tool](tools.md).
- [Run Shell and Python in an execution environment](environments.md).
- [Continue a blocked session](troubleshooting.md#continue-a-session-after-an-uncertain-execution) after checking an uncertain result.
- [Configure execution capacity](capacity.md).

## Manage or integrate Orux

- [Administer a Linux installation](administration.md) for shared servers, provider credentials, updates, backups and recovery.
- [Troubleshoot Orux](troubleshooting.md) when you cannot connect, publish or complete an execution.
- [Workflow data reference](typed-workflows.md) for supported types, bindings and outcomes.
- [API reference](api.md) for applications that connect to Orux.
- [Developer guide](development.md), [engineering architecture](architecture.md) and [Orux release notes](releases/README.md).
