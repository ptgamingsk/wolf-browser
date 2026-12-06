# WOLF Browser 2.0 – natívny Chromium (vývojová vetva)

Cieľom je nahradiť WPF/WebView2 shell plným upstream prehliadačom Chromium, nie inou vloženou webovou komponentou. Natívny správca hesiel, nastavenia, karty a mechanizmy vypĺňania sa budú testovať v upstream prehliadači. Táto vetva je štart migrácie, nie hotová verzia 2.0.

## Stav a ochrana pôvodnej verzie
- Existujúci WOLF 1.x a jeho aktualizačný kanál zostávajú nezmenené.
- Nový build používa samostatný priečinok zdrojov a samostatný testovací používateľský profil.
- Nečíta ani nekopíruje databázy hesiel Chrome, WebView2 alebo WOLF 1.x. Prihlasovacie cookies sa neprenášajú.
- Žiadny automatický export hesiel, zásah do ochrany Chromium ani súkromné kľúče Google API.
- Zatiaľ žiadny inštalátor, automatická aktualizácia, ani distribúcia používateľom.

## Vývojové prostredie

Oficiálny návod: https://chromium.googlesource.com/chromium/src/+/main/docs/windows_build_instructions.md

Použi Windows x64, NTFS s minimálne 100 GB voľného miesta (odporúčame rezervu výrazne nad minimum), Git for Windows, Visual Studio s C++ a ATL/MFC a Windows SDK podľa návodu pre vybraný upstream tag. Aktuálne požiadavky main vetvy sa môžu líšiť od staršieho vydania. Nemeň globálne bezpečnostné nastavenia Windows.

1. Vyber aktuálne podporovaný upstream release tag a over ho v oficiálnych správach Chromium/Chrome. Skripty zámerne nemajú prednastavený starý tag.
2. V CMD spusti `prepare.cmd <verzia-tag>`. Skript stiahne oficiálne zdroje, nastaví požadovanú revíziu a závislosti. Prerušený checkout rieš podľa upstream návodu; skript existujúci checkout neprepisuje.
3. Voliteľne spusti `powershell -NoProfile -File brand-metadata.ps1`. Zmení iba názvové resource hodnoty, zachová upstream copyright. Toto ešte nie je úplná značka WOLF ani samostatná identita inštalátora.
4. Spusti `build.cmd`. Používa GN a autoninja, natívny cieľ chrome, x64, vývojovú konfiguráciu s nízkym paralelizmom.
5. Spusti `launch-test.cmd`. Otvorí natívnu stránku správcu hesiel v izolovanom profile. Skripty neboli overené zostavením na Windows.

## Kritériá prijatia pred prechodom na 2.0

- [ ] Zostavenie z aktuálneho podporovaného upstream tagu; zaznamenaná revízia.
- [ ] Natívny správca hesiel: ponuka uloženia skúšobného účtu a zobrazenie záznamu.
- [ ] Po zatvorení a reštarte: vyplnenie uloženého mena a hesla na pôvodnej stránke, správa viacerých účtov, aktualizácia a odstránenie záznamov.
- [ ] Ručný import testovacieho CSV prostredníctvom natívneho rozhrania, bez kopírovania databáz.
- [ ] Overenie, že heslo sa neponúka nesúvisiacemu pôvodu, na podvodnej podobnej doméne ani v nevhodných kontextoch.
- [ ] Natívne profily, záložky, história, obnovenie kariet, nastavenia a rozšírenia.
- [ ] Prihlásenie na webové služby Google a zachovanie relácie. Chrome Sync nie je dostupný tretím stranám; neobchádzať obmedzenia.
- [ ] Samostatná identita produktu a inštalácie, pôvodné vlčie logo a čierno-zelený vzhľad, slovenská lokalizácia.
- [ ] Návrh migrácie WOLF Sync a vlastných záložiek cez podporované rozhrania; žiadny automatický export reálnych hesiel.
- [ ] Bezpečnostná kontrola, pravidelné aktualizácie upstream bezpečnostných opráv, overená distribúcia a podpísaný inštalátor.

Na lokálny test použi `python login_fixture.py` a otvor http://127.0.0.1:8765/ v testovacom prehliadači. Stránka používa iba fiktívny účet. Nikdy nezadávaj skutočné heslá do fixture. Ak natívny správca na HTTP loopback formulár nereaguje, over na samostatnej testovacej HTTPS stránke s platným certifikátom; nevypínaj overovanie certifikátov.

Zdroj natívneho CSV importu: https://chromium.googlesource.com/chromium/src/+/HEAD/components/password_manager/core/browser/import/password_importer.h

Obmedzenia Google Sync: https://blog.chromium.org/2021/01/limiting-private-api-availability-in.html

Verejný build 1.x nesmie byť nahradený, kým nový prehliadač nesplní kritériá vyššie.

## Prenos údajov a synchronizácia bez Googlu

Pozri [SYNC.md](SYNC.md) a lokálny export záložiek `export-bookmarks.ps1`. Rozšírenia a synchronizácia zatiaľ neboli otestované vo WOLF 2.0.

## Zjednodušené lokálne zostavenie

Po nainštalovaní nástrojov podľa upstream návodu spusti `START-WOLF-2.cmd -CheckOnly` v CMD. Overí voľné miesto, NTFS, Git a základnú prítomnosť C++ toolchainu. Na samotné zostavenie spusti `START-WOLF-2.cmd` a potvrď BUILD. Automaticky vyhľadá verejnú stabilnú verziu (bez prihlásenia), overí existenciu upstream tagu a spustí prípravu, build a izolovaný testovací profil. Voliteľne možno zadať `-Version 123.0.0.0` s reálne existujúcim podporovaným tagom. Pri opakovanom spustení použije zaznamenanú revíziu; neaktualizuje ju automaticky. Ak príprava zlyhá, neprepisuje existujúci checkout. Bezpečné riešenie je manuálne skontrolovať chybu a pripraviť nový samostatný checkout podľa upstream návodu. Nepoužívaj produkčné heslá v tomto vývojovom builde.

Štandardný GitHub Windows runner má iba 14 GB SSD; upstream Chromium vyžaduje minimálne 100 GB voľného miesta. Preto sa tento build nespúšťa na existujúcom bezplatnom release workflow. Vhodný samostatný build počítač alebo dostatočne veľký runner je potrebný pred vydaním. Skripty ešte neboli vykonané na Windows; nevytvárajú hotový inštalátor, automatickú synchronizáciu ani natívnu WOLF identitu.
