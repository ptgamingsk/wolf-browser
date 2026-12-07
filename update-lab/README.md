# WOLF Update — isolated verification lab
Based on WOLF Reborn 0.3.0. No production browser changes.

The Node 24 reference implementation verifies Ed25519 signatures over exact manifest bytes, requires experimental Windows x64 WOLF releases, rejects expired manifests, rejects current/older versions, restricts HTTPS download origins, and stages only size/hash-verified bytes into a unique .pending file. Tests use synthetic installer bytes, mock HTTP responses and temporary directories. The signing key in tests is ephemeral and not a production key. Nothing is executed or published.

Run: node --test update-lab/update.test.mjs

Next gates: a native Windows updater with a pinned real public key (private key held separately offline), signed release publishing and key rotation/revocation design, real HTTPS roundtrip, verification immediately before installer execution, safe shutdown of every WOLF process, installation preserving profile data/language, authenticated rollback and post-install health checks, notification, and explicit opt-in for automatic downloads. Do not ship or enable automatic installation until these are tested. The existing Gecko update/security behavior remains unchanged. 

## Stage 2 — lifecycle fixture
The isolated disposable fixture models opt-in startup checking, signed staging, waiting for zero open windows, pre-apply hash revalidation, health checking, one-time Slovak notification and recovery after failure or simulated interruption. It does not enumerate OS processes, invoke an installer, modify a real browser, persist across actual process crashes or implement native rollback. Tests use mock downloads and a temporary synthetic installation. Real Windows integration and signed releases remain separate gates.
