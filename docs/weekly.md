# Share a weekly inference allowance

The operator can set an allowance for the Orux installation.
Foreground work and Discovery compete for the same remaining tokens and money.
The default workflows use **Progress** to inspect effort without weekly balances or reset times.
Operators can explicitly add **Budget** to expose that information. Execution controls apply independently.

## Choose when work must stop

Use **operatingTokens** or **operatingGbp** for an operating allowance.
Orux admits a new chargeable objective while each configured operating balance remains positive.
It deducts settled usage and outstanding reservations before checking the balance.
An admitted objective can finish over allowance. **A soft allowance cannot guarantee a maximum bill.**

The original **tokens** and **gbp** settings remain absolute ceilings.
Orux checks them before each provider request. Keep either or both alongside an operating allowance for additional protection.
A hard ceiling can stop admitted work. Existing files retain their original meaning.

For example, [this combined configuration](../examples/operating.json) sets two operating allowances and two absolute ceilings.
Use only the settings you need. For a token-only operating allowance, start with this example.

```json
{
  "weekly": {
    "operatingTokens": 500000,
    "models": [
      {"provider":"openai","model":"check","inputBound":16000,"outputBound":8192}
    ]
  }
}
```

If a stimulus spends one million tokens, the settled deficit reaches 500,000 tokens.
Its synchronous tools and final reply share the admission.
A new delegated objective, review or research tangent requires another admission.
Deferring an operator event or continuing the same Discovery item retains its original identity.
A voluntary deferral after the cumulative run time reaches the execution lease requires fresh admission on resume.
Earlier yields and recovery keep the admission. A spending hold preserves the checkpoint and wake reason.
The model cannot choose that identity. The scheduler derives it from the event, item or independent execution root.

Orux admits brain work when it claims the stimulus. Other executions enter the gate before dispatch.
The gate checks published graphs for inference, including synchronous calls. A conditional inference branch can therefore hold the entire graph.
A provider reservation starts at request time. Several admitted objectives can still be active before their first request.
The operating balance can become negative while they finish.
Orux charges each provider request to its own admission week.
Work spanning Monday keeps its admission. Later calls consume the new week's ordinary allowance.
Earlier deficits stay in charge history. They do not reduce the next allowance.

## Check the provider first

Use a provider that reports total input and output tokens and honours an explicit output limit.
Confirm its maximum billable input for one request, including messages, framing, tools and any server additions.
Use a guaranteed provider ceiling or a limit that your gateway enforces.
An approximate context estimate cannot supply this guarantee.
Do not enable this policy for endpoints without those guarantees.

The provider must include cached input and reasoning output in the respective totals.
Orux counts each subset once. The supported rate card charges one flat input rate and one flat output rate.
For a discounted category, use a documented upper rate that covers it.
This can overestimate costs. Orux cannot infer rates, exchange rates, hidden retries or separate fees.
Use GBP rates only. No adapter supplies an invoice amount.
The allowance excludes embeddings, command execution, storage and other non-inference costs.

## Adopt the policy

Review the [limits catalogue](limits.md) before adoption. Allow existing work to finish before changing execution ceilings.
Copy your current limits file. Preserve each explicit restriction.
Add a `weekly` object to that file. Set `ORUX_LIMITS` to its absolute path and restart the service.
A file replaces the Limits configuration section. Use the [schema](../examples/limits.schema.json) for validation.

This [example](../examples/weekly.json) uses a synthetic provider and illustrative prices.
Replace the model and both bounds with verified values. Replace the prices with your own rate card.

```json
{
  "weekly": {
    "tokens": 1000000,
    "gbp": 5,
    "models": [
      {
        "provider": "openai", "model": "check",
        "inputBound": 16000, "outputBound": 8192,
        "priceVersion": "fixture-1", "inputPerMillion": 2, "outputPerMillion": 8
      }
    ]
  }
}
```

Match the provider and model names in the recorded inference binding exactly.
Supply bounds for every authorised model that needs to run.
The model list cannot grant access. Missing bindings and unsupported usage reporting prevent dispatch.
Omit `gbp` and the three price fields for a token-only allowance. Omit `tokens` for GBP alone.
When both absolute ceilings apply, the tighter one binds. A zero allowance is intentional.
Change `priceVersion` when changing rates. Rates support £0.001 per million token increments.
Orux calculates totals in billionths of a pound. It pins both rates when admitting each request.
Earlier unpriced admissions in the current week prevent enabling a reliable GBP ceiling until reset.

Without a weekly policy, existing installations retain their previous limits.
Adoption raises only omitted execution counts. Keep explicit values to retain tighter controls.
Existing published workflows retain their pins. Follow [template adoption](brain.md#upgrade-or-roll-back) to adopt Progress.
Review and publish Discovery separately. You can add the pinned Budget workflow in the designer.
Leave Discovery paused or keep its hourly throttle if required. A zero throttle blocks new background requests.
The operator can remove the throttle explicitly. No layer has a fixed spending share.

## Inspect the allowance

Open **Brain → Discovery → Resource use** to see both layers.
The installation totals stay the same when you change the layer filter.

![The resource view shows the weekly balance and observed execution usage.](images/discovery-queue.png)

Use an operator connection for detailed inspection.

```sh
python3 clients/orux.py brain/budget
python3 clients/orux.py brain/charges
python3 clients/orux.py brain/resources '{"layer":"discovery"}'
```

The display separates operating balances from absolute headroom.
Overdrawn amounts include settled consumption only. Remaining balances also deduct reservations.
Uncertain holds form part of the reserved total. Do not add them twice.
The weekly ledger uses reported tokens. An unavailable estimate stays null.
The GBP figures represent calculations at configured rates.

The actual model binding determines each reservation.
Orux reserves the whole guaranteed input bound plus a positive output ceiling.
Automatic output respects the model, activity, remaining context, execution policy and weekly allowance.
A short request can require substantial temporary capacity.
Use a smaller authorised provider bound only when the endpoint enforces it.

Orux charges every admitted inference once, including retries, synchronous descendants and separately delegated tasks.
All sessions and ordinary workflows on the installation share the same ledger.
Observers of a shared execution incur no additional charge for its existing requests.
Renaming the agent, switching profiles and changing publications cannot reset usage.
Changing the file requires restart. Changes affect future admissions.
Earlier reservations keep their original rates and period. A lower allowance can leave a negative balance.

Weeks begin on Monday at 00:00 UTC. The next reset appears in `resetAt`.
The admission week owns the request even if settlement occurs later.
The latest charged period prevents clock rollback from reopening an earlier week.
Keep the system clock accurate. A forward jump can start a new period early.
`recentRequests` counts current-period admissions in the last hour.
The operator can page through historical charges using `cursor`. Each page holds up to 32 attempts.

## Handle exhaustion or uncertainty

When operating capacity runs out, new chargeable stimuli remain queued.
Inspect the reason `operating_allowance_exhausted`, held counts and reviews at risk.
Discovery keeps new items pending. A held child stays cancellable.
The scheduler checks eligibility after settlement, reset or a configuration restart without asking a model.
A queued hold does not consume the child execution lease.
A priority change cannot release a spending hold.

When an absolute ceiling prevents admission, the coordinator defers eligible work until reset. Discovery preserves progress without spending a failure attempt.
A resumed operator turn receives bounded prior execution evidence.
Orux rejects an identical completed Shell command for that event after a budget wait.
A differently worded command can still perform the same effect. Verify receipts before requesting another action.
The agent cannot infer which external operations completed when their outcomes remain uncertain.
Inspect independent executions and resolve uncertainty separately.

Missing usage holds the full reservation. Check the provider record before releasing capacity.
Use the original attempt ID and confirmed totals from the provider.

```sh
python3 clients/orux.py brain/verify-usage '{"attempt":"ATTEMPT_ID","input":1200,"output":320}'
```

This operator operation affects weekly accounting only. It cannot mark the execution successful or replay its effects.
A repeated identical verification has no additional effect. Orux rejects conflicting totals.
A reported bound violation stops further admissions for the affected week. Investigate the provider before resuming.

## Roll back

Restore the earlier limits file and restart the service. Restore earlier workflow revisions separately if necessary.
Keep the database and receipts. Preserve unresolved work for review.
The ledger retains weekly admissions across policy changes.
Usage outside an enabled weekly policy has no weekly reservation or retrospective pricing.
