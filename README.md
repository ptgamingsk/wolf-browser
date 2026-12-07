# WOLF Browser

Čistý vývojový základ pre PTGamingSK, oddelený od WOLF 1.x a predchádzajúceho Chromium experimentu. Základ: Mozilla Firefox/Gecko, natívne spracovanie webu, hesiel, profilov, záložiek a formulárov. Nepoužíva WebView2 ani vlastné vkladanie hesiel cez JavaScript.

## Stav

Tento repozitár/vetva obsahuje patch vlastného rozhrania a automatizované experimentálne zostavenie zo zdrojov Mozilla. Obsahuje aj experimentálny inštalátor; verzia 0.1.0 prešla základnými CI testami. Firefox artifact mode používa natívne komponenty z Mozilla CI; kompatibilita s vybraným zdrojovým commitom je podmienkou. Nejde o garantovaný produkčný build, nepoužívaj v ňom reálne heslá. Neupravujeme sandbox, overovanie certifikátov, správcu hesiel, šifrovanie ani ochranu rozšírení.

- Upstream: https://github.com/mozilla-firefox/firefox
- Pripnutá revízia vývojového buildu: bc2fd94327402b85e44e1b47866d88fd420b0b05
- Mozilla Public License 2.0 platí pre upravené upstream súbory; ich pôvodné hlavičky sa zachovávajú. Zdroj je upstream revízia plus patch v tomto repozitári. Pred distribúciou treba splniť licenčné a brandingové podmienky. WOLF nie je oficiálny produkt Mozilla.
- Natívne rozhranie správcu hesiel a Sync zostáva upstream. Vlastné meno a farby ešte nezaručujú kompatibilitu účtov Mozilla a ich serverov; nepredstierame oficiálny Firefox ani nemeníme identifikačné hodnoty služieb. Google Chrome Sync nie je podporovaný.
- Slovenská lokalizácia, kompletná identita inštalátora, aktualizačný kanál a bezpečnostné vydania ešte nie sú pripravené.

## Zostavenie

Workflow WOLF Browser – Gecko development build beží na štandardnom Windows GitHub runneri. Získa pripnutú upstream revíziu, overí patch, pripraví MozillaBuild, spustí mach v artifact mode a uloží výstup ako krátkodobý vývojový artefakt, iba ak build a základný test spustenia uspejú. Neukladá verejné vydanie. Pri nedostatku disku alebo nekompatibilite artifact mode sa zostavenie ukončí s chybou; neskryje ju.

## Povinné testy pred používaním

V izolovanom testovacom profile otestovať: uloženie fiktívneho hesla, automatické vyplnenie a zmenu hesla, reštart s uloženou reláciou, import fiktívneho Chrome CSV, oddelenie profilov, synchronizáciu testovacieho účtu medzi dvoma zariadeniami, prihlásenie do Google webových služieb, záložky a bezpečnostné aktualizácie. Žiadne presúvanie reálnych databáz Chrome/WOLF 1.x. Ak služba Mozilla neumožňuje kompatibilnú synchronizáciu v odvodenom produkte, použiť podporovanú alternatívu a jasne označiť jej poskytovateľa.

Dokumentácia: https://firefox-source-docs.mozilla.org/contributing/build/artifact_builds.html

## Jazyk a testovací inštalátor

Samostatný experimentálny Setup používa Inno Setup a ponúka slovenčinu, češtinu a angličtinu. Inštaluje sa do odlišného priečinka a používa oddelený testovací profil. CI overuje tichú inštaláciu s voľbou oboch jazykov a spustenie nainštalovaného prehliadača. Setup je nepodpísaný testovací artefakt, nie verejné vydanie. Lokalizácia samotného Gecko UI vyžaduje kompatibilné jazykové balíky sk a cs; nie je zatiaľ súčasťou tohto buildu. Žiadne prepisovanie pôvodného WOLF ani automatické aktualizácie produkčného prehliadača.

## 0.1.1 – dva lokálne profily

Menu vedľa hlavnej ponuky otvorí predvolený profil alebo PTGamingSK v samostatnom okne Gecko. Pôvodný priečinok `Profile` zostáva nezmenený, druhý má vlastný priečinok `Profile-PTGamingSK`. Každý profil má oddelené cookies, záložky, históriu, heslá a nastavenia. Setup vytvára obidva priečinky a odkazy v Štart menu; odinštalovanie ich nemaže. Ponuka funguje iba v týchto dvoch WOLF profiloch, nie v súkromných oknách. Nové okno sa otvorí cez explicitný `-profile` bez násilného vytvárania ďalšieho procesu pre zamknutý profil. CI kontroluje syntax, patch a základné samostatné spustenie obidvoch profilov; interaktívne prepínanie a synchronizácia ešte vyžadujú test. Nejde o bezpečnostnú hranicu medzi používateľmi Windows. Jazyk menu sa riadi jazykom Gecko (sk/cs/en); kompletný preklad prehliadača zatiaľ nie je súčasťou buildu.

## 0.1.2 – WOLF EDITION

Viditeľný názov inštalátora je WOLF Browser (Experimental), výstup WOLF-Browser-Setup-x64.exe. Odkazy v ponuke Štart a na ploche majú odlíšenie Gecko Test, aby nekolidovali s existujúcim WOLF 1.x. Názov vetvy, AppId a interné priečinky WOLF Reborn Lab zostávajú kvôli kompatibilite. Pôvodný vlčí ICO je súčasťou panela a odkazov. Horný panel má zelené akcenty a zaoblené karty, zachováva sa súkromné okno a podpora systémových režimov. Domovská stránka, kompletná lokalizácia a WOLF Update/Sync ešte nie sú hotové. Testy overujú aplikáciu patchu, zahrnutie ikony v inštalácii a základné spustenie; vizuál treba overiť interaktívne. Jadro a profily sa nemenia.

## 0.1.3 – lokálna domovská stránka WOLF

Statická stránka `wolf-home/index.html` sa balí s prehliadačom, obsahuje pôvodné logo, vyhľadávacie pole Google a odkazy na Google, YouTube, Kick a PTGamingSK. Bez skriptov, externých obrázkov a sledovacích prvkov. Internet sa používa až pri vyhľadávaní alebo otvorení odkazu. Tlačidlo WOLF v paneli otvorí stránku v novej karte. Pri prvom normálnom spustení v jednom z dvoch WOLF profilov sa nastaví ako domovská stránka iba pri pôvodnom `about:home` bez používateľskej, podnikovej alebo rozširujúcej zmeny. Používateľ ju môže zmeniť v nastaveniach; ďalšie spustenie ju už neprepíše. Nové karty naďalej používajú Gecko about:newtab. CI overí statický obsah, syntax, balenie a základné vykreslenie; reálne kliknutia, nastavenie pri prvom spustení a vzhľad treba overiť interaktívne. WOLF Update a Sync zatiaľ nie sú implementované.

## 0.1.4 – jednotný názov WOLF Browser

Setup a zoznam nainštalovaných aplikácií zobrazujú WOLF Browser. Odkazy v ponuke Štart sú WOLF Browser a WOLF Browser - PTGamingSK; voliteľný odkaz na ploche je WOLF Browser. Inštalácia odstráni iba zastarané odkazy Gecko Test a Reborn Lab. AppId, inštalačný priečinok a oba profilové priečinky zostávajú nezmenené kvôli kompatibilite. Ak je stále nainštalovaný starý WebView2 WOLF 1.x, najprv ho odinštalujte, aby sa odkazy s rovnakým názvom neprekrývali. Nové vydanie je stále experimentálne a nepodpísané; upozornenie pri inštalácii zostáva. Táto zmena nerieši vzhľad stránky novej karty ani lokalizáciu jadra.

## 0.1.5 – nová karta WOLF

Lokálna statická stránka WOLF sa používa pri about:newtab aj about:home. Existujúce Gecko príznaky bezpečnosti, rozšírenia a voľba prázdnej karty zostávajú nezmenené. Stránka nemá skripty ani vzdialené obrázky; vyhľadávanie smeruje na Google až po odoslaní formulára. Česká verzia sa vyberá podľa locale Gecko cs, inak slovenská; kompletná lokalizácia Firefox rozhrania nie je hotová. Pokročilý používateľ môže cez about:config nastaviť wolf.newtab.enabled=false a vrátiť pôvodnú novú kartu. Vlastné domovské URL sa neprepíše. Test lokálneho Marionette v CI overuje skutočný DOM a titulok oboch about stránok. Produkčný prehliadač nemá Marionette automaticky zapnutý. Zelený fokus a neskoršie pripojenie menu sa musia overiť na reálnom okne. WOLF Update a Sync naďalej chýbajú.

## Rýchlejšie zostavovanie – GitHub Actions cache

Zostavenie ukladá samostatne čisté Git objekty pripnutej Gecko revízie a stiahnuté Mozilla toolchain / package-frontend cache. Kľúče zahŕňajú OS, architektúru a presnú upstream revíziu; pri balíkoch aj hash mozconfig. Cache Git objektov vzniká pred WOLF patchmi. Obnovený checkout sa overí podľa revízie, origin URL a čistoty pracovného stromu. Pri neplatnom zdrojovom cache sa použije čisté sťahovanie. Hotové binárky WOLF, objdir, používateľské profily, tokeny ani venv sa neukladajú. Všetky testy a tvorba Setupu zostávajú povinné. Prvé zostavenie môže byť pomalšie kvôli uloženiu cache; ďalšie môže byť rýchlejšie, ak sa cache úspešne obnoví. GitHub môže cache vyradiť podľa kapacity alebo neaktivity. Skutočný prínos sa overí porovnaním dvoch zostavení.

## 0.1.6 – migrácia domovskej stránky a oprava profilového menu

Setup nastaví Gecko príznak InvalidateCaches v existujúcom compatibility.ini oboch WOLF profilov, aby sa pri ďalšom spustení obnovili štartovacie cache aj pri rovnakom upstream BuildID. Neodstraňuje heslá, záložky ani históriu. Staré presné lokálne WOLF homepage URL sa pri spustení vráti na predvolenú about:home, vlastná alebo uzamknutá stránka zostane. Profilové menu je mimo prispôsobiteľného cieľa panela a inicializuje sa po browser-delayed-startup-finished. CI kontroluje viditeľnosť a označenie oboch profilov v skutočnom nainštalovanom prehliadači, nie však samotné interaktívne prepnutie okna. Pred inštaláciou zatvorte všetky okná WOLF. Nové logo sa nemení.

## 0.1.7 – jeden hlavný odkaz v ponuke Štart

Setup už vytvára iba hlavný odkaz WOLF Browser (predvolený profil) a voliteľný odkaz na ploche. Pri aktualizácii odstráni presne starý odkaz WOLF Browser - PTGamingSK.lnk z používateľskej ponuky Štart. Oba existujúce profilové priečinky, AppId a profilové menu zostávajú nezmenené. CI simuluje starý odkaz, kontroluje jeho odstránenie, cieľ hlavného odkazu a naďalej testuje obidva profily a viditeľnosť prepínača. Interaktívne prepínanie na používateľovom PC ešte treba potvrdiť. Samostatný odkaz súkromného prehliadania spravovaný Gecko sa touto zmenou nerieši. Pridávanie ďalších profilov nie je súčasťou tejto verzie.

## 0.2.0 – WOLF EDITION domovská stránka

Nový geometrický vlčí znak na domovskej stránke a favicon, zachovaný zeleno-antracitový vzhľad, hodiny s dátumom, sedem predvolených odkazov. Panel Prispôsobiť ponúka tri lokálne pozadia, pridanie a odstránenie najviac 16 odkazov a obnovenie predvolených. Odkazy povoľujú len HTTP(S) bez prihlasovacích údajov. Nastavenia používa lokálne úložisko aktuálnej stránky/profilu, bez cloudovej synchronizácie; pri nedostupnom úložisku sa zobrazí upozornenie. Zdieľanie medzi about:home a about:newtab zatiaľ nie je potvrdené. Skript je lokálne zabalený, bez privilegovaných rozhraní alebo externého kódu. CI overuje načítanie, uloženie témy a odkazu po opätovnom otvorení novej karty. Pôvodný Windows ICO, profilové menu, Gecko, dáta používateľa a bezpečnostné príznaky about stránky sa nemenia. Vlastné fotografie pozadia, výber vyhľadávača, kompletná lokalizácia rozhrania a WOLF Update zostávajú v pláne. Verzia je nepodpísaná a experimentálna.

### 0.2.0 – oprava ukladania

Prvý build prešiel kompiláciou a načítaním stránok, ale zlyhal test perzistencie nastavení. Interné stránky teraz používajú dve presne povolené správy cez natívny AboutNewTab actor a jednu profilovú preferenciu, nie localStorage. Rodičovský proces overuje URL stránky, top-level kontext, súkromné prehliadanie, zamknutú preferenciu, povolené témy, dĺžky a HTTP(S) adresy bez používateľských údajov. Súkromné okná nesmú čítať ani meniť trvalé nastavenia. Test čaká na potvrdenie uloženia a overí údaje aj v about:home. Starý lokálny file fallback zostáva oddelený. Testovací build zatiaľ nie je potvrdený.

## 0.2.1 – ikony a vzhľad

Domovská stránka a zoznam úprav zobrazujú lokálne zabalené značkové symboly Google, YouTube, Kick, Discord, Facebook, Gmail (Simple Icons, CC0, commit c2026b83a303ae69fbc3b685ef4edaa82968c53b; značky patria ich vlastníkom) a WOLF ikonu pre web PTGamingSK. Vlastné odkazy používajú uložený favicon cez Places, iba pre aktuálne uložené odkazy v nesúkromnom profile; pri nedostupnom symbole použijú zemeguľu. Žiadne dopyty na externé favicon služby ani automatické návštevy stránok. Karty, záložky a história ponechávajú natívny Gecko favicon systém; ich zobrazenie na používateľovom PC ešte nebolo overené. Oprava rozmerov a scrollovania panela. Zmenené Windows ikony generované z existujúceho wolf-mark.png. Experimentálna nepodpísaná verzia.

## 0.2.2 – lokálne profily a príprava zostavenia

Prepínač sa presunie do pevnej časti PanelUI-button mimo prispôsobiteľného panelu. Oba existujúce profily zostávajú v pôvodných priečinkoch; nové profily sa vytvárajú výlučne v samostatných priečinkoch Profile-WOLF-<názov> pod WOLF adresárom. Príkazy iba z dôveryhodnej udalosti browser chrome, bez odstránenia profilov. CI kontroluje aj umiestnenie a viditeľnosť tlačidla v rámci okna; ručné vytvorenie a prepnutie na reálnom Windows ešte vyžaduje overenie. Nový profil zatiaľ používa spoločný vlčí symbol. Google OAuth, automatická fotografia, premenovanie, správa obrázkov a WOLF Sync nie sú implementované. Checkout používa štyroch workerov a Windows filesystem cache; zrýchlenie sa musí zmerať. Pôvodný dizajn a dáta sa nemenia. Ikona bežiaceho procesu na paneli úloh môže byť stále Firefox, pretože artifact mode používa predkompilovanú binárku.

## 0.2.3 – pokračovanie posledného profilu
Odkaz WOLF Browser spúšťa lokálny launcher, ktorý vyberie posledný explicitne zvolený profil alebo pri prvom spustení po 0.2.2 jediný profil s uloženou Google identitou. Neplatný záznam sa ignoruje; žiadne profily sa nemažú. Staré pripnuté odkazy na firefox.exe môžu naďalej otvárať predvolený profil; použite nový odkaz zo Štartu. Prepínanie ponecháva druhé okná otvorené. WOLF avatar má 26 px, menu zobrazuje lokálne uložené Google meno. Duplicitné tlačidlo Mozilla účtu v navigačnej lište je skryté iba pri aktívnej správe WOLF profilov; Firefox Sync a bezpečnostné funkcie sa nemenia. Google OAuth je experimentálny, bez synchronizácie Chrome a bez trvalého uloženia tokenov. CI testuje výber profilu a rozhranie, skutočný reštart a vzhľad treba overiť na Windows.

## 0.2.4 – štartovací výber WOLF profilov
Samostatné natívne okno Windows pred spustením Gecko, lokálne karty existujúcich profilov s uloženým Google menom a obrázkom (JPEG/PNG podporované, inak WOLF logo), pridanie profilu a voľba Zobraziť pri spustení (predvolene zapnutá). Pri vypnutí sa použije posledný zvolený profil. Ponuka v prehliadači umožní znovu otvoriť výber. Výber spúšťa jeden profil, ostatné existujúce okná nezatvára. Nemení Google konfiguráciu ani údaje profilov. Režim hosťa zatiaľ nie je implementovaný. CI testuje lokálne dáta a nastavenie, vizuálne zobrazenie vyžaduje ručný test na Windows. Experimentálna verzia.

## 0.2.5 – kompaktný výber profilov
Karty profilov sú zarovnané na stred, majú zaoblené rohy, väčšie fotografie, jemnú animáciu pri prechode myšou, samostatný symbol plus a tmavú lištu Windows. Predvolený profil je skrytý v oboch ponukách, jeho priečinok a dáta sa nemažú. Pri vypnutí výberu sa spúšťa posledný viditeľný profil alebo PTGamingSK, ak je dostupný. Pôvodný profil zostáva dostupný ako núdzová možnosť, ak neexistuje žiadny pomenovaný profil. CI kontroluje lokálne dáta a výber, vzhľad vyžaduje ručný test.

## 0.2.6 – vlastné poradie profilov
Karty pomenovaných profilov sa dajú presunúť myšou za názov, obrázok alebo voľnú plochu karty; klik na tlačidlo otvorí profil. Pri zameranom tlačidle funguje aj Alt+šípka vľavo/vpravo. Karta Pridať profil zostáva na konci. Poradie je uložené atomicky v lokálnom wolf-profile-order.json, nové profily sa doplnia na koniec a neplatné/duplicitné záznamy sa ignorujú. Profily ani ich Google identity sa nemenia. CI testuje uloženie, načítanie, nové a neplatné položky; interakcia myšou vyžaduje ručný test na Windows.

## 0.2.7 – WOLF Identity
Windows executable icon and FileDescription/ProductName are branded using a resource-only edit with rcedit built from pinned source 28a13190599ed35f472fbaea1179116a29ff8f10. Original Gecko executable filename, version, legal metadata and security logic remain; edited executables are experimental and cannot retain any original Authenticode signature. Windows taskbar and cached pinned shortcuts must be verified manually. The main menu hides duplicate Mozilla sign-in/profile promotions when WOLF profiles are active, adds WOLF profile/support entries, labels the legacy Mozilla sync settings honestly, and adds a WOLF build label in About. Existing Mozilla Sync and official security help/update mechanisms are not disabled or replaced. WOLF Sync/Update remain future projects. Setup refreshes startup caches also for named custom profiles, preserving all data. No user identity is included in source or build.

## 0.2.8 – WOLF Tabs
Visual refresh of normal horizontal browser tabs (not start-page shortcuts or profile cards): dark inactive backgrounds, 10px corners, neon green active outline and subtle shadow, hover/press feedback and reduced-motion-aware transitions. Keeps native widths, shrinking/overflow, favicon/title/close controls and reordering. No forced fixed widths or geometry-changing animation; pinned, grouped, split, container, vertical, multi-selected and high-contrast tabs retain upstream behavior. CI checks the actual selected tab's computed style; desktop appearance and mouse interaction need manual verification. No change to account/profile data or bookmarks.

## 0.3.0 – WOLF Languages
Builds SK, CS and en-US resources into one package using the Gecko-pinned translation revision 4ff524a4482d9459369ca69e5ee39ed1ce0e3a08; no external language pack installation or signature bypass. The initial setup language is recorded locally and provides a default Gecko preference, which does not override individual profile language choices in native Settings. Upgrades preserve the installation default even when setup is run in another language. New-tab content follows the active browser locale; startup profile picker follows the installation default. Upstream locale gaps can fall back to English; this is not a claim of complete translation. Tests check all packaged locales and new-tab language, as well as install language retention. Existing profile preferences are untouched. Experimental build, no production security guarantee.
