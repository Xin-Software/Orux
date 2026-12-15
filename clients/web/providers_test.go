package main

import (
	"context"
	"net/http"
	"net/http/httptest"
	"net/url"
	"strings"
	"testing"

	"github.com/Xin-Software/orux/clients/web/internal/profile"
)

func TestFirstProvider(t *testing.T) {
	p := page{Area: "Resources", Base: "/s/local", Connected: true}
	p.selectResourceType("provider")
	if p.ResourceType != "provider" || len(p.ResourceTabs) != 1 {
		t.Fatal("missing Providers tab on an empty server")
	}
	w := httptest.NewRecorder()
	render(w, httptest.NewRequest("GET", "/", nil), p)
	if strings.Contains(w.Body.String(), "password") {
		t.Fatal("remote credential form")
	}
}

func TestAdministrationRequiresSelectedLocalServer(t *testing.T) {
	t.Setenv("XDG_CONFIG_HOME", t.TempDir())
	s, err := profile.Open()
	if err != nil {
		t.Fatal(err)
	}
	defer s.Close()
	a := app{store: s, host: "127.0.0.1:7332", cookie: "private", csrf: "csrf"}
	a.scope, a.cancel = context.WithCancel(context.Background())
	defer a.cancel()
	s.Config.Default = "remote"
	s.Config.Connections["remote"] = profile.Connection{Endpoint: "ws://127.0.0.1:7331/v1/ws"}
	s.Config.Connections["local"] = profile.Connection{Endpoint: "ws://127.0.0.1:7331/v1/ws", Local: true}
	for _, path := range []string{"remote/providers", "local/providers", "remote/environments", "local/environments"} {
		form := url.Values{"csrf": {"csrf"}, "key": {"sensitive-value"}}
		r := httptest.NewRequest("POST", "http://"+a.host+"/s/"+path, strings.NewReader(form.Encode()))
		r.AddCookie(&http.Cookie{Name: "orux_web", Value: a.cookie})
		r.Header.Set("Content-Type", "application/x-www-form-urlencoded")
		w := httptest.NewRecorder()
		a.handler().ServeHTTP(w, r)
		if w.Code != 403 || strings.Contains(w.Body.String(), "sensitive-value") {
			t.Fatalf("unsafe administration access %s %d", path, w.Code)
		}
	}
}
