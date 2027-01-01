<img src="brand/Orux.svg" width="40" height="40" alt="">

# Orux

> **Experimental runtime** · This branch runs typed Orux JSON workflows directly.
> Start with an empty, private state directory. Existing paired databases, compiled
> extensions and execution fingerprints from `feature/brain` require a separate installation.
> Keep your original state intact. There is no in-place migration.
> Release downloads below refer to the published product.

Build from this checkout with the SDK in `global.json`. To start the base service locally,
set `ORUX_TOKEN` to a private bearer token and run

```bash
export ORUX_STATE="$(mktemp -d)"
dotnet run --project src/Orux.Service
```

Reuse that directory when testing restarts. To run the AI service, select `src/Orux.AI`.
See [troubleshooting](docs/troubleshooting.md#continue-a-session-after-an-uncertain-execution) before you retry an uncertain execution.

Orux is a browser workspace for building and running workflows. Use it to review a request before work continues, turn meeting notes into a checklist with an AI assistant, or reuse the same steps across several tasks.

**[Get started with Orux](docs/getting-started.md)** · [Documentation](docs/README.md)

Orux runs on Linux. You can run it on your own computer or connect to a server someone manages for you. [Download the latest Orux release](https://github.com/Xin-Software/Orux/releases/latest).

## Quickstart

### Linux

Run these commands to install the latest Orux server and web client.

```bash
curl -fsSL https://github.com/Xin-Software/Orux/releases/latest/download/install.sh | bash
curl -fsSL https://github.com/Xin-Software/Orux/releases/latest/download/install-web.sh | bash
```

### Windows

Coming soon

## Workflows and sessions

![Orux workflow editor showing how an agenda review branches after approval or rejection](docs/images/workflow-editor.png)

[Choose a session environment](docs/operations.md#create-a-session) and run a published workflow.
You can change workflows during a session.

![A meeting notes assistant answers a follow-up in the same session.](docs/images/conversation.png)

[Manage an installation](docs/administration.md) · [API reference](docs/api.md) · [Contribute to Orux](CONTRIBUTING.md)
