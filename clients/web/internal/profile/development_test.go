package profile

import (
	"os"
	"path/filepath"
	"testing"
)

func TestDevelopmentSecret(t *testing.T) {
	t.Setenv("XDG_CONFIG_HOME", t.TempDir())
	s, err := Open()
	if err != nil {
		t.Fatal(err)
	}
	first, err := s.DevelopmentSecret(false)
	if err != nil || len(first) != 32 {
		t.Fatalf("create secret: length %d, error %v", len(first), err)
	}
	s.Close()
	s, err = Open()
	if err != nil {
		t.Fatal(err)
	}
	defer s.Close()
	second, err := s.DevelopmentSecret(false)
	if err != nil || string(first) != string(second) {
		t.Fatalf("secret did not survive restart: %v", err)
	}
	reset, err := s.DevelopmentSecret(true)
	if err != nil || string(reset) == string(first) {
		t.Fatalf("reset did not rotate secret: %v", err)
	}
	for path, mode := range map[string]os.FileMode{
		filepath.Join(s.Dir, "development"):           0700,
		filepath.Join(s.Dir, "development", "secret"): 0600,
	} {
		info, err := os.Stat(path)
		if err != nil || info.Mode().Perm() != mode {
			t.Fatalf("private state permissions: %s: %v", path, err)
		}
	}
}

func TestDevelopmentSecretRejectsUnsafeState(t *testing.T) {
	for _, kind := range []string{"directory-permissions", "file-permissions", "symlink", "hardlink", "truncated"} {
		t.Run(kind, func(t *testing.T) {
			t.Setenv("XDG_CONFIG_HOME", t.TempDir())
			s, err := Open()
			if err != nil {
				t.Fatal(err)
			}
			defer s.Close()
			if _, err = s.DevelopmentSecret(false); err != nil {
				t.Fatal(err)
			}
			dir := filepath.Join(s.Dir, "development")
			path := filepath.Join(dir, "secret")
			switch kind {
			case "directory-permissions":
				err = os.Chmod(dir, 0755)
			case "file-permissions":
				err = os.Chmod(path, 0644)
			case "symlink":
				target := filepath.Join(dir, "target")
				if err = os.Rename(path, target); err == nil {
					err = os.Symlink(target, path)
				}
			case "hardlink":
				err = os.Link(path, filepath.Join(dir, "other"))
			case "truncated":
				err = os.WriteFile(path, []byte("invalid"), 0600)
			}
			if err != nil {
				t.Fatal(err)
			}
			for _, reset := range []bool{false, true} {
				if _, err = s.DevelopmentSecret(reset); err == nil {
					t.Fatalf("unsafe state accepted (reset=%v)", reset)
				}
			}
		})
	}
}
