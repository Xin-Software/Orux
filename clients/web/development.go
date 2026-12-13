package main

import (
	"crypto/hmac"
	"crypto/sha256"
	"encoding/hex"
	"fmt"
	"log"
	"net/http"
	"time"

	"github.com/Xin-Software/orux/clients/web/internal/profile"
)

func (a *app) development(secret []byte) {
	derive := func(label string) string {
		mac := hmac.New(sha256.New, secret)
		mac.Write([]byte("orux-web development " + label))
		return hex.EncodeToString(mac.Sum(nil))
	}
	a.cookie = derive("browser cookie")
	a.csrf = derive("csrf")
	a.revision = profile.ID()
}

func (a *app) developmentEvents(w http.ResponseWriter, r *http.Request) {
	w.Header().Set("Content-Type", "text/event-stream")
	ctl := http.NewResponseController(w)
	send := func(message string) error {
		if err := ctl.SetWriteDeadline(time.Now().Add(5 * time.Second)); err != nil {
			return err
		}
		if _, err := fmt.Fprint(w, message); err != nil {
			return err
		}
		return ctl.Flush()
	}
	report := func(err error) {
		if r.Context().Err() == nil {
			log.Print("development reload stream failed: ", err)
		}
	}
	if err := send("retry: 500\ndata: " + a.revision + "\n\n"); err != nil {
		report(err)
		return
	}
	ticker := time.NewTicker(15 * time.Second)
	defer ticker.Stop()
	for {
		select {
		case <-r.Context().Done():
			return
		case <-ticker.C:
			if err := send(": keepalive\n\n"); err != nil {
				report(err)
				return
			}
		}
	}
}
