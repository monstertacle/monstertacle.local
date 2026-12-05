# Verify a historical native session before retiring its controller

An operator can obtain a small, read-only record of the last successfully completed turn of a saved Codex thread. The source run ended successfully under the original controller. The destination workspace must be drained at the exact enrolled generation. The original controller keeps its execution history and any unfinished work.

1. Stage an exact copy of the original run record in a private operator directory. Bind a source run digest and ID obtained independently from its owner, the original thread, Codex profile, model, provider, canonical workspace and destination Local owner and drain generation.
2. Validate that the source record has a successful end, no pending retry, matches the enrollment, and that the enrolled app-server can read matching saved history and its most recent completed turn. An active, ambiguous, missing or different record produces no export. Distinguish an idle local view from a saved thread which is unloaded in the observing process.
3. Return only source identifiers, source digest, destination owner and generation, and the observed completed turn. Never return private text or native history. Repetition and interruption have no execution side effects.
4. Historical provenance confers no execution authority. Reopen Local separately after fencing and draining its predecessor. For new work use an explicitly approved independent task and a new request UUID. The original native session and any work still needing it finish with their originating owner.
