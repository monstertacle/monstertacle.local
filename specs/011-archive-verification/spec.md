# Verify sealed historical receipts locally

An operator with read access to two sealed archive roots selects one resumed parent wait. The standalone CLI verifies the stored receipt, the exact set of linked child requests, their accepted manifests and each retained artifact's SHA-256 and length. It returns a bounded JSON report with identifiers, digests and sizes. An optional expected receipt SHA-256 pins the result to independent operator evidence.

The verifier uses the fixed historical v1 layouts and bounded regular files at fixed locations. It never follows document-supplied paths. Missing files, mismatched identities or hashes, unsupported phases, duplicates and unsafe paths fail the operation before any result is emitted. It creates no host, database, lock, network connection or enrollment. Native execution evidence and device grants remain in their originating systems.

An operator can also select a single accepted child without a parent wait. Verify its stored request, acceptance, manifest and blobs and optionally require an independently retained manifest SHA-256. A verified child alone makes no claim about delivery to a parent.
