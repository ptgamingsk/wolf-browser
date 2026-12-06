# WOLF Browser — clean rebuild

WOLF EDITION / PTGamingSK. Fresh native Gecko experiment, independent from WPF/WebView2 and the old Chromium migration. Upstream: Mozilla Firefox release source, pinned in upstream.lock.json. This branch is not a distributable product. Gecko's existing password manager is retained; no custom capture, credential injection or browser-database extraction.

## What is actually implemented
- Source overlay changing display name, localization brand strings and Windows icons using the original WOLF logo.
- Isolated development profile with native password saving/autofill preferences and original dark/green palette.
- Automated overlay tests against fixture files and pinned real upstream source.
- Windows artifact build attempt using Mozilla's supported artifact build concept, with disk capacity and installer signature checks. Only standard GitHub-hosted runners; no paid runners configured. No release publishing or old-profile migration.

## Important limits
- A Mozilla artifact build uses upstream compiled native binaries; changing source branding strings does not guarantee every embedded executable identifier or icon is changed. Full native branding and isolated installer registration must be verified before release.
- Hosted Mozilla Sync is deliberately disabled in the experimental profile until third-party client identity, privacy notice, terms and isolated server testing have been verified. This is not a completed sync integration. Google Chrome Sync cannot be used. The existing native Firefox Sync implementation provides a candidate for a compliant self-hosted or approved service. No account data is read or copied.
- Upstream updater disabled for this experimental build to avoid replacing the customized binary. A production release requires security update infrastructure and signing. Do not use real accounts in development builds.
- Browser runtime, saving, autofilling, import, cloud synchronization, website login and final WOLF branding all require practical tests after a successful build. English base localization; Slovak UI requires localization work.

## Acceptance gates
1. Windows x64 artifact build and smoke launch in an isolated profile. No changes to WOLF 1.x or Chrome.
2. Native save/update/restart/autofill and native CSV import of dummy accounts; check exact-origin behavior and private mode.
3. Two isolated profiles: real native sync with a compliant test service, addition/update/deletion, recovery and opt-out.
4. Slovak interface, original wolf logo and green/black layout; independent app identity and profile.
5. Current upstream security fixes, signed package, working safe updater, privacy notice and upstream license notices.

Sources: https://firefox-source-docs.mozilla.org/contributing/build/artifact_builds.html
https://firefox-source-docs.mozilla.org/setup/windows_build.html
https://firefox-source-docs.mozilla.org/browser/branding/docs/index.html
https://moz-services-docs.readthedocs.io/en/latest/tos.html

Firefox source is MPL-2.0 and upstream license notices must be retained. WOLF is a separate development project, not affiliated with Mozilla. No Mozilla trademarks are claimed. No automatic releases from this branch.
