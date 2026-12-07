# WOLF Sync Lab — stage 1

Isolated experiment based on wolf-reborn 0.3.0. NOT shipped or enabled in WOLF Browser.
This module encrypts and decrypts flat HTTP(S) bookmark snapshots and merges them additively.
It does not read or modify Gecko profiles, connect to a cloud, access accounts, store keys,
synchronize passwords, history or cookies, or change Mozilla Sync. No real user data in tests.
Bookmarks deleted on another device are not propagated; local titles win, folders are not supported.
There is no security audit or production readiness claim.

Run on Node.js 24: `node --test sync-lab/bookmarks.test.mjs`.

Next gate: review cryptographic and data-format choices, verify tests, then implement an opt-in
Gecko Places integration using official native APIs and isolated synthetic profiles.
Select and test a supported storage provider, conflict handling and deletion semantics before real data.
No automatic update or public release from this branch. Existing builds and profiles remain untouched.

## Stage 2: shared folder transport
The new shared-folder.mjs module exchanges encrypted per-device snapshots in a dedicated,
trusted local directory. It can later be used with a desktop cloud client's synchronized
directory, but no actual OneDrive/Google Drive/Dropbox account or client has been tested.
Each device needs a unique generated ID and the same strong secret. No automatic task,
credential store, browser registration, browser UI or installer integration is included.
All snapshots are authenticated before replacement of the local device's file. The
protocol is additive only; deleted bookmarks can return, folder structure and remote
title changes are not synced. Use a single writer per device and a dedicated private
directory; cloud conflicts, rollback, malicious directory contents and concurrent
processes are not supported. Never use real bookmarks or secrets in this lab.
The adapter for the Firefox WebExtensions bookmarks API is tested using simulated profiles,
not a real Gecko instance. Tests run with Node.js 24:
`node --test sync-lab/*.test.mjs`.
Next gate: opt-in real Gecko integration with disposable profiles, a reviewed bridge
between Gecko and the local filesystem, and a real cloud-client round trip.

## Stage 3 — verified Gecko roundtrip and settings preview
Successful Windows integration run 47859667027 verified two disposable Gecko profiles, bidirectional additive exchange, persistent storage, and no duplicates. The test waits for Places browser startup before touching test bookmarks.
The next experimental build adds a separate WOLF Sync pane in native settings (en-US/sk/cs). It deliberately reports not connected; no account, cloud, passwords, real bookmark transfer, or automatic task is enabled. Mozilla Sync remains separate. The build workflow runs only on the lab branch; no release is published. Native UI verification is required before advancing to the transport bridge.

## Stage 4 — private storage API lab
The Node 24 vault server and client exchange WBS1 encrypted bookmark snapshots over a loopback-only HTTP service with manually provisioned unique random device tokens (SHA-256 digests on server). The encryption passphrase stays client-side. Devices in one vault may read each other's snapshots but write only their own. Files persist across server restarts. Tests cover invalid credentials, wrong-device writes, malformed and oversized data, origin rejection, corruption and incorrect passphrase.
This is not a deployed cloud, not a Google account login, and not wired to the browser. No real data. Before remote deployment: authenticated enrollment and revocation, per-account isolation, TLS, quotas/rate limits, replay/rollback protection, backups, audit and hosting approval. Add-only merge still has no deletion propagation. Do not expose this lab on a public interface.
