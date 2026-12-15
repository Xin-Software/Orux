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
	Local, Shell    bool
	Projects        []string
	Notice, Problem string
}

func (p *page) loadEnvironments(r *http.Request, admin adminCommand) {
	p.environmentStatus(r.URL.Query())
	if len(p.Workspaces) == 0 {
		return
	}
	ctx, cancel := context.WithTimeout(r.Context(), 10*time.Second)
	defer cancel()
	data, err := admin.command(ctx, "environment", "list").Output()
	var registry struct{ Projects map[string]json.RawMessage }
	if err != nil || json.Unmarshal(data, &registry) != nil {
		p.EnvironmentSetup.Problem = "Cannot list registered projects. Check the local server installation."
		return
	}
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
	case "invalid":
		setup.Problem = "Check the name, absolute home path, workspace access and timeout."
	case "failed":
		setup.Problem = "Registration failed. Use a unique name and an existing, dedicated directory. Check the directory permissions and workspace registration."
	case "saved":
		name := q.Get("name")
		for _, item := range p.Environments {
			if text(item, "id") == name {
				setup.Notice = "The environment is available. Select it when you create a session."
				if !setup.Shell {
					setup.Problem = "Shell is unavailable. Check the tool/shell grant."
				}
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
	args = append(args, "--timeout="+strconv.Itoa(timeout))
	if v("grant") == "yes" {
		args = append(args, "--grant-shell")
	} else {
		args = append(args, "--grant-environment")
	}
	ctx, cancel := context.WithTimeout(r.Context(), 30*time.Second)
	defer cancel()
	if err := admin.command(ctx, args...).Run(); err != nil {
		http.Redirect(w, r, dest+"failed", http.StatusSeeOther)
		return
	}
	http.Redirect(w, r, dest+"saved&name="+url.QueryEscape(name), http.StatusSeeOther)
}
