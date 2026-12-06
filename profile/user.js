// Isolated development profile only. The native Firefox password manager handles logins.
// These are preferences, not custom credential capture or autofill scripts.
user_pref("signon.rememberSignons", true);
user_pref("signon.autofillForms", true);
user_pref("browser.startup.page", 3);
user_pref("browser.shell.checkDefaultBrowser", false);
user_pref("browser.theme.content-theme", 0);
user_pref("browser.theme.toolbar-theme", 0);
user_pref("toolkit.legacyUserProfileCustomizations.stylesheets", true);
// Experimental custom client must not access the hosted Sync service before validation.
user_pref("identity.fxaccounts.enabled", false);
