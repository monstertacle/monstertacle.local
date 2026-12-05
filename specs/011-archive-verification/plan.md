# Implementation plan

Add `monstertacle archive-verify JOBS_DIR WAITS_DIR WAIT_ID [EXPECTED_RECEIPT_SHA256]` as an operator-only CLI entry. Validate the legacy recorded request, resume handover and receipt digests from canonical stored JSON. Resolve fixed filenames and numbered artifact blobs from the selected roots and checked identifiers. Cross-check the receipt, wait request and job binding set before verification of each child. Use bounded reads, source-format limits and SHA-256; suppress input bodies, embedded paths and private configuration from output. The signed-in OS account and sealed directory permissions govern access. No remote tool is registered.

Use an independent synthetic historical bundle for successful and failing public-command tests. Verify unchanged files, byte corruption, wrong parent/child/request, malformed or oversized input, path traversal and link rejection. Exercise the normal Linux and Windows repository gates.

Add `monstertacle archive-verify-job JOBS_DIR JOB_ID [EXPECTED_MANIFEST_SHA256]` for other historically approved standalone jobs. Reuse the child verifier and preserve its original recorded acceptance.
