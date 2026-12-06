# WOLF Browser 1.0.0 – PTGamingSK WOLF EDITION

Testovacia verzia zdrojového kódu pre Windows 11 x64. C# / .NET 10 / Microsoft Edge WebView2 (Chromium). Nie je to samostatne vyvinuté prehliadacie jadro.

## Zostavenie cez GitHub (bez inštalácie SDK na vlastnom PC)
1. Otvor Actions → WOLF Browser - Windows x64. Po úspešnom builde stiahni artefakt WOLF-Browser-1.0.0-Windows-x64.
2. Rozbaľ celý artefakt a spusti WOLF Browser.exe. Ostatné súbory v priečinku sú potrebné.

## Zostavenie lokálne
Nainštaluj [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) a spusti BUILD-WINDOWS.cmd. Výsledok je v publish.

## Požiadavky
Windows 11 x64, Microsoft Edge WebView2 Evergreen Runtime (https://developer.microsoft.com/microsoft-edge/webview2/). Pripojenie na internet pre obnovenie NuGet balíkov a web. Aplikácia je nepodpísaná; SmartScreen ju môže označiť ako neznámu. Pred verejnou distribúciou treba otestovať a podpísať vydanie; neobchádzaj bezpečnostné upozornenia.

## Funkcie v zdrojovom kóde
Karty, adresa a Google vyhľadávanie, späť/vpred, obnovenie, domovská stránka, záložky, história, predvolený dialóg sťahovania WebView2. Skratky Ctrl+T, Ctrl+W, Ctrl+L, Ctrl+D, F5 (pri zameraní hostiteľského okna; správanie pri zameraní webu treba otestovať).
Údaje sú uložené v %LOCALAPPDATA%\PTGamingSK\WOLF Browser. Odstránenie histórie v menu čistí len vlastný zoznam histórie, nie cookies ani cache WebView2. Aplikácia nemá vlastnú telemetriu, ale WebView2 a navštívené stránky môžu používať sieťové služby a ukladať dáta podľa svojich nastavení.

## Stav a obmedzenia
Pred vydaním over kompiláciu, otváranie kariet, navigáciu, chyby certifikátov, prihlásenia, sťahovanie a povolenia. Niektoré weby môžu odmietnuť prihlásenie v zabudovanom prehliadači. Nie je implementovaný blokovač reklám, anonymný režim, plnohodnotný správca sťahovania, herný režim, aktualizácia aplikácie ani inštalátor. Jadro Evergreen sa aktualizuje nezávisle od aplikácie. Priebežne aktualizuj SDK a závislosti a testuj zmeny.
