const revision = document.querySelector('meta[name="orux-web-dev-revision"]')?.content;
if (revision) {
  const events = new EventSource("/__dev/events");
  events.onmessage = (event) => {
    if (event.data !== revision) {
      events.close();
      location.reload();
    }
  };
  // EventSource reconnects after Air restarts the application.
  addEventListener("pagehide", () => events.close(), { once: true });
}
