import { el } from "./editor.mjs";

export function brainOperator(brain, base, conversationId, call, signal) {
  const contexts = brain.querySelector("#brain-contexts");
  const promises = brain.querySelector("#brain-promises");

  const busy = new Set();

  function action(section, operation) {
    return async (event) => {
      event?.preventDefault();
      if (busy.has(section)) return;
      busy.add(section);
      const status = section.querySelector("[role=status]");
      try {
        const message = await operation();
        if (!signal.aborted) status.textContent = message ?? "";
      } catch (error) {
        if (!signal.aborted) status.textContent = error.message;
      } finally {
        busy.delete(section);
      }
    };
  }

  function button(section, text, operation) {
    const control = el("button", text, { type: "button" });
    control.onclick = action(section, async () => {
      control.disabled = true;
      try {
        return await operation();
      } finally {
        control.disabled = false;
      }
    });
    return control;
  }

  function confirmChange(message, operation) {
    return () => confirm(message) ? operation() : undefined;
  }

  const focus = contexts.querySelector("[data-focus]");
  const limits = contexts.querySelector("[data-limits]");
  const choices = focus.elements.contextId;
  const contextList = contexts.querySelector("[data-context-list]");
  let available = [];

  function showContexts(items) {
    if (signal.aborted) return;
    available = items.filter(({ id }) => !id.includes(" "));
    const previous = choices.value;
    choices.replaceChildren(...available.map(({ id, objective }) =>
      el("option", objective + " · " + id, { value: id })));
    if (available.some(({ id }) => id === previous)) choices.value = previous;
    focus.hidden = !available.length;
    limits.hidden = false;
    contextList.replaceChildren(...items.map(contextCard));
    if (!items.length) contextList.append(el("p", "No working contexts."));
  }

  function contextCard({ id, objective, level, revision, detailBytes, cue }) {
    const card = el("article", null, { class: "item" });
    card.append(
      el("h3", objective),
      el("p", `${id} · ${level} · Revision ${revision} · ${detailBytes} bytes`, { class: "muted" }),
    );
    if (cue) card.append(el("p", cue, { class: "literal" }));
    const retire = level === "condensed";
    if (id.includes(" ")) return card;
    card.append(button(contexts, retire ? "Retire context" : "Reduce detail",
      confirmChange(retire ? "Retire this context?" : "Reduce the retained detail in this context?", async () => {
        showContexts(await call("compact", { contextId: id, expectedRevision: revision }));
        return retire ? "Context retired." : "Context detail reduced.";
      })));
    return card;
  }

  contexts.ontoggle = action(contexts, async () => {
    if (contexts.open) showContexts(await call("contexts"));
  });
  if (contexts.open) contexts.ontoggle();
  focus.onsubmit = action(contexts, async () => {
    const selected = available.find(({ id }) => id === choices.value);
    if (!selected) return;
    await call("focus", { conversationId, contextId: selected.id, objective: selected.objective });
    return "Context selected for this conversation.";
  });
  limits.onsubmit = action(contexts, async () => {
    if (!confirm("Apply these limits? The server can reduce or retire contexts to fit.")) return;
    await call("limits", {
      contexts: limits.elements.contexts.valueAsNumber,
      detailBytes: limits.elements.detailBytes.valueAsNumber,
    });
    showContexts(await call("contexts"));
    return "Limits applied.";
  });

  const promiseList = promises.querySelector("[data-promise-list]");
  const previousPage = promises.querySelector("[data-previous]");
  const nextPage = promises.querySelector("[data-next]");
  const pageSize = 100;
  let offset = 0;

  async function showPromises(start = offset) {
    const items = await call("promises", { offset: start });
    if (signal.aborted) return;
    offset = start;
    promiseList.replaceChildren(...items.map(promiseCard));
    if (!items.length) promiseList.append(el("p", "No promises on this page."));
    previousPage.hidden = offset === 0;
    nextPage.hidden = items.length < pageSize;
  }

  function execution(id, label) {
    return el("a", label, { href: base + "/executions?id=" + encodeURIComponent(id) });
  }

  function promiseCard(record) {
    const { id, conversationId, sourceRunId, reviewRunId, reviewState, delivery,
      promise, state, observation, evaluation } = record;
    const card = el("article", null, { class: "item" });
    const links = el("div", null, { class: "tools" });
    if (!conversationId.includes(" ")) {
      links.append(el("a", "Original conversation", {
        href: base + "/brain?id=" + encodeURIComponent(conversationId),
      }));
    }
    links.append(execution(sourceRunId, "Source execution"));
    if (reviewRunId) links.append(execution(reviewRunId, "Review execution"));
    card.append(
      el("h3", promise.objective),
      el("p", promise.criteria, { class: "literal" }),
      el("p", `${state} · Review at ${promise.reviewAt}`, { class: "muted" }),
    );
    if (promise.eventId) card.append(el("p", "Trigger event " + promise.eventId));
    if (promise.runId) links.append(execution(promise.runId, "Trigger execution"));
    if (reviewState) card.append(el("p", "Review " + reviewState));
    if (delivery) card.append(el("p", "Delivery receipt " + delivery));
    if (promise.prediction) {
      card.append(el("p", `Prediction · ${promise.prediction} (${promise.confidence}% confidence)`));
    }
    card.append(el("p", observation ? "Observation · " +
      (observation.message ?? observation.state ?? "Recorded") : "No observation"));
    if (observation?.runId) links.append(execution(observation.runId, "Observation execution"));
    if (evaluation) card.append(el("p", "Evaluation · " + evaluation));
    card.append(links);

    const controls = el("div", null, { class: "tools" });
    function update(label, command, data) {
      controls.append(button(promises, label, confirmChange(label + "?", async () => {
        await call(command, { id, ...data });
        await showPromises();
      })));
    }
    if (state === "open" || (state === "queued" && reviewState && !["running", "uncertain"].includes(reviewState))) {
      update("Release promise", "release");
    }
    if (promise.prediction && observation && !evaluation) {
      update("Confirm prediction", "evaluate", { outcome: "confirmed" });
      update("Contradict prediction", "evaluate", { outcome: "contradicted" });
    }
    if (controls.childElementCount) card.append(controls);
    return card;
  }

  promises.ontoggle = action(promises, async () => {
    if (promises.open) await showPromises();
  });
  if (promises.open) promises.ontoggle();
  previousPage.onclick = action(promises, () => showPromises(offset - pageSize));
  nextPage.onclick = action(promises, () => showPromises(offset + pageSize));
}
