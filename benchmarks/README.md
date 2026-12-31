# Brain benchmark records

Use this area to compare measured brain behaviour across revisions.
The [benchmark harness](../tests/benchmarks/README.md) contains the runners and scoring instructions.

## Baselines

Use the automatic output record for new Reasoning Gym comparisons.
Compare each model against its Managed Agent and fresh brain on the same profile.
The first two runs used a 768-token output cap. Retain them for historical analysis.

| Date | Suite | Environment | Revision | Results |
| --- | --- | --- | --- | --- |
| 2026-12-30 | Reasoning Gym | Host | [Automatic at 100b2b6](https://github.com/Xin-Software/Orux/commit/100b2b6b219f533a5f4f5b87f4b49f39ce183473) | [Current model and brain baselines, 896 trials](reasoning-gym/2026-12-30-automatic/README.md) |
| 2026-12-30 | Reasoning Gym | Host | [Managed Agent at e5bfb7a](https://github.com/Xin-Software/Orux/commit/e5bfb7a9c474f911b0fe334d856e9e12849249a5) | [Capped model, 448 trials](reasoning-gym/2026-12-30-managed/README.md) |
| 2026-12-30 | Reasoning Gym | Host | [dev at 10919b9](https://github.com/Xin-Software/Orux/commit/10919b9a71554d6abea3ee12e4a12dc099f7b292) | [Capped brain and controls, 1,088 trials](reasoning-gym/2026-12-30-dev/README.md) |

## Comparisons

- [Experience, cold performance and native action reuse](experience/2026-12-31-host/README.md) compares 3,520 decisions and 96 simulated publishing jobs on Host.

- [Continuous feedback and confidence calibration](continuous/2026-12-31-host/README.md) compares 1,600 Host decisions across five conditions.

- [Prediction and independent checks](reasoning-gym/2026-12-30-deliberation/README.md) compares 2,944 live trials on Luna and Sol.

- [Awareness, guidance and provisional forecasts](reasoning-gym/2026-12-30-awareness/README.md) covers 1,688 live Host turns with automatic output length.

- [Callable Decide, harder operational choices and diagnostic replays](reasoning-gym/2026-12-30-callable/README.md) covers 838 new Host trials.

- [Decide and selective routing against dev on Host](reasoning-gym/2026-12-30-decide/README.md) covers 998 new Luna and Sol trials.

## Record a comparison

1. Create a directory under the suite using the date and a short variant name.
2. Record the tested commits, workflow runs, models, budgets, environment and dataset version.
3. Save the metrics for each trial. Exclude credentials, prompts, model responses and tool arguments.
4. Check completeness and match the prompt and reference hashes against the baseline before comparing results.
5. Report accuracy, paired gains and losses, token use, latency, failures and limitations.
6. Link the comparison to its baseline and add it to this index. Preserve previous records.

Keep quick, full and qualification results separate. Compare each variant with the same model and profile.


1. Create a directory under the suite using the date and a short variant name.
2. Record the tested commits, workflow runs, models, budgets, environment and dataset version.
3. Save the metrics for each trial. Exclude credentials, prompts, model responses and tool arguments.
4. Check completeness and match the prompt and reference hashes against the baseline before comparing results.
5. Report accuracy, paired gains and losses, token use, latency, failures and limitations.
6. Link the comparison to its baseline and add it to this index. Preserve previous records.

Keep quick, full and qualification results separate. Compare each variant with the same model and profile.
