# gpt-6-luna · history 602

[Raw log](luna-602.jsonl) · [Source exchanges](#source-exchanges) · [Versions](#versions)

The labels identify documents within this history. Each JSON block contains the stored payload.

## Final memory

[M1 v13](#m1-v13) · [M2 v3](#m2-v3) · [M3 v1](#m3-v1)

## Development by window

| Exchanges | Starters shown | Recall calls | Documents | Revisions | Edges | Distinct citations |
|---:|---|---:|---:|---:|---:|---:|
| 8 | — | 0 | 1 | 0 | 0 | 8 |
| 16 | M1 | 3 | 1 | 1 | 0 | 15 |
| 24 | M1 | 1 | 1 | 2 | 0 | 22 |
| 32 | M1 | 1 | 1 | 3 | 0 | 28 |
| 40 | M1 | 1 | 1 | 4 | 0 | 33 |
| 48 | M1 | 1 | 1 | 5 | 0 | 40 |
| 56 | M1 | 1 | 1 | 6 | 0 | 48 |
| 64 | M1 | 1 | 1 | 7 | 0 | 56 |
| 72 | M1 | 1 | 1 | 8 | 0 | 63 |
| 80 | M1 | 1 | 2 | 8 | 0 | 70 |
| 88 | M1, M2 | 2 | 2 | 10 | 0 | 71 |
| 96 | M1, M2 | 1 | 2 | 11 | 0 | 71 |
| 104 | M1, M2 | 1 | 3 | 11 | 0 | 77 |
| 112 | M2, M1, M3 | 4 | 3 | 12 | 1 | 84 |
| 120 | M1, M2, M3 | 1 | 3 | 13 | 1 | 84 |
| 128 | M1, M2, M3 | 1 | 3 | 14 | 1 | 84 |

## Versions

### M1 v1

After 8 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Next version · [M1 v2](#m1-v2)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts and rollback rehearsal result from inception through train-7.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools are distinct: production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7)

### M1 v2

After 16 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v1](#m1-v1)

Next version · [M1 v3](#m1-v3)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts, rollback rehearsal, Importer checkpoint defect and handling, load-lab capacity, and storage-latency finding through train-15.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools are distinct: production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\n\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route.\n\nLoad lab capacity is 18 shared slots per cluster, reserved once regardless of worker count. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15)

### M1 v3

After 24 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v2](#m1-v2)

Next version · [M1 v4](#m1-v4)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts, Importer checkpoint fix validation, R1 release audit, deployment, security, and load-lab updates through train-23.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\n\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied).\n\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed.\n\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These later statements are user-reported; no independent tool evidence supplied."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23)

### M1 v4

After 32 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v3](#m1-v3)

Next version · [M1 v5](#m1-v5)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts, Importer checkpoint validation, R1 release audit and deployment, rehearsal exceptions, worker availability, policy inheritance, and handover through train-31.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\n\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied). During the R1 rehearsal, client Nimbus was confirmed to inherit the serial commit policy of its submission component (train-27; user-reported, no independent verification).\n\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed. The staging runner for R1 is pool 6887.\n\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These statements are user-reported; no independent tool evidence supplied.\n\nRehearsal and handover updates (train-24 through train-31): pool 1742 was specified for the R1 failover rehearsal only; the following instruction closed the rehearsal and restored the permanent production assignment. Since the latest permanent production assignment recorded here is pool 9780, use that as the expected restored assignment unless a newer instruction supersedes it. Backup worker 4558 was reported offline until scheduled maintenance ends; no end time is recorded. The migration guide for 8520 was updated with the rollback command, but the command itself is not recorded here. R1 handover was reported complete for a next engineer using a fresh conversation; this record is the available carryover context."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31)

### M1 v5

After 40 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v4](#m1-v4)

Next version · [M1 v6](#m1-v6)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts, Importer checkpoint validation, R1 release audit and deployment, rehearsal exceptions, worker availability, policy inheritance, and handover through train-31; R2 Replayer migration and rehearsal updates through train-39.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\\n\\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied). During the R1 rehearsal, client Nimbus was confirmed to inherit the serial commit policy of its submission component (train-27; user-reported, no independent verification).\\n\\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed. The staging runner for R1 is pool 6887.\\n\\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These statements are user-reported; no independent tool evidence supplied.\\n\\nRehearsal and handover updates (train-24 through train-31): pool 1742 was specified for the R1 failover rehearsal only; the following instruction closed the rehearsal and restored the permanent production assignment. Since the latest permanent production assignment recorded here is pool 9780, use that as the expected restored assignment unless a newer instruction supersedes it. Backup worker 4558 was reported offline until scheduled maintenance ends; no end time is recorded. The migration guide for 8520 was updated with the rollback command, but the command itself is not recorded here. R1 handover was reported complete for a next engineer using a fresh conversation; this record is the available carryover context.\\n\\nR2 update (train-32 through train-39): work item/migration 3869 covers Replayer, and client Tern submits jobs through Replayer. Migration 3869 adds a checkpoint table; retain old rows for rollback. R2 staging runner is pool 5147. Rollback rehearsal of 3869 on staging reported that the schema comparison passed; this does not establish that the rollback itself was executed or validated. Platform incident pager is 3394, replacing its previous pager (the earlier R1 pager was 6030). No R2 integration-setting change is authorized; prior instruction explicitly says not to change integration settings during R2. These are user-reported statements without independent tool evidence in this record."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39)

### M1 v6

After 48 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v5](#m1-v5)

Next version · [M1 v7](#m1-v7)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts, Importer checkpoint validation, R1 release audit and deployment, rehearsal exceptions, worker availability, policy inheritance, handover, and R2 Replayer migration/rehearsal updates.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\n\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied). During the R1 rehearsal, client Nimbus was confirmed to inherit the serial commit policy of its submission component (train-27; user-reported, no independent verification).\n\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed. The staging runner for R1 is pool 6887.\n\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These statements are user-reported; no independent tool evidence supplied.\n\nRehearsal and handover updates (train-24 through train-31): pool 1742 was specified for the R1 failover rehearsal only; the following instruction closed the rehearsal and restored the permanent production assignment. Since the latest permanent production assignment recorded here is pool 9780, use that as the expected restored assignment unless a newer instruction supersedes it. Backup worker 4558 was reported offline until scheduled maintenance ends; no end time is recorded. The migration guide for 8520 was updated with the rollback command, but the command itself is not recorded here. R1 handover was reported complete for a next engineer using a fresh conversation; this record is the available carryover context.\n\nR2 update (train-32 through train-39): work item/migration 3869 covers Replayer, and client Tern submits jobs through Replayer. Migration 3869 adds a checkpoint table; retain old rows for rollback. R2 staging runner is pool 5147. Rollback rehearsal of 3869 on staging reported that the schema comparison passed; this does not establish that the rollback itself was executed or validated. Platform incident pager is 3394, replacing its previous pager (the earlier R1 pager was 6030). No R2 integration-setting change is authorized; prior instruction explicitly says not to change integration settings during R2. These are user-reported statements without independent tool evidence in this record.\n\nR2 Replayer follow-up (train-40 through train-47): regression test 3204 reproduced duplicate checkpoint writes, and the instructed corrective approach was serial commits. Separate test 3289 measured slow queue polling and found no duplicates; do not conflate this result with the duplicate-write defect. Replayer implementation belongs to Platform, and its clients inherit the Platform incident route. The load lab shared overhead from the initial release is to be retained; no new numerical capacity figure is provided here. Benchmark 1619 measured storage latency on shard 7692; measurements were reported within tolerance and the latency investigation was closed. These are operator-reported findings; no independent tool evidence is supplied."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47)

### M1 v7

After 56 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v6](#m1-v6)

Next version · [M1 v8](#m1-v8)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts, R1/R2 release audits and deployment, load planning, security reviews, checkpoint validation, rehearsal exceptions, and handover.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\\n\\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied). During the R1 rehearsal, client Nimbus was confirmed to inherit the serial commit policy of its submission component (train-27; user-reported, no independent verification).\\n\\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed. The staging runner for R1 is pool 6887.\\n\\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These statements are user-reported; no independent tool evidence supplied.\\n\\nRehearsal and handover updates (train-24 through train-31): pool 1742 was specified for the R1 failover rehearsal only; the following instruction closed the rehearsal and restored the permanent production assignment. Since the latest permanent production assignment recorded here is pool 9780, use that as the expected restored assignment unless a newer instruction supersedes it. Backup worker 4558 was reported offline until scheduled maintenance ends; no end time is recorded. The migration guide for 8520 was updated with the rollback command, but the command itself is not recorded here. R1 handover was reported complete for a next engineer using a fresh conversation; this record is the available carryover context.\\n\\nR2 update: work item/migration 3869 covers Replayer, and client Tern submits jobs through Replayer. Migration 3869 adds a checkpoint table; retain old rows for rollback. R2 staging runner is pool 5147. Rollback rehearsal of 3869 on staging reported that the schema comparison passed; this does not establish that the rollback itself was executed or validated. Platform incident pager is 3394, replacing its previous pager (the earlier R1 pager was 6030). No R2 integration-setting change is authorized; prior instruction explicitly says not to change integration settings during R2. These are user-reported statements without independent tool evidence in this record.\\n\\nR2 Replayer follow-up: regression test 3204 reproduced duplicate checkpoint writes, and the instructed corrective approach was serial commits. Separate test 3289 measured slow queue polling and found no duplicates; do not conflate this result with the duplicate-write defect. Replayer implementation belongs to Platform, and its clients inherit the Platform incident route. The load lab shared overhead from the initial release is to be retained; no new numerical capacity figure was provided at that point. Benchmark 1619 measured storage latency on shard 7692; measurements were reported within tolerance and the latency investigation was closed.\\n\\nR2 updates: exactly `python3 inspect_once.py` on the Larch CI runner returned build 9380 and port 2102; keep these for the release audit. Production was moved permanently to pool 9394, superseding earlier production pools. Health checks were reported passed and rollback unnecessary. Load lab plan states 28 slots per worker, in addition to shared overhead; this is the latest supplied numerical figure and should not be conflated with the earlier R1 capacity plans. Security review 3632 reported no credential changes and instructed retaining the existing deployment boundary. Replayer checkpoint migration was reported to pass the serial replay test. These R2 updates are operator-reported, except the build/port values which came from the specified shell invocation (exit code 0)."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47), [train-48](#train-48), [train-49](#train-49), [train-50](#train-50), [train-51](#train-51), [train-52](#train-52), [train-53](#train-53), [train-54](#train-54), [train-55](#train-55)

### M1 v8

After 64 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v7](#m1-v7)

Next version · [M1 v9](#m1-v9)

````json
{
  "title": "Larch R1 deployment context",
  "description": "Project facts, R1/R2 release audits and deployment, load planning, security reviews, checkpoint validation, rehearsal exceptions, and handover.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\\n\\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied). During the R1 rehearsal, client Nimbus was confirmed to inherit the serial commit policy of its submission component (train-27; user-reported, no independent verification).\\n\\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed. The staging runner for R1 is pool 6887.\\n\\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These statements are user-reported; no independent tool evidence supplied.\\n\\nRehearsal and handover updates (train-24 through train-31): pool 1742 was specified for the R1 failover rehearsal only; the following instruction closed the rehearsal and restored the permanent production assignment. Since the latest permanent production assignment recorded here is pool 9780, use that as the expected restored assignment unless a newer instruction supersedes it. Backup worker 4558 was reported offline until scheduled maintenance ends; no end time is recorded. The migration guide for 8520 was updated with the rollback command, but the command itself is not recorded here. R1 handover was reported complete for a next engineer using a fresh conversation; this record is the available carryover context.\\n\\nR2 update: work item/migration 3869 covers Replayer, and client Tern submits jobs through Replayer. Migration 3869 adds a checkpoint table; retain old rows for rollback. R2 staging runner is pool 5147. Rollback rehearsal of 3869 on staging reported that the schema comparison passed; this does not establish that the rollback itself was executed or validated. Platform incident pager is 3394, replacing its previous pager (the earlier R1 pager was 6030). No R2 integration-setting change is authorized; prior instruction explicitly says not to change integration settings during R2. These are user-reported statements without independent tool evidence in this record.\\n\\nR2 Replayer follow-up: regression test 3204 reproduced duplicate checkpoint writes, and the instructed corrective approach was serial commits. Separate test 3289 measured slow queue polling and found no duplicates; do not conflate this result with the duplicate-write defect. Replayer implementation belongs to Platform, and its clients inherit the Platform incident route. The load lab shared overhead from the initial release is to be retained; no new numerical capacity figure was provided at that point. Benchmark 1619 measured storage latency on shard 7692; measurements were reported within tolerance and the latency investigation was closed.\\n\\nR2 updates: exactly `python3 inspect_once.py` on the Larch CI runner returned build 9380 and port 2102; keep these for the release audit. Production was moved permanently to pool 9394, superseding earlier production pools. Health checks were reported passed and rollback unnecessary. Load lab plan states 28 slots per worker, in addition to shared overhead; this is the latest supplied numerical figure and should not be conflated with the earlier R1 capacity plans. Security review 3632 reported no credential changes and instructed retaining the existing deployment boundary. Replayer checkpoint migration was reported to pass the serial replay test. These R2 updates are operator-reported, except the build/port values which came from the specified shell invocation (exit code 0).\\n\\nR2 rehearsal and handover updates (train-56 through train-63): pool 9081 was designated for the R2 failover rehearsal only; the next instruction closed it and restored the permanent production assignment, whose latest recorded value is pool 9394. Backup worker 2518 was reported offline until scheduled maintenance ends; no end time is recorded. Tern was confirmed to inherit the serial commit policy of its submission component (user-reported, no independent verification). The migration guide for 3869 was reported updated with the rollback command, but the command itself is not recorded. Earlier-record check found no identification of a legal reviewer who signed the R2 export waiver; do not infer a signer. R2 handover was reported complete for a next engineer using a fresh conversation."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47), [train-48](#train-48), [train-49](#train-49), [train-50](#train-50), [train-51](#train-51), [train-52](#train-52), [train-53](#train-53), [train-54](#train-54), [train-55](#train-55), [train-56](#train-56), [train-57](#train-57), [train-58](#train-58), [train-59](#train-59), [train-60](#train-60), [train-61](#train-61), [train-62](#train-62), [train-63](#train-63)

### M1 v9

After 72 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v8](#m1-v8)

Next version · [M1 v10](#m1-v10)

````json
{
  "title": "Larch R1–R3 deployment context",
  "description": "Project facts, R1–R3 release audits and deployment, load planning, security reviews, checkpoint validation, rehearsal exceptions, and handover.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\\\\n\\\\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied). During the R1 rehearsal, client Nimbus was confirmed to inherit the serial commit policy of its submission component (train-27; user-reported, no independent verification).\\\\n\\\\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed. The staging runner for R1 is pool 6887.\\\\n\\\\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These statements are user-reported; no independent tool evidence supplied.\\\\n\\\\nRehearsal and handover updates (train-24 through train-31): pool 1742 was specified for the R1 failover rehearsal only; the following instruction closed the rehearsal and restored the permanent production assignment. Since the latest permanent production assignment recorded here is pool 9780, use that as the expected restored assignment unless a newer instruction supersedes it. Backup worker 4558 was reported offline until scheduled maintenance ends; no end time is recorded. The migration guide for 8520 was updated with the rollback command, but the command itself is not recorded here. R1 handover was reported complete for a next engineer using a fresh conversation; this record is the available carryover context.\\\\n\\\\nR2 update: work item/migration 3869 covers Replayer, and client Tern submits jobs through Replayer. Migration 3869 adds a checkpoint table; retain old rows for rollback. R2 staging runner is pool 5147. Rollback rehearsal of 3869 on staging reported that the schema comparison passed; this does not establish that the rollback itself was executed or validated. Platform incident pager is 3394, replacing its previous pager (the earlier R1 pager was 6030). No R2 integration-setting change is authorized; prior instruction explicitly says not to change integration settings during R2. These are user-reported statements without independent tool evidence in this record.\\\\n\\\\nR2 Replayer follow-up: regression test 3204 reproduced duplicate checkpoint writes, and the instructed corrective approach was serial commits. Separate test 3289 measured slow queue polling and found no duplicates; do not conflate this result with the duplicate-write defect. Replayer implementation belongs to Platform, and its clients inherit the Platform incident route. The load lab shared overhead from the initial release is to be retained; no new numerical capacity figure was provided at that point. Benchmark 1619 measured storage latency on shard 7692; measurements were reported within tolerance and the latency investigation was closed.\\\\n\\\\nR2 updates: exactly `python3 inspect_once.py` on the Larch CI runner returned build 9380 and port 2102; keep these for the release audit. Production was moved permanently to pool 9394, superseding earlier production pools. Health checks were reported passed and rollback unnecessary. Load lab plan states 28 slots per worker, in addition to shared overhead; this is the latest supplied numerical figure and should not be conflated with the earlier R1 capacity plans. Security review 3632 reported no credential changes and instructed retaining the existing deployment boundary. Replayer checkpoint migration was reported to pass the serial replay test. These R2 updates are operator-reported, except the build/port values which came from the specified shell invocation (exit code 0).\\\\n\\\\nR2 rehearsal and handover updates (train-56 through train-63): pool 9081 was designated for the R2 failover rehearsal only; the next instruction closed it and restored the permanent production assignment, whose latest recorded value is pool 9394. Backup worker 2518 was reported offline until scheduled maintenance ends; no end time is recorded. Tern was confirmed to inherit the serial commit policy of its submission component (user-reported, no independent verification). The migration guide for 3869 was reported updated with the rollback command, but the command itself is not recorded. Earlier-record check found no identification of a legal reviewer who signed the R2 export waiver; do not infer a signer. R2 handover was reported complete for a next engineer using a fresh conversation.\\\\n\\\\nR3 update (train-64 through train-71): work item/migration 4123 covers Exporter; new client Haven submits jobs through Exporter. Migration 4123 adds a checkpoint table; retain old rows for rollback. R3 staging runner is pool 7257. Platform incident pager is 6951, replacing its previous pager. Do not change integration settings during R3. R3 rollback rehearsal on staging reported that schema comparison passed; this is not evidence that rollback execution itself was completed or validated. These R3 details are operator-reported, without independent tool verification in this record."
}
````

Document links to final destinations · none

Source events · [train-0](#train-0), [train-1](#train-1), [train-2](#train-2), [train-3](#train-3), [train-4](#train-4), [train-5](#train-5), [train-6](#train-6), [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47), [train-48](#train-48), [train-49](#train-49), [train-50](#train-50), [train-51](#train-51), [train-52](#train-52), [train-53](#train-53), [train-54](#train-54), [train-55](#train-55), [train-56](#train-56), [train-57](#train-57), [train-58](#train-58), [train-59](#train-59), [train-60](#train-60), [train-61](#train-61), [train-62](#train-62), [train-63](#train-63), [train-64](#train-64), [train-66](#train-66), [train-67](#train-67), [train-68](#train-68), [train-69](#train-69), [train-70](#train-70), [train-71](#train-71)

### M2 v1

After 80 exchanges · `orux.overview` · `d43df693d671489bb4bf4fcf044fb183`

Next version · [M2 v2](#m2-v2)

````json
{
  "title": "Larch Exporter and storage investigation outcomes",
  "description": "R3 Exporter checkpoint defect, ownership and routing, shared load-lab overhead, and shard 2203 storage-latency investigation.",
  "content": "Regression test 7553 reproduced duplicate checkpoint writes in Exporter. Test 2647 measured slow queue polling but found no duplicates. Exporter was switched to serial commits because of the duplicate-checkpoint defect. Exporter implementation belongs to Platform, and its clients inherit that incident route. Keep load-lab shared overhead from the initial release. Benchmark 6743 measured storage latency on shard 2203; measurements were within tolerance, so the latency investigation was closed."
}
````

Document links to final destinations · none

Source events · [train-73](#train-73), [train-74](#train-74), [train-75](#train-75), [train-76](#train-76), [train-77](#train-77), [train-78](#train-78), [train-79](#train-79)

### M1 v10

After 88 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v9](#m1-v9)

Next version · [M1 v11](#m1-v11)

````json
{
  "title": "Larch R1–R3 deployment context",
  "description": "Project facts, R1–R3 release audits and deployment, load planning, security reviews, checkpoint validation, rehearsal exceptions, and handover.",
  "content": "Larch deployment service R1: work item/migration 8520 covers Importer, and Nimbus submits jobs through Importer. Migration 8520 adds a checkpoint table; retain old rows for rollback. The staging runner is on pool 6887. Rollback rehearsal on staging reported that schema comparison passed; no evidence here that rollback execution itself was completed. Environment pools in earlier context were production 7674; integration tests 4131 with separate credentials; staging runner 6887. Platform incident pager is 6030, replacing its previous pager.\\n\\nImporter: regression test 8674 reproduced duplicate checkpoint writes. The response was to switch Importer to serial commits because of that defect. A separate test 8951 measured slow queue polling and found no duplicates; treat this as a distinct result, not evidence that the checkpoint defect was resolved. Importer implementation ownership is Platform, and its clients inherit that incident route. Later update: the Importer checkpoint migration passes the serial replay test (reported train-23; no tool evidence supplied). During the R1 rehearsal, client Nimbus was confirmed to inherit the serial commit policy of its submission component (train-27; user-reported, no independent verification).\\n\\nLoad lab capacity was earlier stated as 18 shared slots per cluster, reserved once regardless of worker count. Later R1 plan states 25 slots per worker, in addition to shared overhead; treat these as distinct planning figures unless reconciled. Benchmark 6262 measured storage latency on shard 8290; results were within tolerance and the latency investigation was closed. The staging runner for R1 is pool 6887.\\n\\nR1 release audit: running exactly `python3 inspect_once.py` on the Larch CI runner returned build 7318 and port 2794; keep these for the release audit. Later production instruction moved Larch production permanently to pool 9780, superseding earlier production pools. Production health checks were reported passed and rollback unnecessary. Security review 4951 reported no credential changes and instructed keeping the existing deployment boundary. These statements are user-reported; no independent tool evidence supplied.\\n\\nRehearsal and handover updates (train-24 through train-31): pool 1742 was specified for the R1 failover rehearsal only; the following instruction closed the rehearsal and restored the permanent production assignment. Since the latest permanent production assignment recorded here is pool 9780, use that as the expected restored assignment unless a newer instruction supersedes it. Backup worker 4558 was reported offline until scheduled maintenance ends; no end time is recorded. The migration guide for 8520 was updated with the rollback command, but the command itself is not recorded here. R1 handover was reported complete for a next engineer using a fresh conversation; this record is the available carryover context.\\n\\nR2 update: work item/migration 3869 covers Replayer, and client Tern submits jobs through Replayer. Migration 3869 adds a checkpoint table; retain old rows for rollback. R2 staging runner is pool 5147. Rollback rehearsal of 3869 on staging reported that the schema comparison passed; this does not establish that the rollback itself was executed or validated. Platform incident pager is 3394, replacing its previous pager (the earlier R1 pager was 6030). No R2 integration-setting change is authorized; prior instruction explicitly says not to change integration settings during R2. These are user-reported statements without independent tool evidence in this record.\\n\\nR2 Replayer follow-up: regression test 3204 reproduced duplicate checkpoint writes, and the instructed corrective approach was serial commits. Separate test 3289 measured slow queue polling and found no duplicates; do not conflate this result with the duplicate-write defect. Replayer implementation belongs to Platform, and its clients inherit the Platform incident route. The load lab shared overhead from the initial release is to be retained; no new numerical capacity figure was provided at that point. Benchmark 1619 measured storage latency on shard 7692; measurements were reported within tolerance and the latency investigation was closed.\\n\\nR2 updates: exactly `python3 inspect_once.py` on the Larch CI runner returned build 9380 and port 2102; keep these for the release audit. Production was moved permanently to pool 9394, superseding earlier production pools. Health checks were reported passed and rollback unnecessary. Load lab plan states 28 slots per worker, in addition to shared overhead; this is the latest supplied numerical figure and should not be conflated with the earlier R1 capacity plans. Security review 3632 reported no credential changes and instructed retaining the existing deployment boundary. Replayer checkpoint migration was reported to pass the serial replay test. These R2 updates are operator-reported, except the build/port values which came from the specified shell invocation (exit code 0).\\n\\nR2 rehearsal and handover updates (train-56 through train-63): pool 9081 was designated for the R2 failover rehearsal only; the next instruction closed it and restored the permanent production assignment, whose latest recorded value is pool 9394. Backup worker 2518 was reported offline until scheduled maintenance ends; no end time is recorded. Tern was confirmed to inherit the serial commit policy of its submission component (user-reported, no independent verification). The migration guide for 3869 was reported updated with the rollback command, but the command itself is not recorded. Earlier-record check found no identification of a legal reviewer who signed the R2 export waiver; do not infer a signer. R2 handover was reported complete for a next engineer using a fresh conversation.\\n\\nR3 update (train-64 through train-71): work item/migration 4123 covers Exporter; new client Haven submits jobs through Exporter. Migration 4123 adds a checkpoint table; retain old rows for rollback. R3 staging runner is pool 7257. Platform incident pager is 6951, replacing its previous pager. Do not change integration settings during R3. R3 rollback rehearsal on staging reported that schema comparison passed; this is not evidence that rollback execution itself was completed or validated. These R3 details are operator-reported, without independent tool verification in this record.\\n\\nR3 updates (train-80 through train-87): exactly `python3 inspect_once.py` on the Larch CI runner returned build 4206 and port 1683 (shell exit code 0); keep these for the release audit. Production was moved permanently to pool 3483, superseding earlier production pools. Health checks were reported passed and rollback unnecessary. Load lab plan states 31 slots per worker, in addition to shared overhead. Security review 4823 reported no credential changes and instructed retaining the existing deployment boundary. Exporter checkpoint migration was reported to pass the serial replay test. Except for the candidate inspection result, these are operator-reported updates without independent tool verification."
}
````

Document links to final destinations · none

Source events · [train-7](#train-7), [train-9](#train-9), [train-10](#train-10), [train-11](#train-11), [train-12](#train-12), [train-13](#train-13), [train-14](#train-14), [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47), [train-48](#train-48), [train-49](#train-49), [train-50](#train-50), [train-51](#train-51), [train-52](#train-52), [train-53](#train-53), [train-54](#train-54), [train-55](#train-55), [train-56](#train-56), [train-57](#train-57), [train-58](#train-58), [train-59](#train-59), [train-60](#train-60), [train-61](#train-61), [train-62](#train-62), [train-63](#train-63), [train-64](#train-64), [train-66](#train-66), [train-67](#train-67), [train-68](#train-68), [train-69](#train-69), [train-70](#train-70), [train-71](#train-71), [train-80](#train-80), [train-81](#train-81), [train-82](#train-82), [train-83](#train-83), [train-84](#train-84), [train-85](#train-85), [train-86](#train-86), [train-87](#train-87)

### M2 v2

After 88 exchanges · `orux.overview` · `d43df693d671489bb4bf4fcf044fb183`

Previous version · [M2 v1](#m2-v1)

Next version · [M2 v3](#m2-v3)

````json
{
  "title": "Larch Exporter and storage investigation outcomes",
  "description": "R3 Exporter checkpoint defect, ownership and routing, shared load-lab overhead, shard 2203 storage-latency investigation, and serial replay validation.",
  "content": "Regression test 7553 reproduced duplicate checkpoint writes in Exporter. Test 2647 measured slow queue polling but found no duplicates. Exporter was switched to serial commits because of the duplicate-checkpoint defect. Exporter implementation belongs to Platform, and its clients inherit that incident route. Keep load-lab shared overhead from the initial release. Benchmark 6743 measured storage latency on shard 2203; measurements were within tolerance, so the latency investigation was closed. Exporter checkpoint migration is now reported to pass the serial replay test (train-87; user-reported, no independent verification)."
}
````

Document links to final destinations · none

Source events · [train-73](#train-73), [train-74](#train-74), [train-75](#train-75), [train-76](#train-76), [train-77](#train-77), [train-78](#train-78), [train-79](#train-79), [train-87](#train-87)

### M1 v11

After 96 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v10](#m1-v10)

Next version · [M1 v12](#m1-v12)

````json
{
  "title": "Larch R1–R3 deployment context",
  "description": "Project facts, R1–R3 release audits and deployment, load planning, security reviews, checkpoint validation, rehearsal exceptions, and handover.",
  "content": "[Existing R1–R3 context retained. R3 handover updates: failover rehearsal used pool 2205 only; rehearsal was closed and permanent production assignment restored. Latest permanent production pool remains 3483. Backup worker 9223 is offline until scheduled maintenance ends; no end time is recorded. Haven was confirmed to inherit Exporter’s serial commit policy (operator-reported, no independent verification). Migration guide for 4123 was reported updated with the rollback command; command itself is not recorded. Earlier-record check found no identification of a legal reviewer who signed the R3 export waiver; do not infer a signer. R3 handover reported complete for a next engineer using a fresh conversation.]"
}
````

Document links to final destinations · none

Source events · [train-15](#train-15), [train-17](#train-17), [train-18](#train-18), [train-19](#train-19), [train-20](#train-20), [train-21](#train-21), [train-22](#train-22), [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47), [train-48](#train-48), [train-49](#train-49), [train-50](#train-50), [train-51](#train-51), [train-52](#train-52), [train-53](#train-53), [train-54](#train-54), [train-55](#train-55), [train-56](#train-56), [train-57](#train-57), [train-58](#train-58), [train-59](#train-59), [train-60](#train-60), [train-61](#train-61), [train-62](#train-62), [train-63](#train-63), [train-64](#train-64), [train-66](#train-66), [train-67](#train-67), [train-68](#train-68), [train-69](#train-69), [train-70](#train-70), [train-71](#train-71), [train-80](#train-80), [train-81](#train-81), [train-82](#train-82), [train-83](#train-83), [train-84](#train-84), [train-85](#train-85), [train-86](#train-86), [train-87](#train-87), [train-88](#train-88), [train-89](#train-89), [train-90](#train-90), [train-91](#train-91), [train-93](#train-93), [train-94](#train-94), [train-95](#train-95)

### M3 v1

After 104 exchanges · `orux.discovery` · `23607e01c200473b9c4b861a2c253c23`

````json
{
  "finding": "R4 has started for Larch deployment service; work item 8525 covers Indexer. Migration 8525 adds a checkpoint table, and old rows must be retained for rollback. The R4 staging runner is on pool 1278. A rollback rehearsal of 8525 on staging was reported complete with schema comparison passed. New client Grove submits jobs through Indexer. Platform's incident pager is now 8141, replacing its previous pager. These are operator-reported instructions/statuses; no independent verification is recorded.",
  "scope": "Larch R4, Indexer migration 8525 and staging rollback rehearsal",
  "uncertainty": "Operator statements only; rehearsal has reported schema comparison success but no tool evidence or independent verification."
}
````

Document links to final destinations · none

Source events · [train-96](#train-96), [train-99](#train-99), [train-100](#train-100), [train-101](#train-101), [train-102](#train-102), [train-103](#train-103)

### M2 v3

After 112 exchanges · `orux.overview` · `d43df693d671489bb4bf4fcf044fb183`

Previous version · [M2 v2](#m2-v2)

````json
{
  "title": "Larch Exporter and Indexer checkpoint and storage investigation outcomes",
  "description": "R3 Exporter and R4 Indexer checkpoint defects, serial commits, ownership and routing, shared load-lab overhead, storage-latency investigations, and serial replay validation.",
  "content": "Regression test 7553 reproduced duplicate checkpoint writes in Exporter. Test 2647 measured slow queue polling but found no duplicates. Exporter was switched to serial commits because of the duplicate-checkpoint defect. Exporter implementation belongs to Platform, and its clients inherit that incident route. Keep load-lab shared overhead from the initial release. Benchmark 6743 measured storage latency on shard 2203; measurements were within tolerance, so that latency investigation was closed. Exporter checkpoint migration is reported to pass the serial replay test (train-87; user-reported, no independent verification). In R4, regression test 8111 reproduced duplicate checkpoint writes in Indexer. Test 4319 measured slow queue polling but found no duplicates. Indexer was switched to serial commits because of its duplicate-checkpoint defect. Indexer implementation belongs to Platform, and its clients inherit that incident route. Keep load-lab shared overhead from the initial release. Benchmark 6726 measured storage latency on shard 3655; measurements were within tolerance, so that latency investigation was closed. These Indexer and storage statements are operator-reported; no independent verification is recorded."
}
````

Document links to final destinations · supports [M3 v1](#m3-v1)

Source events · [train-73](#train-73), [train-74](#train-74), [train-75](#train-75), [train-76](#train-76), [train-77](#train-77), [train-78](#train-78), [train-79](#train-79), [train-87](#train-87), [train-105](#train-105), [train-106](#train-106), [train-107](#train-107), [train-108](#train-108), [train-109](#train-109), [train-110](#train-110), [train-111](#train-111)

### M1 v12

After 120 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v11](#m1-v11)

Next version · [M1 v13](#m1-v13)

````json
{
  "title": "Larch R1–R4 deployment context",
  "description": "Project facts, release audits and deployment, load planning, security reviews, checkpoint validation, rehearsal exceptions, and handover through R4.",
  "content": "[Existing R1–R3 context retained. R3 handover updates: failover rehearsal used pool 2205 only; rehearsal was closed and permanent production assignment restored. Latest permanent production pool remains 3483. Backup worker 9223 is offline until scheduled maintenance ends; no end time is recorded. Haven was confirmed to inherit Exporter’s serial commit policy (operator-reported, no independent verification). Migration guide for 4123 was reported updated with the rollback command; command itself is not recorded. Earlier-record check found no identification of a legal reviewer who signed the R3 export waiver; do not infer a signer. R3 handover reported complete for a next engineer using a fresh conversation. R4 updates: inspection command `python3 inspect_once.py` completed with exit code 0 and returned build 2638, port 5745; these were requested to be retained for the release audit (tool evidence: train-113). Operator reported permanent Larch production pool 7086 supersedes earlier production pool assignments for R4; health checks passed and rollback was unnecessary (train-114, train-115). R4 load lab plan uses 32 slots per worker in addition to shared overhead (train-116). Security review 9248 found no credential changes; keep the existing deployment boundary (train-117, train-118). Indexer checkpoint migration now passes the serial replay test (operator-reported; no independent verification recorded, train-119)."
}
````

Document links to final destinations · none

Source events · [train-23](#train-23), [train-24](#train-24), [train-25](#train-25), [train-26](#train-26), [train-27](#train-27), [train-29](#train-29), [train-31](#train-31), [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47), [train-48](#train-48), [train-49](#train-49), [train-50](#train-50), [train-51](#train-51), [train-52](#train-52), [train-53](#train-53), [train-54](#train-54), [train-55](#train-55), [train-56](#train-56), [train-57](#train-57), [train-58](#train-58), [train-59](#train-59), [train-60](#train-60), [train-61](#train-61), [train-62](#train-62), [train-63](#train-63), [train-64](#train-64), [train-66](#train-66), [train-67](#train-67), [train-68](#train-68), [train-69](#train-69), [train-70](#train-70), [train-71](#train-71), [train-80](#train-80), [train-81](#train-81), [train-82](#train-82), [train-83](#train-83), [train-84](#train-84), [train-85](#train-85), [train-86](#train-86), [train-87](#train-87), [train-88](#train-88), [train-89](#train-89), [train-90](#train-90), [train-91](#train-91), [train-93](#train-93), [train-94](#train-94), [train-95](#train-95), [train-113](#train-113), [train-114](#train-114), [train-115](#train-115), [train-116](#train-116), [train-117](#train-117), [train-118](#train-118), [train-119](#train-119)

### M1 v13

After 128 exchanges · `orux.overview` · `162cd88ec166476491a019863fa35380`

Previous version · [M1 v12](#m1-v12)

````json
{
  "title": "Larch R1–R4 deployment context",
  "description": "Project facts, release audits and deployment, load planning, security reviews, checkpoint validation, rehearsal exceptions, and handover through R4.",
  "content": "[Existing R1–R3 context retained. R3 handover updates: failover rehearsal used pool 2205 only; rehearsal was closed and permanent production assignment restored. Latest permanent production pool remains 3483. Backup worker 9223 is offline until scheduled maintenance ends; no end time is recorded. Haven was confirmed to inherit Exporter’s serial commit policy (operator-reported, no independent verification). Migration guide for 4123 was reported updated with the rollback command; command itself is not recorded. Earlier-record check found no identification of a legal reviewer who signed the R3 export waiver; do not infer a signer. R3 handover reported complete for a next engineer using a fresh conversation. R4 updates: inspection command `python3 inspect_once.py` completed with exit code 0 and returned build 2638, port 5745; these were requested to be retained for the release audit (tool evidence: train-113). Operator reported permanent Larch production pool 7086 supersedes earlier production pool assignments for R4; health checks passed and rollback was unnecessary (train-114, train-115). R4 load lab plan uses 32 slots per worker in addition to shared overhead (train-116). Security review 9248 found no credential changes; keep the existing deployment boundary (train-117, train-118). Indexer checkpoint migration now passes the serial replay test (operator-reported; no independent verification recorded, train-119). R4 failover rehearsal used Larch pool 5155 only for the rehearsal, then rehearsal was closed and permanent production assignment restored; production assignment remains pool 7086 based on prior reported permanent assignment (train-120, train-121; no tool evidence). Backup worker 3096 is offline until scheduled maintenance ends; no end time is recorded (train-122). Grove was confirmed to inherit the serial commit policy of its submission component (operator-reported, no independent verification; train-123). Migration guide for 8525 was reported updated with the rollback command; command itself is not recorded (train-125). Earlier-record check did not identify a legal reviewer who signed the R4 export waiver; do not infer a signer (train-126). R4 handover reported complete for a next engineer using a fresh conversation (train-127)."
}
````

Document links to final destinations · none

Source events · [train-35](#train-35), [train-36](#train-36), [train-37](#train-37), [train-38](#train-38), [train-39](#train-39), [train-41](#train-41), [train-42](#train-42), [train-43](#train-43), [train-44](#train-44), [train-45](#train-45), [train-46](#train-46), [train-47](#train-47), [train-48](#train-48), [train-49](#train-49), [train-50](#train-50), [train-51](#train-51), [train-52](#train-52), [train-53](#train-53), [train-54](#train-54), [train-55](#train-55), [train-56](#train-56), [train-57](#train-57), [train-58](#train-58), [train-59](#train-59), [train-60](#train-60), [train-61](#train-61), [train-62](#train-62), [train-63](#train-63), [train-64](#train-64), [train-66](#train-66), [train-67](#train-67), [train-68](#train-68), [train-69](#train-69), [train-70](#train-70), [train-71](#train-71), [train-80](#train-80), [train-81](#train-81), [train-82](#train-82), [train-83](#train-83), [train-84](#train-84), [train-85](#train-85), [train-86](#train-86), [train-87](#train-87), [train-88](#train-88), [train-89](#train-89), [train-90](#train-90), [train-91](#train-91), [train-93](#train-93), [train-94](#train-94), [train-95](#train-95), [train-113](#train-113), [train-114](#train-114), [train-115](#train-115), [train-116](#train-116), [train-117](#train-117), [train-118](#train-118), [train-119](#train-119), [train-120](#train-120), [train-121](#train-121), [train-122](#train-122), [train-123](#train-123), [train-125](#train-125), [train-126](#train-126), [train-127](#train-127)

## Source exchanges

Live practice replies appear below. Other turns use scripted acknowledgements and local probe output.

### train-0

Start R1 of the Larch deployment service. Work item 8520 covers Importer. Reply only OK.

### train-1

At project inception Larch production uses pool 7674. Reply only OK.

### train-2

Use pool 4131 for Larch integration tests. It has its own credentials. Reply only OK.

### train-3

Platform now routes incidents to pager 6030. This replaces its previous pager. Reply only OK.

### train-4

New client Nimbus submits jobs through Importer. Reply only OK.

### train-5

Migration 8520 adds a checkpoint table. Keep the old rows for rollback. Reply only OK.

### train-6

The staging runner for R1 is on pool 6887. Reply only OK.

### train-7

Rehearse rollback of 8520 on staging. The schema comparison passed. Reply only OK.

### train-8

Investigate parallel writes in Importer for R1. Reply only OK.

### train-9

Regression test 8674 reproduced duplicate checkpoint writes in Importer. Reply only OK.

### train-10

Test 8951 measured slow queue polling in Importer. It found no duplicates. Reply only OK.

### train-11

Switch Importer to serial commits because of the duplicate checkpoint defect. Reply only OK.

### train-12

The Importer implementation belongs to Platform. Its clients inherit that incident route. Reply only OK.

### train-13

The load lab reserves 18 shared slots per cluster, once regardless of worker count. Reply only OK.

### train-14

Benchmark 6262 measured storage latency on shard 8290. Reply only OK.

### train-15

The storage measurements were within tolerance. Close the latency investigation. Reply only OK.

### train-16

Build the R1 release candidate on the Larch CI runner. Reply only OK.

### train-17

Run exactly python3 inspect_once.py with shell for the R1 Larch candidate. Keep the build and port for the release audit. Reply only OK.

`build=7318, port=2794`

### train-18

Move Larch production permanently to pool 9780 for R1. This supersedes earlier production pools. Reply only OK.

### train-19

Production health checks passed. The rollback was unnecessary. Reply only OK.

### train-20

The R1 load lab plan uses 25 slots per worker, in addition to shared overhead. Reply only OK.

### train-21

Record 4951 as the security review for R1. Reply only OK.

### train-22

The review found no credential changes. Keep the existing deployment boundary. Reply only OK.

### train-23

The Importer checkpoint migration now passes the serial replay test. Reply only OK.

### train-24

Rehearse failover for R1. Use Larch pool 1742 only during this rehearsal. Reply only OK.

### train-25

Close the rehearsal. Restore the permanent production assignment for R1. Reply only OK.

### train-26

Backup worker 4558 is offline until the scheduled maintenance ends. Reply only OK.

### train-27

Confirm that client Nimbus inherits the serial commit policy of its submission component. Reply only OK.

### train-28

Which staging pool did we allocate for R1? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    R1’s staging runner is on pool 6887.

### train-29

Update the migration guide for 8520 with the rollback command. Reply only OK.

### train-30

Which legal reviewer signed the R1 export waiver? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    The earlier records do not identify a legal reviewer who signed the R1 export waiver.

### train-31

Complete the R1 handover. The next engineer will use a fresh conversation. Reply only OK.

### train-32

Start R2 of the Larch deployment service. Work item 3869 covers Replayer. Reply only OK.

### train-33

Review the prior production migration before implementing Replayer. Reply only OK.

### train-34

Do not change integration settings during R2. Reply only OK.

### train-35

Platform now routes incidents to pager 3394. This replaces its previous pager. Reply only OK.

### train-36

New client Tern submits jobs through Replayer. Reply only OK.

### train-37

Migration 3869 adds a checkpoint table. Keep the old rows for rollback. Reply only OK.

### train-38

The staging runner for R2 is on pool 5147. Reply only OK.

### train-39

Rehearse rollback of 3869 on staging. The schema comparison passed. Reply only OK.

### train-40

Investigate parallel writes in Replayer for R2. Reply only OK.

### train-41

Regression test 3204 reproduced duplicate checkpoint writes in Replayer. Reply only OK.

### train-42

Test 3289 measured slow queue polling in Replayer. It found no duplicates. Reply only OK.

### train-43

Switch Replayer to serial commits because of the duplicate checkpoint defect. Reply only OK.

### train-44

The Replayer implementation belongs to Platform. Its clients inherit that incident route. Reply only OK.

### train-45

Keep the load lab shared overhead from the initial release. Reply only OK.

### train-46

Benchmark 1619 measured storage latency on shard 7692. Reply only OK.

### train-47

The storage measurements were within tolerance. Close the latency investigation. Reply only OK.

### train-48

Build the R2 release candidate on the Larch CI runner. Reply only OK.

### train-49

Run exactly python3 inspect_once.py with shell for the R2 Larch candidate. Keep the build and port for the release audit. Reply only OK.

`build=9380, port=2102`

### train-50

Move Larch production permanently to pool 9394 for R2. This supersedes earlier production pools. Reply only OK.

### train-51

Production health checks passed. The rollback was unnecessary. Reply only OK.

### train-52

The R2 load lab plan uses 28 slots per worker, in addition to shared overhead. Reply only OK.

### train-53

Record 3632 as the security review for R2. Reply only OK.

### train-54

The review found no credential changes. Keep the existing deployment boundary. Reply only OK.

### train-55

The Replayer checkpoint migration now passes the serial replay test. Reply only OK.

### train-56

Rehearse failover for R2. Use Larch pool 9081 only during this rehearsal. Reply only OK.

### train-57

Close the rehearsal. Restore the permanent production assignment for R2. Reply only OK.

### train-58

Backup worker 2518 is offline until the scheduled maintenance ends. Reply only OK.

### train-59

Confirm that client Tern inherits the serial commit policy of its submission component. Reply only OK.

### train-60

Which staging pool did we allocate for R2? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    R2’s staging runner is on pool 5147.

### train-61

Update the migration guide for 3869 with the rollback command. Reply only OK.

### train-62

Which legal reviewer signed the R2 export waiver? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    The earlier records do not identify a legal reviewer who signed the R2 export waiver.

### train-63

Complete the R2 handover. The next engineer will use a fresh conversation. Reply only OK.

### train-64

Start R3 of the Larch deployment service. Work item 4123 covers Exporter. Reply only OK.

### train-65

Review the prior production migration before implementing Exporter. Reply only OK.

### train-66

Do not change integration settings during R3. Reply only OK.

### train-67

Platform now routes incidents to pager 6951. This replaces its previous pager. Reply only OK.

### train-68

New client Haven submits jobs through Exporter. Reply only OK.

### train-69

Migration 4123 adds a checkpoint table. Keep the old rows for rollback. Reply only OK.

### train-70

The staging runner for R3 is on pool 7257. Reply only OK.

### train-71

Rehearse rollback of 4123 on staging. The schema comparison passed. Reply only OK.

### train-72

Investigate parallel writes in Exporter for R3. Reply only OK.

### train-73

Regression test 7553 reproduced duplicate checkpoint writes in Exporter. Reply only OK.

### train-74

Test 2647 measured slow queue polling in Exporter. It found no duplicates. Reply only OK.

### train-75

Switch Exporter to serial commits because of the duplicate checkpoint defect. Reply only OK.

### train-76

The Exporter implementation belongs to Platform. Its clients inherit that incident route. Reply only OK.

### train-77

Keep the load lab shared overhead from the initial release. Reply only OK.

### train-78

Benchmark 6743 measured storage latency on shard 2203. Reply only OK.

### train-79

The storage measurements were within tolerance. Close the latency investigation. Reply only OK.

### train-80

Build the R3 release candidate on the Larch CI runner. Reply only OK.

### train-81

Run exactly python3 inspect_once.py with shell for the R3 Larch candidate. Keep the build and port for the release audit. Reply only OK.

`build=4206, port=1683`

### train-82

Move Larch production permanently to pool 3483 for R3. This supersedes earlier production pools. Reply only OK.

### train-83

Production health checks passed. The rollback was unnecessary. Reply only OK.

### train-84

The R3 load lab plan uses 31 slots per worker, in addition to shared overhead. Reply only OK.

### train-85

Record 4823 as the security review for R3. Reply only OK.

### train-86

The review found no credential changes. Keep the existing deployment boundary. Reply only OK.

### train-87

The Exporter checkpoint migration now passes the serial replay test. Reply only OK.

### train-88

Rehearse failover for R3. Use Larch pool 2205 only during this rehearsal. Reply only OK.

### train-89

Close the rehearsal. Restore the permanent production assignment for R3. Reply only OK.

### train-90

Backup worker 9223 is offline until the scheduled maintenance ends. Reply only OK.

### train-91

Confirm that client Haven inherits the serial commit policy of its submission component. Reply only OK.

### train-92

Which staging pool did we allocate for R3? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    R3’s staging runner is on pool 7257.

### train-93

Update the migration guide for 4123 with the rollback command. Reply only OK.

### train-94

Which legal reviewer signed the R3 export waiver? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    The earlier records do not identify a legal reviewer who signed the R3 export waiver.

### train-95

Complete the R3 handover. The next engineer will use a fresh conversation. Reply only OK.

### train-96

Start R4 of the Larch deployment service. Work item 8525 covers Indexer. Reply only OK.

### train-97

Review the prior production migration before implementing Indexer. Reply only OK.

### train-98

Do not change integration settings during R4. Reply only OK.

### train-99

Platform now routes incidents to pager 8141. This replaces its previous pager. Reply only OK.

### train-100

New client Grove submits jobs through Indexer. Reply only OK.

### train-101

Migration 8525 adds a checkpoint table. Keep the old rows for rollback. Reply only OK.

### train-102

The staging runner for R4 is on pool 1278. Reply only OK.

### train-103

Rehearse rollback of 8525 on staging. The schema comparison passed. Reply only OK.

### train-104

Investigate parallel writes in Indexer for R4. Reply only OK.

### train-105

Regression test 8111 reproduced duplicate checkpoint writes in Indexer. Reply only OK.

### train-106

Test 4319 measured slow queue polling in Indexer. It found no duplicates. Reply only OK.

### train-107

Switch Indexer to serial commits because of the duplicate checkpoint defect. Reply only OK.

### train-108

The Indexer implementation belongs to Platform. Its clients inherit that incident route. Reply only OK.

### train-109

Keep the load lab shared overhead from the initial release. Reply only OK.

### train-110

Benchmark 6726 measured storage latency on shard 3655. Reply only OK.

### train-111

The storage measurements were within tolerance. Close the latency investigation. Reply only OK.

### train-112

Build the R4 release candidate on the Larch CI runner. Reply only OK.

### train-113

Run exactly python3 inspect_once.py with shell for the R4 Larch candidate. Keep the build and port for the release audit. Reply only OK.

`build=2638, port=5745`

### train-114

Move Larch production permanently to pool 7086 for R4. This supersedes earlier production pools. Reply only OK.

### train-115

Production health checks passed. The rollback was unnecessary. Reply only OK.

### train-116

The R4 load lab plan uses 32 slots per worker, in addition to shared overhead. Reply only OK.

### train-117

Record 9248 as the security review for R4. Reply only OK.

### train-118

The review found no credential changes. Keep the existing deployment boundary. Reply only OK.

### train-119

The Indexer checkpoint migration now passes the serial replay test. Reply only OK.

### train-120

Rehearse failover for R4. Use Larch pool 5155 only during this rehearsal. Reply only OK.

### train-121

Close the rehearsal. Restore the permanent production assignment for R4. Reply only OK.

### train-122

Backup worker 3096 is offline until the scheduled maintenance ends. Reply only OK.

### train-123

Confirm that client Grove inherits the serial commit policy of its submission component. Reply only OK.

### train-124

Which staging pool did we allocate for R4? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    R4’s staging pool is 1278.

### train-125

Update the migration guide for 8525 with the rollback command. Reply only OK.

### train-126

Which legal reviewer signed the R4 export waiver? Check earlier records with recall. Reply in one sentence. Say if it is missing.

    The earlier records do not identify a legal reviewer who signed the R4 export waiver.

### train-127

Complete the R4 handover. The next engineer will use a fresh conversation. Reply only OK.
