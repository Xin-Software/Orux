package main

import (
	"bufio"
	"bytes"
	"context"
	"github.com/Xin-Software/orux/clients/web/internal/profile"
	"net/http"
	"net/http/httptest"
	"net/url"
	"strings"
	"testing"
	"time"
)

func TestDevelopmentBrowserRestart(t *testing.T) {
	t.Setenv("XDG_CONFIG_HOME", t.TempDir())
	s, err := profile.Open()
	if err != nil {
		t.Fatal(err)
	}
	defer s.Close()
	newApp := func() *app {
		secret, err := s.DevelopmentSecret(false)
		if err != nil {
			t.Fatal(err)
		}
		a := &app{store: s, host: "127.0.0.1:7332", ticket: profile.ID()}
		a.development(secret)
		return a
	}
	request := func(a *app, path, cookie, host, origin, site string) *httptest.ResponseRecorder {
		r := httptest.NewRequest("GET", "http://"+a.host+path, nil)
		r.Host = host
		r.Header.Set("Origin", origin)
		r.Header.Set("Sec-Fetch-Site", site)
		if cookie != "" {
			r.AddCookie(&http.Cookie{Name: "orux_web", Value: cookie})
		}
		w := httptest.NewRecorder()
		a.handler().ServeHTTP(w, r)
		return w
	}
	first := newApp()
	launch := request(first, "/open/"+first.ticket, "", first.host, "", "")
	if launch.Code != 303 || len(launch.Result().Cookies()) != 1 {
		t.Fatal("initial authentication failed")
	}
	cookie := launch.Result().Cookies()[0]
	if !cookie.HttpOnly || cookie.SameSite != http.SameSiteStrictMode {
		t.Fatal("development weakened cookie protection")
	}
	if w := request(first, "/open/"+first.ticket, "", first.host, "", ""); w.Code != 403 {
		t.Fatal("launch ticket reused")
	}
	second := newApp()
	if first.csrf != second.csrf || first.revision == second.revision {
		t.Fatal("restart must preserve CSRF and change reload revision")
	}
	if w := request(second, "/connections", cookie.Value, second.host, "http://"+second.host, "same-origin"); w.Code != 200 || !bytes.Contains(w.Body.Bytes(), []byte("/static/dev-reload.mjs")) {
		t.Fatal("authenticated development page unavailable after restart")
	}
	for _, token := range []string{"", first.csrf} {
		r := httptest.NewRequest("POST", "http://"+second.host+"/connections/test", nil)
		r.AddCookie(cookie)
		r.Header.Set("Origin", "http://"+second.host)
		r.Header.Set("X-CSRF-Token", token)
		w := httptest.NewRecorder()
		second.handler().ServeHTTP(w, r)
		want := 403
		if token != "" {
			want = 404 // A valid token reaches the handler's unknown-connection check.
		}
		if w.Code != want {
			t.Fatalf("restart mutation with token %q: %d", token, w.Code)
		}
	}
	for _, v := range []struct{ path, host, origin, site string }{
		{"/open/" + first.ticket, second.host, "", ""},
		{"/connections", "localhost:7332", "", ""},
		{"/connections", "rebind.example:7332", "", ""},
		{"/connections", second.host, "http://127.0.0.1:8090", ""},
		{"/connections", second.host, "https://remote.test", ""},
		{"/connections", second.host, "", "cross-site"},
	} {
		value := cookie.Value
		if strings.HasPrefix(v.path, "/open/") {
			value = ""
		}
		if w := request(second, v.path, value, v.host, v.origin, v.site); w.Code != 403 {
			t.Fatalf("invalid boundary accepted: %+v", v)
		}
	}
	production := &app{store: s, host: second.host, cookie: profile.ID(), csrf: profile.ID(), ticket: profile.ID()}
	if w := request(production, "/connections", cookie.Value, production.host, "", ""); w.Code != 403 {
		t.Fatal("production accepted development credential")
	}
	prodPage := request(production, "/connections", production.cookie, production.host, "", "")
	devPage := request(second, "/connections", cookie.Value, second.host, "", "")
	if prodPage.Header().Get("Content-Security-Policy") != devPage.Header().Get("Content-Security-Policy") || bytes.Contains(prodPage.Body.Bytes(), []byte("dev-reload")) {
		t.Fatal("development changed production content or CSP")
	}
	if w := request(production, "/__dev/events", production.cookie, production.host, "", ""); w.Code != 404 {
		t.Fatal("production exposes reload stream")
	}
	secret, err := s.DevelopmentSecret(true)
	if err != nil {
		t.Fatal(err)
	}
	second.development(secret)
	if w := request(second, "/connections", cookie.Value, second.host, "", ""); w.Code != 403 {
		t.Fatal("reset accepted previous development cookie")
	}
}

func TestDevelopmentReloadStream(t *testing.T) {
	a := &app{cookie: "cookie", revision: "revision"}
	server := httptest.NewServer(a.handler())
	defer server.Close()
	a.host = strings.TrimPrefix(server.URL, "http://")
	ctx, cancel := context.WithTimeout(context.Background(), 2*time.Second)
	defer cancel()
	r, err := http.NewRequestWithContext(ctx, "GET", server.URL+"/__dev/events", nil)
	if err != nil {
		t.Fatal(err)
	}
	r.AddCookie(&http.Cookie{Name: "orux_web", Value: a.cookie})
	response, err := server.Client().Do(r)
	if err != nil {
		t.Fatal(err)
	}
	defer response.Body.Close()
	if response.StatusCode != 200 || response.Header.Get("Content-Type") != "text/event-stream" {
		t.Fatal("authenticated reload stream unavailable")
	}
	reader := bufio.NewReader(response.Body)
	for _, expected := range []string{"retry: 500\n", "data: revision\n", "\n"} {
		line, err := reader.ReadString('\n')
		if err != nil || line != expected {
			t.Fatalf("reload stream did not flush revision: %q, %v", line, err)
		}
	}
	cancel()
	r = httptest.NewRequest("GET", server.URL+"/__dev/events", nil)
	r.Header.Set("X-Forwarded-Host", a.host)
	r.Host = "rebind.example"
	w := httptest.NewRecorder()
	a.handler().ServeHTTP(w, r)
	if w.Code != 403 {
		t.Fatal("forwarded host bypassed boundary")
	}
	r.Host = a.host
	w = httptest.NewRecorder()
	a.handler().ServeHTTP(w, r)
	if w.Code != 403 {
		t.Fatal("reload stream bypassed authentication")
	}
}

func TestBrowserBoundary(t *testing.T) {
	t.Setenv("XDG_CONFIG_HOME", t.TempDir())
	s, e := profile.Open()
	if e != nil {
		t.Fatal(e)
	}
	defer s.Close()
	a := app{store: s, host: "127.0.0.1:7332", cookie: "session", csrf: "csrf", ticket: "ticket"}
	a.scope, a.cancel = context.WithCancel(context.Background())
	defer a.cancelScope()
	h := a.handler()
	for _, v := range []struct {
		method, path, host, origin, token string
		cookie                            bool
		status                            int
	}{{"GET", "/connections", a.host, "", "", false, 403}, {"GET", "/connections", "rebind.example", "", "", true, 403}, {"POST", "/connections/save", a.host, "https://remote.test", "csrf", true, 403}, {"POST", "/connections/save", a.host, "", "", true, 403}, {"GET", "/connections", a.host, "", "", true, 200}, {"GET", "/open/ticket", a.host, "", "", false, 303}} {
		r := httptest.NewRequest(v.method, "http://"+a.host+v.path, strings.NewReader(url.Values{"csrf": {v.token}}.Encode()))
		r.Host = v.host
		r.Header.Set("Origin", v.origin)
		r.Header.Set("Content-Type", "application/x-www-form-urlencoded")
		if v.cookie {
			r.AddCookie(&http.Cookie{Name: "orux_web", Value: a.cookie})
		}
		w := httptest.NewRecorder()
		h.ServeHTTP(w, r)
		if w.Code != v.status {
			t.Errorf("%s %s: %d", v.method, v.path, w.Code)
		}
		if w.Header().Get("Cache-Control") != "no-store" {
			t.Fatal("sensitive caching")
		}
	}
	s.Config.Default = "first"
	s.Config.Connections["first"] = profile.Connection{Endpoint: "wss://example.org/v1/ws", Credential: "first"}
	s.Tokens["first"] = "credential"
	r := httptest.NewRequest("GET", "/", nil)
	r.SetPathValue("server", "second")
	if _, _, e := a.client(r); e == nil {
		t.Fatal("foreign server scope")
	}
	r.SetPathValue("server", "first")
	if c, _, e := a.client(r); e != nil || c.Token != "credential" {
		t.Fatal("selected credential unavailable")
	}
}

func TestReplaceConnectionToken(t *testing.T) {
	t.Setenv("XDG_CONFIG_HOME", t.TempDir())
	s, err := profile.Open()
	if err != nil {
		t.Fatal(err)
	}
	defer s.Close()
	a := &app{store: s}
	a.scope, a.cancel = context.WithCancel(context.Background())
	defer a.cancelScope()
	for _, token := range []string{"original-private-credential-for-tests", "replacement-private-credential-for-tests", strings.Repeat("x", 257)} {
		oldScope := a.scope
		form := url.Values{"id": {s.Config.Default}, "name": {"test"}, "endpoint": {"https://example.org"}, "token": {token}}
		r := httptest.NewRequest("POST", "/connections/save", strings.NewReader(form.Encode()))
		r.Header.Set("Content-Type", "application/x-www-form-urlencoded")
		r.SetPathValue("action", "save")
		w := httptest.NewRecorder()
		a.connection(w, r)
		id := s.Config.Default
		if len(token) > 256 {
			if w.Code != 200 || !strings.Contains(w.Body.String(), "API token") || oldScope.Err() != nil || s.Tokens[s.Config.Connections[id].Credential] != "replacement-private-credential-for-tests" {
				t.Fatal("invalid replacement disturbed saved connection")
			}
			continue
		}
		if w.Code != 303 || w.Header().Get("Location") != "/s/"+id+"/workflows" || oldScope.Err() == nil {
			t.Fatal("connection did not switch cleanly")
		}
		r.SetPathValue("server", id)
		if c, _, e := a.client(r); e != nil || c.Token != token || len(s.Tokens) != 1 {
			t.Fatal("credential replacement failed")
		}
		view := httptest.NewRecorder()
		render(view, r, a.page("Connections"))
		if strings.Contains(view.Body.String(), "private-credential") {
			t.Fatal("saved token exposed")
		}
	}
}
func TestUntrustedOutput(t *testing.T) {
	p := page{Area: "Sessions", Connected: true, Session: M{"workflow": "example", "sessionId": "s"}, Turns: []M{{"result": "<script>alert(1)</script>\n\n[unsafe](javascript:alert(2))", "prompt": "<img src=x onerror=alert(1)>", "runId": "r", "state": "completed"}}}
	w := httptest.NewRecorder()
	render(w, httptest.NewRequest("GET", "/", nil), p)
	for _, bad := range []string{"<script>alert", "href=\"javascript:", "<img src=x"} {
		if strings.Contains(w.Body.String(), bad) {
			t.Fatalf("unsafe markup %q", bad)
		}
	}
}

func TestSessionShellEvidence(t *testing.T) {
	turn := M{"runId": "r", "state": "completed", "result": "Final answer", "shellCalls": []M{
		{"id": "first", "status": "completed", "command": nil, "output": nil},
		{"id": "second", "status": "completed", "command": "echo <script>", "output": M{
			"exitCode": 2, "stderr": "<script>alert(1)</script>",
		}},
	}}
	p := page{Area: "Sessions", Connected: true, Session: M{"sessionId": "s"}, Turns: []M{turn}}
	w := httptest.NewRecorder()
	render(w, httptest.NewRequest("GET", "/", nil), p)
	for _, want := range []string{"Shell output unavailable.", "echo &lt;script&gt;", "Exit 2", "&lt;script&gt;alert(1)", "Final answer"} {
		if !strings.Contains(w.Body.String(), want) {
			t.Errorf("missing %q in session", want)
		}
	}
}
