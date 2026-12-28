[English](README.md) · [Deutsch](README.de.md) · **Français** · [Español](README.es.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

<p align="center"><img src="docs/SaberDeck-social-preview.png" width="640" alt="SaberDeck – Control OBS Studio from inside Beat Saber"></p>
<p align="center"><img src="docs/SaberDeck-icon.png" width="96" alt="SaberDeck icon"></p>
<p align="center"><sub>Icône : conçue par zhHighwayRacer03 avec <a href="https://www.canva.com">Canva</a>.</sub></p>

# SaberDeck

[![release](https://img.shields.io/github/v/release/zhHighwayRacer03/SaberDeck?label=release&color=orange)](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) [![downloads](https://img.shields.io/github/downloads/zhHighwayRacer03/SaberDeck/total?label=downloads)](https://github.com/zhHighwayRacer03/SaberDeck/releases) [![License](https://img.shields.io/badge/License-SaberDeck%20License-green)](LICENSE) [![Beat Saber](https://img.shields.io/badge/Beat%20Saber-1.40.x%20%7C%201.42.x-blue)](#)

**Contrôlez OBS Studio depuis Beat Saber avec vos manettes VR** – scènes, audio, sources, stream et enregistrement,
actions rapides et mode confidentialité, sans retirer le casque.

> ⚠️ **1.2.0** – testé dans Beat Saber 1.40.8 (aussi 1.42.3) avec OBS 33.0.3 (un PC, et OBS sur un second PC du réseau local) et
> Streamer.bot, voir [résultats des tests](docs/TESTING.md). Pas encore testé pendant un vrai live public.
> Utilisation à vos risques.

**Téléchargement :** [dernière version](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest)

| | |
|---|---|
| Version | 1.2.0 |
| Jeu | Beat Saber **1.40.0 – 1.40.8** et **1.42.0 – 1.42.3** (PC VR, Steam/BSManager) – testé dans 1.40.0, 1.40.8 et 1.42.3, autres versions non testées |
| OBS | OBS Studio 28+ avec le serveur intégré **obs-websocket 5.x** |
| Dépendances | BSIPA 4.3+, BeatSaberMarkupLanguage 1.12+, SiraUtil 3.2+ |
| Licence | SaberDeck License (code consultable, non commercial) |

## Fonctionnalités

**Menu principal → Mods → SaberDeck**, onglets sur deux lignes :

- **Tableau de bord** – connexion, version d'OBS, scène actuelle, stream (LIVE + durée), enregistrement, statistiques
  (FPS, CPU, débit, images ignorées – demandées uniquement quand l'onglet est visible).
- **Rapide** – vos actions rapides favorites en grands boutons avec leur état (ex. « muet », « REC »), et le mode
  confidentialité.
- **Scènes** – toutes les scènes OBS, changement à la manette (succès affiché seulement après confirmation d'OBS).
  **Mode studio** : scène d'aperçu et transition.
- **Audio** – couper/rétablir et volume (dB) de chaque entrée ; **Sources** – afficher/masquer, groupes compris.
  Filtre « Voir : scène / tout » : seulement ce que la scène actuelle utilise (plus les périphériques audio globaux) ou tout.
- **Sorties** – stream, enregistrement (pause/reprise), tampon de relecture (sauvegarde), caméra virtuelle.
  Démarrer/arrêter le stream et arrêter un enregistrement demandent toujours confirmation.
- **Actions** – actions rapides jusqu'à 10 étapes : changer de scène, muet, visibilité d'une source, enregistrement,
  stream, tampon de relecture, caméra virtuelle, attente (0,1–60 s). Chaque étape est vérifiée auprès d'OBS ; l'action
  s'arrête à la première étape en erreur. Les actions qui démarrent/arrêtent le stream ou un enregistrement demandent
  toujours confirmation. Aucun script ni commande shell.
  **Mode confidentialité** : passe sur la scène choisie, coupe/masque ce que vous avez listé et restaure exactement cela
  ensuite (aucune garantie que tout contenu privé soit masqué – seulement ce que vous configurez).
- **Automatisation** (désactivée par défaut) – « quand la chanson commence / pause / reprise / réussie / ratée /
  quittée → exécuter une action rapide », avec mode test. Pour une logique pilotée par le chat ou plus complexe,
  BeatSaberPlus Chat Integrations est l'outil le plus adapté.
- **Panneau & HUD** – panneau du menu pause (état, confidentialité, favoris) et HUD d'état optionnel pendant les
  chansons (LIVE/REC/confidentialité/OBS, en option FPS/CPU/images ignorées/débit). Déplaçables (icône cadenas),
  optionnellement aussi dans le menu principal ; affichés seulement en pause ou pendant toute la chanson ; visibles dans
  le **casque uniquement** (pas dans la fenêtre bureau, Camera2 ou le stream), dans le stream uniquement, ou les deux.
- **Nouveau en 1.2 :**
  - **Micro principal** dans les paramètres : le HUD affiche son niveau, le HUD et le panneau de pause indiquent « MIC muet » quand il est coupé.
  - **Boutons d'actualisation** dans Audio et Sources (Scènes en avait déjà un) – recharge tout depuis OBS.
  - Le HUD, le panneau et le menu changent de langue immédiatement (aussi après une chanson), la liste des paramètres garde sa position.
  - Correctif : une étape stream en mode **basculer** démarre maintenant le stream quand tu es hors ligne.
- **Nouveau en 1.1 :**
  - **Niveau du micro** dans le HUD (optionnel) : barre en direct avec crête en dB, entrée au choix, « muet » si coupé.
  - **Alertes de stream** dans le HUD pendant le direct : images sautées, réseau saturé, reconnexion. Vibration des
    manettes en option (désactivée par défaut, avec bouton de test).
  - **Chapitre par chanson** (désactivé par défaut) : un marqueur de chapitre à chaque début de chanson (titre,
    artiste, mappeur, mode, difficulté, durée) et à la fin (temps joué / durée). Seulement si OBS enregistre en
    Hybrid MP4/MOV – SaberDeck vérifie d'abord le format et reste désactivé sinon.
  - **Étapes filtre et média** pour les actions rapides : activer/désactiver un filtre de source, lire/pause/arrêter/
    relancer une source média, les deux choisis dans une liste.
  - **Maps 360° / 90° :** le panneau de pause et le HUD tournent en douceur avec la direction de jeu, comme le HUD du
    jeu (option, activée par défaut).
- **Streamer.bot** (optionnel, désactivé par défaut) – une étape d'action rapide peut lancer une action Streamer.bot,
  et Streamer.bot peut lancer tes actions rapides ou changer le mode privé (seulement si tu l'autorises).
  Voir [Streamer.bot](#streamerbot).
- **Paramètres** – profils OBS (ex. « PC » et « Portable », chacun avec son mot de passe chiffré), hôte, port, mot de
  passe, tester/connecter/déconnecter, connexion automatique (désactivée par défaut), reconnexion automatique, langue,
  interrupteur général pour désactiver SaberDeck.
- **À propos** – version, liens vers GitHub, Discord (support & communauté), Twitch, Ko-fi et Linktree.

Dans Beat Saber, **Paramètres → Mod Settings → SaberDeck** affiche la même page À propos et l'interrupteur marche/arrêt
du mod, toujours dans la langue du jeu.

En plus : connexion robuste (délais d'attente, reconnexion 1–30 s, pas de nouvel essai après un mauvais mot de passe,
données obsolètes signalées, actions bloquées tant qu'OBS est injoignable). SaberDeck ne démarre ni n'arrête jamais
votre stream ou votre enregistrement de lui-même.

**Langues :** exactement celles de Beat Saber – English, Deutsch, Français, Español, 日本語, 한국어 – en suivant
la langue du jeu. Les traductions fr/es/ja/ko ont été créées avec une IA et n'ont pas encore été relues par des
locuteurs natifs ([détails](docs/LANGUAGES.md)).

Juste pour rire : **UwU English** et **Pirate English** – uniquement au choix dans Paramètres → Langue, jamais
automatiquement.

## Installation

1. Installez les dépendances avec votre gestionnaire de mods (BSManager / ModAssistant) : **BSIPA, BeatSaberMarkupLanguage, SiraUtil**.
2. Fermez Beat Saber.
3. Téléchargez le ZIP de votre version du jeu – `SaberDeck-1.2.0-bs1.40.0-to-1.40.8.zip` ou `SaberDeck-1.2.0-bs1.42.0-to-1.42.3.zip` – depuis les [versions](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) et extrayez-le dans votre dossier
   Beat Saber (`SaberDeck.dll` va dans `Plugins`).
4. Lancez le jeu → menu principal → **Mods** (à gauche) → **SaberDeck**.

## Configuration d'OBS

1. OBS → *Outils → Paramètres du serveur WebSocket* → **Activer le serveur WebSocket**, port **4455**,
   **Activer l'authentification**.
2. Dans SaberDeck → *Paramètres* : hôte `127.0.0.1` (même PC) et port `4455`, activer *Utiliser un mot de passe*.
3. Mot de passe : dans OBS, *Afficher les informations de connexion → Copier* à côté du mot de passe, puis en VR
   **Modifier** à côté de *Mot de passe* → **Coller** → **Appliquer**. Il n'est affiché que sous la forme `***` et ne
   peut pas être recopié.
4. **Tester**, puis **Connecter**.

OBS sur un autre PC du réseau local : saisissez son IP locale (ex. `192.168.1.20`) et autorisez le port TCP 4455 dans
son pare-feu Windows pour les réseaux privés uniquement. **Aucune redirection de port ni exposition publique n'est
nécessaire ou recommandée.**

### Alternative : mot de passe dans un fichier

Jeu fermé, créez `<Beat Saber>\UserData\SaberDeck\SaberDeck.secrets.json` avec :

```json
{ "obsPasswordPlain": "votre-mot-de-passe-obs" }
```

Au prochain démarrage, SaberDeck le chiffre (pour le profil actif) pour votre utilisateur Windows (DPAPI) et supprime le
texte en clair.

## Configuration

| Fichier | Contenu |
|---|---|
| `UserData\SaberDeck\SaberDeck.json` | paramètres, profils (hôte/port), actions, automatisations – aucun secret, partageable |
| `UserData\SaberDeck\SaberDeck.secrets.json` | mots de passe OBS chiffrés, un par profil (valables uniquement pour votre utilisateur Windows sur ce PC) |

Les fichiers de configuration invalides sont sauvegardés sous `SaberDeck.json.invalid-<horodatage>` et remplacés par les
valeurs par défaut ; les anciennes versions sont migrées automatiquement. Journaux : `Logs\SaberDeck\` – mots de passe,
données d'authentification et nom d'utilisateur Windows sont masqués.

### Streamer.bot

Optionnel, désactivé par défaut. Dans Streamer.bot, active **Servers/Clients → WebSocket Server** (par défaut
127.0.0.1:8080). Dans SaberDeck : **Paramètres → Streamer.bot** : activer, hôte/port, mot de passe si Streamer.bot
utilise l'authentification (stocké chiffré comme le mot de passe OBS).

- **SaberDeck → Streamer.bot :** dans une action rapide, ajoute l'étape **Action Streamer.bot** et choisis une de tes
  actions. L'étape est réussie quand Streamer.bot accepte la requête ; ce que fait l'action dépend de Streamer.bot.
- **Streamer.bot → SaberDeck** (option « Streamer.bot peut contrôler SaberDeck », désactivée par défaut) : ajoute une
  sous-action *Core → C# → Execute C# Code*, par exemple

  Lancer une action rapide :

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // remplace QUICK_ACTION_NAME par le nom de ton action rapide (majuscules/minuscules sans importance)
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"run\",\"action\":\"QUICK_ACTION_NAME\"}");
          return true;
      }
  }
  ```

  Changer le mode privé :

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // on = activer, off = désactiver, toggle = basculer
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"privacy\",\"state\":\"on\"}");
          return true;
      }
  }
  ```

  `run` lance l'action rapide portant ce nom, `privacy` accepte `on`, `off` ou `toggle`. Les actions rapides qui
  démarrent/arrêtent le stream ou un enregistrement, et la **désactivation** du mode privé, nécessitent chacune une
  option supplémentaire. Les commandes ne sont jamais mises en attente : si OBS n'est pas connecté, elles sont ignorées.
  La dernière commande et son résultat sont affichés dans les paramètres.

## Compiler depuis les sources

Prérequis : Windows, [.NET SDK 8](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.8`),
Git et un Beat Saber 1.40.x ou 1.42.x moddé (le build suit le dossier de jeu indiqué). Aucun paquet NuGet n'est utilisé ; les références viennent de votre dossier de jeu et
ne sont jamais publiées.

```powershell
git clone https://github.com/zhHighwayRacer03/SaberDeck.git
cd SaberDeck
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\chemin\vers\Beat Saber" -Install    # compiler, tester, installer (jeu fermé)
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\chemin\vers\Beat Saber" -Package    # artifacts\SaberDeck-<version>-bs<versions du jeu>.zip
```

`-BeatSaberDir` peut être remplacé par la variable d'environnement `BEAT_SABER_DIR`. `-Install` sauvegarde un
`SaberDeck.dll` existant dans `UserData\SaberDeck\Backups` et ne touche aucun autre fichier. Voir [docs/TESTING.md](docs/TESTING.md).

### Structure du projet

```
src/SaberDeck/
  Core/          code sans Unity (testé) : Obs/, Actions/, Automation/, StreamerBot/, Config/, Localization/, Logging/
  Platform/      journal BSIPA, DPAPI, langue du jeu, événements du jeu, passage au thread principal
  Installers/    liaisons SiraUtil/Zenject (App, Menu, Player)
  UI/            écran du menu, panneau pause, HUD, clavier, vues BSML
  Resources/     tables de langues (en, de, fr, es, ja, ko), icônes
tests/SaberDeck.Tests/      lanceur de tests + serveurs obs-websocket et Streamer.bot simulés
```

## Dépannage

| Problème | À vérifier |
|---|---|
| Pas de bouton SaberDeck | `Logs\_latest.log` : BSML et SiraUtil sont-ils chargés ? Le jeu est-il en 1.40.x ou 1.42.x, avec le bon ZIP ? |
| « OBS injoignable » | OBS lancé ? Serveur WebSocket activé ? Hôte/port/profil corrects ? Pare-feu (réseau local uniquement) ? |
| « Échec de l'authentification » | Mot de passe depuis *Afficher les informations de connexion* ; SaberDeck ne réessaie pas un mauvais mot de passe. |
| « Le serveur ne répond pas comme obs-websocket 5 » | Mauvais port, ou ancien plugin obs-websocket 4.x. |
| La pause n'a aucun effet | L'enregistrement OBS réglé sur « Identique au stream » ignore la pause – utilisez un encodeur séparé. |
| Mot de passe perdu après changement de PC/utilisateur | Les données DPAPI ne valent que pour le même utilisateur Windows – saisissez-le à nouveau. |

## Confidentialité & sécurité

- Aucune télémétrie, aucun service cloud ; rien ne quitte votre PC/réseau local sauf la connexion à l'OBS configuré.
- SaberDeck ne modifie ni le gameplay, ni les notes, scores ou modificateurs ; il parle uniquement à OBS.
- Le menu SaberDeck peut être visible dans la vue bureau/stream ; le mot de passe n'est jamais affiché. Le panneau pause
  et le HUD sont visibles dans le casque uniquement par défaut.
- Streamer.bot n'est contacté que si tu l'actives, à l'hôte que tu indiques (par défaut : ce PC).

## Feuille de route

| Version | Contenu |
|---|---|
| 1.0.0 | Première version – tout ce qui est listé dans Fonctionnalités |
| 1.1.0 | Niveau du micro et alertes de stream dans le HUD, chapitre par chanson, étapes filtre et média, correctif 360°/90° |
| 1.2.0 | Micro principal, langues pour rire, boutons d'actualisation, correctifs de langue et de défilement, correctif du basculement du stream *(actuelle)* |
| plus tard | Améliorations et idées via les issues |

## Soutenir

SaberDeck est gratuit. Si vous souhaitez soutenir son développement, vous pouvez le faire librement sur Ko-fi :
[☕ ko-fi.com/zhhighwayracer03](https://ko-fi.com/zhhighwayracer03)

**Aide & contact :** questions, bugs et idées – de préférence sur Discord (support & communauté) ou dans une issue GitHub.
[Discord](https://discord.gg/SN7ZnYY952) · [Twitch](https://www.twitch.tv/zhhighwayracer03) · [Linktree](https://linktr.ee/zhhighwayracer03)

## Licence

SaberDeck License © 2026 zhHighwayRacer03 – voir [LICENSE](LICENSE). En bref :

- ✅ Utiliser SaberDeck gratuitement (aussi en stream ou en enregistrement, monétisé ou non).
- ✅ Modifier le code et utiliser vous-même votre version modifiée, en local.
- ❌ Ne pas publier, re-téléverser ni partager SaberDeck ou une version modifiée – il n'est distribué que via le dépôt officiel et sa page BeatMods (les installateurs comme BSManager peuvent l'installer depuis là).
- 💡 Idées et améliorations bienvenues via une issue ou une pull request ; ce qui entre dans une mise à jour est décidé dans le projet officiel.
- ❌ Pas de vente ni d'usage commercial du mod lui-même.

Ce résumé n'est pas la licence ; seul le fichier [LICENSE](LICENSE) (en anglais) fait foi. Beat Saber, BSIPA, BSML,
SiraUtil et OBS appartiennent à leurs propriétaires respectifs ; aucun de leurs fichiers n'est inclus dans ce dépôt.
