[English](README.md) · **Deutsch** · [Français](README.fr.md) · [Español](README.es.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

<p align="center"><img src="docs/SaberDeck-social-preview.png" width="640" alt="SaberDeck – Control OBS Studio from inside Beat Saber"></p>
<p align="center"><img src="docs/SaberDeck-icon.png" width="96" alt="SaberDeck icon"></p>
<p align="center"><sub>Icon: gestaltet von zhHighwayRacer03 mit <a href="https://www.canva.com">Canva</a>.</sub></p>

# SaberDeck

[![release](https://img.shields.io/github/v/release/zhHighwayRacer03/SaberDeck?label=release&color=orange)](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) [![downloads](https://img.shields.io/github/downloads/zhHighwayRacer03/SaberDeck/total?label=downloads)](https://github.com/zhHighwayRacer03/SaberDeck/releases) [![License](https://img.shields.io/badge/License-SaberDeck%20License-green)](LICENSE) [![Beat Saber](https://img.shields.io/badge/Beat%20Saber-1.40.x%20%7C%201.42.x-blue)](#)

**OBS Studio direkt aus Beat Saber mit den VR-Controllern steuern** – Szenen, Audio, Quellen, Stream und Aufnahme,
Schnellaktionen und ein Privacy Mode, ohne das Headset abzunehmen.

> ⚠️ **1.2.0** – getestet in Beat Saber 1.40.8 (auch 1.42.3) mit OBS 33.0.3 (ein PC sowie OBS auf einem zweiten PC im Heimnetz) und
> Streamer.bot, siehe [Testergebnisse](docs/TESTING.md). Noch nicht während eines echten öffentlichen Livestreams getestet.
> Nutzung auf eigene Verantwortung.

**Download:** [neuestes Release](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest)

| | |
|---|---|
| Version | 1.2.0 |
| Spiel | Beat Saber **1.40.0 – 1.40.8** und **1.42.0 – 1.42.3** (PC-VR, Steam/BSManager) – getestet in 1.40.0, 1.40.8 und 1.42.3, andere Versionen ungetestet |
| OBS | OBS Studio 28+ mit eingebautem **obs-websocket-5.x**-Server |
| Benötigt | BSIPA 4.3+, BeatSaberMarkupLanguage 1.12+, SiraUtil 3.2+ |
| Lizenz | SaberDeck License (Quellcode einsehbar, nicht kommerziell) |

## Funktionen

**Hauptmenü → Mods → SaberDeck**, Tabs in zwei Zeilen:

- **Übersicht** – Verbindung, OBS-Version, aktuelle Szene, Stream (LIVE + Dauer), Aufnahme, Statistik
  (FPS, CPU, Bitrate, ausgelassene Frames – wird nur abgefragt, solange sichtbar).
- **Schnell** – deine Favoriten-Schnellaktionen als grosse Knöpfe mit aktuellem Zustand (z. B. «stumm», «REC») plus Privacy Mode.
- **Szenen** – alle OBS-Szenen, Wechsel mit dem Controller (Erfolg erst nach Bestätigung durch OBS). **Studio Mode**:
  Vorschau-Szene und Übergang.
- **Audio** – Stummschalten und Lautstärke (dB) jedes Eingangs; **Quellen** – Quellen ein-/ausblenden, auch in Gruppen.
  Filter «Zeige: Szene / alle»: nur was die aktuelle Szene nutzt (plus globale Audiogeräte) oder alles.
- **Ausgaben** – Stream, Aufnahme (Pause/Fortsetzen), Replay-Puffer (Speichern), virtuelle Kamera. Stream starten/stoppen
  und Aufnahme stoppen fragen immer nach.
- **Aktionen** – Schnellaktionen mit bis zu 10 Schritten: Szene wechseln, Stumm, Quelle, Aufnahme, Stream,
  Replay-Puffer, virtuelle Kamera, Warten (0,1–60 s). Jeder Schritt wird bei OBS geprüft; die Aktion stoppt beim ersten
  Fehler. Aktionen, die Stream oder Aufnahme starten/stoppen, fragen immer nach. Keine Skripte oder Shell-Befehle.
  **Privacy Mode**: wechselt in deine gewählte Szene, schaltet stumm bzw. blendet aus, was du eingetragen hast, und
  stellt genau das danach wieder her (keine Garantie, dass alles Private verborgen ist – nur was du einrichtest).
- **Automation** (standardmässig aus) – «wenn der Song startet / du pausierst / weiterspielst / schaffst / verlierst /
  verlässt → Schnellaktion ausführen», mit Testmodus. Für Chat-Befehle oder komplexe Abläufe ist BeatSaberPlus Chat
  Integrations das bessere Werkzeug.
- **Panel & HUD** – Panel im Pausenmenü (Status, Privacy, Favoriten) und optionales Status-HUD im Song
  (LIVE/REC/PRIVACY/OBS, optional FPS/CPU/ausgelassene Frames/Bitrate). Beide verschiebbar (Schloss-Symbol), optional
  auch im Hauptmenü; nur in der Pause oder den ganzen Song sichtbar; sichtbar **nur im VR-Headset** (nicht im
  Desktop-Fenster, in Camera2 oder im Stream), nur im Stream oder in beidem.
- **Neu in 1.2:**
  - **Haupt-Mikrofon** in den Einstellungen: Das HUD zeigt seinen Pegel, HUD und Pause-Panel zeigen „MIC stumm“, wenn es stumm ist.
  - **Aktualisieren-Knöpfe** in Audio und Quellen (Szenen hatte schon einen) – lädt alles neu aus OBS.
  - HUD, Panel und Menü wechseln die Sprache sofort (auch nach einem Song), die Einstellungsliste behält ihre Scroll-Position.
  - Fix: Ein Stream-Schritt auf **Umschalten** startet den Stream jetzt, wenn du offline bist.
- **Neu in 1.1:**
  - **Mikro-Pegel** im HUD (optional): Live-Balken mit Spitzenwert in dB, Eingang wählbar, „stumm“ wenn stummgeschaltet.
  - **Stream-Warnungen** im HUD während du live bist: übersprungene Frames, Netzwerk-Überlastung, Neuverbindung.
    Optional Controller-Vibration (standardmässig aus, mit Test-Button).
  - **Kapitel pro Song** (standardmässig aus): eine Kapitelmarke bei jedem Songstart (Song, Künstler, Mapper, Modus,
    Schwierigkeit, Länge) und am Ende (gespielte Zeit / Länge). Nur wenn OBS in Hybrid MP4/MOV aufnimmt – SaberDeck
    prüft das Format zuerst und bleibt sonst aus.
  - **Filter- und Medien-Schritte** für Schnellaktionen: Quellenfilter an/aus, Medienquelle abspielen/pausieren/stoppen/
    neu starten, beides aus einer Liste gewählt.
  - **360°- / 90°-Maps:** Pause-Panel und HUD drehen sich weich mit der Spielrichtung mit, wie das HUD des Spiels
    (Option, standardmässig an).
- **Streamer.bot** (optional, standardmässig aus) – ein Schritt einer Schnellaktion kann eine Streamer.bot-Aktion
  ausführen, und Streamer.bot kann deine Schnellaktionen ausführen oder den Privacy Mode schalten (nur wenn du es
  erlaubst). Siehe [Streamer.bot](#streamerbot).
- **Einstellungen** – OBS-Profile (z. B. «PC» und «Laptop», jedes mit eigenem verschlüsseltem Passwort), Host, Port,
  Passwort, Testen/Verbinden/Trennen, automatisch verbinden (standardmässig aus), automatisch neu verbinden, Sprache,
  Hauptschalter zum Ausschalten von SaberDeck.
- **Über** – Version, Links zu GitHub, Discord (Support & Community), Twitch, Ko-fi und Linktree.

In Beat Saber unter **Einstellungen → Mod Settings → SaberDeck** steht dieselbe Über-Seite plus der Ein/Aus-Schalter
für den Mod, immer in der Spielsprache.

Ausserdem: robuste Verbindung (Zeitlimits, Neuverbindung nach 1–30 s, kein erneuter Versuch nach falschem Passwort,
veraltete Daten markiert, Aktionen gesperrt, solange OBS nicht erreichbar ist). SaberDeck startet oder stoppt deinen
Stream oder deine Aufnahme nie von selbst.

**Sprachen:** genau die, die Beat Saber anbietet – English, Deutsch, Français, Español, 日本語, 한국어 – und
folgt der Spielsprache. Die Übersetzungen fr/es/ja/ko wurden mit KI erstellt und noch nicht von Muttersprachlern
geprüft ([Details](docs/LANGUAGES.md)).

Nur zum Spass: **UwU English** und **Pirate English** – nur von Hand unter Einstellungen → Sprache wählbar, nie
automatisch.

## Installation

1. Abhängigkeiten mit dem Mod-Manager installieren (BSManager / ModAssistant): **BSIPA, BeatSaberMarkupLanguage, SiraUtil**.
2. Beat Saber schliessen.
3. Das ZIP für deine Spielversion – `SaberDeck-1.2.0-bs1.40.0-to-1.40.8.zip` oder `SaberDeck-1.2.0-bs1.42.0-to-1.42.3.zip` – bei den [Releases](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) herunterladen und in deinen Beat-Saber-Ordner
   entpacken (`SaberDeck.dll` landet in `Plugins`).
4. Spiel starten → Hauptmenü → **Mods** (links) → **SaberDeck**.

## OBS einrichten

1. OBS → *Werkzeuge → WebSocket-Servereinstellungen* → **WebSocket-Server aktivieren**, Port **4455**,
   **Authentifizierung aktivieren**.
2. In SaberDeck → *Einstellungen*: Host `127.0.0.1` (gleicher PC) und Port `4455`, *Passwort verwenden* einschalten.
3. Passwort: in OBS *Verbindungsinformationen anzeigen → Kopieren* neben dem Passwort, dann in VR **Ändern** neben
   *Passwort* → **Einfügen** → **Übernehmen**. Das Passwort wird nur als `***` angezeigt und kann nicht herauskopiert werden.
4. **Testen**, dann **Verbinden**.

OBS auf einem anderen PC im Heimnetz: dessen LAN-IP eintragen (z. B. `192.168.1.20`) und in dessen Windows-Firewall
TCP-Port 4455 nur für private Netzwerke freigeben. **Keine Portweiterleitung und keine öffentliche Freigabe nötig oder
empfohlen.**

### Alternative: Passwort per Datei

Bei geschlossenem Spiel `<Beat Saber>\UserData\SaberDeck\SaberDeck.secrets.json` anlegen mit:

```json
{ "obsPasswordPlain": "dein-obs-passwort" }
```

Beim nächsten Start verschlüsselt SaberDeck es (für das aktive Profil) für deinen Windows-Benutzer (DPAPI) und entfernt
den Klartext.

## Konfiguration

| Datei | Inhalt |
|---|---|
| `UserData\SaberDeck\SaberDeck.json` | Einstellungen, Profile (Host/Port), Aktionen, Automationen – keine Geheimnisse, teilbar |
| `UserData\SaberDeck\SaberDeck.secrets.json` | verschlüsselte OBS-Passwörter, eins pro Profil (nur für deinen Windows-Benutzer auf diesem PC gültig) |

Ungültige Konfigurationsdateien werden als `SaberDeck.json.invalid-<Zeitstempel>` gesichert und durch Standardwerte
ersetzt; ältere Versionen werden automatisch übernommen. Logs: `Logs\SaberDeck\` – Passwörter, Anmeldedaten und dein
Windows-Benutzername werden unkenntlich gemacht.

### Streamer.bot

Optional, standardmässig aus. In Streamer.bot **Servers/Clients → WebSocket Server** aktivieren (Standard 127.0.0.1:8080).
In SaberDeck: **Einstellungen → Streamer.bot**: einschalten, Host/Port, Passwort falls Streamer.bot Authentifizierung
nutzt (verschlüsselt gespeichert wie das OBS-Passwort).

- **SaberDeck → Streamer.bot:** in einer Schnellaktion den Schritt **Streamer.bot-Aktion** hinzufügen und eine deiner
  Aktionen wählen. Der Schritt gilt als erledigt, wenn Streamer.bot die Anfrage annimmt; was die Aktion tut, bestimmt
  Streamer.bot.
- **Streamer.bot → SaberDeck** (Schalter „Streamer.bot darf SaberDeck steuern“, standardmässig aus): eine Sub-Action
  *Core → C# → Execute C# Code* anlegen, z. B.

  Schnellaktion ausführen:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // QUICK_ACTION_NAME durch den Namen deiner Schnellaktion ersetzen (Gross-/Kleinschreibung egal)
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"run\",\"action\":\"QUICK_ACTION_NAME\"}");
          return true;
      }
  }
  ```

  Privacy Mode schalten:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // on = einschalten, off = ausschalten, toggle = umschalten
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"privacy\",\"state\":\"on\"}");
          return true;
      }
  }
  ```

  `run` startet die Schnellaktion mit diesem Namen, `privacy` kennt `on`, `off` oder `toggle`. Schnellaktionen, die
  Stream oder Aufnahme starten/stoppen, und das **Aus**schalten des Privacy Mode brauchen je einen eigenen Zusatzschalter.
  Befehle werden nie gesammelt: ist OBS nicht verbunden, verfallen sie. Der letzte Befehl und sein Ergebnis stehen in
  den Einstellungen.

## Aus dem Quellcode bauen

Voraussetzungen: Windows, [.NET SDK 8](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.8`),
Git und ein gemoddetes Beat Saber 1.40.x oder 1.42.x (der Build richtet sich nach dem angegebenen Spielordner). Es werden keine NuGet-Pakete verwendet; Referenzen kommen aus deinem
Spielordner und werden nie eingecheckt.

```powershell
git clone https://github.com/zhHighwayRacer03/SaberDeck.git
cd SaberDeck
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\Pfad\zu\Beat Saber" -Install    # bauen, testen, installieren (Spiel geschlossen)
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\Pfad\zu\Beat Saber" -Package    # artifacts\SaberDeck-<Version>-bs<Spielversionen>.zip
```

Statt `-BeatSaberDir` geht auch die Umgebungsvariable `BEAT_SABER_DIR`. `-Install` sichert eine vorhandene
`SaberDeck.dll` nach `UserData\SaberDeck\Backups` und verändert keine anderen Dateien. Siehe [docs/TESTING.md](docs/TESTING.md).

## Fehlerbehebung

| Problem | Was prüfen |
|---|---|
| Kein SaberDeck-Knopf | `Logs\_latest.log`: Sind BSML und SiraUtil geladen? Ist das Spiel 1.40.x oder 1.42.x, mit dem passenden ZIP? |
| «OBS ist nicht erreichbar» | Läuft OBS? WebSocket-Server aktiviert? Host/Port/Profil richtig? Firewall (nur LAN)? |
| «Anmeldung fehlgeschlagen» | Passwort aus *Verbindungsinformationen anzeigen*; bei falschem Passwort versucht SaberDeck es nicht erneut. |
| «Server antwortet nicht wie obs-websocket 5» | Falscher Port oder altes obs-websocket-4.x-Plugin. |
| Pause wirkt nicht | Aufnahme in OBS mit «Streamkodierer verwenden» ignoriert Pause – eigenen Encoder wählen. |
| Passwort weg nach PC-/Benutzerwechsel | DPAPI-Daten gelten nur für denselben Windows-Benutzer – neu eingeben. |

## Datenschutz & Sicherheit

- Keine Telemetrie, keine Cloud-Dienste; nichts verlässt deinen PC bzw. dein Heimnetz ausser der Verbindung zum
  eingestellten OBS.
- SaberDeck verändert weder Gameplay noch Noten, Punkte oder Modifier; es spricht nur mit OBS.
- Das SaberDeck-Menü kann in der Desktop-/Stream-Ansicht sichtbar sein; das Passwort wird nie angezeigt. Pausen-Panel
  und HUD sind standardmässig nur im Headset sichtbar.
- Streamer.bot wird nur kontaktiert, wenn du es einschaltest, und nur unter dem eingetragenen Host (Standard: dieser PC).

## Roadmap

| Version | Inhalt |
|---|---|
| 1.0.0 | Erstes Release – alles unter Funktionen |
| 1.1.0 | Mikro-Pegel und Stream-Warnungen im HUD, Kapitel pro Song, Filter- und Medien-Schritte, 360°/90°-Fix |
| 1.2.0 | Haupt-Mikrofon, Spasssprachen, Aktualisieren-Knöpfe, Sprach- und Scroll-Korrekturen, Stream-Umschalten-Fix *(aktuell)* |
| später | Verbesserungen und Ideen über Issues |

## Unterstützen

SaberDeck ist kostenlos. Wer die Entwicklung unterstützen möchte, kann das freiwillig auf Ko-fi tun:
[☕ ko-fi.com/zhhighwayracer03](https://ko-fi.com/zhhighwayracer03)

**Hilfe & Kontakt:** Fragen, Fehler und Ideen – am besten auf Discord (Support & Community) oder als GitHub-Issue.
[Discord](https://discord.gg/SN7ZnYY952) · [Twitch](https://www.twitch.tv/zhhighwayracer03) · [Linktree](https://linktr.ee/zhhighwayracer03)

## Lizenz

SaberDeck License © 2026 zhHighwayRacer03 – siehe [LICENSE](LICENSE). Kurz gesagt:

- ✅ SaberDeck kostenlos nutzen (auch beim Streamen oder Aufnehmen, mit oder ohne Monetarisierung).
- ✅ Den Code ändern und die geänderte Version selbst lokal nutzen.
- ❌ SaberDeck oder eine geänderte Version nicht veröffentlichen, neu hochladen oder weitergeben – verbreitet wird nur
  über das offizielle Repository und seine BeatMods-Seite (Installer wie BSManager dürfen es von dort installieren).
- 💡 Ideen und Verbesserungen gerne als Issue oder Pull Request; was in ein Update kommt, wird im offiziellen Projekt entschieden.
- ❌ Kein Verkauf und keine kommerzielle Nutzung der Mod selbst.

Diese Zusammenfassung ist nicht die Lizenz; es gilt die Datei [LICENSE](LICENSE) (englisch). Beat Saber, BSIPA, BSML,
SiraUtil und OBS gehören ihren jeweiligen Eigentümern; keine ihrer Dateien ist in diesem Repository enthalten.
