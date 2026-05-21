# PC-Remote-NET

Remote control for your Windows PC from an Android phone.

PC-Remote-NET lets you wake up a computer, connect to it from home or over the internet, and send the commands you need without heavy enterprise tools or remote desktop suites.

## Downloads

- Latest release page: [Releases](https://github.com/RoXy228/PC-Remote-NET/releases)
- Android APK: [PC.Remote.NET.apk](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.1.0/PC.Remote.NET.apk)
- Windows installer: [PCRemoteSetup.exe](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.1.0/PCRemoteSetup.exe)

Current ready-to-use files:

- Android package: about 31 MB
- Windows installer: about 68 MB

---

## RU

### Что это

PC-Remote-NET это связка из Windows-программы и Android-приложения для удалённого управления домашним ПК.

Сценарий простой:

- ставишь Windows-приложение на компьютер;
- ставишь Android-приложение на телефон;
- привязываешь телефон через QR;
- после этого телефон работает как пульт для ПК.

Проект рассчитан на обычного пользователя, которому нужно включить компьютер, проверить, доступен ли он, и отправить нужную команду без сложных корпоративных решений.

### Что умеет

- работать в локальной сети;
- работать через интернет при нормальной сетевой настройке;
- включать ПК через Wake-on-LAN;
- отправлять команды выключения, перезагрузки и таймера;
- показывать статус компьютера в Android-приложении;
- управлять доверенными устройствами прямо из Windows-приложения.

### Что изменилось в текущей версии

- Привязка новых телефонов теперь возможна только пока открыто QR-окно.
- Для каждого телефона создаётся отдельный доступ, а не один общий секрет на всех.
- В Windows есть отдельный раздел безопасности со списком доверенных устройств.
- Можно удалить один телефон или полностью сбросить все привязки.
- При полном сбросе перевыпускаются ключи и сертификат.
- Android-клиент стал надёжнее показывать состояние ПК и подключения.
- Установщик и деинсталлятор на Windows оформлены в стиле самой программы.

### Безопасность простыми словами

В проекте теперь сделан более аккуратный и предсказуемый доступ:

- новый телефон нельзя привязать "всегда", только во время активного QR-сеанса;
- у каждого телефона свой отдельный доступ после успешной привязки;
- в Windows-приложении видно, какие телефоны доверены и когда они были активны в последний раз;
- доступ можно отозвать у одного телефона без переустановки всего приложения;
- телефон проверяет сертификат ПК, а сам канал работает через TLS;
- секреты на Android сохраняются в защищённом хранилище устройства.

Если нужен внешний доступ, самый спокойный вариант по безопасности это VPN вроде WireGuard или Tailscale. Прямой проброс порта тоже поддерживается, но его нужно настраивать осознанно.

### Как это выглядит в использовании

1. Устанавливаешь программу на Windows.
2. Открываешь QR в Windows-приложении.
3. Сканируешь его с телефона.
4. После успешной привязки телефон получает доступ именно к этому ПК.
5. Дальше можно работать из локальной сети или через внешний адрес.

### Подключение через локальную сеть и интернет

#### Локальная сеть

Это основной и самый простой режим.

Он подходит, когда:

- телефон и компьютер подключены к одному роутеру;
- оба устройства находятся в одной домашней сети.

В этом режиме приложение подключается к локальному IP компьютера и обычно работает стабильнее всего.

#### Через интернет

Этот режим нужен, если ты хочешь управлять ПК вне дома.

Обычно для этого нужны:

- белый внешний IP или DDNS;
- проброс нужного порта на роутере;
- корректно настроенный Wake-on-LAN, если нужен запуск выключенного ПК.

Если провайдер использует CGNAT, прямой внешний доступ может не работать даже при правильной настройке роутера. В таком случае лучше смотреть в сторону VPN.

### Статусы на Android

В приложении есть трёхсостоячный индикатор:

- красный: ПК недоступен;
- жёлтый: сам компьютер в сети виден, но сервис PC Remote не ответил;
- зелёный: Windows-часть отвечает и готова принимать команды.

### Скриншоты

Главное окно на Windows с новым разделом безопасности и доверенными устройствами.

![Главный экран Windows](./docs/screenshots/desktop-main-ru.png)

Главный экран Android-приложения.

<img src="./docs/screenshots/android-home-ru.jpg" alt="Главный экран Android" width="280">

Экран управления на Android.

<img src="./docs/screenshots/android-control-ru.jpg" alt="Экран управления Android" width="280">

Экран настроек на Android.

<img src="./docs/screenshots/android-settings-ru.jpg" alt="Экран настроек Android" width="280">

### Что скачивать обычному пользователю

Если тебе не нужны исходники, скачивай готовые файлы из Releases:

- Android: [PC.Remote.NET.apk](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.1.0/PC.Remote.NET.apk)
- Windows: [PCRemoteSetup.exe](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.1.0/PCRemoteSetup.exe)

Windows-установщик уже включает всё нужное для запуска программы на ПК. Отдельно искать runtime обычному пользователю не нужно.

---

## EN

### What It Is

PC-Remote-NET is a Windows plus Android setup for controlling a home PC remotely.

The flow is simple:

- install the Windows app on the computer;
- install the Android app on the phone;
- pair the phone with a QR code;
- use the phone as a remote control for the PC.

This project is aimed at normal users who want to wake up a computer, check whether it is reachable, and send a command without dealing with heavy enterprise solutions.

### What It Can Do

- work inside a local network;
- work over the internet when the network is configured correctly;
- wake a PC through Wake-on-LAN;
- send shutdown, reboot, and timer commands;
- show PC availability inside the Android app;
- manage trusted devices from the Windows app.

### What Changed In The Current Version

- New phones can be paired only while the QR window is open.
- Each phone now gets its own access instead of sharing one long-term secret.
- Windows now includes a dedicated security page with trusted devices.
- You can remove one phone or reset every pairing at once.
- A full reset rotates keys and the certificate.
- The Android client now reports PC and service status more reliably.
- The Windows installer and uninstaller now match the main app style.

### Security In Plain Terms

The current version is much more predictable and controlled:

- a new phone cannot pair at any time, only during an active QR session;
- every phone gets its own access after a successful pairing;
- the Windows app shows which phones are trusted and when they were last active;
- access can be revoked for one phone without reinstalling everything;
- the phone validates the PC certificate and the channel itself uses TLS;
- Android secrets are stored in the device's secure storage.

If you want internet access, the safest everyday option is a VPN such as WireGuard or Tailscale. Direct port forwarding is still possible, but it should be configured carefully.

### Typical User Flow

1. Install the Windows app.
2. Open the QR window in Windows.
3. Scan it from the phone.
4. After a successful pairing, the phone gets access to that specific PC.
5. Then you can use it either on the local network or through an external address.

### Local Network And Internet Access

#### Local Network

This is the main and easiest mode.

It fits when:

- the phone and the PC are connected to the same router;
- both devices are inside the same home network.

In this mode the app connects to the computer's local IP address and usually gives the smoothest experience.

#### Through The Internet

This mode is for controlling the PC while you are away from home.

You usually need:

- a public external IP or DDNS;
- router port forwarding;
- a correct Wake-on-LAN setup if you want to turn on a powered-off PC.

If your provider uses CGNAT, direct outside access may fail even when the router itself is configured correctly. In that case, a VPN approach is usually the better choice.

### Android Status Colors

The Android app uses a three-state indicator:

- red: the PC is unreachable;
- yellow: the host is visible on the network, but the PC Remote service did not answer;
- green: the Windows side answered and is ready to receive commands.

### Screenshots

Main Windows screen with the new security section and trusted devices.

![Main Windows screen](./docs/screenshots/desktop-main-en.png)

Main Android screen.

<img src="./docs/screenshots/android-home-en.jpg" alt="Main Android screen" width="280">

Android control screen.

<img src="./docs/screenshots/android-control-en.jpg" alt="Android control screen" width="280">

Android settings screen.

<img src="./docs/screenshots/android-settings-en.jpg" alt="Android settings screen" width="280">

### What A Normal User Should Download

If you do not need the source code, use the ready-made files from Releases:

- Android: [PC.Remote.NET.apk](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.1.0/PC.Remote.NET.apk)
- Windows: [PCRemoteSetup.exe](https://github.com/RoXy228/PC-Remote-NET/releases/download/v1.1.0/PCRemoteSetup.exe)

The Windows installer already contains everything needed to run the application on the PC, so normal users do not need to hunt for a separate runtime.
