const revision = document.querySelector('meta[name="orux-web-dev-revision"]')?.content;
if (revision) {
  let events;
  const close = () => {
    events?.close();
    events = undefined;
  };
  const connect = () => {
    if (events) return;
    events = new EventSource("/__dev/events");
    events.onmessage = (event) => {
      if (event.data !== revision) {
        close();
        location.reload();
      }
    };
  };
  // EventSource reconnects after Air restarts the application.
  connect();
  addEventListener("pagehide", close);
  // Restoring a cached page does not run this module again.
  addEventListener("pageshow", (event) => {
    if (event.persisted) connect();
  });
}
