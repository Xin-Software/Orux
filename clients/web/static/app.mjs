import { brain } from "./brain.mjs";
import { memoryDialog } from "./memory.mjs";
import { Graph } from "./graph.mjs";
import { editor, canvas, rpc, typeAdministration, responseFields } from "./editor.mjs";
let workspace;
async function inspection(root, base) {
  const box = root.querySelector("#execution-graph");
  if (!box || box.dataset.loading) return;
  box.dataset.loading = "true";
  const run = box.dataset.run;
  try {
    const result = await rpc(base, "topology", { runId: run });
    if (!result.design) {
      box.replaceWith(
        document.createTextNode(
          "Native definition · Recorded activity is shown below.",
        ),
      );
      return;
    }
    const graph = new Graph(result.design, []);
    const show = (id) => {
      for (const d of root.querySelectorAll("[data-block]"))
        if (d.dataset.block === id) {
          d.open = true;
          d.scrollIntoView({ block: "nearest" });
        }
    };
    const df = canvas(
      box,
      graph,
      {},
      show,
      () => {},
      () => {},
    );
    df.editor_mode = "view";
    for (const node of box.querySelectorAll(".drawflow-node")) {
      node.onclick = () => show(node.dataset.row);
      const content = node.querySelector(".drawflow_content_node");
      const marker = Object.assign(document.createElement("small"), {
        className: "activity-state",
      });
      const labels = content.querySelector(".route-label");
      if (labels) labels.before(marker);
      else content.append(marker);
    }
    let syncing = false;
    const states = new Map(), routes = new Set();
    box.updateEvidence = async () => {
      if (syncing) return;
      syncing = true;
      try {
        states.clear(); routes.clear();
        let after;
        do {
          const page = await rpc(base, "occurrences", { executionId: run, ...(after ? {after} : {}), limit: 100 });
          for (const record of page.items) {
            if (!graph.row(record.activityId)) continue;
            const path = record.provenance?.continuation;
            const destination = path?.destination === "$finish" ? "workflow completion" : graph.row(path?.destination)?.title;
            const continuation = path && (path.inferred ? "Inferred" : "Explicit") + " → " + (destination || path.destination);
            states.set(record.activityId, [record.status, record.resultCase, record.behavior, continuation].filter(Boolean).join(" · "));
            for (const outcome of record.outcomes) routes.add(record.activityId + "|" + outcome);
          }
          if (page.nextCursor === after && after) throw Error("Occurrence cursor did not advance");
          after = page.nextCursor;
        } while (after && box.isConnected);
      } catch (e) {
        if (box.isConnected) {
          box.setAttribute("aria-label", "Execution graph · records unavailable");
          const msg = document.createElement("p");
          msg.textContent = e.message;
          box.after(msg);
        }
      } finally {
        syncing = false;
      }
      for (const visit of root.querySelectorAll("[data-block]"))
        if (!states.has(visit.dataset.block))
          states.set(visit.dataset.block, "Visited");
      for (const node of box.querySelectorAll(".drawflow-node"))
        node.querySelector(".activity-state").textContent =
          states.get(node.dataset.row) || "No recorded visit";
      for (const node of box.querySelectorAll(".drawflow-node"))
        df.updateConnectionNodes(node.id);
      for (const line of box.querySelectorAll(".connection")) {
        const cls = [...line.classList],
          idx =
            Number(cls.find((c) => c.startsWith("node_out_node-"))?.slice(14)) -
            1,
          port = Number(cls.find((c) => c.startsWith("output_"))?.slice(7)) - 1;
        const row = graph.document.rows[idx];
        line.classList.toggle(
          "traversed",
          !!row && routes.has(row.id + "|" + row.routes[port]?.id),
        );
      }
    };
    await box.updateEvidence();
  } catch (e) {
    box.replaceWith(document.createTextNode(e.message));
  }
}
function followOutput(history, snapshot) {
  let following = true;
  let previousTop = history.scrollTop;
  history.onscroll = () => {
    // Output can grow again before the browser delivers our own scroll event.
    if (history.scrollTop < previousTop) following = false;
    if (history.scrollHeight - history.clientHeight - history.scrollTop <= 2) following = true;
    previousTop = history.scrollTop;
  };
  const observer = new ResizeObserver(() => {
    if (following) history.scrollTop = history.scrollHeight;
  });
  observer.observe(history);
  observer.observe(snapshot);
  return observer;
}
function executionDrawer(root, dialog, signal, refreshSession) {
  const content = dialog.querySelector("[data-execution-content]");
  const full = dialog.querySelector("[data-full-execution]");
  let pending, active;
  function stop() {
    pending?.abort();
    active?.abort();
    content.replaceChildren();
  }
  signal.addEventListener("abort", stop);
  dialog.addEventListener("close", stop, { signal });

  async function load(url, body) {
    pending?.abort();
    const controller = new AbortController();
    pending = controller;
    const request = controller.signal;
    if (!body) {
      active?.abort();
      full.setAttribute("href", url);
      content.textContent = "Loading execution…";
    }
    if (!dialog.open) dialog.showModal();
    try {
      const response = await fetch(url, {
        signal: request,
        headers: { "HX-Target": "workspace" },
        method: body ? "POST" : "GET",
        body,
      });
      const html = await response.text();
      if (request.aborted) return;
      if (!response.ok) throw Error(html || "Could not load execution.");
      const page = new DOMParser().parseFromString(html, "text/html");
      const snap = page.querySelector("#snapshot");
      if (!snap) throw Error(page.querySelector(".alert")?.textContent || "Execution unavailable.");
      // Keep the current stream alive if an answer or cancellation fails.
      active?.abort();
      active = controller;
      pending = null;
      if (body) refreshSession();
      const target = new URL(body ? response.url : url, location.href);
      full.setAttribute("href", target.pathname + target.search + target.hash);
      snap.removeAttribute("id");
      content.replaceChildren(snap);
      content.scrollTop = 0;
      watchSnapshot(content, snap, root.dataset.base, target.href, request);
      if (target.hash) document.getElementById(target.hash.slice(1))?.scrollIntoView();
    } catch (error) {
      if (request.aborted) return;
      const alert = document.createElement("p");
      alert.className = "alert";
      alert.setAttribute("role", "alert");
      alert.textContent = error.message;
      content.querySelector(":scope > .alert")?.remove();
      if (body) content.prepend(alert);
      else content.replaceChildren(alert);
      content.scrollTop = 0;
    }
  }
  root.addEventListener("click", event => {
    const link = event.target.closest("a[href]");
    if (!link || event.defaultPrevented || event.button || event.metaKey ||
        event.ctrlKey || event.shiftKey || event.altKey || link === full ||
        link.closest(".markdown") || link.origin !== location.origin ||
        link.pathname !== root.dataset.base + "/executions") return;
    event.preventDefault();
    load(link.getAttribute("href"));
  }, { signal });
  content.addEventListener("submit", event => {
    event.preventDefault();
    const form = event.target;
    load(form.action, new URLSearchParams(new FormData(form, event.submitter)));
  }, { signal });
}
function init() {
  workspace?.abort();
  workspace = new AbortController();
  const { signal } = workspace;
  const root = document.querySelector("#workspace");
  if (!root) return;
  const base = root.dataset.base;
  for (const control of root.querySelectorAll("[data-session-dialog], [data-run-workflow]"))
    control.disabled = false;
  for (const panel of root.querySelectorAll("[data-value-schema]"))
    if (!panel.closest("#snapshot")) responseFields(panel);
  if (root.querySelector("#brain")) brain(root, base, signal);
  const typePanel = root.querySelector("[data-type-admin]");
  if (typePanel) typeAdministration(typePanel, base).catch(error=>{typePanel.textContent=error.message;});
  if (root.querySelector("#author"))
    editor(root.querySelector("#author"), base).catch(
      (e) => (document.querySelector("#feedback").textContent = e.message),
    );
  const snap = root.querySelector("#snapshot");
  if (!snap) return;
  const refresh = watchSnapshot(root, snap, base, location.href, signal);
  const drawer = root.querySelector("#execution-drawer");
  if (drawer) executionDrawer(root, drawer, signal, refresh);
}
function watchSnapshot(root, snap, base, url, signal) {
  for (const panel of snap.querySelectorAll("[data-value-schema]")) responseFields(panel);
  inspection(root, base);
  const history = root.querySelector(".session-history");
  const observer = history && followOutput(history, snap);
  if (observer) signal.addEventListener("abort", () => observer.disconnect());
  let refreshTimer, source;
  signal.addEventListener("abort", () => {
    source?.close();
    clearTimeout(refreshTimer);
  });
  let preview;
  function showPreview() {
    const panel = snap.querySelector("[data-assistant-preview]");
    if (!panel || !preview) return;
    const process = preview.kind === "process.preview";
    if (process && preview.invocationId) {
      panel.hidden = true;
      const output = snap.querySelector(`[data-shell-live="${CSS.escape(preview.invocationId)}"]`);
      if (output) output.textContent = preview.text;
      return;
    }
    panel.hidden = !preview.text;
    panel.querySelector("h3").textContent = process ? "Process output" : "Response in progress";
    panel.querySelector("p").textContent = preview.text;
  }
  let busy = false,
    again = false,
    retryDelay = 120;
  async function refresh() {
    if (signal.aborted) return;
    if (busy) {
      again = true;
      return;
    }
    busy = true;
    try {
      const response = await fetch(url, {
        signal,
        headers: { "HX-Target": "workspace" },
      });
      if (!response.ok) { retryDelay = Math.min(5000, Math.max(1000, retryDelay * 2)); again = true; return; }
      const next = new DOMParser()
        .parseFromString(await response.text(), "text/html")
        .querySelector("#snapshot");
      if (!next || signal.aborted) return;
      retryDelay = 120;
      // Keep a partially answered request intact until the user leaves the field.
      if (
        snap.contains(document.activeElement) &&
        document.activeElement.matches("input,textarea,select")
      ) {
        document.activeElement.addEventListener("blur", schedule, {
          once: true,
        });
        return;
      }
      const open = [...snap.querySelectorAll("details[open]")].map(
        (x) => x.id || x.dataset.block,
      );
      const existing = snap.querySelector("#execution-graph");
      const slot = next.querySelector("#execution-graph");
      if (existing && slot && existing.dataset.run === slot.dataset.run)
        slot.replaceWith(existing);
      if (!snap.id) next.removeAttribute("id");
      for (const panel of next.querySelectorAll("[data-value-schema]")) responseFields(panel);
      observer?.unobserve(snap);
      snap.replaceWith(next);
      observer?.observe(next);
      const changedRun = snap.dataset.stream !== next.dataset.stream;
      snap = next;
      if (changedRun) subscribe();
      showPreview();
      for (const d of snap.querySelectorAll("details"))
        if (open.includes(d.id || d.dataset.block)) d.open = true;
      if (existing?.updateEvidence) await existing.updateEvidence();
      else await inspection(root, base);
    } catch (error) {
      retryDelay = Math.min(5000, Math.max(1000, retryDelay * 2));
      again = true;
    } finally {
      busy = false;
      if (again) {
        again = false;
        schedule();
      }
    }
  }
  function schedule() {
    if (signal.aborted || refreshTimer) return;
    refreshTimer = setTimeout(() => {
      refreshTimer = null;
      refresh();
    }, retryDelay);
  }
  function subscribe() {
    source?.close();
    preview = null;
    if (!snap.dataset.stream || signal.aborted) return;
    const events = new EventSource(base + "/events/" + encodeURIComponent(snap.dataset.stream));
    source = events;
    events.addEventListener("preview", event => {
      if (signal.aborted || events !== source) return;
      preview = JSON.parse(event.data);
      showPreview();
    });
    events.addEventListener("snapshot", schedule);
    events.addEventListener("terminal", () => {
      events.close();
      schedule();
    });
    events.addEventListener("reconnect", () => {
      if (!snap.querySelector(".reconnect")) {
        const p = document.createElement("p");
        p.className = "reconnect";
        p.textContent = "Connection interrupted · Reconnecting…";
        snap.prepend(p);
      }
    });
    events.onopen = schedule;
    events.onerror = schedule;
  }
  subscribe();
  return schedule;
}
document.addEventListener("click", (e) => {
  const opener = e.target.closest("[data-session-dialog]");
  if (opener) {
    const dialog = document.getElementById(opener.dataset.sessionDialog);
    if (dialog.id === "new-session") {
      dialog.querySelector("form").reset();
      sessionStep(dialog, "location");
      syncWorkspace(dialog.querySelector("[name=environmentId]"));
    }
    dialog.showModal();
    if (dialog.id === "memory") memoryDialog(dialog, opener);
  }
  if (e.target.matches("[data-close-session]")) e.target.closest("dialog").close();
  if (e.target.matches("[data-next-step]"))
    sessionStep(e.target.closest("dialog"), e.target.dataset.nextStep);
  const b = e.target.closest("[data-confirm]");
  if (b && !confirm(b.dataset.confirm)) e.preventDefault();
});
document.addEventListener("input", (e) => {
  if (e.target.matches("[data-filter]"))
    document
      .querySelectorAll("[data-filter-item]")
      .forEach(
        (n) =>
          (n.hidden = !n.textContent
            .toLowerCase()
            .includes(e.target.value.toLowerCase())),
      );
});
function sessionStep(dialog, step) {
  for (const section of dialog.querySelectorAll("[data-step]")) {
    section.hidden = section.dataset.step !== step;
    if (!section.hidden) section.querySelector("h2").focus();
  }
}
function syncWorkspace(environment) {
  const workspace = environment?.form.elements.workspaceId;
  if (workspace) workspace.disabled = !!environment.value;
}
document.addEventListener("change", async (e) => {
  if (e.target.matches("[data-run-workflow]")) e.target.form.requestSubmit();
  if (e.target.matches("select[name=environmentId]")) syncWorkspace(e.target);
  if (e.target.matches("[data-attachment]")) {
    const f = e.target.files[0];
    if (!f) return;
    if (f.size > 8192) {
      alert("Choose a text file up to 8 KiB.");
      return;
    }
    const form = e.target.form;
    form.elements.name.value = f.name;
    form.elements.text.value = await f.text();
  }
});
document.addEventListener("htmx:afterSwap", (e) => {
  if (e.detail.target.id === "session-switch-list") return;
  init();
  if (e.detail.requestConfig?.elt?.matches(".session-submit")) {
    document.querySelector('.session-submit :is(input[type="text"], textarea)')?.focus({ preventScroll: true });
  }
});
document.addEventListener("htmx:responseError", (e) => {
  const msg = document.createElement("p");
  msg.className = "alert";
  msg.setAttribute("role", "alert");
  msg.textContent = e.detail.xhr.responseText;
  document.querySelector("#workspace").prepend(msg);
});
window.addEventListener("pagehide", () => {
  workspace?.abort();
});
window.addEventListener("pageshow", (e) => {
  if (e.persisted) location.reload();
});
init();
