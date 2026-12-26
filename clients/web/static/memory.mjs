import { el, rpc } from "./editor.mjs";

export function memoryDialog(dialog, opener) {
  const root = dialog.closest("#workspace");
  const base = root.dataset.base;
  const edit = dialog.querySelector("[data-edit]");
  const note = edit.querySelector("textarea");
  const search = dialog.querySelector("[data-search]");
  const query = search.querySelector("input");
  const results = dialog.querySelector("[data-results]");
  const alert = dialog.querySelector("[role=alert]");
  const composer = root.querySelector(
    '.session-submit :is(textarea[name=prompt], input.compact-field[type=text], textarea.compact-field)',
  );
  let source;
  const offsets = [0];
  let phrase = "";
  const controls = () => dialog.querySelectorAll("button:not([data-close-session]), input, textarea");
  const active = () => dialog.open && dialog.onclose === close;
  function close() {
    dialog.onclose = null;
    results.replaceChildren();
    note.value = "";
    query.value = "";
    alert.textContent = "";
  }
  dialog.onclose = close;

  async function perform(action) {
    alert.textContent = "";
    for (const control of controls()) control.disabled = true;
    try {
      await action();
    } catch (error) {
      if (active()) alert.textContent = error.message;
    } finally {
      if (active()) {
        for (const control of controls()) control.disabled = false;
        if (!edit.hidden) note.focus();
      }
    }
  }
  function showEditor(memory) {
    source = memory;
    edit.hidden = !memory;
    search.hidden = results.hidden = !!memory;
    note.value = memory?.text ?? "";
    if (memory) note.focus();
  }
  function button(label, click) {
    const item = el("button", label, { type: "button" });
    item.onclick = click;
    return item;
  }
  function card(memory) {
    const { runId, revision, text } = memory;
    const article = el("article", null, { class: "panelbox" });
    article.append(
      el("a", "Source execution", { href: base + "/executions?id=" + encodeURIComponent(runId) }),
      el("p", text, { class: "literal" }),
      button("Edit", () => showEditor(memory)),
    );
    if (composer) {
      article.append(button("Insert into message", () => perform(async () => {
        const { items } = await rpc(base, "memory-search", { runId });
        if (!active()) return;
        if (items[0]?.revision !== revision) {
          await list();
          throw Error("This memory changed. Review the current results before inserting it.");
        }
        composer.setRangeText(text, composer.selectionStart, composer.selectionEnd, "end");
        composer.dispatchEvent(new Event("change", { bubbles: true }));
        dialog.close();
        composer.focus();
      })));
    }
    article.append(button("Forget", () => {
      if (!confirm("Forget this memory and its revisions? Session and execution records will remain.")) return;
      perform(async () => {
        const saved = await rpc(base, "memory-forget", { runId, expectedRevision: revision });
        await refresh(saved);
      });
    }));
    return article;
  }
  async function list(start = 0) {
    const { items: matches, nextOffset } = await rpc(base, "memory-search", {
      query: phrase, offset: start,
    });
    if (!active()) return;
    const index = offsets.indexOf(start);
    if (index < 0) offsets.push(start);
    else offsets.length = index + 1;
    showEditor(null);
    results.replaceChildren(...matches.map(card));
    if (!matches.length) results.append(el("p", "No matching memories."));
    if (start) results.append(button("Previous", () => perform(() => list(offsets.at(-2)))));
    if (nextOffset != null) results.append(button("Next", () => perform(() => list(nextOffset))));
  }
  async function refresh(saved) {
    if (!active()) return;
    for (const control of root.querySelectorAll(".remember"))
      if (control.dataset.source === saved.runId) control.dataset.revision = saved.revision;
    phrase = query.value = "";
    showEditor(null);
    results.replaceChildren();
    await list();
  }
  edit.onsubmit = (event) => {
    event.preventDefault();
    perform(async () => {
      const saved = await rpc(base, "memory-save", {
        runId: source.runId, expectedRevision: source.revision, text: note.value,
      });
      await refresh(saved);
    });
  };
  edit.querySelector("[data-cancel]").onclick = () => perform(() => list(offsets.at(-1)));
  search.onsubmit = (event) => {
    event.preventDefault();
    phrase = query.value;
    perform(() => list());
  };
  showEditor(null);
  perform(async () => {
    const runId = opener.dataset.source;
    if (!runId) return list();
    const { items: [existing] } = await rpc(base, "memory-search", { runId });
    if (active()) showEditor(existing ?? {
      runId, revision: Number(opener.dataset.revision),
      text: opener.closest(".session-prompt").querySelector(".literal").textContent,
    });
  });
}
