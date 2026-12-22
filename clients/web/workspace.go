package main

import (
	"encoding/json"
	"net/http"
	"net/url"
	"slices"
	"strconv"
	"strings"
)

func (a *app) workspace(w http.ResponseWriter, r *http.Request) {
	area := r.PathValue("area")
	if area == "conversations" { // Support bookmarks from v0.4.0.
		area = "sessions"
	}
	p := a.page(strings.Title(area))
	s, ctx, done, e := a.socket(r)
	if e != nil {
		p.Error = e.Error()
		render(w, r, p)
		return
	}
	defer done()
	p.Connected = true
	p.Brain = slices.Contains(s.Caps.Features, "brain-v1")
	p.BrainProfiles = slices.Contains(s.Caps.Features, "brain-profiles")
	p.BrainCallables = slices.Contains(s.Caps.Features, "brain-callables")
	p.BrainSetupDiscovery = slices.Contains(s.Caps.Features, "brain-setup-discovery")
	p.BrainDiscovery = slices.Contains(s.Caps.Features, "brain-discovery")
	p.ContextStructure = s.Caps.ContextStructure
	p.Author = slices.Contains(s.Caps.Features, "workflow-authoring")
	call := func(method string, params, out any) {
		if p.Error == "" {
			if e := s.Call(ctx, method, params, out); e != nil {
				p.Error = e.Error()
			}
		}
	}
	q := r.URL.Query()
	var interactions []M
	call("interaction/list", nil, &interactions)
	for _, i := range interactions {
		if i["state"] == "pending" {
			p.Pending = append(p.Pending, i)
		}
	}
	p.PendingCount = len(p.Pending)
	id := q.Get("id")
	switch area {
	case "workflows":
		call("workflow/list", nil, &p.Workflows)
		if p.Author {
			var cat struct{ Workflows []string }
			call("workflow/manage/list", nil, &cat)
			for _, n := range cat.Workflows {
				p.Items = append(p.Items, M{"name": n})
			}
			p.Editor = q.Has("id")
			p.Heading = id
		} else {
			p.Items = p.Workflows
		}
		for _, workflow := range p.Items {
			name := text(workflow, "name")
			if p.Error != "" {
				break
			}
			if name == "" {
				continue
			}
			var recent struct {
				Items      []M
				NextCursor string
			}
			call("execution/list", M{"limit": 3, "workflow": name}, &recent)
			if p.Error != "" {
				break
			}
			workflow["executionsLoaded"] = true
			workflow["recentExecutions"] = recent.Items
			workflow["hasMoreExecutions"] = recent.NextCursor != ""
		}
	case "brain":
		if !p.Brain {
			http.NotFound(w, r)
			return
		}
		p.Heading = id
		p.OperatorMemory = slices.Contains(s.Caps.Features, "operator-memory")
		call("brain/status", M{}, &p.Detail)
		if p.BrainProfiles {
			call("brain/profiles", M{}, &p.Environments)
		}
	case "sessions":
		p.OperatorMemory = slices.Contains(s.Caps.Features, "operator-memory")
		p.SharedSessions = slices.Contains(s.Caps.Features, "shared-sessions")
		if id == "" && q.Get("tool") == "" {
			p.Archived = q.Get("archived") == "true"
			call("session/list", M{"archived": p.Archived}, &p.Items)
			number, _ := strconv.Atoi(q.Get("page"))
			p.sessionPage(number)
			if p.sessionDrawer(r) {
				p.Session = M{"sessionId": q.Get("current")}
				render(w, r, p)
				return
			}
		}
		if id == "" && (slices.Contains(s.Caps.Features, "session-workspaces") || slices.Contains(s.Caps.Features, "execution-environments")) {
			var resources []M
			call("resource/list", nil, &resources)
			for _, resource := range resources {
				if text(resource, "type") == "environment" {
					p.Environments = append(p.Environments, resource)
				}
				if text(resource, "type") == "workspace" {
					p.Workspaces = append(p.Workspaces, resource)
				}
			}
		}
		call("workflow/list", nil, &p.Workflows)
		if id != "" {
			args := M{"sessionId": id}
			call("session/get", args, &p.Session)
			p.selectSessionWorkflow(q.Get("workflow"))
			call("session/transcript", args, &p.Turns)
			for _, turn := range p.Turns {
				// Typed text arrives as a JSON string. Keep structured inputs and plain text intact.
				prompt := text(turn, "prompt")
				var message string
				if strings.HasPrefix(prompt, `"`) && json.Unmarshal([]byte(prompt), &message) == nil {
					turn["prompt"] = message
				}
				activity, _ := turn["activity"].([]any)
				var actions []string
				for _, entry := range activity {
					label, ok := entry.(string)
					if !ok {
						continue
					}
					kind, tool, _ := strings.Cut(label, " ")
					if tool == "shell" && turn["shellCalls"] != nil {
						continue
					}
					switch kind {
					case "tool.started":
						if tool != "" {
							actions = append(actions, "Started "+tool)
						}
					case "tool.completed":
						if tool != "" {
							actions = append(actions, "Completed "+tool)
						}
					case "tool.failed":
						if tool != "" {
							actions = append(actions, "Failed "+tool)
						}
					case "tool.proposed":
						if tool != "" {
							actions = append(actions, "Awaiting approval for "+tool)
						}
					}
				}
				if len(actions) > 0 {
					turn["actions"] = actions
					turn["lastAction"] = actions[len(actions)-1]
				}
			}
			if turn := p.latestLiveTurn(); turn != nil && p.SharedSessions {
				var run M
				call("run/get", M{"runId": p.Stream}, &run)
				turn["checkout"] = run["checkout"]
			}
		}
		test := q.Get("tool")
		if test != "" && (id == "" || text(p.Session, "workflow") == "tool-test") &&
			slices.Contains(s.Caps.Features, "registered-tools") {
			var tools []M
			call("tool/list", nil, &tools)
			for _, tool := range tools {
				if text(tool, "id") == test {
					p.TestTool = tool
					break
				}
			}
			if p.TestTool == nil && p.Error == "" {
				p.Error = "This tool is unavailable. Choose a tool from Resources"
			}
		}
	case "executions":
		var executions struct {
			Items      []M
			NextCursor string
		}
		listArgs := M{}
		if after := q.Get("after"); after != "" {
			listArgs["after"] = after
		}
		if workflow := q.Get("workflow"); workflow != "" {
			listArgs["workflow"] = workflow
			p.Filter = workflow
		}
		call("execution/list", listArgs, &executions)
		p.ExecutionCursor = executions.NextCursor
		p.Items = executions.Items
		if id != "" {
			args := M{"runId": id}
			call("execution/detail", M{"executionId": id}, &p.Detail)
			var occurrences struct {
				Items      []M
				NextCursor string
			}
			recordArgs := M{"executionId": id}
			if after := q.Get("occurrencesAfter"); after != "" {
				recordArgs["after"] = after
			}
			call("execution/occurrences", recordArgs, &occurrences)
			p.Visits = occurrences.Items
			p.RecordCursor = occurrences.NextCursor
			if occurrence := q.Get("occurrence"); occurrence != "" {
				var selected M
				call("execution/occurrence", M{"executionId": id, "occurrenceId": occurrence}, &selected)
				ports := []struct{ direction, id string }{{"input", "input"}, {"input", "operand"}}
				if text(selected, "resultCase") == "failure" || text(selected, "resultCase") == "cancelled" {
					ports = append(ports, struct{ direction, id string }{"output", "operational"})
				} else if outcomes, ok := selected["outcomes"].([]any); ok {
					for _, outcome := range outcomes {
						if port, ok := outcome.(string); ok {
							ports = append(ports, struct{ direction, id string }{"output", port})
						}
					}
				}
				for _, port := range ports {
					var evidence M
					call("execution/value-evidence", M{"executionId": id, "occurrenceId": occurrence, "direction": port.direction, "portId": port.id}, &evidence)
					p.ValueEvidence = append(p.ValueEvidence, evidence)
				}
			}
			var tools struct {
				Items      []M
				NextCursor string
			}
			toolArgs := M{"executionId": id}
			if after := q.Get("toolsAfter"); after != "" {
				toolArgs["after"] = after
			}
			call("execution/tools", toolArgs, &tools)
			p.Tools = tools.Items
			if invocation := q.Get("toolInvocation"); invocation != "" {
				call("execution/tool-evidence", M{"executionId": id, "invocationId": invocation}, &p.ToolEvidence)
			}
			p.ToolCursor = tools.NextCursor
			var children struct {
				Items      []M
				NextCursor string
			}
			childArgs := M{"executionId": id}
			if after := q.Get("childrenAfter"); after != "" {
				childArgs["after"] = after
			}
			call("execution/children", childArgs, &children)
			p.Children = children.Items
			p.ChildCursor = children.NextCursor
			call("usage/get", args, &p.Usage)
			p.Run = id
			if slices.Contains(s.Caps.Features, "tool-artifacts") {
				call("execution/artifacts", args, &p.Artifacts)
				if artifact := q.Get("artifact"); artifact != "" {
					offset, _ := strconv.Atoi(q.Get("offset"))
					call("execution/artifact", M{"runId": id, "artifactId": artifact, "offset": offset}, &p.Artifact)
					p.NextOffset = offset + 4096
				}
			}
			p.PromptSupport = slices.Contains(s.Caps.Features, "model-evidence")
			if p.PromptSupport {
				var models struct {
					Items      []M
					NextCursor string
				}
				modelArgs := M{"executionId": id}
				if after := q.Get("modelsAfter"); after != "" {
					modelArgs["after"] = after
				}
				call("execution/models", modelArgs, &models)
				p.ModelCalls = models.Items
				p.ModelCursor = models.NextCursor
				if p.Attempt = q.Get("attempt"); p.Attempt != "" {
					for _, direction := range []string{"request", "response"} {
						var evidence M
						call("execution/model-evidence", M{"executionId": id, "invocationId": p.Attempt, "direction": direction}, &evidence)
						p.ModelEvidence = append(p.ModelEvidence, evidence)
					}
				}
			}
			if live(text(p.Detail, "status")) {
				p.Stream = id
			}
		}
	case "interactions":
	case "resources":
		p.ValueSchemas = slices.Contains(s.Caps.Features, "value-schemas-v1")
		call("resource/list", nil, &p.Items)
		if slices.Contains(s.Caps.Features, "registered-tools") {
			var tools []M
			call("tool/list", nil, &tools)
			for _, item := range p.Items {
				if text(item, "type") == "environment" {
					p.Environments = append(p.Environments, item)
				}
				if text(item, "type") == "workspace" {
					p.Workspaces = append(p.Workspaces, item)
				}
				for _, tool := range tools {
					if text(tool, "type") == text(item, "type") && text(tool, "revision") == text(item, "revision") {
						caps, _ := tool["capabilities"].(map[string]any)
						if caps != nil && text(caps, "name") == text(item, "id") {
							item["testBinding"] = text(tool, "id")
							item["capabilities"] = caps
							break
						}
					}
				}
			}
		}
		if p.Author {
			var catalog struct {
				Blocks []struct {
					Kind            string
					Inputs, Outputs []string
				}
			}
			call("workflow/manage/list", nil, &catalog)
			for _, b := range catalog.Blocks {
				p.Items = append(p.Items, M{"type": "activity", "id": b.Kind, "description": strings.Join(b.Inputs, ", ") + " → " + strings.Join(b.Outputs, ", ")})
			}
		}
		kind := q.Get("type")
		if kind == "" && id != "" {
			kind = "provider"
		} // Existing model discovery bookmarks.
		admin := localAdmin(p.Profiles[p.ID])
		p.EnvironmentSetup.Local = admin != nil
		p.selectResourceType(kind)
		if p.ResourceType == "environment" && p.EnvironmentSetup.Local {
			p.loadEnvironments(r, admin)
		}
		if p.ResourceType == "provider" {
			p.loadProviders(r)
		}
		if p.ResourceType == "type" {
			call("type/list", nil, &p.Items)
			for _, item := range p.Items {
				item["capabilities"] = item["schema"]
			}
		}
		if p.ResourceType == "provider" && id != "" {
			call("models/list", M{"provider": id}, &p.Detail)
		}
	default:
		http.NotFound(w, r)
		return
	}
	if area == "executions" || p.Session != nil {
		var requests []M
		if p.Run != "" {
			call("interaction/list", M{"runId": p.Run}, &requests)
		}
		p.filterRequests(requests)
	}
	render(w, r, p)
}

func live(s string) bool {
	return !slices.Contains([]string{"completed", "failed", "cancelled", "interrupted", "uncertain"}, s)
}
func (a *app) action(w http.ResponseWriter, r *http.Request) {
	s, ctx, done, e := a.socket(r)
	if e != nil {
		http.Error(w, e.Error(), 409)
		return
	}
	defer done()
	v := r.PostFormValue
	id := v("id")
	args := M{"sessionId": id}
	dest := "sessions?id=" + url.QueryEscape(id)
	method := r.PathValue("action")
	var result M
	switch method {
	case "start", "tool-test":
		args = M{}
		if method == "tool-test" {
			method = "workflow/manage/tool-test-session"
			args["tool"] = v("tool")
		} else {
			method = "session/start"
			// An omitted workflow asks the server to use its default.
			if w := v("workflow"); w != "" || slices.Contains(s.Caps.Features, "shared-sessions") {
				args["workflow"] = w
			}
		}
		if env := v("environmentId"); env != "" {
			args["environmentId"] = env
		} else if workspace := v("workspaceId"); workspace != "" {
			args["workspaceId"] = workspace
		}
	case "rename":
		method = "session/rename"
		args["title"] = v("title")
	case "archive":
		method = "session/archive"
		args["archived"] = v("archive") == "true"
		dest = "sessions"
	case "attach":
		method = "session/attach"
		args["name"] = v("name")
		args["text"] = v("text")
	case "continue":
		method = "session/continue"
		args["runId"] = v("runId")
		if workflow := v("workflow"); workflow != "" {
			dest += "&workflow=" + url.QueryEscape(workflow)
		}
	case "submit":
		method = "run/submit"
		args["idempotencyKey"] = v("key")
		if workflow := v("workflow"); workflow != "" {
			args["workflow"] = workflow
			dest += "&workflow=" + url.QueryEscape(workflow)
		}
		if v("typedValue") != "" {
			args["input"] = M{"value": json.RawMessage(v("typedValue"))}
		} else if v("prompt") != "" {
			args["input"] = M{"value": v("prompt")}
		}
	case "cancel":
		method = "run/cancel"
		args = M{"runId": id}
		dest = "executions?id=" + url.QueryEscape(id)
	case "respond":
		method = "interaction/respond"
		rev, _ := strconv.Atoi(v("revision"))
		var val any = v("answer")
		if v("typedValue") != "" {
			val = json.RawMessage(v("typedValue"))
		} else if v("kind") == "structured" {
			val = M{"answer": val}
		}
		args = M{"interactionId": id, "expectedRevision": rev, "idempotencyKey": v("key"), "response": val}
		dest = "interactions"
		if session := v("session"); identifier.MatchString(session) {
			dest = "sessions?id=" + url.QueryEscape(session)
			if workflow := v("workflow"); workflow != "" {
				dest += "&workflow=" + url.QueryEscape(workflow)
			}
		} else if execution := v("execution"); identifier.MatchString(execution) {
			dest = "executions?id=" + url.QueryEscape(execution)
		}
	default:
		http.NotFound(w, r)
		return
	}
	if e = s.Call(ctx, method, args, &result); e != nil {
		http.Error(w, e.Error(), 422)
		return
	}
	base := "/s/" + r.PathValue("server") + "/"
	if method == "session/start" {
		dest = "sessions?id=" + url.QueryEscape(text(result, "sessionId"))
	}
	if method == "workflow/manage/tool-test-session" {
		dest = "sessions?id=" + url.QueryEscape(text(result, "sessionId")) + "&tool=" + url.QueryEscape(v("tool"))
	}
	http.Redirect(w, r, base+dest, 303)
}
