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
