import { el, rpc } from "./editor.mjs";

export function discovery(brain, base, call, signal) {
  const panel = brain.querySelector("#brain-discovery");
  if (!panel) return;
  const get = name => panel.querySelector("[data-" + name + "]");
  const status = panel.querySelector("[role=status]");
  const collection = get("collection");
  const resources = get("resources");
  const layer = resources.querySelector("select");
  let offset = 0, current, busy = false;

  function bind(control, fn) {
    if (!control) return;
    const type = control.matches("form") ? "submit" : control.matches("select") ? "change" : "click";
    control.addEventListener(type, async event => {
      event.preventDefault();
      await perform(fn);
    });
  }

  async function perform(fn) {
    if (busy || signal.aborted) return;
    busy = true;
    get("intake").disabled = true;
    panel.setAttribute("aria-busy", "true");
    status.textContent = "";
    try {
      await fn();
    } catch (error) {
      status.textContent = error.message;
      status.scrollIntoView({ block: "nearest" });
    } finally {
      panel.removeAttribute("aria-busy");
      get("intake").disabled = false;
      busy = false;
    }
  }

  function button(label, fn) {
    const node = el("button", label, { type: "button" });
    bind(node, fn);
    return node;
  }

  function execution(id, text) {
    return el("a", text, { href: base + "/executions?id=" + encodeURIComponent(id) });
  }

  async function usage(target, filter, cursor) {
    const page = await call("resources", { ...filter, cursor });
    target.replaceChildren(el("p", "Discovery requests in the last hour · " + page.hourlyRequests));
    const budget = page.weekly;
    if (budget?.enabled) {
      const amounts = (tokens, gbp) => [
        tokens == null ? null : tokens + " tokens",
        gbp == null ? null : "£" + gbp,
      ].filter(Boolean).join(" · ") || "Unknown";
      const held = budget.held;
      if (budget.policy === "operating") {
        target.append(el("p", "Weekly allowance remaining · Operating · " +
          amounts(budget.operatingRemainingTokens, budget.operatingRemainingGbp)),
          el("small", "Admitted work can continue beyond the operating allowance."));
        if (budget.overdrawnTokens || budget.overdrawnGbp)
          target.append(el("p", "Overdrawn · " + amounts(budget.overdrawnTokens, budget.overdrawnGbp)));
        if (held) target.append(el("p", "Held · " + held.stimuli + " stimuli · " +
          held.executions + " executions · " + held.reviewsAtRisk + " reviews at risk"));
      }
      if (budget.tokens != null || budget.gbp != null)
        target.append(el("p", "Weekly allowance remaining · Absolute ceiling · " +
          amounts(budget.remainingTokens, budget.remainingGbp)));
      target.append(el("p", "Settled · " + amounts(budget.usedTokens, budget.calculatedGbp)),
        el("small", "Reserved · " + amounts(budget.reservedTokens, budget.reservedGbp) +
          " · Uncertain requests · " + budget.uncertain + " · Reset · " +
          new Date(budget.resetAt).toUTCString()));
      if (budget.restriction) target.append(el("p", "Restriction · " + budget.restriction));
    }
    for (const { execution: run, usage } of page.items) {
      const article = el("article", null, { class: "item" });
      const totals = usage.totals;
      const elapsed = Date.parse(run.updated) - Date.parse(run.created);
      const interval = Number.isFinite(elapsed) ? " · " + (elapsed / 1000).toFixed(1) + " s to last update" : "";
      article.append(execution(run.runId, run.workflow + " · " + run.state),
        el("p", "Origin · " + run.eventId),
        el("p", "Requests · " + totals.calls + " · Tool calls · " + usage.toolCalls + " · Unsettled · " + totals.unsettled + interval),
        el("small", "Reported tokens · " + totals.reportedInput + " in / " + totals.reportedOutput + " out"));
      if (usage.pressure?.reason) {
        const pressure = usage.pressure;
        article.append(el("p", [pressure.reason, pressure.failedActivity, pressure.lastFinish,
          pressure.lastProposal?.names?.join(", ")].filter(Boolean).join(" · ")));
      }
      if (totals.unsettled) article.append(el("p", "Usage is incomplete."));
      target.append(article);
    }
    if (!page.items.length) target.append(el("p", "No matching executions."));
    if (page.cursor) target.append(button("Older executions", () => usage(target, filter, page.cursor)));
    if (cursor) target.append(button("Latest executions", () => usage(target, filter)));
  }

  function itemCard(item) {
    const card = el("article", null, { class: "item" });
    const actions = el("div", null, { class: "tools" });
    card.append(el("strong", [item.subject, item.reason, item.state].filter(Boolean).join(" · ")),
      el("p", "Origin · " + item.origin + " · Attempts · " + item.attempts + " · Failures · " + item.failures),
      el("small", "Item · " + item.id, { class: "muted" }));
    if (item.opportunity || item.priority || item.decision)
      card.append(el("p", [item.opportunity, item.decision, item.priority].filter(Boolean).join(" · ")));
    if (item.reference) card.append(el("p", "Reference · " + item.reference +
      (item.revision ? " · Revision " + item.revision : "")));
    if (item.detail) card.append(el("p", item.detail));
    if (item.state === "pending") card.append(el("p", "Eligible from " + new Date(item.due * 1000).toLocaleString()));
    if (item.runId) {
      const detail = el("details");
      const runs = el("div");
      detail.append(el("summary", "Item resource use"), runs);
      detail.ontoggle = () => detail.open && perform(() => usage(runs, { itemId: item.id }));
      card.append(detail);
      actions.append(execution(item.runId, "Inspect execution"));
    }
    if (item.state === "failed") actions.append(button("Retry", () =>
      confirm("Retry this item after checking the failure?") && control("retry", { id: item.id })));
    if (["pending", "backlog", "failed", "uncertain"].includes(item.state)) actions.append(button("Discard", () =>
      confirm("Discard this opportunity? This keeps the original evidence and obligations.") &&
      control("discard", { id: item.id })));
    if (actions.childNodes.length) card.append(actions);
    return card;
  }

  async function sources() {
    const rows = await call("sources");
    const list = get("sources");
    list.replaceChildren();
    if (!rows.length) list.append(el("p", "No approved sources."));
    for (const { id, revision } of rows) {
      const row = el("div", null, { class: "tools" });
      row.append(el("code", id + " · " + revision), button("Revoke", async () => {
        if (!confirm("Revoke access to revision " + revision + " of " + id + "?")) return;
        await call("source", { id, revision, enabled: false });
        await sources();
      }));
      list.append(row);
    }
  }

  function refreshUsage() {
    return usage(get("runs"), { layer: layer.value });
  }

  async function refresh(start = 0) {
    const data = await call("discovery", { offset: start });
    current = data;
    offset = start;
    get("setup").hidden = data.configured;
    get("configured").hidden = !data.configured;
    get("state").textContent = "Not installed";
    if (data.configured) {
      const state = data.paused ? "Paused" : data.budgetAvailable ? "Enabled" : "Waiting for budget";
      get("state").textContent = state + " · " + (data.hourly == null ? "No hourly limit" : data.hourly + " requests per hour") +
        (data.overflow ? " · Queue overflow " + data.overflow : "");
      get("toggle").textContent = data.paused ? "Resume Discovery" : "Pause Discovery";
      get("designer").href = base + "/workflows?id=" + encodeURIComponent(data.workflow);
      get("revision").textContent = data.version;
      get("intake").value = data.intake ?? "automatic";
      get("budget").elements.hourly.value = data.hourly ?? "";
      if (get("activate")) get("activate").elements.workflow.value = data.workflow;
      get("items").replaceChildren(...data.items.map(itemCard));
      if (!data.items.length) get("items").append(el("p", offset ? "No more items." : "The queue is empty."));
      get("previous").hidden = !offset;
      get("next").hidden = data.items.length < 32;
      if (collection.open) await sources();
    }
    if (resources.open) await refreshUsage();
  }

  async function control(action, params = {}) {
    await call("discovery-control", { action, ...params });
    await refresh();
  }

  panel.ontoggle = () => panel.open && perform(refresh);
  bind(get("refresh"), () => refresh(offset));
  bind(get("intake"), () => control(get("intake").value));
  bind(get("previous"), () => refresh(offset - 32));
  bind(get("next"), () => refresh(offset + 32));
  bind(get("install"), async () => {
    if (!confirm("Publish Discovery and its missing dependencies? Discovery will start paused.")) return;
    await call("discovery-install");
    await refresh();
  });
  bind(get("toggle"), () => control(current.paused ? "resume" : "pause"));
  bind(get("unthrottle"), () => control("unthrottle"));
  bind(get("budget"), () => control("budget", { hourly: Number(get("budget").elements.hourly.value) }));
  const activate = get("activate");
  bind(activate, async () => {
    const { workflow, version } = Object.fromEntries(new FormData(activate));
    const target = version || (await rpc(base, "get", { id: workflow })).published;
    if (!target) throw Error("Publish this workflow before activation.");
    if (!confirm("Activate " + workflow + " at " + target + " and pause Discovery?")) return;
    await call("discovery-activate", { workflow, version: target });
    activate.reset();
    await refresh();
  });
  collection.ontoggle = () => collection.open && perform(sources);
  const source = collection.querySelector("form");
  bind(source, async () => {
    const { id, revision } = Object.fromEntries(new FormData(source));
    if (!confirm("Allow Explore to read revision " + revision + " of " + id + "?")) return;
    await call("source", { id, revision: Number(revision), enabled: true });
    source.reset();
    await sources();
  });
  resources.ontoggle = () => resources.open && perform(refreshUsage);
  bind(layer, refreshUsage);
}
