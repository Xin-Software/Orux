package main

import (
	"context"
	"net/http"
	"net/http/httptest"
	"net/url"
	"os"
	"path/filepath"
	"strings"
	"testing"

	"github.com/Xin-Software/orux/clients/web/internal/profile"
)

func TestFirstEnvironment(t *testing.T) {
	p := page{Area: "Resources", Base: "/s/local", Connected: true}
	p.EnvironmentSetup.Local = true
	p.selectResourceType("environment")
	w := httptest.NewRecorder()
	render(w, httptest.NewRequest("GET", "/", nil), p)
	if !strings.Contains(w.Body.String(), `action="/s/local/environments"`) {
		t.Fatal("missing local setup form on empty server")
	}
	if strings.Contains(w.Body.String(), `name="grant"`) || strings.Contains(w.Body.String(), "Also grant Shell access") {
		t.Fatal("environment registration must not offer Shell access")
	}
	p.Environments = []M{{"id": "dev"}}
	p.environmentStatus(url.Values{"environmentStatus": {"saved"}, "name": {"dev"}})
	if p.EnvironmentSetup.Problem != "" || p.EnvironmentSetup.Notice == "" {
		t.Fatal("expected successful registration without a Shell grant")
	}
}

func localEnvironmentApp(t *testing.T) (*app, string) {
	t.Helper()
	dir := t.TempDir()
	t.Setenv("XDG_CONFIG_HOME", dir)
	config := filepath.Join(dir, "orux")
	if err := os.Mkdir(config, 0700); err != nil {
		t.Fatal(err)
	}
	if err := os.WriteFile(filepath.Join(config, "config.toml"), []byte("[server]\nport=7331\n"), 0600); err != nil {
		t.Fatal(err)
	}
	server := filepath.Join(dir, "server")
	t.Setenv("ORUX_WEB_LOCAL_SERVER", server)
	if err := os.WriteFile(server, []byte("#!/bin/sh\nprintf '%s\\n' \"$@\" > \"$0.args\"\ncat > \"$0.input\"\n"), 0700); err != nil {
		t.Fatal(err)
	}
	s, err := profile.Open()
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { s.Close() })
	a := app{store: s, host: "127.0.0.1:7332", cookie: "private", csrf: "csrf"}
	a.scope, a.cancel = context.WithCancel(context.Background())
	t.Cleanup(a.cancel)
	s.Config.Default = "local"
	s.Config.Connections["local"] = profile.Connection{Endpoint: "ws://127.0.0.1:7331/v1/ws", Local: true}
	return &a, server
}

func TestRegisterEnvironment(t *testing.T) {
	a, server := localEnvironmentApp(t)
	for _, grant := range []string{"", "yes", "network", "guidance", "github"} {
		form := url.Values{"csrf": {"csrf"}, "name": {"dev"}, "home": {"/srv/private home"}, "timeout": {"45"}}
		want := "--admin\nenvironment\nregister\ndev\n/srv/private home\n--timeout=45\n--grant-environment\n"
		if grant == "guidance" {
			form.Set("inheritGuidance", "yes")
			want += "--inherit-guidance\n"
		} else if grant == "github" {
			form.Set("inheritGitHubAuth", "yes")
			form.Set("allowNetwork", "yes")
			want += "--inherit-github-auth\n--allow-network\n"
		} else if grant == "network" {
			form.Set("allowNetwork", "yes")
			want += "--allow-network\n"
		} else if grant != "" {
			form.Set("grant", grant) // An older web client can still submit this field.
		}
		r := httptest.NewRequest("POST", "http://"+a.host+"/s/local/environments", strings.NewReader(form.Encode()))
		r.AddCookie(&http.Cookie{Name: "orux_web", Value: a.cookie})
		r.Header.Set("Content-Type", "application/x-www-form-urlencoded")
		w := httptest.NewRecorder()
		a.handler().ServeHTTP(w, r)
		if w.Code != 303 || !strings.Contains(w.Header().Get("Location"), "environmentStatus=saved") {
			t.Fatalf("registration failed: %v", w.Result())
		}
		args, err := os.ReadFile(server + ".args")
		if err != nil || string(args) != want {
			t.Fatalf("unexpected arguments %q (%v)", args, err)
		}
	}
}

func TestSaveEnvironmentVariable(t *testing.T) {
	a, server := localEnvironmentApp(t)
	form := url.Values{
		"csrf": {"csrf"}, "name": {"dev"}, "key": {"API_TOKEN"},
		"value": {"first line\r\nprivate & value\r\n"}, "sensitive": {"yes"}, "action": {"set"},
	}
	submit := func() int {
		r := httptest.NewRequest("POST", "http://"+a.host+"/s/local/environments/variables", strings.NewReader(form.Encode()))
		r.AddCookie(&http.Cookie{Name: "orux_web", Value: a.cookie})
		r.Header.Set("Content-Type", "application/x-www-form-urlencoded")
		w := httptest.NewRecorder()
		a.handler().ServeHTTP(w, r)
		return w.Code
	}
	if submit() != http.StatusSeeOther {
		t.Fatal("local variable submission failed")
	}
	args, _ := os.ReadFile(server + ".args")
	input, _ := os.ReadFile(server + ".input")
	if string(args) != "--admin\nenvironment\nset\ndev\nAPI_TOKEN\n--sensitive\n" || string(input) != "first line\nprivate & value\n" {
		t.Fatal("expected the environment variable value on standard input only")
	}
	a.store.Config.Connections["local"] = profile.Connection{Endpoint: "ws://127.0.0.1:7331/v1/ws"}
	if submit() != http.StatusForbidden {
		t.Fatal("a saved connection cannot administer variables")
	}
}

func TestEnvironmentVariables(t *testing.T) {
	p := page{Area: "Resources", Base: "/s/local", Connected: true, Items: []M{{"type": "environment", "id": "dev"}}}
	p.EnvironmentSetup.Local = true
	p.selectResourceType("environment")
	w := httptest.NewRecorder()
	render(w, httptest.NewRequest("GET", "/", nil), p)
	if !strings.Contains(w.Body.String(), `action="/s/local/environments/variables"`) {
		t.Fatal("missing variable editor on local environment")
	}
	if !strings.Contains(w.Body.String(), `<textarea name="value"`) {
		t.Fatal("variable editor must accept multiline values")
	}
}
