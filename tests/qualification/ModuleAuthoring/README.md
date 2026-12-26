# Module qualification

Build the solution in Debug and run `python3 tests/qualification/ModuleAuthoring/verify.py` to check descriptor discovery, typed configuration, publication, restart and grants.

The qualification host also supports controlled failures in temporary state directories.

- `tests/workflow_background.py` kills the worker after a durable receipt and pauses delivery while an approval arrives.
- `tests/workflow_native_memory.py` corrupts persisted slots and injects a checkpoint save failure.
- `tests/workflow_invocation.py` kills the worker after child delivery.
- `tests/session_recovery.py` exercises session transaction boundaries.

The production host does not register these probes.
