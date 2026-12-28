[English](README.md) · [Deutsch](README.de.md) · [Français](README.fr.md) · [Español](README.es.md) · [日本語](README.ja.md) · **한국어**

<p align="center"><img src="docs/SaberDeck-social-preview.png" width="640" alt="SaberDeck – Control OBS Studio from inside Beat Saber"></p>
<p align="center"><img src="docs/SaberDeck-icon.png" width="96" alt="SaberDeck icon"></p>
<p align="center"><sub>아이콘: zhHighwayRacer03이 <a href="https://www.canva.com">Canva</a>로 제작.</sub></p>

# SaberDeck

[![release](https://img.shields.io/github/v/release/zhHighwayRacer03/SaberDeck?label=release&color=orange)](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) [![downloads](https://img.shields.io/github/downloads/zhHighwayRacer03/SaberDeck/total?label=downloads)](https://github.com/zhHighwayRacer03/SaberDeck/releases) [![License](https://img.shields.io/badge/License-SaberDeck%20License-green)](LICENSE) [![Beat Saber](https://img.shields.io/badge/Beat%20Saber-1.40.x%20%7C%201.42.x-blue)](#)

**VR 컨트롤러로 Beat Saber 안에서 OBS Studio를 제어** – 장면, 오디오, 소스, 방송과 녹화, 빠른 액션, 개인정보 모드를
헤드셋을 벗지 않고 사용합니다.

> ⚠️ **1.2.0** – Beat Saber 1.40.8(1.42.3에서도)과 OBS 33.0.3(PC 한 대, 그리고 LAN의 다른 PC에 있는 OBS), Streamer.bot으로 테스트했습니다
> ([테스트 결과](docs/TESTING.md)). 실제 공개 생방송 중에는 아직 테스트하지 않았습니다. 사용에 따른 책임은 본인에게 있습니다.

**다운로드:** [최신 릴리스](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest)

| | |
|---|---|
| 버전 | 1.2.0 |
| 게임 | Beat Saber **1.40.0 – 1.40.8** 및 **1.42.0 – 1.42.3** (PC VR, Steam/BSManager) – 1.40.0, 1.40.8, 1.42.3에서 테스트함, 다른 버전은 미검증 |
| OBS | 내장 **obs-websocket 5.x** 서버가 있는 OBS Studio 28+ |
| 필요 | BSIPA 4.3+, BeatSaberMarkupLanguage 1.12+, SiraUtil 3.2+ |
| 라이선스 | SaberDeck License (소스 공개, 비상업적) |

## 기능

**메인 메뉴 → Mods → SaberDeck** (탭 두 줄):

- **대시보드** – 연결, OBS 버전, 현재 장면, 방송(LIVE + 시간), 녹화, 통계(FPS, CPU, 비트레이트, 건너뛴 프레임 –
  표시 중일 때만 요청).
- **빠른 실행** – 즐겨찾기 빠른 액션을 상태와 함께 큰 버튼으로 표시(예: "음소거", "REC"), 개인정보 모드.
- **장면** – 모든 OBS 장면, 컨트롤러로 전환(OBS 확인 후 성공 표시). **스튜디오 모드**: 미리보기 장면과 전환.
- **오디오** – 각 입력의 음소거와 볼륨(dB). **소스** – 표시/숨기기(그룹 포함). 필터 "표시: 장면 / 전체": 현재 장면에서
  사용하는 것(+ 전역 오디오 장치)만 또는 전체.
- **출력** – 방송, 녹화(일시정지/재개), 리플레이 버퍼(저장), 가상 카메라. 방송 시작/중지와 녹화 중지는 항상 확인합니다.
- **액션** – 최대 10단계의 빠른 액션: 장면 전환, 음소거, 소스 표시, 녹화, 방송, 리플레이 버퍼, 가상 카메라,
  대기(0.1~60초). 각 단계는 OBS에서 확인되며 처음 실패한 단계에서 멈춥니다. 방송이나 녹화를 시작/중지하는 액션은
  항상 확인합니다. 스크립트나 셸 명령은 실행하지 않습니다.
  **개인정보 모드**: 선택한 장면으로 전환하고 등록한 것을 음소거/숨기며, 끝날 때 정확히 그것만 되돌립니다(설정한 것
  외의 개인 콘텐츠가 숨겨진다는 보장은 없습니다).
- **자동화**(기본값 꺼짐) – "곡 시작 / 일시정지 / 계속 / 클리어 / 실패 / 나가기 → 빠른 액션 실행", 테스트 모드 포함.
  채팅 연동이나 복잡한 로직에는 BeatSaberPlus Chat Integrations가 더 적합합니다.
- **패널 & HUD** – 일시정지 메뉴 패널(상태, 개인정보, 즐겨찾기)과 곡 중 선택적 상태 HUD(LIVE/REC/개인정보/OBS,
  선택적으로 FPS/CPU/건너뛴 프레임/비트레이트). 이동 가능(잠금 아이콘), 메인 메뉴에도 표시 가능. 일시정지 중만/곡 내내
  표시 선택 가능. 표시 대상: **헤드셋만**(데스크톱 창, Camera2, 방송에 안 보임), 방송만, 또는 둘 다.
- **1.2의 새 기능:**
  - 설정의 **메인 마이크**: HUD에 레벨을 표시하고, 음소거되면 HUD와 일시정지 패널에 "MIC 음소거"를 표시합니다.
  - 오디오와 소스에 **새로 고침 버튼**(장면에는 이미 있음) – OBS에서 모두 다시 불러옵니다.
  - HUD, 패널, 메뉴가 즉시 언어를 바꾸고(곡이 끝난 뒤에도), 설정 목록은 스크롤 위치를 유지합니다.
  - 수정: **전환** 모드의 방송 단계가 오프라인일 때 방송을 시작합니다.
- **1.1의 새 기능:**
  - HUD의 **마이크 레벨**(선택): 피크(dB)가 표시되는 실시간 막대, 입력 선택 가능, 음소거 시 "음소거" 표시.
  - 방송 중 HUD의 **방송 경고**: 건너뛴 프레임, 네트워크 혼잡, 재연결. 컨트롤러 진동은 선택(기본값 꺼짐,
    테스트 버튼 있음).
  - **곡별 챕터**(기본값 꺼짐): 곡 시작 시(곡, 아티스트, 매퍼, 모드, 난이도, 길이)와 끝날 때(플레이 시간 / 길이)
    챕터 마커. OBS가 Hybrid MP4/MOV로 녹화할 때만 – SaberDeck이 먼저 형식을 확인하고 맞지 않으면 꺼진 채로 둡니다.
  - 빠른 액션의 **필터/미디어 단계**: 소스 필터 켜기/끄기, 미디어 소스 재생/일시정지/정지/처음부터 재생,
    둘 다 목록에서 선택.
  - **360° / 90° 맵:** 일시정지 패널과 HUD가 게임 HUD처럼 플레이 방향을 따라 부드럽게 회전합니다
    (옵션, 기본값 켜짐).
- **Streamer.bot**(선택, 기본값 꺼짐) – 빠른 액션의 단계로 Streamer.bot 액션을 실행할 수 있고, Streamer.bot에서
  빠른 액션을 실행하거나 프라이버시 모드를 전환할 수 있습니다(허용한 경우에만). [Streamer.bot](#streamerbot) 참고.
- **설정** – OBS 프로필(예: "PC", "노트북", 각각 암호화된 비밀번호), 호스트, 포트, 비밀번호, 테스트/연결/해제,
  자동 연결(기본값 꺼짐), 자동 재연결, 언어, SaberDeck 전체 켜기/끄기.
- **정보** – 버전, GitHub·Discord(지원 & 커뮤니티)·Twitch·Ko-fi·Linktree 링크.

Beat Saber **설정 → Mod Settings → SaberDeck**에는 같은 정보 페이지와 모드 켜기/끄기 스위치가 있으며, 항상 게임 언어로 표시됩니다.

또한: 안정적인 연결(타임아웃, 1~30초 재연결, 잘못된 비밀번호는 재시도 안 함, 오래된 데이터 표시, OBS에 연결할 수
없는 동안 동작 잠금). SaberDeck은 방송이나 녹화를 스스로 시작하거나 중지하지 않습니다.

**언어:** Beat Saber와 동일 – English, Deutsch, Français, Español, 日本語, 한국어 – 게임 언어를 따릅니다.
fr/es/ja/ko 번역은 AI로 만들었으며 아직 원어민 검토를 받지 않았습니다([자세히](docs/LANGUAGES.md)).

재미로: **UwU English**와 **Pirate English** – 설정 → 언어에서 직접 선택할 때만 쓰이며 자동으로 선택되지 않습니다.

## 설치

1. 모드 관리자(BSManager / ModAssistant)로 필수 모드 설치: **BSIPA, BeatSaberMarkupLanguage, SiraUtil**.
2. Beat Saber를 닫습니다.
3. [릴리스](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest)에서 게임 버전에 맞는 ZIP(`SaberDeck-1.2.0-bs1.40.0-to-1.40.8.zip` 또는 `SaberDeck-1.2.0-bs1.42.0-to-1.42.3.zip`)을 내려받아 Beat Saber 폴더에 압축을
   풉니다(`SaberDeck.dll`은 `Plugins`에 들어갑니다).
4. 게임 시작 → 메인 메뉴 → **Mods**(왼쪽) → **SaberDeck**.

## OBS 설정

1. OBS → *도구 → WebSocket 서버 설정* → **WebSocket 서버 사용**, 포트 **4455**, **인증 사용**.
2. SaberDeck → *설정*: 호스트 `127.0.0.1`(같은 PC), 포트 `4455`, *비밀번호 사용* 켜기.
3. 비밀번호: OBS에서 비밀번호 옆 *연결 정보 표시 → 복사*, VR에서 *비밀번호* 옆 **변경** → **붙여넣기** → **적용**.
   비밀번호는 `***`로만 표시되며 다시 복사할 수 없습니다.
4. **테스트** 후 **연결**.

LAN의 다른 PC에 있는 OBS: 그 PC의 LAN IP(예: `192.168.1.20`)를 입력하고, 그 PC의 Windows 방화벽에서 개인 네트워크에만
TCP 4455를 허용하세요. **포트 포워딩이나 외부 공개는 필요 없으며 권장하지 않습니다.**

### 대안: 파일로 비밀번호 설정

게임을 닫은 상태에서 `<Beat Saber>\UserData\SaberDeck\SaberDeck.secrets.json` 파일을 다음 내용으로 만듭니다:

```json
{ "obsPasswordPlain": "your-obs-password" }
```

다음 실행 시 SaberDeck이 (활성 프로필용으로) Windows 사용자에 맞게 암호화(DPAPI)하고 평문을 삭제합니다.

## 구성 파일

| 파일 | 내용 |
|---|---|
| `UserData\SaberDeck\SaberDeck.json` | 설정, 프로필(호스트/포트), 액션, 자동화 – 비밀 정보 없음, 공유 가능 |
| `UserData\SaberDeck\SaberDeck.secrets.json` | 암호화된 OBS 비밀번호, 프로필마다 하나(이 PC의 본인 Windows 사용자에서만 유효) |

잘못된 구성 파일은 `SaberDeck.json.invalid-<시각>`으로 백업되고 기본값으로 대체됩니다. 이전 버전은 자동으로
변환됩니다. 로그: `Logs\SaberDeck\` – 비밀번호, 인증 데이터, Windows 사용자 이름은 가려집니다.

### Streamer.bot

선택 기능이며 기본값은 꺼짐입니다. Streamer.bot에서 **Servers/Clients → WebSocket Server**를 켭니다(기본 127.0.0.1:8080).
SaberDeck에서 **설정 → Streamer.bot**: 켜고, 호스트/포트, Streamer.bot이 인증을 사용하면 비밀번호를 입력합니다
(OBS 비밀번호처럼 암호화되어 저장).

- **SaberDeck → Streamer.bot:** 빠른 액션에 **Streamer.bot 액션** 단계를 추가하고 액션을 고릅니다. Streamer.bot이
  요청을 받아들이면 성공으로 처리되며, 액션이 하는 일은 Streamer.bot에서 정해집니다.
- **Streamer.bot → SaberDeck**(스위치 "Streamer.bot이 SaberDeck 제어 가능", 기본값 꺼짐): 서브 액션
  *Core → C# → Execute C# Code*를 추가합니다. 예:

  빠른 액션 실행:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // QUICK_ACTION_NAME을 빠른 액션 이름으로 바꾸세요(대소문자 구분 없음)
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"run\",\"action\":\"QUICK_ACTION_NAME\"}");
          return true;
      }
  }
  ```

  프라이버시 모드 전환:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // on = 켜기, off = 끄기, toggle = 전환
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"privacy\",\"state\":\"on\"}");
          return true;
      }
  }
  ```

  `run`은 해당 이름의 빠른 액션을 실행하고, `privacy`는 `on`, `off`, `toggle`을 받습니다. 방송이나 녹화를
  시작/중지하는 빠른 액션과 프라이버시 모드 **끄기**에는 각각 별도의 추가 스위치가 필요합니다. 명령은 대기열에
  쌓이지 않으며, OBS가 연결되어 있지 않으면 버려집니다. 마지막 명령과 결과는 설정에 표시됩니다.

## 소스에서 빌드

필요: Windows, [.NET SDK 8](https://dotnet.microsoft.com/download)(`winget install Microsoft.DotNet.SDK.8`), Git,
모드가 설치된 Beat Saber 1.40.x 또는 1.42.x(빌드는 지정한 게임 폴더를 따릅니다). NuGet 패키지는 사용하지 않으며, 참조는 게임 폴더에서 가져오고 저장소에 포함되지 않습니다.

```powershell
git clone https://github.com/zhHighwayRacer03/SaberDeck.git
cd SaberDeck
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\path\to\Beat Saber" -Install    # 빌드, 테스트, 설치(게임 종료 상태)
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\path\to\Beat Saber" -Package    # artifacts\SaberDeck-<version>-bs<게임 버전>.zip
```

`-BeatSaberDir` 대신 환경 변수 `BEAT_SABER_DIR`를 사용할 수 있습니다. `-Install`은 기존 `SaberDeck.dll`을
`UserData\SaberDeck\Backups`에 백업하며 다른 파일은 건드리지 않습니다. [docs/TESTING.md](docs/TESTING.md) 참조.

### 프로젝트 구조

```
src/SaberDeck/
  Core/          Unity와 무관한 코드(테스트됨): Obs/, Actions/, Automation/, StreamerBot/, Config/, Localization/, Logging/
  Platform/      BSIPA 로그, DPAPI, 게임 언어, 게임 이벤트, 메인 스레드 전달
  Installers/    SiraUtil/Zenject 바인딩(App, Menu, Player)
  UI/            메뉴 화면, 일시정지 패널, HUD, 키보드, BSML 뷰
  Resources/     언어 테이블(en, de, fr, es, ja, ko), 아이콘
tests/SaberDeck.Tests/      테스트 실행기 + 모의 obs-websocket·Streamer.bot 서버
```

## 문제 해결

| 문제 | 확인할 것 |
|---|---|
| SaberDeck 버튼이 없음 | `Logs\_latest.log`: BSML과 SiraUtil이 로드되었나요? 게임이 1.40.x 또는 1.42.x이고 맞는 ZIP을 썼나요? |
| "OBS에 연결할 수 없음" | OBS 실행 중? WebSocket 서버 사용? 호스트/포트/프로필이 맞나요? 방화벽(LAN만)? |
| "인증 실패" | *연결 정보 표시*의 비밀번호 사용. SaberDeck은 잘못된 비밀번호를 자동으로 재시도하지 않습니다. |
| "서버가 obs-websocket 5처럼 응답하지 않음" | 잘못된 포트 또는 오래된 obs-websocket 4.x 플러그인. |
| 일시정지가 작동하지 않음 | 녹화를 "방송과 동일"로 설정한 OBS는 일시정지를 무시합니다 – 별도 인코더를 사용하세요. |
| PC/사용자 변경 후 비밀번호가 사라짐 | DPAPI 데이터는 같은 Windows 사용자에서만 유효합니다 – 다시 입력하세요. |

## 개인정보 및 안전

- 텔레메트리나 클라우드 서비스가 없습니다. PC/LAN 밖으로 나가는 것은 설정한 OBS로의 연결뿐입니다.
- SaberDeck은 게임플레이, 노트, 점수, 모디파이어를 변경하지 않으며 OBS와만 통신합니다.
- SaberDeck 메뉴는 데스크톱/방송 화면에 보일 수 있으며 비밀번호는 표시되지 않습니다. 일시정지 패널과 HUD는 기본적으로
  헤드셋에서만 보입니다.
- Streamer.bot은 켰을 때만, 입력한 호스트(기본: 이 PC)로 연결합니다.

## 로드맵

| 버전 | 내용 |
|---|---|
| 1.0.0 | 첫 릴리스 – 기능에 나온 모든 것 |
| 1.1.0 | HUD의 마이크 레벨과 방송 경고, 곡별 챕터, 필터/미디어 단계, 360°/90° 수정 |
| 1.2.0 | 메인 마이크 설정, 장난 언어, 새로 고침 버튼, 언어 및 스크롤 수정, 방송 전환 수정 *(현재)* |
| 이후 | 이슈를 통한 개선과 아이디어 |

## 후원

SaberDeck은 무료입니다. 개발을 응원하고 싶다면 Ko-fi에서 자유롭게 후원할 수 있습니다:
[☕ ko-fi.com/zhhighwayracer03](https://ko-fi.com/zhhighwayracer03)

**도움말 및 연락처:** 질문, 버그, 아이디어는 Discord(지원 & 커뮤니티) 또는 GitHub 이슈로 알려 주세요.
[Discord](https://discord.gg/SN7ZnYY952) · [Twitch](https://www.twitch.tv/zhhighwayracer03) · [Linktree](https://linktr.ee/zhhighwayracer03)

## 라이선스

SaberDeck License © 2026 zhHighwayRacer03 – [LICENSE](LICENSE) 참조. 요약:

- ✅ SaberDeck을 무료로 사용할 수 있습니다(방송·녹화 중에도, 수익화 여부와 무관).
- ✅ 코드를 변경하고 변경한 버전을 본인 로컬 환경에서 사용할 수 있습니다.
- ❌ SaberDeck이나 변경된 버전을 공개, 재업로드, 공유하지 마세요 – 배포는 공식 저장소와 BeatMods 페이지에서만 합니다(BSManager 같은 설치 프로그램은 거기서 설치할 수 있음).
- 💡 아이디어와 개선은 이슈나 풀 리퀘스트로 환영합니다. 업데이트 포함 여부는 공식 프로젝트에서 결정됩니다.
- ❌ 모드 자체의 판매 및 상업적 이용은 금지됩니다.

이 요약은 라이선스 자체가 아니며 [LICENSE](LICENSE)(영어) 파일이 적용됩니다. Beat Saber, BSIPA, BSML, SiraUtil, OBS는
각 소유자의 자산이며, 이 저장소에는 그 파일이 포함되어 있지 않습니다.
