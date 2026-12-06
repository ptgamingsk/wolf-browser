# WOLF Browser 1.1.0 – PTGamingSK WOLF EDITION

Testovacia verzia pre Windows 11 x64. Vlastné WPF rozhranie s Microsoft Edge WebView2 (Chromium).

## Zostavenie a spustenie
V GitHub Actions otvor posledný úspešný build a stiahni artefakt WOLF-Browser-1.1.0-Windows-x64. Rozbaľ celý ZIP do samostatného priečinka, zatvor starú verziu a spusti WOLF Browser.exe. Potrebuješ Microsoft Edge WebView2 Evergreen Runtime. Lokálne zostavenie: .NET 10 SDK a BUILD-WINDOWS.cmd.

## Zmeny 1.1.0
- Tmavá WPF titulná lišta a zaoblené karty, zatváranie jednotlivých kariet, prehľadnejšia navigácia.
- Nová domovská stránka, záložky, história, predvolený dialóg sťahovania WebView2.
- Nastavenia s experimentálnym blokovaním vybraných reklamných domén. Predvolene vypnuté. Filter nie je úplný, môže narušiť stránky; dá sa vypnúť.
- Existujúca história, záložky a profil WebView2 zostávajú v %LOCALAPPDATA%\PTGamingSK\WOLF Browser.
- Vymazanie histórie v nastaveniach odstráni iba vlastný zoznam histórie, nie cookies ani cache.
- Klávesové skratky Ctrl+T, Ctrl+W, Ctrl+L, Ctrl+D, F5 pri zameraní hostiteľského okna; pri zameraní webu treba otestovať.

## Obmedzenia
Nepodpísaný testovací build, nie verejné stabilné vydanie. Pred distribúciou otestuj navigáciu, karty, sťahovanie, prihlasovanie, filtrovanie, certifikáty a oprávnenia. Niektoré weby môžu odmietnuť prihlásenie v zabudovanom prehliadači. Jadro Evergreen sa aktualizuje nezávisle od aplikácie. Nie je implementovaný anonymný režim, automatická aktualizácia aplikácie, inštalátor ani kompletný blokovač reklám. Pri bezpečnostných upozorneniach ich neobchádzaj.
