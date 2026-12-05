# Verify a sealed historical receipt

Use an operator-controlled, read-only snapshot of the original job store and parent-waits directory. The local OS account must have read access to both. Select the known wait identifier. An operator who retained a receipt SHA-256 separately can provide it as the final argument.

```text
monstertacle archive-verify /archive/jobs /archive/parent-waits WAIT_ID EXPECTED_RECEIPT_SHA256
```

For a standalone accepted job, supply its identifier and optionally its expected manifest digest. This operation checks the original recorded acceptance, manifest and blobs and makes no parent-delivery assertion.

```text
monstertacle archive-verify-job /archive/jobs JOB_ID EXPECTED_MANIFEST_SHA256
```

The version-1 verifier reads the selected resumed wait, its recorded receipt, every referenced accepted child, each frozen manifest and each numbered artifact. It verifies the recorded request digests, the parent lane, parent work and parent configuration binding, the child revision and work key, the recorded resume handover, the manifest SHA-256 and the size and SHA-256 of every blob. Embedded historical paths identify the original manifest. All blob reads use fixed names under the supplied archive roots, so the complete snapshot can be relocated. Keep the directories sealed throughout the command.

Success writes one JSON record to stdout and exits zero. It contains the wait ID, receipt digest and the child job IDs, recorded run IDs, manifest digests, artifact indices, sizes and digests. A missing or inconsistent file causes a nonzero exit before any report is written. Without an independently retained expected digest the result establishes consistency among the supplied records. An independently retained receipt digest anchors the parent request and each linked child manifest digest, which in turn anchors its artifact bytes. The parent configuration digest and child request digests come from the wait record outside that receipt. Their cross-check establishes consistency within the sealed archive. Authenticating those fields independently requires an additional trusted record of the wait file. For a standalone job, the optional manifest digest anchors the manifest and its artifacts. The verifier reports historical acceptance and parent delivery recorded in those files. Proving native execution or reenabling a remote reader requires the original execution evidence or an explicit authorization decision respectively.

The command uses the archive directly and creates no lease, database, network listener or provider session. Source artifacts remain in their numbered files. Archive access is local and is outside the MCP tool set.
