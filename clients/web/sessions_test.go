package main

import (
	"bytes"
	"strings"
	"testing"
)

func TestUnavailableSessionWorkflow(t *testing.T) {
	p := page{
		SharedSessions: true,
		Session:        M{"sessionId": "s", "workflow": "retired"},
		Workflows:      []M{{"name": "available"}},
	}
	p.selectSessionWorkflow("")
	var out bytes.Buffer
	if err := templates.ExecuteTemplate(&out, "sessions", p); err != nil {
		t.Fatal(err)
	}
	if !strings.Contains(out.String(), "Choose a workflow") || strings.Contains(out.String(), "/action/submit") {
		t.Fatal("require an explicit choice before submitting with a retired preference")
	}
}

func TestSessionRequestsIncludeEarlierRuns(t *testing.T) {
	earlier := M{"sessionId": "s", "interactionId": "first", "state": "pending"}
	current := M{"sessionId": "s", "interactionId": "last", "state": "pending"}
	other := M{"sessionId": "other", "interactionId": "third", "state": "pending"}
	p := page{Session: M{"sessionId": "s"}, Pending: []M{earlier, current, other}}
	p.filterRequests([]M{current})
	if len(p.Pending) != 2 || p.Pending[0]["interactionId"] != "last" || p.Pending[1]["interactionId"] != "first" {
		t.Fatal("expected each pending request for this session once")
	}
}

func TestSessionPageBoundaries(t *testing.T) {
	for _, tc := range []struct{ number, first, count, previous, next int }{
		{1, 0, 10, 0, 2}, {2, 10, 1, 1, 0}, {3, 0, 10, 0, 2}, {-1, 0, 10, 0, 2},
	} {
		p := page{}
		for i := range 11 {
			p.Items = append(p.Items, M{"sessionId": i})
		}
		p.sessionPage(tc.number)
		if len(p.Items) != tc.count || p.Items[0]["sessionId"] != tc.first || p.PreviousPage != tc.previous || p.NextPage != tc.next {
			t.Errorf("unexpected sessions or navigation for page %d", tc.number)
		}
	}
}

func TestContinueSessionTargetsCurrentBlocker(t *testing.T) {
	p := page{
		Session: M{"sessionId": "session", "selected": "current"},
		Turns:   []M{{"runId": "uncertain-run", "state": "uncertain"}, {"runId": "later", "state": "queued"}},
		Stream:  "later",
	}
	var out bytes.Buffer
	if err := templates.ExecuteTemplate(&out, "sessions", p); err != nil {
		t.Fatal(err)
	}
	if strings.Contains(out.String(), "Continue session") {
		t.Fatal("offered continuation without a checkout holder")
	}
	p.Session["blockingRunId"] = "uncertain-run"
	out.Reset()
	if err := templates.ExecuteTemplate(&out, "sessions", p); err != nil {
		t.Fatal(err)
	}
	for _, want := range []string{"Continue session", "Queued work can start immediately", `name="runId" value="uncertain-run"`, `name="workflow" value="current"`} {
		if !strings.Contains(out.String(), want) {
			t.Errorf("missing %q in recovery form", want)
		}
	}
}
