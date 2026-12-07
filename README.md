# WOLF Browser REBORN

Čistý vývojový základ pre PTGamingSK, oddelený od WOLF 1.x a predchádzajúceho Chromium experimentu. Základ: Mozilla Firefox/Gecko, natívne spracovanie webu, hesiel, profilov, záložiek a formulárov. Nepoužíva WebView2 ani vlastné vkladanie hesiel cez JavaScript.

## Stav

Tento repozitár/vetva obsahuje patch vlastného rozhrania a automatizované experimentálne zostavenie zo zdrojov Mozilla. Nie je to hotový inštalátor. Firefox artifact mode používa natívne komponenty z Mozilla CI; kompatibilita s vybraným zdrojovým commitom je podmienkou. Nejde o garantovaný produkčný build, nepoužívaj v ňom reálne heslá. Neupravujeme sandbox, overovanie certifikátov, správcu hesiel, šifrovanie ani ochranu rozšírení.

- Upstream: https://github.com/mozilla-firefox/firefox
- Pripnutá revízia vývojového buildu: bc2fd94327402b85e44e1b47866d88fd420b0b05
- Mozilla Public License 2.0 platí pre upravené upstream súbory; ich pôvodné hlavičky sa zachovávajú. Zdroj je upstream revízia plus patch v tomto repozitári. Pred distribúciou treba splniť licenčné a brandingové podmienky. WOLF nie je oficiálny produkt Mozilla.
- Natívne rozhranie správcu hesiel a Sync zostáva upstream. Vlastné meno a farby ešte nezaručujú kompatibilitu účtov Mozilla a ich serverov; nepredstierame oficiálny Firefox ani nemeníme identifikačné hodnoty služieb. Google Chrome Sync nie je podporovaný.
- Slovenská lokalizácia, kompletná identita inštalátora, aktualizačný kanál a bezpečnostné vydania ešte nie sú pripravené.

## Zostavenie

Workflow WOLF REBORN – Gecko development build beží na štandardnom Windows GitHub runneri. Získa pripnutú upstream revíziu, overí patch, pripraví MozillaBuild, spustí mach v artifact mode a uloží výstup ako krátkodobý vývojový artefakt, iba ak build a základný test spustenia uspejú. Neukladá verejné vydanie. Pri nedostatku disku alebo nekompatibilite artifact mode sa zostavenie ukončí s chybou; neskryje ju.

## Povinné testy pred používaním

V izolovanom testovacom profile otestovať: uloženie fiktívneho hesla, automatické vyplnenie a zmenu hesla, reštart s uloženou reláciou, import fiktívneho Chrome CSV, oddelenie profilov, synchronizáciu testovacieho účtu medzi dvoma zariadeniami, prihlásenie do Google webových služieb, záložky a bezpečnostné aktualizácie. Žiadne presúvanie reálnych databáz Chrome/WOLF 1.x. Ak služba Mozilla neumožňuje kompatibilnú synchronizáciu v odvodenom produkte, použiť podporovanú alternatívu a jasne označiť jej poskytovateľa.

Dokumentácia: https://firefox-source-docs.mozilla.org/contributing/build/artifact_builds.html

## Jazyk a testovací inštalátor

Samostatný experimentálny Setup používa Inno Setup a ponúka slovenčinu, češtinu a angličtinu. Inštaluje sa do odlišného priečinka a používa oddelený testovací profil. CI overuje tichú inštaláciu s voľbou oboch jazykov a spustenie nainštalovaného prehliadača. Setup je nepodpísaný testovací artefakt, nie verejné vydanie. Lokalizácia samotného Gecko UI vyžaduje kompatibilné jazykové balíky sk a cs; nie je zatiaľ súčasťou tohto buildu. Žiadne prepisovanie pôvodného WOLF ani automatické aktualizácie produkčného prehliadača.

## 0.1.1 – dva lokálne profily

Menu vedľa hlavnej ponuky otvorí predvolený profil alebo PTGamingSK v samostatnom okne Gecko. Pôvodný priečinok `Profile` zostáva nezmenený, druhý má vlastný priečinok `Profile-PTGamingSK`. Každý profil má oddelené cookies, záložky, históriu, heslá a nastavenia. Setup vytvára obidva priečinky a odkazy v Štart menu; odinštalovanie ich nemaže. Ponuka funguje iba v týchto dvoch WOLF profiloch, nie v súkromných oknách. Nové okno sa otvorí cez explicitný `-profile` bez násilného vytvárania ďalšieho procesu pre zamknutý profil. CI kontroluje syntax, patch a základné samostatné spustenie obidvoch profilov; interaktívne prepínanie a synchronizácia ešte vyžadujú test. Nejde o bezpečnostnú hranicu medzi používateľmi Windows. Jazyk menu sa riadi jazykom Gecko (sk/cs/en); kompletný preklad prehliadača zatiaľ nie je súčasťou buildu.
