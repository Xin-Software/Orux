package main

import (
	"context"
	"encoding/json"
	"net/http"
	"net/url"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"time"
	"unicode"

	"github.com/Xin-Software/orux/clients/web/internal/profile"
)

type providerConfig struct {
	Name, Type, Endpoint, Credential string
}

type providerSetup struct {
	Available       bool
	Configured      []providerConfig
	Notice, Problem string
	Dynamic         string
}

type adminCommand []string

func (admin adminCommand) command(ctx context.Context, args ...string) *exec.Cmd {
	return exec.CommandContext(ctx, admin[0], append(admin[1:], args...)...)
}

// Only the workstation account can administer its own server. A saved API token
// (even for a loopback address) does not grant host administration.
func localAdmin(c profile.Connection) adminCommand {
	if !c.Local {
		return nil
	}
	endpoint, err := profile.LocalEndpoint()
	if err != nil || endpoint != c.Endpoint {
		return nil
	}
	if binary := os.Getenv("ORUX_WEB_LOCAL_SERVER"); binary != "" {
		if !filepath.IsAbs(binary) {
			return nil
		}
		return adminCommand{binary, "--admin"}
	}
	dir := os.Getenv("ORUX_BIN_DIR")
	if dir == "" {
		home, err := os.UserHomeDir()
		if err != nil {
			return nil
		}
		dir = filepath.Join(home, ".local", "bin")
	}
	if !filepath.IsAbs(dir) {
		return nil
	}
	return adminCommand{filepath.Join(dir, "orux")}
}

func (admin adminCommand) providers(ctx context.Context) ([]providerConfig, error) {
	b, err := admin.command(ctx, "provider", "list", "--json").Output()
	if err != nil {
		return nil, err
	}
	var rows []providerConfig
	err = json.Unmarshal(b, &rows)
	return rows, err
}

func (p *page) loadProviders(r *http.Request) {
	admin := localAdmin(p.Profiles[p.ID])
	if admin == nil {
		return
	}
	ctx, cancel := context.WithTimeout(r.Context(), 10*time.Second)
	defer cancel()
	rows, err := admin.providers(ctx)
	if err != nil {
		p.Providers.Problem = "Cannot read local providers. Check the Orux installation and server configuration."
		return
	}
	p.Providers.Available = true
	p.Providers.Configured = rows
	status := r.URL.Query().Get("providerStatus")
	switch status {
	case "saved":
		p.Providers.Notice = "Saved. Select Discover models to check the connection."
	case "deleted":
		p.Providers.Notice = "Deleted the provider connection. Orux kept any stored API key."
	case "published":
		p.Providers.Problem = "A published workflow uses this provider. Change or unpublish the workflow before deletion."
	case "unfinished":
		p.Providers.Problem = "An unfinished run includes this provider in its snapshot. Wait for the run to finish or cancel it."
	case "delete-failed":
		p.Providers.Problem = "Could not delete the provider. Check the current connection and local server configuration."
	case "missing":
		p.Providers.Problem = "Orux saved the connection without its key. Set the API key below."
	case "failed":
		p.Providers.Problem = "Could not save. Check the connection name, endpoint and AI server configuration."
	case "duplicate":
		p.Providers.Problem = "That connection name already exists. Choose another name or update the existing key."
	case "invalid":
		p.Providers.Problem = "Check the connection name and endpoint. OpenAI requires an API key of up to 4096 characters."
	default:
		if name, ok := strings.CutPrefix(status, "dynamic-"); ok && identifier.MatchString(name) {
			p.Providers.Dynamic = name
			p.Providers.Problem = "A published workflow selects its provider dynamically. Deletion could cause that workflow to fail."
		}
	}
}

func (a *app) saveProvider(w http.ResponseWriter, r *http.Request) {
	p := a.page("Resources")
	admin := localAdmin(p.Profiles[p.ID])
	if p.ID != r.PathValue("server") || admin == nil {
		http.Error(w, "Select the local workstation first.", http.StatusForbidden)
		return
	}
	ctx, cancel := context.WithTimeout(r.Context(), 15*time.Second)
	defer cancel()
	status := updateProvider(ctx, admin, r)
	http.Redirect(w, r, p.Base+"/resources?type=provider&providerStatus="+status, http.StatusSeeOther)
}

func updateProvider(ctx context.Context, admin adminCommand, r *http.Request) string {
	v := r.PostFormValue
	name, kind := strings.TrimSpace(v("name")), v("kind")
	key, endpoint := v("key"), strings.TrimSpace(v("endpoint"))
	if !identifier.MatchString(name) || len(name) > 64 || strings.HasPrefix(name, "-") {
		return "invalid"
	}
	switch kind {
	case "delete":
		return deleteProvider(ctx, admin, name, endpoint, v("allowDynamic") == "yes")
	case "openai", "key":
		if strings.TrimSpace(key) == "" || len(key) > 4096 || strings.IndexFunc(key, unicode.IsControl) >= 0 {
			return "invalid"
		}
	case "ollama":
		if key != "" {
			return "invalid"
		}
	default:
		return "invalid"
	}
	u, err := url.Parse(endpoint)
	if err != nil || u.Hostname() == "" || u.User != nil || u.RawQuery != "" || u.Fragment != "" ||
		(u.Scheme != "https" && u.Scheme != "http") {
		return "invalid"
	}
	rows, err := admin.providers(ctx)
	if err != nil {
		return "failed"
	}
	existing := false
	for _, c := range rows {
		if !strings.EqualFold(name, c.Name) {
			continue
		}
		if kind != "key" {
			return "duplicate"
		}
		if c.Name != name || c.Type != "openai" || c.Endpoint != endpoint {
			return "failed"
		}
		existing = true
	}
	if kind == "key" && !existing {
		return "failed"
	}
	if !existing {
		args := []string{"provider", "add", name, kind, endpoint}
		if kind == "openai" {
			// Do not reuse a deleted connection's key or an unrelated shared reference.
			args = append(args, profile.ID())
		}
		if admin.command(ctx, args...).Run() != nil {
			return "failed"
		}
		if kind == "ollama" {
			return "saved"
		}
	}
	login := admin.command(ctx, "auth", "login", name, "--stdin")
	login.Stdin = strings.NewReader(key + "\n")
	if login.Run() != nil {
		if existing {
			return "failed"
		}
		return "missing"
	}
	return "saved"
}

func deleteProvider(ctx context.Context, admin adminCommand, name, endpoint string, allowDynamic bool) string {
	if endpoint == "" || len(endpoint) > 4096 {
		return "delete-failed"
	}
	args := []string{"provider", "remove", name, "--yes", "--if-endpoint", endpoint}
	if allowDynamic {
		args = append(args, "--allow-dynamic")
	}
	err := admin.command(ctx, args...).Run()
	if err == nil {
		return "deleted"
	}
	if exit, ok := err.(*exec.ExitError); ok {
		switch exit.ExitCode() {
		case 2:
			return "published"
		case 3:
			return "unfinished"
		case 4:
			return "dynamic-" + name
		}
	}
	return "delete-failed"
}
