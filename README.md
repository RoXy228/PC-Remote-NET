# PC-Remote-NET

## RU

### Что это

PC-Remote-NET это приложение для удаленного управления Windows-ПК с телефона на Android.

Схема простая:

- на ПК ставится Windows-программа и служба
- на телефон ставится Android-приложение
- устройства привязываются через QR
- после этого телефон работает как пульт управления для одного или нескольких ПК

Проект рассчитан на обычного пользователя. Он нужен не для администрирования серверов, а для понятного домашнего сценария: включить ПК, проверить его состояние и отправить нужную команду с телефона.

### Что умеет проект сейчас

- привязка телефона к ПК через QR-код
- поддержка нескольких ПК в одном Android-приложении
- отдельные параметры для каждого ПК
- локальное подключение внутри одной сети
- подключение через интернет по внешнему IP или DDNS
- отдельная настройка внешнего TCP-порта для доступа извне
- отдельная настройка внешнего Wake-on-LAN порта
- статус ПК в приложении: сервис доступен, отвечает только ping или ПК недоступен
- список доверенных устройств на Windows
- удаление одной привязки или полный сброс всех привязок
- фоновая Windows-служба для выполнения команд
- фирменный установщик и отдельный uninstall host

### Как это работает

На ПК работает установленная Windows-служба. Она принимает команды от доверенного телефона и выполняет нужное действие.

После привязки приложение на Android:

1. выбирает локальный или внешний адрес в зависимости от режима
2. подключается к Windows-службе
3. отправляет подписанный запрос
4. получает ответ и обновляет статус ПК

Если ПК выключен, приложение может сначала отправить Wake-on-LAN, а потом уже ждать появления самого сервиса.

### Два режима подключения

#### 1. Локальная сеть

Этот режим используется, когда телефон и ПК находятся в одной сети.

В этом случае приложение работает через локальный IP, а внутренняя Windows-служба использует свой обычный порт `5055`.

Плюсы такого режима:

- меньше настроек
- выше стабильность
- не нужен внешний доступ из интернета

#### 2. Через интернет

Этот режим нужен, когда ты хочешь управлять ПК не из дома.

В этом случае приложение использует внешний IP или DDNS и отдельный внешний TCP-порт, который ты задаешь в параметрах конкретного ПК на телефоне.

Это как раз полезно, если:

- у тебя несколько ПК в одной локальной сети
- у всех них один внутренний сервисный порт `5055`
- но на роутере ты пробрасываешь разные внешние порты на разные ПК

Пример:

- внешний порт `60000`
- внутренний порт `5055`

Тогда в Android-приложении для этого ПК нужно указать внешний порт `60000`, а сама Windows-программа на ПК всё равно продолжает слушать свой внутренний `5055`.

### Что важно про порты

У проекта сейчас есть две разные портовые настройки.

#### Порт PC Remote

- внутренний порт Windows-службы фиксирован: `5055`
- в Android для каждого ПК можно отдельно задать внешний TCP-порт
- эта настройка нужна только для доступа извне через роутер

#### Wake-on-LAN

- локально приложение отправляет обычный WoL на стандартные порты `7` и `9`
- отдельное поле в Android относится именно к внешнему Wake-on-LAN порту
- по умолчанию для внешнего WoL используется `40000`

Если внешний WoL не работает, стоит проверять:

- включен ли WoL в BIOS/UEFI
- разрешено ли пробуждение в Windows
- подключён ли ПК по Ethernet
- настроен ли проброс UDP на роутере
- не требует ли роутер другой внутренний WoL-порт, например `7` или `9`

### Что важно про привязку и безопасность

Привязка идёт через QR-код. Телефон сначала пытается достучаться до ПК по локальной сети, и только если локальный сценарий не сработал, использует внешний адрес.

После успешной привязки:

- устройство попадает в список доверенных
- для каждого телефона используется отдельная связь
- на Windows можно посмотреть список доверенных устройств
- можно удалить одну привязку или сбросить их все целиком

QR-окно больше не держит регистрацию постоянно: новый телефон можно добавить только пока окно привязки реально открыто.

### Что насчёт интернета, DDNS и CGNAT

Чтобы внешний доступ работал нормально, обычно нужны:

- белый внешний IP или рабочий DDNS
- корректный проброс портов на роутере
- отдельный внешний TCP-порт для PC Remote
- отдельный внешний UDP-порт для Wake-on-LAN, если нужен WoL извне

Если у провайдера CGNAT, прямой входящий доступ часто не работает даже при правильной настройке роутера. В таком случае локальный сценарий будет работать, а внешний может быть недоступен сам по себе.

### Как это выглядит

Главный экран Windows-приложения.  
Здесь видно статус службы, сетевые параметры, список доверенных устройств, QR-привязку и действия для сброса.

![Главный экран Windows](./docs/screenshots/PCMainRu.png)

Главный экран Android-приложения.  
Теперь здесь может храниться сразу несколько ПК, а у каждой карточки есть свой статус.

<img src="./docs/screenshots/AndroidMainRu.jpg" alt="Главный экран Android" width="280">

Экран управления ПК на Android.  
На нём видно цветовой статус, Wake-on-LAN, блокировку, перезагрузку, выключение и другие основные действия.

<img src="./docs/screenshots/AndroidControlRu.jpg" alt="Экран управления Android" width="280">

Параметры конкретного ПК на Android.  
Здесь настраиваются внешний IP или DDNS, локальный IP, внешний порт PC Remote, внешний порт Wake-on-LAN и сетевой режим именно для этой привязки.

<img src="./docs/screenshots/AndroidSettingsPcRu.jpg" alt="Параметры ПК на Android" width="280">

### Как проект устроен

Внутри есть три основные части:

- `Windows Client` — видимая программа на ПК
- `Windows Service` — фоновая часть, которая реально принимает и выполняет команды
- `Android Client` — мобильное приложение

Пользователю не нужно вникать в код. Важно понимать только одно: телефон отправляет запрос, Windows-служба его принимает, проверяет доверенное устройство и выполняет нужное действие.

### Загрузка

Обычному пользователю правильнее скачивать готовые сборки через GitHub Releases, а не собирать проект вручную.

Актуальные версии по платформам:

- Android: [PC Remote NET.apk](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.2.0/PC.Remote.NET.apk) примерно `31.5 MB`
- Windows 1.3.0: [PCRemoteSetup.exe](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.3.0/PCRemoteSetup.exe) примерно `68.3 MB`

Страницы релизов: Android — [v1.2.0](https://github.com/RoXy228/PC-Remote-NET/releases/tag/v1.2.0), Windows — [v1.3.0](https://github.com/RoXy228/PC-Remote-NET/releases/tag/v1.3.0).

## Сообщество

Плагин в Home Assistant для интеграции Алисы [ссылОчка](https://github.com/RoXy228/PC-Remote-NET-Plugin-Home-Assistant).

📣 Новости проекта · 💬 Вопросы и поддержка · 📦 Файлы и загрузки — [сообщество PC Remote в Telegram](https://t.me/+cNiiLFuGbSU0OTg6).

---

## EN

### What It Is

PC-Remote-NET is an application for controlling a Windows PC remotely from an Android phone.

The idea is simple:

- install the Windows app and service on the PC
- install the Android app on the phone
- link them through a QR code
- use the phone as a remote for one or more PCs

This project is built for normal home users. It is not meant to be a heavy admin tool. The goal is simple remote control: wake the PC, check its state, and send commands from the phone.

### What the project does now

- QR-based device pairing
- support for multiple PCs inside one Android app
- separate settings for each linked PC
- local network access
- internet access through external IP or DDNS
- dedicated external TCP port setting for remote access
- dedicated external Wake-on-LAN port setting
- PC state indicator inside the app: service online, ping only, or offline
- trusted devices list on Windows
- remove one linked device or reset all pairings
- background Windows service for commands
- custom setup host and custom uninstall host

### How It Works

The installed Windows service listens for commands from a trusted phone and performs the requested action.

After pairing, the Android app:

1. chooses a local or external address depending on the mode
2. connects to the Windows service
3. sends a signed request
4. receives the response and updates the PC state

If the PC is powered off, the app can first send Wake-on-LAN and then wait for the service to become available.

### Two Connection Modes

#### 1. Local Network

This mode is used when the phone and the PC are inside the same network.

In that case, the app connects through the local IP address, and the internal Windows service keeps using its normal port `5055`.

Benefits:

- fewer settings
- better stability
- no need to expose the PC to the internet

#### 2. Through the Internet

This mode is used when you want to control the PC while away from home.

In that case, the app uses an external IP or DDNS plus a dedicated external TCP port configured for that specific PC inside the Android app.

This is useful when:

- you have multiple PCs in the same local network
- all of them still use the same internal Windows service port `5055`
- but your router forwards different external ports to different PCs

Example:

- external port `60000`
- internal port `5055`

So the Android app should use `60000` for that PC, while the Windows program on the PC still listens on its internal `5055`.

### Important Port Details

The project now uses two separate port concepts.

#### PC Remote port

- the internal Windows service port is fixed: `5055`
- Android lets you configure a separate external TCP port for each PC
- this setting is meant for remote access through the router

#### Wake-on-LAN

- on a local network, the app sends regular WoL packets to the standard ports `7` and `9`
- the separate field in Android is for the external Wake-on-LAN port
- the default external WoL port is `40000`

If external WoL does not work, it is worth checking:

- whether WoL is enabled in BIOS/UEFI
- whether wake is allowed in Windows
- whether the PC uses Ethernet
- whether UDP forwarding is configured correctly on the router
- whether the router expects another internal WoL port such as `7` or `9`

### Pairing and Security

Pairing is done through a QR code. The phone now tries the local network first, and only if the local flow does not succeed does it fall back to the external address.

After a successful pairing:

- the phone becomes a trusted device
- each phone gets its own trust relationship
- Windows shows the trusted devices list
- you can remove one link or reset them all

The QR registration window is no longer open permanently. New devices can only be added while the pairing window is actually open.

### Internet, DDNS and CGNAT

For remote access to work properly, you usually need:

- a public external IP or working DDNS
- correct router port forwarding
- a separate external TCP port for PC Remote
- a separate external UDP port for Wake-on-LAN if you want WoL over the internet

If your provider uses CGNAT, direct inbound access often fails even when the router is configured correctly. In that case the local scenario can still work while direct internet access may remain unavailable.

### What It Looks Like

Main Windows screen.  
This screen shows the service state, network details, trusted devices, QR pairing and reset actions.

![Main Windows screen](./docs/screenshots/PCMainEn.png)

Main Android screen.  
The app can now keep multiple PCs, and each card has its own live state indicator.

<img src="./docs/screenshots/AndroidMainEn.jpg" alt="Main Android screen" width="280">

Android control screen.  
This screen shows the color state indicator, Wake-on-LAN, lock, reboot, shutdown and other main actions.

<img src="./docs/screenshots/AndroidControlEn.jpg" alt="Android control screen" width="280">

Android per-PC settings.  
This is where you configure external IP or DDNS, local IP, external PC Remote port, external Wake-on-LAN port and network mode for that specific linked PC.

<img src="./docs/screenshots/AndroidSettingsPcEn.jpg" alt="Android per-PC settings" width="280">

### High-Level Structure

There are three main parts inside the project:

- `Windows Client` — the visible desktop program
- `Windows Service` — the background component that receives and executes commands
- `Android Client` — the mobile application

The user does not need to understand the source code. The important part is simple: the phone sends the request, the Windows service accepts it, verifies the trusted device and performs the requested action.

### Downloads

For normal users, the correct way to get the app is through GitHub Releases rather than building it manually.

Current versions by platform:

- Android: [PC Remote NET.apk](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.2.0/PC.Remote.NET.apk) about `31.5 MB`
- Windows 1.3.0: [PCRemoteSetup.exe](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.3.0/PCRemoteSetup.exe) about `68.3 MB`

Release pages: Android — [v1.2.0](https://github.com/RoXy228/PC-Remote-NET/releases/tag/v1.2.0), Windows — [v1.3.0](https://github.com/RoXy228/PC-Remote-NET/releases/tag/v1.3.0).
