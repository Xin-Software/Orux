package profile

import (
	"os"
	"path/filepath"
	"strings"
	"testing"
)

func TestRemoteRequiresTLS(t *testing.T) {
	for _, addr := range []string{"http://example.org", "https://me:secret@example.org", "wss://example.org/ws?q=1", "file:///tmp/x", "http://127.0.0.1.example.org"} {
		if _, e := Endpoint(addr); e == nil {
			t.Errorf("accepted %q", addr)
		}
	}
	for a, w := range map[string]string{"demo.example": "wss://demo.example/v1/ws", "http://127.0.0.1:7331": "ws://127.0.0.1:7331/v1/ws", "wss://a.example/custom": "wss://a.example/custom"} {
		if got, _ := Endpoint(a); got != w {
			t.Errorf("%q: %q", a, got)
		}
	}
}
func TestPrivateProfiles(t *testing.T) {
	root := t.TempDir()
	t.Setenv("XDG_CONFIG_HOME", root)
	s, e := Open()
	if e != nil {
		t.Fatal(e)
	}
	defer s.Close()
	if _, e = Open(); e == nil {
		t.Fatal("concurrent writer allowed")
	}
	if e = s.Secret("demo", "private-value"); e != nil {
		t.Fatal(e)
	}
	config, _ := os.ReadFile(filepath.Join(s.Dir, "config.toml"))
	if strings.Contains(string(config), "private-value") {
		t.Fatal("secret in TOML")
	}
	p := filepath.Join(s.Dir, "auth.json")
	st, _ := os.Stat(p)
	if st.Mode().Perm() != 0600 {
		t.Fatal(st.Mode())
	}
	if e = os.Chmod(p, 0644); e != nil {
		t.Fatal(e)
	}
	if s.Secret("other", "x") == nil {
		t.Fatal("unsafe permission accepted")
	}
	os.Rename(p, p+".saved")
	os.Symlink(p+".saved", p)
	if s.Secret("other", "x") == nil {
		t.Fatal("symlink accepted")
	}
}

func TestLocalTokenFollowsReplacement(t *testing.T) {
	t.Setenv("XDG_CONFIG_HOME", t.TempDir())
	dir := localDir()
	if err := os.Mkdir(dir, 0700); err != nil {
		t.Fatal(err)
	}
	if err := write(dir, "config.toml", []byte("[server]\nport=7373\n")); err != nil {
		t.Fatal(err)
	}
	for _, token := range []string{"initial", "replacement"} {
		if err := write(dir, "auth.json", []byte(`{"version":1,"credentials":{"server.token":"`+token+`","provider.example":"unrelated"}}`)); err != nil {
			t.Fatal(err)
		}
		if got, err := LocalToken("ws://127.0.0.1:7373/v1/ws"); err != nil || got != token {
			t.Fatal("local token unavailable")
		}
		if _, err := LocalToken("ws://127.0.0.1:7374/v1/ws"); err == nil {
			t.Fatal("credential available to another endpoint")
		}
	}
}

func TestProfileRejectsUnreadableSize(t *testing.T) {
	t.Setenv("XDG_CONFIG_HOME", t.TempDir())
	s, err := Open()
	if err != nil {
		t.Fatal(err)
	}
	defer s.Close()
	if err := s.Secret("demo", "original"); err != nil {
		t.Fatal(err)
	}
	if err := s.Secret("demo", strings.Repeat("x", 1<<20)); err == nil {
		t.Fatal("oversized file accepted")
	}
	if s.Tokens["demo"] != "original" {
		t.Fatal("credential lost")
	}
	if _, err := read(s.Dir, "auth.json"); err != nil {
		t.Fatal(err)
	}
}
