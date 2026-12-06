# Synchronizácia WOLF 2.0 bez Google Sync

Stav: integračný plán a postup, nie hotová natívna synchronizácia. Kompatibilitu rozšírení s konkrétnym buildom WOLF treba overiť. Žiadne konto ani server sa nevytvára automaticky.

## Heslá
Ako prvé otestujeme existujúci správca hesiel Bitwarden (voliteľná externá služba). Jeho rozšírenie podporuje uloženie, vypĺňanie a synchronizáciu vlastného trezora. Vyžaduje samostatný účet; Google účet nepotrebuje. Používateľ môže použiť službu Bitwarden alebo vlastný kompatibilný server podľa oficiálneho návodu.
- Inštalácia iba z odkazu oficiálneho poskytovateľa: https://bitwarden.com/help/getting-started-browserext/
- Prenos hesiel z Chrome: https://bitwarden.com/help/import-from-chrome/
- Automatické vypĺňanie: https://bitwarden.com/help/auto-fill-browser/
- Synchronizácia: https://bitwarden.com/help/vault-sync/

Najprv použiť fiktívny účet. Pred importom reálnych údajov overiť obnovu účtu a synchronizáciu medzi dvoma testovacími profilmi. Neposielať CSV do chatu, repozitára ani cloudového priečinka; ak je potrebný CSV, použiť lokálny priečinok a po overení importu súbor odstrániť. Pôvodný Google trezor nemažeme. Nepovoľovať vypĺňanie na nesúvisiacich doménach. Prístupové kľúče, MFA a cookies nie sú automaticky prenesené importom hesiel.

## Záložky
Skript export-bookmarks.ps1 číta výhradne bookmarks.json existujúceho WOLF 1.x a vytvorí nový HTML súbor bez zásahu do zdroja.
Po zostavení 2.0 použiť natívne rozhranie správcu záložiek na import HTML. Ak treba konkrétny profil, zadať parametre -Source a -Output. Exportovaný súbor môže obsahovať súkromné adresy; neposielať ho verejne.
Voliteľné rozšírenie Floccus umožňuje synchronizáciu záložiek cez WebDAV, napríklad vlastný Nextcloud. Potrebný je existujúci WebDAV server alebo účet, nie Google účet.
- https://floccus.org/download/
- https://floccus.org/guides/

## Podmienky vydania
1. Otestované natívne Chromium zostavenie Windows x64 so samostatným profilom.
2. Inštalácia oficiálnych rozšírení bežným spôsobom bez obchádzania ochrany prehliadača.
3. Na dvoch izolovaných profiloch overiť uloženie, zmenu, vypĺňanie a synchronizáciu skúšobného hesla; overiť aj odomknutie a obnovu.
4. Overiť vytvorenie, zmenu a odstránenie skúšobnej záložky na oboch profiloch. Pred zapnutím synchronizácie reálnych údajov vytvoriť zálohu.
5. Jasne odlíšiť voliteľné externé služby od budúcej natívnej WOLF Sync. Nikdy nezobrazovať úspech bez potvrdeného výsledku.
6. Žiadne nasadenie 2.0 ako automatickej aktualizácie 1.x pred bezpečnostnými a funkčnými testami.

Prihlasovanie do služieb Google ostáva samostatnou webovou funkciou. Chrome Sync sa neobchádza.
