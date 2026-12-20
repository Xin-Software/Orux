package main

import (
	"context"
	"encoding/json"
	"fmt"
	"net/http"
	"slices"
	"strings"
	"time"

	"github.com/Xin-Software/orux/clients/web/internal/protocol"
)

func (a *app) editorRPC(w http.ResponseWriter, r *http.Request) {
	s, ctx, done, e := a.socket(r)
	if e != nil {
		http.Error(w, e.Error(), 409)
		return
	}
	defer done()
	op := r.PathValue("action")
	m := "workflow/manage/" + op
	switch op {
	case "brain-discovery", "brain-discovery-install", "brain-discovery-activate", "brain-discovery-control",
		"brain-resources", "brain-source", "brain-sources":
		if !slices.Contains(s.Caps.Features, "brain-discovery") {
			http.Error(w, "Discovery is unavailable.", 409)
			return
		}
		m = strings.Replace(op, "-", "/", 1)
	case "brain-template", "brain-profile", "brain-setup", "brain-send", "brain-history", "brain-activate", "brain-disable", "brain-restore",
		"brain-contexts", "brain-limits", "brain-focus", "brain-compact",
		"brain-promises", "brain-evaluate", "brain-release",
		"brain-beliefs", "brain-consolidate", "brain-review-belief":
		if !slices.Contains(s.Caps.Features, "brain-v1") {
			http.Error(w, "Brain is unavailable.", 409)
			return
		}
		m = strings.Replace(op, "-", "/", 1)
	case "memory-save", "memory-search", "memory-forget":
		if !slices.Contains(s.Caps.Features, "operator-memory") {
			http.Error(w, "Operator memory is unavailable.", 409)
			return
		}
		m = strings.Replace(op, "-", "/", 1)
	case "occurrences":
		m = "execution/occurrences"
	case "topology":
		m = "execution/topology"
		if !slices.Contains(s.Caps.Features, "execution-topology") {
			http.Error(w, "This server does not advertise pinned execution topology.", 409)
			return
		}
	case "models":
		m = "models/list"
	case "type-dependencies", "type-list", "type-validate", "type-register", "type-retire":
		m = strings.Replace(op, "-", "/", 1)
	case "bindings", "contracts", "get", "list", "save", "check", "try", "publish", "revision":
		if !slices.Contains(s.Caps.Features, "workflow-authoring") {
			http.Error(w, "Workflow authoring requires a compatible server.", 403)
			return
		}
	default:
		http.NotFound(w, r)
		return
	}
	var p json.RawMessage
	if e = json.NewDecoder(r.Body).Decode(&p); e != nil {
		http.Error(w, "Invalid request", 400)
		return
	}
	var out json.RawMessage
	if e = s.Call(ctx, m, p, &out); e != nil {
		http.Error(w, e.Error(), 409)
		return
	}
	w.Header().Set("Content-Type", "application/json")
	w.Write(out)
}

var streams = make(chan struct{}, 16)

func (a *app) events(w http.ResponseWriter, r *http.Request) {
	id := r.PathValue("run")
	if !identifier.MatchString(id) {
		http.Error(w, "Invalid execution", 400)
		return
	}
	c, scope, e := a.client(r)
	if e != nil {
		http.Error(w, e.Error(), 409)
		return
	}
	ctx, cancel := context.WithCancel(r.Context())
	stop := context.AfterFunc(scope, cancel)
	defer stop()
	defer cancel()
	select {
	case streams <- struct{}{}:
		defer func() { <-streams }()
	default:
		http.Error(w, "Close an unused execution tab", 429)
		return
	}

	w.Header().Set("Content-Type", "text/event-stream")
	ctl := http.NewResponseController(w)
	send := func(event string, seq int64) error {
		ctl.SetWriteDeadline(time.Now().Add(5 * time.Second))
		if _, e := fmt.Fprintf(w, "id: %d\nevent: %s\ndata: {}\n\n", seq, event); e != nil {
			return e
		}
		return ctl.Flush()
	}
	// Reconnection always reconciles current records. Only invalidations
	// and explicitly public response previews cross this boundary.
	err := c.Follow(ctx, id, func(event protocol.Event) error {
		if event.Kind == "assistant.preview" || event.Kind == "process.preview" {
			data, err := json.Marshal(map[string]string{
				"text": event.Text, "kind": event.Kind, "invocationId": event.InvocationID,
			})
			if err != nil {
				return err
			}
			ctl.SetWriteDeadline(time.Now().Add(5 * time.Second))
			if _, err = fmt.Fprintf(w, "event: preview\ndata: %s\n\n", data); err != nil {
				return err
			}
			return ctl.Flush()
		}
		revision := event.Revision
		if event.Terminal() {
			return send("terminal", revision)
		}
		return send("snapshot", revision)
	})
	if err != nil && ctx.Err() == nil {
		send("reconnect", 0)
	}
}
