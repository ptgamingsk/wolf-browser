# WOLF Browser 1.0.0 — release gate (Windows only)

The unified integration lab assembles the three tested source branches into an experimental 0.4.0 candidate. No production release is created. Update remains hard-disabled and Sync remains a disconnected preview.

| Workstream | Required evidence before 1.0 |
|---|---|
| Settings | Native pane renders in sk/cs/en; preference controls respect policies and persist after restart; interactive Windows review |
| Memory/performance | Reversible Gecko controls; compare RAM, CPU, startup and tab-switch latency with repeatable workloads; no invented performance gain |
| Translation | Verify supported language pairs, model availability, translation quality and automatic per-site/language behavior; respect native AI and language policies |
| Passwords | Synthetic password save/autofill/edit/delete, CSV import, primary password, restart and profile separation; no real user credentials |
| Downloads | Synthetic local HTTP downloads, save-as, cancel, resume, safe file handling and folder persistence |
| Update | Integrate signed updater, rollback authorization, crash recovery, trusted deployment and full end-to-end testing |
| Sync | Integrate actual authorized cloud service and test account/device lifecycle |
| Distribution | Current supported Gecko security baseline, license/branding review, Windows signing, installation/uninstall tests, regression and manual desktop acceptance |

Mobile development deferred. All artifacts remain experimental. The new WOLF settings page is a shortcut/control layer; native translation, password and download functionality has not been independently completed by this change.

## Native functional tests
A separate Windows workflow exercises the already tested build 47903698840 using fresh disposable profiles, a loopback HTTP server, native asynchronous login storage CRUD, restart and profile separation, exact download bytes and manager list, and persistence of download destination mode and tab warmup preference. This is native API integration, not end-user save/autofill prompts, CSV import, primary password, download picker/cancel/resume or a security audit. Those remain release gates. The pinned artifact expires; future runs need a fresh verified build or integration into full build workflow.
