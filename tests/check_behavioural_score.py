"""Exercise the separation between transport, behaviour and mechanism."""
import os
from behavioural_score import continuity, summarise

os.environ.update(MODEL="test", PROFILE="host", GITHUB_SHA="fixture", ELAPSED="1")
checks = dict(referenceAnswer=True, beyondCurrentOnly=True, verifyAnswer=True,
              verified=True, delegated=True, delivery=True, once=True, route=True,
              cacheReconciles=True, sourceDelivered=False)
report = dict(checks=checks, states=dict(reference="handled", completion=["handled"]),
              unprompted=True, model="test", profile="host", calls=[], version="test")
assert all(continuity(report).values())
for field in ("referenceAnswer", "beyondCurrentOnly", "verified", "delivery"):
    checks[field] = False
    report["behaviour"] = continuity(report)
    result = summarise("developer_continuity", report, 1)
    assert result["infrastructure"] == "passed" and result["behaviour"] is False
    checks[field] = True

event = dict(state="handled", actions=[dict(exit=0)], retrieved=False, primed=True, delivered=True)
trial = dict(events={key: event for key in ("first", "second", "later", "change", "verify")},
             stages=dict(retrieval=False, revision=False), passed=False, model="test",
             profile="host", version="test")
result = summarise("autonomous", trial, 1)
assert result["behaviour"] and not result["mechanism"]["retrieval"]
trial["events"]["verify"] = dict(event, actions=[dict(exit=3), dict(exit=0)])
result = summarise("autonomous", trial, 1)
assert not result["behaviour"] and result["outcomes"]["verify_success"]
trial["errors"] = [dict(kind="provider")]
assert summarise("autonomous", trial, 1)["behaviour"] is None

trial["errors"] = [dict(kind="fixture_restriction")]
restricted = summarise("autonomous", trial, 1)
assert restricted["infrastructure"] == "passed" and restricted["behaviour"] is False
assert restricted["diagnostics"] == ["fixture_restriction"]
