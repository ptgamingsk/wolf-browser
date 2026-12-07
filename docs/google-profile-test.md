# WOLF Google profile (experimental)

Use a separate test Google account and a different trusted system-default browser. Do not use sensitive accounts in the Gecko lab.

1. In Google Auth Platform create a Desktop app OAuth client and configure the test audience.
2. Download its installed-app JSON. Rename a local copy to `google-client.json`.
3. Place it in `%LOCALAPPDATA%\PTGamingSK\WOLF Reborn Lab\google-client.json`. Never commit this file or send it in chat.
4. In WOLF open the profile menu and choose Google sign-in (test).
5. Sign in in the system browser and return to WOLF. The helper uses loopback only, PKCE S256, random state, and Google's HTTPS token and UserInfo endpoints.
6. Only a display name and optional cached photo are saved in the selected local profile. No access/refresh/ID tokens or passwords are persisted.
7. Disconnect removes that local profile identity. It does not sign out Google websites or revoke the Google account grant. You may manage Google grants in Google account settings.

This is not Chrome Sync, WOLF Sync, or an authentication service. No real OAuth exchange is performed in CI. The helper is an unsigned experimental build.
