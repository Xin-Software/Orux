# Brain benchmark records

Use this area to compare measured brain behaviour across revisions.
The [benchmark harness](../tests/benchmarks/README.md) contains the runners and scoring instructions.

## Baselines

Use the Managed Agent as the model reference for each new Reasoning Gym comparison.
Use the fresh dev brain as the original architecture reference.
Compare the same model, questions and profile. Retain direct inference as a separate diagnostic control.

| Date | Suite | Environment | Revision | Results |
| --- | --- | --- | --- | --- |
| 2026-12-30 | Reasoning Gym | Host | [Managed Agent at e5bfb7a](https://github.com/Xin-Software/Orux/commit/e5bfb7a9c474f911b0fe334d856e9e12849249a5) | [Model baseline, 448 trials](reasoning-gym/2026-12-30-managed/README.md) |
| 2026-12-30 | Reasoning Gym | Host | [dev at 10919b9](https://github.com/Xin-Software/Orux/commit/10919b9a71554d6abea3ee12e4a12dc099f7b292) | [Luna and Sol, 1,088 trials](reasoning-gym/2026-12-30-dev/README.md) |

## Record a comparison

1. Create a directory under the suite using the date and a short variant name.
2. Record the tested commits, workflow runs, models, budgets, environment and dataset version.
3. Save the metrics for each trial. Exclude credentials, prompts, model responses and tool arguments.
4. Check completeness and match the prompt and reference hashes against the baseline before comparing results.
5. Report accuracy, paired gains and losses, token use, latency, failures and limitations.
6. Link the comparison to its baseline and add it to this index. Preserve previous records.

Keep quick, full and qualification results separate. Compare each variant with the same model and profile.
