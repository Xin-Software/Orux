package main

import (
	"context"
	"errors"
	"maps"
	"net/http"
	"regexp"
	"strings"
	"time"

	"github.com/Xin-Software/orux/clients/web/internal/profile"
	"github.com/Xin-Software/orux/clients/web/internal/protocol"
)

var bearer = regexp.MustCompile(`^[A-Za-z0-9._~+/-]+=*$`)

func (a *app) connection(w http.ResponseWriter, r *http.Request) {
	p := a.page("Connections")
	err := func(e error) { p.Error = e.Error(); render(w, r, p) }
	a.mu.Lock()
	defer a.mu.Unlock()
	s := a.store
	previous := s.Config
	previous.Connections = maps.Clone(s.Config.Connections)
	committed := false
	defer func() {
		if !committed {
			s.Config = previous
		}
	}()
	retired := ""
	id := r.PostFormValue("id")
	old, exists := s.Config.Connections[id]
	action := r.PathValue("action")
	switch action {
	case "save":
		name := strings.TrimSpace(r.PostFormValue("name"))
		if name == "" || len(name) > 96 {
			err(errors.New("enter a name of up to 96 characters"))
			return
		}
		local := r.PostFormValue("local") == "on"
		endpoint, e := profile.Endpoint(r.PostFormValue("endpoint"))
		if local {
			endpoint, e = profile.LocalEndpoint()
		}
		if e != nil {
			err(e)
			return
		}
		token := r.PostFormValue("token")
		if id != "" && !exists {
			http.Error(w, "Unknown connection", 404)
			return
		}
		if !exists || old.Endpoint != endpoint || old.Local != local {
			if !local && token == "" {
				err(errors.New("enter the API token for this endpoint"))
				return
			}
			if exists {
				retired = old.Credential
				delete(s.Config.Connections, id)
			}
			id = profile.ID()
			old = profile.Connection{Credential: id}
		}
		if token != "" && !local {
			if len(token) < 32 || len(token) > 256 || !bearer.MatchString(token) {
				err(errors.New("enter a valid API token of 32 to 256 characters"))
				return
			}
			if exists && old.Credential != "" && s.Tokens[old.Credential] != "" {
				retired = old.Credential
				old.Credential = profile.ID()
			}
			old.Last = ""
			if e = s.Secret(old.Credential, token); e != nil {
				err(e)
				return
			}
		}
		old.Name = name
		old.Endpoint = endpoint
		old.Local = local
		s.Config.Connections[id] = old
		s.Config.Default = id
		a.reset()
	case "select", "remove", "test":
		if !exists {
			http.Error(w, "Unknown connection", 404)
			return
		}
		switch action {
		case "select":
			s.Config.Default = id
			a.reset()
		case "remove":
			delete(s.Config.Connections, id)
			if s.Config.Default == id {
				s.Config.Default = ""
				a.reset()
			}
			retired = old.Credential
		case "test":
			client, e := a.connectionClient(old)
			if e != nil {
				err(e)
				return
			}
			ctx, cancel := protocol.Deadline(r.Context())
			defer cancel()
			sock, e := client.Connect(ctx)
			if e != nil {
				err(e)
				return
			}
			defer sock.Close()
			old.Last = time.Now().UTC().Format(time.RFC3339)
			s.Config.Connections[id] = old
		}
	default:
		http.NotFound(w, r)
		return
	}
	if e := s.Save(); e != nil {
		err(e)
		return
	}
	committed = true
	if retired != "" {
		inUse := false
		for _, p := range s.Config.Connections {
			if p.Credential == retired {
				inUse = true
			}
		}
		if !inUse {
			if e := s.Secret(retired, ""); e != nil {
				err(e)
				return
			}
		}
	}
	dest := "/connections"
	if action == "select" || action == "save" {
		dest = "/s/" + id + "/workflows"
	}
	http.Redirect(w, r, dest, 303)
}
func (a *app) client(r *http.Request) (protocol.Client, context.Context, error) {
	a.mu.Lock()
	defer a.mu.Unlock()
	id := r.PathValue("server")
	p, ok := a.store.Config.Connections[id]
	if !ok || a.store.Config.Default != id {
		return protocol.Client{}, nil, errors.New("server selection changed; reopen the workspace")
	}
	client, err := a.connectionClient(p)
	return client, a.scope, err
}

func (a *app) connectionClient(p profile.Connection) (protocol.Client, error) {
	token := a.store.Tokens[p.Credential]
	if p.Local {
		var err error
		token, err = profile.LocalToken(p.Endpoint)
		if err != nil {
			return protocol.Client{}, err
		}
	}
	return protocol.Client{Endpoint: p.Endpoint, Token: token}, nil
}

func (a *app) socket(r *http.Request) (*protocol.Socket, context.Context, func(), error) {
	c, scope, e := a.client(r)
	if e != nil {
		return nil, nil, func() {}, e
	}
	ctx, cancel := protocol.Deadline(r.Context())
	stop := context.AfterFunc(scope, cancel)
	done := func() { stop(); cancel() }
	s, e := c.Connect(ctx)
	if e != nil {
		done()
		return nil, nil, func() {}, e
	}
	return s, ctx, func() { s.Close(); done() }, nil
}
