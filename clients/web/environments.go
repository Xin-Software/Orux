package main

import (
	"context"
	"encoding/json"
	"net/http"
	"net/url"
	"path/filepath"
	"regexp"
	"strconv"
	"strings"
	"time"
)

var environmentName = regexp.MustCompile(`^[a-z][a-z0-9_-]{0,47}$`)

type environmentSetup struct {
	Local           bool
	Editing         string
	Projects        []string
	Variables       map[string]map[string]bool
	Notice, Problem string
}

func (p *page) loadEnvironments(r *http.Request, admin adminCommand) {
	p.environmentStatus(r.URL.Query())
	if len(p.Workspaces) == 0 && len(p.Items) == 0 {
		return
	}
	ctx, cancel := context.WithTimeout(r.Context(), 10*time.Second)
	defer cancel()
	data, err := admin.command(ctx, "environment", "list").Output()
	var registry struct {
		Projects  map[string]json.RawMessage
		Variables map[string]map[string]bool
	}
	if err != nil || json.Unmarshal(data, &registry) != nil {
		p.EnvironmentSetup.Problem = "Cannot list projects or environment variables. Check the local server installation."
		return
	}
	p.EnvironmentSetup.Variables = registry.Variables
	for _, workspace := range p.Workspaces {
		id := text(workspace, "id")
		if _, registered := registry.Projects[id]; registered {
			p.EnvironmentSetup.Projects = append(p.EnvironmentSetup.Projects, id)
		}
	}
}

func (p *page) environmentStatus(q url.Values) {
	setup := &p.EnvironmentSetup
	switch q.Get("environmentStatus") {
	case "variable":
		setup.Editing = q.Get("name")
		setup.Notice = "Orux updated the variables. The next command will use the new settings."
	case "variable-error":
		setup.Problem = "Cannot update this variable. Check the environment, reserved names and size limit."
	case "github-network":
		setup.Problem = "GitHub CLI authentication requires outbound network access."
	case "invalid":
		setup.Problem = "Check the name, absolute home path, workspace access and timeout."
	case "failed":
		setup.Problem = "Registration failed. Use a unique name and an existing, dedicated directory. Check the directory permissions and workspace registration."
	case "saved":
		name := q.Get("name")
		for _, item := range p.Environments {
			if text(item, "id") == name {
				setup.Notice = "The environment is available. Select it when you create a session."
				return
			}
		}
		setup.Problem = "Orux saved the environment, but this connection cannot use it. Check access.grants and the execution runtime."
	}
}

func (a *app) saveEnvironment(w http.ResponseWriter, r *http.Request) {
	p := a.page("Resources")
	admin := localAdmin(p.Profiles[p.ID])
	if p.ID != r.PathValue("server") || admin == nil {
		http.Error(w, "Select the local workstation first.", http.StatusForbidden)
		return
	}
	v := r.PostFormValue
	name, home := strings.TrimSpace(v("name")), strings.TrimSpace(v("home"))
	timeout, err := strconv.Atoi(v("timeout"))
	workspace, access := v("workspace"), v("access")
	dest := p.Base + "/resources?type=environment&environmentStatus="
	if !environmentName.MatchString(name) || !filepath.IsAbs(home) || filepath.Clean(home) != home ||
		err != nil || timeout < 1 || timeout > 600 ||
		(workspace != "" && (!environmentName.MatchString(workspace) || (access != "read" && access != "write"))) {
		http.Redirect(w, r, dest+"invalid", http.StatusSeeOther)
		return
	}
	args := []string{"environment", "register", name, home}
	if workspace != "" {
		args = append(args, workspace, access)
	}
	args = append(args, "--timeout="+strconv.Itoa(timeout), "--grant-environment")
	if v("inheritGuidance") == "yes" {
		args = append(args, "--inherit-guidance")
	}
	if v("inheritGitHubAuth") == "yes" {
		if v("allowNetwork") != "yes" {
			http.Redirect(w, r, dest+"github-network", http.StatusSeeOther)
			return
		}
		args = append(args, "--inherit-github-auth")
	}
	if v("allowNetwork") == "yes" {
		args = append(args, "--allow-network")
	}
	ctx, cancel := context.WithTimeout(r.Context(), 30*time.Second)
	defer cancel()
	if err := admin.command(ctx, args...).Run(); err != nil {
		http.Redirect(w, r, dest+"failed", http.StatusSeeOther)
		return
	}
	http.Redirect(w, r, dest+"saved&name="+url.QueryEscape(name), http.StatusSeeOther)
}

var variableName = regexp.MustCompile(`^[A-Z_][A-Z0-9_]{0,127}$`)

func (a *app) saveVariable(w http.ResponseWriter, r *http.Request) {
	p := a.page("Resources")
	admin := localAdmin(p.Profiles[p.ID])
	if p.ID != r.PathValue("server") || admin == nil {
		http.Error(w, "Select the local workstation first.", http.StatusForbidden)
		return
	}
	dest := p.Base + "/resources?type=environment&environmentStatus="
	action, name, key := r.PostFormValue("action"), r.PostFormValue("name"), r.PostFormValue("key")
	if !environmentName.MatchString(name) || !variableName.MatchString(key) || (action != "set" && action != "unset") {
		http.Redirect(w, r, dest+"variable-error", http.StatusSeeOther)
		return
	}
	args := []string{"environment", action, name, key}
	if action == "set" && r.PostFormValue("sensitive") == "yes" {
		args = append(args, "--sensitive")
	}
	ctx, cancel := context.WithTimeout(r.Context(), 30*time.Second)
	defer cancel()
	cmd := admin.command(ctx, args...)
	if action == "set" {
		// HTML forms send textarea line breaks as CRLF.
		cmd.Stdin = strings.NewReader(strings.ReplaceAll(r.PostFormValue("value"), "\r\n", "\n"))
	}
	if err := cmd.Run(); err != nil {
		http.Redirect(w, r, dest+"variable-error", http.StatusSeeOther)
		return
	}
	http.Redirect(w, r, dest+"variable&name="+url.QueryEscape(name), http.StatusSeeOther)
}
