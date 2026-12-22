import { discovery } from "./discovery.mjs";
import { el, rpc } from "./editor.mjs";
import { brainOperator } from "./brain-operator.mjs";

export function brain(root, base, signal) {
  const panel = root.querySelector("#brain");
  const alert = panel.querySelector("[role=alert]");
  const history = panel.querySelector("#brain-history");
  const fresh = new URLSearchParams(location.search).has("new");
  const thread = panel.dataset.conversation || (fresh ? "" : "operator");
  const conversation = thread || crypto.randomUUID();
  const call = (action, data) => rpc(base, "brain-" + action, data);
  if (history) brainOperator(panel, base, conversation, call, signal);
  discovery(panel, base, call, signal);
  function report(error) {
    alert.textContent = error.message;
    alert.hidden = false;
    alert.scrollIntoView({ block: "nearest" });
  }

  function submit(id, action) {
    const form = panel.querySelector("#brain-" + id);
    if (!form) return;
    const button = form.querySelector("button");
    button.disabled = false;
    form.onsubmit = async (event) => {
      event.preventDefault();
      if (button.disabled) return;
      const data = Object.fromEntries(new FormData(form));
      for (const field of form.elements) field.disabled = true;
      alert.hidden = true;
      try {
        const destination = await action(data);
        if (destination && !signal.aborted) {
          location.assign(destination);
          return;
        }
      } catch (error) {
        report(error);
      }
      for (const field of form.elements) field.disabled = false;
    };
  }

  const profile = panel.querySelector("select[name=profile]");
  if (profile) {
    profile.onchange = () => {
      for (const detail of panel.querySelectorAll("[data-profile]"))
        detail.hidden = detail.dataset.profile !== profile.value;
    };
    profile.onchange();
    submit("profile", async (data) => {
      if (!confirm(`Use ${data.profile} for new activations? Existing tasks keep their environments.`)) return;
      await call("profile", data);
      return location.href;
    });
  }

  submit("setup", async (settings) => {
    if (settings.discovery) settings.discovery = true;
    settings.historyLimit = Number(settings.historyLimit);
    settings.recallLimit = Number(settings.recallLimit);
    if (!settings.provider) delete settings.provider;
    await call("setup", settings);
    return base + "/brain";
  });

  // Preserve both identifiers if the operator retries after a lost response.
  let pending;
  submit("send", async ({ text, remember }) => {
    if (remember && text.length > 2048)
      throw Error("Shorten the message to 2048 characters or clear Remember.");
    if (pending?.text !== text || pending.remember !== !!remember)
      pending = { conversationId: conversation, eventId: crypto.randomUUID(), text, remember: !!remember };
    await call("send", pending);
    return base + "/brain?id=" + encodeURIComponent(pending.conversationId);
  });

  submit("template", async ({ id }) => {
    if (!/^[a-zA-Z0-9_-]{1,64}$/.test(id)) throw Error("Invalid workflow ID.");
    if (!confirm("Publish missing cognitive workflows and prepare a separate coordinator draft?")) return;
    const design = await call("template", { install: true });
    design.id = id;
    await rpc(base, "save", { id, revision: 0, published: null, dataVersion: 2, design });
    return base + "/workflows?id=" + encodeURIComponent(id);
  });

  submit("activate", async ({ workflow }) => {
    const { published } = await rpc(base, "get", { id: workflow });
    if (!published) throw Error("Publish this workflow before activation.");
    if (!confirm(`Activate ${workflow} version ${published} and enable the brain?`)) return;
    await call("activate", { workflow, version: published });
    return location.href;
  });

  for (const button of panel.querySelectorAll("[data-action]")) {
    button.onclick = async () => {
      const target = button.dataset.action;
      if (!confirm(button.textContent + (button.title ? " · " + button.title : "") + "?")) return;
      button.disabled = true;
      try {
        if (target === "disable") await call("disable");
        else await call("restore", { target });
        if (!signal.aborted) location.reload();
      } catch (error) {
        button.disabled = false;
        report(error);
      }
    };
  }

  function execution(runId, label) {
    return el("a", label, { href: base + "/executions?id=" + encodeURIComponent(runId) });
  }
  function turn(message) {
    const article = el("article", null, { class: "item" });
    const input = el("section");
    const author = message.eventId.startsWith(" review ") ? "Follow-up"
      : message.eventId.startsWith(" workflow ") ? "Workflow update" : "You";
    input.append(el("strong", author), el("p", message.text, { class: "literal" }));
    article.append(input);
    if (message.reply) article.append(el("p", message.reply, { class: "literal" }));
    const status = el("small", message.state);
    if (message.runId) status.prepend(execution(message.runId, "Execution"));
    article.append(status);
    article.append(el("small", "Event " + message.eventId, { class: "brain-event muted" }));
    if (message.reason) article.append(el("p", message.reason));
    if (message.state === "uncertain") article.append(el("p", "Investigate the execution before sending another message."));
    for (const source of message.sources) {
      const label = source.documentId ? "Document " + source.documentId
        : source.beliefId ? "Belief " + source.beliefId : "Memory source";
      article.append(el("br"), execution(source.runId, label + " · revision " + source.revision));
    }
    return article;
  }

  async function refresh() {
    try {
      const messages = await call("history", { conversationId: thread });
      if (signal.aborted) return;
      const follow = history.scrollHeight - history.scrollTop <= history.clientHeight + 8;
      history.replaceChildren(...messages.map(turn));
      if (follow) history.scrollTop = history.scrollHeight;
      if (panel.querySelector("#brain-send") && messages.some(({ state }) => state === "queued" || state === "running"))
        timer = setTimeout(refresh, 1000);
      else if (panel.querySelector("#brain-send"))
        timer = setTimeout(refresh, 10000);
    } catch (error) {
      report(error);
    }
  }
  let timer;
  signal.addEventListener("abort", () => clearTimeout(timer));
  if (history && thread) refresh();
}
