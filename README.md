# WOLF Browser 1.8.4 – PTGamingSK WOLF EDITION

Testovacia verzia pre Windows 11 x64. Vlastné WPF rozhranie s Microsoft Edge WebView2 (Chromium).

## Verejná testovacia verzia
Stiahnutie bez účtu GitHub: [WOLF Browser – Releases](https://github.com/ptgamingsk/wolf-browser/releases). Vydanie 1.8.4-beta obsahuje samostatný inštalátor EXE a kontrolný súčet SHA-256. Ide o nepodpísanú, bezpečnostne neauditovanú beta verziu; zatiaľ ju nepoužívaj na citlivé účty ani platby.

## Inštalátor Windows
V GitHub Actions stiahni artefakt WOLF-Browser-Setup-1.8.4-x64, rozbaľ jeho ZIP a spusti WOLF-Browser-Setup-1.8.4-x64.exe. Inštalátor je pre aktuálneho používateľa bez požiadavky na správcu, vytvorí odkaz v ponuke Štart a voliteľný odkaz na ploche. Pred inštaláciou zavri všetky okná WOLF Browsera. Aplikácia sa inštaluje do %LOCALAPPDATA%\Programs\PTGamingSK\WOLF Browser; údaje profilu zostávajú v pôvodnom oddelenom priečinku. Odinštalovanie aplikácie neodstráni údaje profilu. Ak chýba WebView2 Evergreen Runtime, nainštaluj ho z oficiálnej stránky Microsoftu. Inštalátor nie je digitálne podpísaný a zatiaľ nie je otestovaný na reálnom PC.

## Zostavenie a spustenie
V GitHub Actions otvor posledný úspešný build a stiahni artefakt WOLF-Browser-1.8.4-Windows-x64. Rozbaľ celý ZIP do samostatného priečinka, zatvor starú verziu a spusti WOLF Browser.exe. Potrebuješ Microsoft Edge WebView2 Evergreen Runtime. Lokálne zostavenie: .NET 10 SDK a BUILD-WINDOWS.cmd.

## Import z Chrome (1.2.0)
Menu ⋮ → Import z Google Chrome. Vyber lokálny profil a údaje. Odporúča sa úplne ukončiť Chrome, aby databáza nebola zamknutá. Import záložiek z JSON alebo HTML (plochý zoznam, bez štruktúry priečinkov), najviac 2 000 návštev histórie; existujúce záznamy sa zlúčia a deduplikujú. História zostáva limitovaná na 2 000 návštev. Otvorené karty možno najprv v Chrome uložiť do záložiek (Ctrl+Shift+D). Import je lokálny a jednorazový, bez prístupu k heslám, cookies či Google Sync. Predvolený prehliadač možno zaregistrovať z menu; výber sa vykoná vo Windows.

## Rozhranie (od 1.1.0)
- Tmavá WPF titulná lišta a zaoblené karty, zatváranie jednotlivých kariet, prehľadnejšia navigácia.
- Nová domovská stránka, záložky, história, predvolený dialóg sťahovania WebView2.
- Nastavenia s experimentálnym blokovaním vybraných reklamných domén. Predvolene vypnuté. Filter nie je úplný, môže narušiť stránky; dá sa vypnúť.
- Existujúca história, záložky a profil WebView2 zostávajú v %LOCALAPPDATA%\PTGamingSK\WOLF Browser.
- Vymazanie histórie v nastaveniach odstráni iba vlastný zoznam histórie, nie cookies ani cache.
- Klávesové skratky Ctrl+T, Ctrl+W, Ctrl+L, Ctrl+D, F5 pri zameraní hostiteľského okna; pri zameraní webu treba otestovať.

## Obmedzenia
Nepodpísaný testovací build, nie verejné stabilné vydanie. Pred distribúciou otestuj navigáciu, karty, sťahovanie, prihlasovanie, filtrovanie, certifikáty a oprávnenia. Niektoré weby môžu odmietnuť prihlásenie v zabudovanom prehliadači. Jadro Evergreen sa aktualizuje nezávisle od aplikácie. Nie je implementovaný automatická inštalácia aktualizácií ani kompletný blokovač reklám. Pri bezpečnostných upozorneniach ich neobchádzaj.

## 1.3.0
Menu obsahuje nastavenia ukladania nových hesiel a automatického vypĺňania cez WebView2, správu kompatibilných lokálnych rozbalených rozšírení (iba dôveryhodné zdroje, bez automatického kopírovania rozšírení Chrome), a dobrovoľnú registráciu HTTP/HTTPS v aktuálnom používateľskom účte Windows. Existujúci profil WebView2 sa zachová. Priamy import hesiel, cookies a Google Sync nie je implementovaný; samostatné používateľské profily WOLF zatiaľ nie sú implementované. Kompatibilitu rozšírení a registráciu treba overiť na Windows.

## 1.4.0
Samostatné lokálne profily (menu Používateľské profily), oddelené úložiská WebView2 a aplikácie. Hlavný profil zostáva v pôvodnom priečinku. Profily sa otvárajú v samostatných procesoch; nepredstavujú izoláciu voči inému programu rovnakého používateľa Windows. Menu Prenos hesiel z Chrome poskytuje návod na oficiálny export a import do dôveryhodného externého správcu hesiel; WOLF samotný neimportuje CSV a nekopíruje heslá ani cookies. Google Sync nie je podporovaný. Pred použitím na citlivé účty over funkčnosť a bezpečnosť aplikácie.

## 1.5.0 – WOLF Update a WOLF Sync
- WOLF Update: kontrola verejných GitHub Releases pri štarte a každých 30 minút pri otvorenej aplikácii, vrátane beta vydaní. Nové vydanie musí mať verziu vyššiu ako 1.5.0, očakávaný inštalátor a SHA256SUMS.txt. Na vyžiadanie stiahne EXE a porovná SHA-256. Kontrolný súčet nie je podpis; inštalátor sa automaticky nespúšťa. Verzie staršie ako 1.5.0 vyžadujú jeden manuálny upgrade. Na kontrolu a download sa používa GitHub bez účtu.
- WOLF Sync: manuálny export/import šifrovaného súboru (AES-256-GCM, PBKDF2-SHA256 600 000 iterácií, náhodná soľ a nonce), so záložkami a voliteľnou históriou a nastaveniami. Používateľ vyberá súbor/priečinok, môže použiť vlastný cloud. Záložky sa zlúčia, história zostáva limitovaná, nastavenia sa prepíšu len na výslovný súhlas. Bez vlastného servera, Firebase účtu či nepretržitej synchronizácie; heslá, cookies, karty a rozšírenia sa neprenášajú. Zmazania sa nesynchronizujú. Heslová fráza sa neukladá; pri strate nemožno obnoviť súbor. Funkcie treba otestovať na Windows, šifrovanie zatiaľ nie je bezpečnostne auditované.

## 1.6.0
Karty: kontextové menu, pripnutie, presunutie myšou v rámci pripnutých/nepripnutých, duplikovanie, Ctrl+Shift+T na obnovenie posledných zatvorených kariet, Ctrl+Tab, uloženie najviac 20 kariet pri riadnom ukončení (voliteľné v nastaveniach), favicon z WebView2 a natívna domovská stránka. Obnovujú sa URL, nie stav formulárov či videí. Záznam relácie je lokálny, nešifrovaný a prepisuje ho posledné zatvorené okno profilu. Odkazy vyžadujúce nové okno sa otvárajú v novej karte. Klávesové skratky pri zameraní webu vyžadujú test. Import Chrome podporuje Bookmarks aj Account Bookmarks, spoločné čítanie záložiek a presnejšie diagnostické chyby. Pri histórii môže byť stále potrebné Chrome úplne ukončiť. Nezaručuje import všetkých profilov alebo všetkých účtových údajov. Funkcie treba otestovať na Windows.

## 1.7.0
Súkromné okno WebView2 InPrivate v samostatnom procese s dočasným dátovým priečinkom a bez vlastnej histórie, obnovy relácie, ukladania hesiel či rozšírení. Dočasný priečinok môže po ukončení zostať na disku; súkromné prehliadanie nie je anonymizácia siete, stiahnuté súbory zostávajú. Lišta záložiek, vyhľadávanie textu cez WebView2 Find, stíšenie karty, voľba vyhľadávača a štyroch odkazov na domovskej stránke, ochrana pred sledovaním Balanced/Strict, vymazanie cookies/cache po potvrdení, správca sťahovania pre aktuálne okno s pozastavením/obnovením podľa podpory servera. Voliteľná úspora pamäte skúša pozastaviť skryté nepripnuté tiché karty po 5 minútach a obnoví ich pri výbere. Predvolene vypnutá, môže zastaviť tichú prácu na pozadí. Tmavá šablóna menu bez bieleho okraja. Všetky funkcie vyžadujú test na Windows; bez bezpečnostného auditu.

## 1.8.1 – WOLF Update: inštalácia a reštart
Opravy zostavenia 1.7.0 (WebView2 FindOptions a typ veľkosti sťahovania). Po výslovnom potvrdení používateľa môže WOLF Update stiahnuť a overiť SHA-256, spustiť inštalátor cez Windows Shell s viditeľným priebehom, ukončiť prehliadač a po úspešnej inštalácii spustiť nový EXE. Len nainštalovaná verzia (nie portable), bez iných otvorených procesov WOLF a bez prebiehajúcich sťahovaní. Inštalátor čaká na ukončenie pôvodného procesu a obnoví profil. Neobchádza ochranu Windows; stiahnutý EXE dostane značku internetového pôvodu. SHA-256 nie je digitálny podpis, vydavateľ zatiaľ nemá certifikát. Staršie verzie vyžadujú jeden manuálny upgrade. Funkciu treba prakticky otestovať pri budúcom vydaní 1.8.1 alebo novšom.

## 1.8.1 – Animácie okna
Natívny štýl okna s vlastnou lištou WindowChrome umožňuje systémové animácie minimalizovania a obnovenia, pokiaľ sú povolené v nastaveniach Windows. Vyžaduje praktický test na Windows 11 vrátane maximalizácie, Snap a zachovania vlastnej lišty.

## 1.8.2 – okná, karty a menu
Tlačidlo + za poslednou kartou, systémové presúvanie okna za prázdnu hornú lištu, nové okno (Ctrl+N pri zameraní WPF) a vytiahnutie karty mimo lišty alebo cez kontextové menu. Presun vytvára nové okno v samostatnom procese a znova načíta URL; nejde o prenos živej relácie, formulárov či videa. Pri bežných oknách zostáva zdieľané úložisko profilu; posledné zatvorené okno môže prepísať uloženú reláciu. Súkromné okno zostáva súkromné, ale má samostatné dočasné úložisko. V menu sú ikonky, zaoblené bloky, zvýraznenie a jemná animácia podľa nastavenia Windows. Praktické testy drag/drop, zobrazenia menu a minimalizácie sú stále potrebné.

## 1.8.3 – Klávesové skratky
Prehľad skratiek v menu. Spoločný obslužný kód pre WPF a WebView2 AcceleratorKeyPressed (akcie sú odložené na UI dispatcher). Navigácia, karty, okná, záložky, história, sťahovania, zoom, vyhľadávanie, tvrdé obnovenie, F11 (skrytie ovládacích líšt pri maximalizácii, nie exkluzívny fullscreen) a otvorenie nastavení súkromia. Neimplementuje všetky skratky Chrome; Ctrl+Shift+Delete otvorí nastavenia namiesto automatického mazania. Potrebné praktické testy zamerania webu, slovenského/českého rozloženia a správania stránok. Dokumentácia: https://support.google.com/chrome/answer/157179 a Microsoft WebView2 AcceleratorKeyPressed.

## 1.8.4 – oprava klávesových skratiek a presun medzi oknami
Odstránené nepodporované WebView2.AcceleratorKeyPressed a použité WPF PreviewKeyDown. Skratky pri zameraní webu vyžadujú test. Prenos karty medzi bežnými oknami rovnakého profilu cez potiahnutie na pás kariet znovu načíta URL v cieľovom okne. Po potvrdení sa pôvodná karta zavrie; posledná karta môže zavrieť zdrojové okno. Súkromné okná sa neprenášajú medzi procesmi. Živý obsah, formuláre a plynulé ťahanie nového okna ako v Chrome sa zatiaľ neprenášajú. Pri viacerých oknách zostáva existujúce obmedzenie ukladania relácie. Praktický test je potrebný.

## 1.8.5 – Alt+Enter
Pri zameranom adresnom riadku Alt+Enter otvorí zadanú URL alebo vyhľadávanie v novej aktívnej karte, pri prázdnom poli otvorí domovskú kartu. Pôvodná karta zostáva otvorená. Bežný Enter naviguje v aktuálnej karte. Potrebný praktický test na Windows 11.

## 1.9.0 – Nastavenia a aktualizácie
Nové okno nastavení s bočnou navigáciou, vyhľadávaním názvov sekcií, kartami a existujúcimi nástrojmi. Niektoré nástroje sa otvárajú v samostatných dialógoch. WOLF automaticky kontroluje vydania a sťahuje overený EXE na pozadí do jedinečného priečinka, bez automatického spúšťania. V sekcii O prehliadači ukazuje stav a ponúkne reštart po potvrdení. Bez digitálneho podpisu nie je možné sľubovať rovnakú dôveryhodnosť ako Chrome. Aktualizácia vyžaduje zatvorenie ostatných procesov. Praktický test je potrebný.

## 1.9.1 – Presun kariet bez otázok
Pri úspešnom vložení karty do druhého bežného okna rovnakého profilu sa pôvodná karta zavrie automaticky. Pri vytiahnutí karty do nového okna sa pôvodná zavrie po úspešnom spustení procesu. Pri zrušenom presune zostáva. Oba presuny sú bez potvrdzovacieho dialógu. Presun zatiaľ znovu načíta URL a môže stratiť rozpracovaný formulár či stav prehrávania; nie je to živý presun WebView2 ako v Chrome. Praktické testy zostávajú potrebné.

## 1.9.2 – Horná lišta
Vyhľadávanie otvorených kariet aktuálneho okna cez šípku alebo Ctrl+Shift+A, tlačidlo rozšírení, zelená hviezdička pre uloženú záložku, všetky záložky vpravo a stredné tlačidlo myši na záložke otvorí kartu na pozadí. Bez importu ikon zo vzdialených služieb. Praktický test rozloženia, popupu a skratiek je potrebný.

## 1.9.3 – Inteligentný adresný riadok
Lokálne návrhy z otvorených kariet aktuálneho okna, záložiek a histórie. @tabs, @bookmarks, @history (posledné dve mimo súkromných okien), výber šípkami a Enter, Alt+Enter, Ctrl+Enter pre jednoduchý názov domény. Ctrl+P tlač, F12 a Ctrl+Shift+I/J vývojárske nástroje, Alt+F/E menu, Ctrl+Shift+M profily. Návrhy sa negenerujú na externom serveri a neodosielajú rozpísaný text. Nie je to úplná implementácia Chrome Omniboxu, cloudovej synchronizácie ani jeho rozšírení. Praktické testy zostávajú potrebné.

## 1.9.4 – Nastavenia vo vlastnej karte
Nastavenia a O prehliadači sú natívnou internou kartou wolf://settings, nie webovou stránkou ani samostatným oknom. Menu znovu použije existujúcu kartu; z nej možno prejsť na bežnú adresu. Interná karta sa nepresúva do iného procesu a pri obnove relácie sa nahradí domovskou kartou. Pokročilé existujúce nástroje môžu naďalej otvárať dialógy. Praktický test rozloženia, navigácie a reštartu je potrebný.

## 1.9.5 – Návrhy adresného riadka v štýle Chrome
Kompaktné jednoriadkové návrhy pod celým adresným panelom, zaoblené zvýraznenie, modré adresy, lokálne dostupné favicony alebo náhradné ikony, označenie otvorenej karty a prioritné dopĺňanie adresy z miestnych údajov. Maximálne osem návrhov bez svetlého scrollbaru. Rozpísaný text sa neposiela službe návrhov. Praktický test rozloženia a dopĺňania je potrebný.

## 1.9.6 – Čitateľnejšie nastavenia
Vlastný tmavý template tlačidiel nastavení odstraňuje svetlomodrý systémový hover. Vybraná sekcia má tmavozelené pozadie a svetlý zelený text, ostatné sekcie svetlý text. Väčšie písmo, širšia navigácia, čitateľnejšie popisy, väčšie ovládacie prvky a vyhľadávacie pole s nápovedou. Ostatné funkcie sa nemenia. Potrebný praktický vizuálny test.

## 1.9.7 – Animované hlavné menu a ikony
Vektorové ikony v menu a bočnej navigácii nastavení, tri rýchle tlačidlá, zoskupené nástroje, zoom a rozbaľovacie podmenu. Fade a hover animácie rešpektujú nastavenia Windows. Google Lens, preklad a skupiny kariet zatiaľ nie sú implementované. Praktické testy zostávajú potrebné.

## 1.9.8 – Ikony hornej lišty a webov
Vektorové navigačné ikony, načítanie faviconu WebView2 aj po dokončení navigácie, krátke opakovanie, pamäťová cache a neutrálna ikona webu pri nedostupnom favicone. Vlčie logo zostáva pre značku a interné stránky. Bez externých služieb faviconov. Praktický test potrebný.

## 1.9.9 – O prehliadači
Kompaktná stránka podľa Chrome: užší panel s logom WOLF, stavom aktualizácie, verziou, indikátorom kontroly a sťahovania, odkazmi na dokumentáciu, GitHub Issues, lokálne nastavenia súkromia a vydania. Samostatný blok informácií o projekte. Bez zmeny bezpečnostného mechanizmu aktualizácií. Praktický test potrebný.

## 1.10.0 – odolnejšie aktualizácie
Pri HTTP 403/429 sa ďalšie volania GitHub REST API odložia minimálne na hodinu podľa hlavičiek servera. Záložná kontrola verejného releases.atom overí prítomnosť inštalátora a kontrolného súčtu pred ponúknutím aktualizácie; SHA-256 kontrola ostáva. Krátka pamäťová cache znižuje opakované požiadavky v jednom procese. Ak zlyhá aj záložný zdroj, použi ručné stiahnutie v Releases. Bez uloženia tokenu do aplikácie. Praktický test HTTP 403 a záložného zdroja potrebný.

## 1.10.1 – Profilový panel a oprava zostavenia
Opravený nezatvorený text v hlásení aktualizácie 1.10.0. Profilové tlačidlo otvára animovaný panel s lokálnym avatarom, názvom, heslami, WOLF Sync, premenovaním, ďalšími profilmi a pridaním profilu. Hosť používa existujúci súkromný režim. Správa profilov zostáva samostatným dialógom. Žiadne Google prihlásenie ani cloudový účet; existujúce údaje sa nemažú. Praktické testy potrebné.

## 1.10.2 – Aktualizácie pri štarte
Pri bežnom štarte nainštalovaného WOLF Browsera bez ďalších bežiacich procesov a bez otvorenia externej URL sa pred obnovením kariet zobrazí kontrola aktualizácií. Nové vydanie sa automaticky stiahne alebo opätovne použije po kontrole SHA-256, potom sa ponúkne potvrdenie inštalácie. Používateľ môže pokračovať bez aktualizácie; prebiehajúce sťahovanie nespustí reštart bez jeho potvrdenia. Relácia sa pri ukončení pred otvorením kariet neprepíše. Pri ďalšom okne, externom odkaze alebo ZIP verzii sa použije bežná kontrola na pozadí. Bez digitálneho podpisu nie je bezobslužná inštalácia povolená. Praktický test potrebný.

## 1.10.3 – Aktualizácie na pozadí
Odstránený blokujúci štartovací dialóg. Nová verzia sa kontroluje a sťahuje na pozadí, tlačidlo Aktualizovať sa zobrazí v hornej lište po overení SHA-256. Po výslovnom potvrdení možno aktualizovať a reštartovať alebo nainštalovať pri zatvorení aktuálneho jediného okna. Nepodpísané vydania sa nespúšťajú bez potvrdenia. Kontrolujú sa obe zobrazenia registra HKCU, používa sa existujúca inštalačná cesta a log inštalácie v priečinku Updates. Inštalátor nezatvára ďalšie aplikácie. Praktický test a identifikácia konkrétnej používateľskej chyby zostávajú potrebné.

## 1.10.4 – Plynulé presúvanie kariet
Hlavička karty sleduje myš a susedné hlavičky animovane uvoľňujú miesto. Poradie sa uloží pri pustení myši bez vytvorenia nového WebView2. Pripnuté karty zostávajú v svojej skupine. Escape/zrušenie zachová pôvodné poradie. Pri vytiahnutí mimo lišty sa použije existujúci presun medzi oknami (znovu načíta URL). Animácie rešpektujú nastavenie Windows. Praktické testy myši a viacerých okien sú potrebné.

## 1.11.0 – Rozmery okna a nové funkcie
Každý bežný profil ukladá pri ukončení rozmery, polohu a maximalizáciu, pri zmene monitorov sa kontroluje dostupnosť okna. WebView2 fullscreen udalosti a F11 prepínajú okno na rozmery monitora vrátane skrytia horných riadkov; Escape obnoví okno. Voliteľná úspora energie na batérii urýchľuje pozastavenie neaktívnych nepripnutých tichých kariet. Automatický WOLF Sync po súhlase spája záložky cez zvolený cloudový priečinok každých päť minút, AES-GCM, DPAPI pre lokálnu frázu. Bez synchronizácie mazania, histórie alebo hesiel; cloud musí byť synchronizovaný samostatnou aplikáciou. Preklad verejnej stránky otvára Google Translate v novej karte po potvrdení, bez parametrov URL. Ručný lokálny trezor hesiel DPAPI nečíta databázu WebView2, nevyplňuje formuláre, nie je auditovaný. Praktické testy všetkých funkcií vrátane aktualizácie a animácií sú potrebné.

## 1.11.1 – Správca hesiel WOLF (beta)
Natívna karta wolf://password-manager s navigáciou Heslá, Skontrolovať, Nastavenia, vyhľadávaním a úpravou existujúceho DPAPI trezora. Ručný CSV import/export po varovaní, bez čítania databázy Chrome a bez sieťového prenosu hesiel. Lokálna kontrola krátkych/opakovaných hesiel, nie kontrola únikov. Nastavenia WebView2 pre ukladanie hesiel a bežné vypĺňanie formulárov sú oddelené od ručného trezora. Windows Hello, passkeys, automatické prihlasovanie a zmeny hesiel nie sú implementované. CSV je nezašifrovaný, neposielať; beta bez bezpečnostného auditu, nepoužívať na citlivé účty. Praktické testy potrebné.

## 1.11.2 – Automatická inštalácia pri zatvorení
Po jednorazovom výslovnom povolení v O prehliadači si WOLF zapamätá súhlas s automatickou inštaláciou overených vydaní na tomto počítači. Nastavenie sa nesynchronizuje. Po stiahnutí a SHA-256 overení sa pripravené vydanie pri riadnom zatvorení posledného bežného okna spustí cez Windows Shell bez nového potvrdenia WOLF; bezpečnostná ochrana Windows zostáva. Ak prebieha sťahovanie alebo sú otvorené ďalšie procesy, aktualizácia sa odloží. Pri ďalšom spustení sa jednorazovo zobrazí WOLF Browser aktualizovaný až po overení, že beží cieľová alebo novšia verzia. Pri neúspechu sa hlásenie nezobrazí. Inštalátor nie je digitálne podpísaný. Praktický test s nasledujúcim vydaním je potrebný.

## 1.11.3 – Kompaktnejší správca hesiel
Nastavenia správcu hesiel používajú riadky s popisom vľavo a zelenými prepínačmi alebo malými obrysovými tlačidlami vpravo, bez veľkých tlačidiel pod textom. Zaoblené vyhľadávanie a ikonky navigácie. Nezmenené funkcie trezora a údaje; nepodporované funkcie zostávajú označené. Potrebný praktický vizuálny test.
