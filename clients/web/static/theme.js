(() => {
  const key = "orux-web-appearance";
  const system = window.matchMedia("(prefers-color-scheme: dark)");
  let preference = "system";
  let toggle;

  function normalisePreference(saved) {
    return saved === "dark" || saved === "light" ? saved : "system";
  }

  try { preference = normalisePreference(localStorage.getItem(key)); } catch {}

  function dark() {
    return preference === "system" ? system.matches : preference === "dark";
  }

  function apply() {
    const enabled = dark();
    document.documentElement.dataset.theme = enabled ? "dark" : "light";
    toggle?.setAttribute("aria-pressed", String(enabled));
  }
  apply();
  system.addEventListener("change", apply);

  window.addEventListener("storage", (event) => {
    if (event.key !== key && event.key !== null) return;
    try {
      if (event.storageArea !== localStorage) return;
      preference = normalisePreference(localStorage.getItem(key));
    } catch {
      return;
    }
    apply();
  });

  document.addEventListener("DOMContentLoaded", () => {
    toggle = document.querySelector("#appearance");
    if (!toggle) return;
    apply();
    toggle.hidden = false;
    toggle.addEventListener("click", () => {
      const nextDark = !dark();
      preference = nextDark === system.matches ? "system" : nextDark ? "dark" : "light";
      try {
        if (preference === "system") localStorage.removeItem(key);
        else localStorage.setItem(key, preference);
      } catch {}

      if (document.startViewTransition &&
          CSS.supports("selector(:active-view-transition-type(theme))") &&
          matchMedia("(prefers-reduced-motion: no-preference)").matches) {
        document.startViewTransition({ update: apply, types: ["theme"] }).ready.catch(() => {});
      } else {
        apply();
      }
    });
  });
})();
