import { el } from "./editor.mjs";

export function brainOperator(brain, base, conversationId, call, signal) {
  const contexts = brain.querySelector("#brain-contexts");
  const promises = brain.querySelector("#brain-promises");
  const beliefs = brain.querySelector("#brain-beliefs");

  const busy = new Set();

  function action(section, operation) {
    return async (event) => {
      event?.preventDefault();
      if (busy.has(section)) return;
      busy.add(section);
      const status = section.querySelector("[role=status]");
      try {
        const message = await operation(event);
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

  let contextOffset = 0;
  const contextSize = 32;
  const earlier = contexts.querySelector("[data-previous]");
  const later = contexts.querySelector("[data-next]");
  earlier.onclick = action(contexts, () => showContexts(contextOffset - contextSize));
  later.onclick = action(contexts, () => showContexts(contextOffset + contextSize));

  async function showContexts(start = 0) {
    const items = await call("contexts", { offset: start, limit: contextSize + 1 });
    contextOffset = start;
    earlier.hidden = start === 0;
    later.hidden = items.length <= contextSize;
    items.splice(contextSize);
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
        await call("compact", { contextId: id, expectedRevision: revision });
        await showContexts(contextOffset);
        return retire ? "Context retired." : "Context detail reduced.";
      })));
    return card;
  }

  contexts.ontoggle = action(contexts, async () => {
    if (contexts.open) await showContexts();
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
    await showContexts();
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
      el("p", promise.reviewAt ? `${state} · Review at ${promise.reviewAt}` : state, { class: "muted" }),
    );
    if (promise.eventId) card.append(el("p", "Trigger event " + promise.eventId));
    if (promise.runId) links.append(execution(promise.runId, "Trigger execution"));
    if (reviewState) card.append(el("p", "Review " + reviewState));
    if (record.reconsiderationState) {
      card.append(el("p", "Internal review · " + record.reconsiderationState));
      if (record.reconsiderationRunId) links.append(execution(record.reconsiderationRunId, "Internal review execution"));
    }
    if (record.action) {
      card.append(el("p", "Action · " + record.action.state + " · " + record.action.callId));
    }
    if (observation?.exitCode != null) card.append(el("p", "Exit code " + observation.exitCode));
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
    const unresolved = promise.prediction && !evaluation && state !== "released";
    if (unresolved && ["delivered", "reviewed"].includes(state)
        && !["running", "uncertain"].includes(record.reconsiderationState)) {
      update("Withdraw prediction", "release");
    }
    if (unresolved && observation) {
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

  const beliefForm = beliefs.querySelector("form");
  const newer = beliefs.querySelector("[data-newer]");
  const older = beliefs.querySelector("[data-older]");
  const beliefList = beliefs.querySelector("[data-belief-list]");
  const beliefPageSize = 32;
  let beliefTopic;
  let beliefOffset;

  async function showBeliefs(topic, start = 0) {
    const items = await call("beliefs", { topic, offset: start });
    if (signal.aborted) return;
    beliefTopic = topic;
    beliefOffset = start;
    beliefList.replaceChildren(...items.map((item) => beliefCard(topic, item)));
    if (!items.length) beliefList.append(el("p", "No beliefs on this page."));
    newer.hidden = start === 0;
    older.hidden = items.length < beliefPageSize;
  }

  function beliefCard(topic, { id, run, events, belief, opposed, state }) {
    const card = el("article", null, { class: "item" });
    card.append(
      el("h3", belief ?? "Comparison"),
      el("p", topic + " · " + state),
      el("p", "Evidence · " + events.join(", ")),
    );
    if (opposed.length) card.append(el("p", "Contrary evidence · " + opposed.join(", ")));
    if (run) card.append(execution(run, "Comparison execution"));
    if (state === "candidate") {
      const controls = el("div", null, { class: "tools" });
      for (const [decision, label] of [["approve", "Approve belief"], ["reject", "Reject belief"]]) {
        controls.append(button(beliefs, label, confirmChange(label + "?", async () => {
          await call("review-belief", { topic, id, decision });
          await showBeliefs(topic, beliefOffset);
        })));
      }
      card.append(controls);
    }
    return card;
  }

  for (const control of beliefForm.querySelectorAll("button")) control.disabled = false;
  beliefForm.onsubmit = action(beliefs, async (event) => {
    const { topic, events } = Object.fromEntries(new FormData(beliefForm));
    const compare = event.submitter?.value === "compare";
    if (compare) {
      const ids = events.trim().split(/\s+/).filter(Boolean);
      if (ids.length < 2 || ids.length > 8 || new Set(ids).size !== ids.length) {
        throw Error("Enter two to eight distinct event IDs.");
      }
      await call("consolidate", { topic, events: ids });
    }
    await showBeliefs(topic);
    if (compare) return "Comparison requested. Select Find beliefs to check its progress.";
  });
  newer.onclick = action(beliefs, () => showBeliefs(beliefTopic, beliefOffset - beliefPageSize));
  older.onclick = action(beliefs, () => showBeliefs(beliefTopic, beliefOffset + beliefPageSize));
}
