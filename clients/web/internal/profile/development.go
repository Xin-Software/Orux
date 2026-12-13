package profile

import (
	"crypto/rand"
	"errors"
	"os"
	"path/filepath"
)

// DevelopmentSecret uses the profile lock and private-file checks, but never
// persists production browser credentials or server/operator authority.
func (s *Store) DevelopmentSecret(reset bool) ([]byte, error) {
	d := filepath.Join(s.Dir, "development")
	if err := os.Mkdir(d, 0700); err != nil && !os.IsExist(err) {
		return nil, err
	}
	if err := directory(d); err != nil {
		return nil, err
	}
	secret, err := read(d, "secret")
	if err != nil && !os.IsNotExist(err) {
		return nil, err
	}
	if err == nil && len(secret) != 32 {
		return nil, errors.New("invalid development authentication secret")
	}
	if err == nil && !reset {
		return secret, nil
	}
	secret = make([]byte, 32)
	if _, err = rand.Read(secret); err != nil {
		return nil, err
	}
	if err = write(d, "secret", secret); err != nil {
		return nil, err
	}
	return secret, nil
}
