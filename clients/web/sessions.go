package main

import (
	"net/http"
	"slices"
)

func (p *page) sessionDrawer(r *http.Request) bool {
	return p.Area == "Sessions" && r.Header.Get("HX-Target") == "session-switch-list"
}

func (p *page) sessionPage(number int) {
	const size = 10
	if number < 1 || number > (len(p.Items)+size-1)/size {
		number = 1
	}
	p.PreviousPage = number - 1
	start := (number - 1) * size
	end := min(start+size, len(p.Items))
	if end < len(p.Items) {
		p.NextPage = number + 1
	}
	p.Items = p.Items[start:end]
	for _, item := range p.Items {
		item["needsInput"] = slices.ContainsFunc(p.Pending, func(req M) bool {
			return req["sessionId"] == item["sessionId"]
		})
	}
}

func (p page) CanSwitchWorkflow() bool {
	return p.SharedSessions && p.Session != nil && p.Session["draft"] != true && p.TestTool == nil
}

func (p *page) selectSessionWorkflow(requested string) {
	if !p.CanSwitchWorkflow() {
		return
	}
	name := requested
	if name == "" {
		name = text(p.Session, "workflow")
	}
	for _, workflow := range p.Workflows {
		if text(workflow, "name") == name {
			p.Session["available"] = true
			p.Session["entry"] = workflow["entry"]
			p.Session["selected"] = requested
			return
		}
	}
}

// A newer queued turn can be cancelled while the previous execution is still running.
func (p *page) latestLiveTurn() M {
	for i := len(p.Turns) - 1; i >= 0; i-- {
		turn := p.Turns[i]
		if live(text(turn, "state")) {
			p.Run = text(turn, "runId")
			p.Stream = p.Run
			return turn
		}
	}
	if len(p.Turns) > 0 {
		p.Run = text(p.Turns[len(p.Turns)-1], "runId")
	}
	return nil
}

// The latest execution can finish while an earlier one still needs input.
// Keep the execution lookup for child runs and servers without session IDs.
func (p *page) filterRequests(requests []M) {
	seen := make(map[string]bool)
	var pending []M
	for _, request := range requests {
		seen[text(request, "interactionId")] = true
		if request["state"] == "pending" {
			pending = append(pending, request)
		}
	}
	if p.Session != nil {
		for _, request := range p.Pending {
			if request["sessionId"] == p.Session["sessionId"] && !seen[text(request, "interactionId")] {
				pending = append(pending, request)
			}
		}
	}
	p.Pending = pending
}
