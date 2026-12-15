package main

import (
	"bytes"
	"strings"
	"testing"
)

func TestExecutionStatusIcons(t *testing.T) {
	for _, test := range []struct {
		status, icon string
	}{
		{"completed", "circle-check"},
		{"failed", "circle-x"},
		{"cancelled", "ban"},
		{"queued", "clock-3"},
		{"running", "loader-circle"},
		{"resuming", "loader-circle"},
		{"suspended", "circle-pause"},
		{"cancelling", "loader-circle"},
		{"interrupted", "circle-question-mark"},
		{"uncertain", "circle-question-mark"},
		{"unrecognized", "circle-question-mark"},
	} {
		t.Run(test.status, func(t *testing.T) {
			var out bytes.Buffer
			if err := templates.ExecuteTemplate(&out, "execution-status", test.status); err != nil {
				t.Fatal(err)
			}
			html := out.String()
			for _, want := range []string{
				"#" + test.icon,
				`title="` + test.status + `"`,
				`<span class="sr-only">` + test.status + `</span>`,
				`aria-hidden="true"`,
			} {
				if !strings.Contains(html, want) {
					t.Errorf("missing %q in %s", want, html)
				}
			}
		})
	}
}
