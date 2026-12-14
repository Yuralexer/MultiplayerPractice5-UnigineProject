# Security — шифрование UDP и защита от DDoS

Ветка: feature/practice-6 (от завершённой feature/practice-5).

## Что реализовано

| Требование | Реализация |
|---|---|
| Обмен ключами | ECDH NIST P-256 + HKDF-SHA256 |
| Шифрование | AES-256-GCM, 12-byte nonce, 16-byte tag |
| Открытый заголовок | type + sequence |
| Повторы | sequence window 64, повторный пакет отклоняется |
| Подмена байта | GCM tag не совпадает, сервер пишет AUTH_FAIL |

> В .NET 8 нет X25519, поэтому используется ECDH P-256. AES-256-GCM и
> схема «открытый заголовок + зашифрованный payload» сохранены.

## Формат пакета

~~~text
[type=ENCRYPTED][sequence 4B][length 2B][nonce 12B][ciphertext][tag 16B]
~~~

AAD = type + sequence. Nonce = 4 случайных байта сессии + 64-bit counter.
Счётчик не повторяется, поэтому пара «ключ+nonce» уникальна.

## Проверка

1. В логах обеих сторон: NET: Ключи: сессия установлена.
2. HUD показывает AES-256-GCM.
3. Подмена байта: сервер пишет AUTH_FAIL и не отвечает.
4. Скриншоты Wireshark до/после: media/security_wireshark_*.png.

## Ограничения

- Нет аутентификации ключей: возможен MITM, нужны подписи или TLS.
- P-256 вместо X25519 из-за .NET 8.
- Cloudflare Spectrum настраивается вручную по отдельной инструкции.

## Где в коде

- MpCore/core/Mp.Core/Net/SecureSession.cs — ECDH, HKDF, AES-GCM, replay window.
- MpCore/core/Mp.Core/Net/Protocol.cs — KEY_EXCHANGE, ENCRYPTED, AAD.
- source/Net/NetServer.cs — сессии по endpoint, расшифровка, AUTH_FAIL.
- source/Net/NetClient.cs — обмен ключами, шифрование, проверка пакетов.
- HUD: строка AES-256-GCM.

## Схема рукопожатия

~~~text
Клиент                                  Сервер
  | -- KEY_EXCHANGE(clientPub) -------------> |
  | <------------- KEY_EXCHANGE(serverPub) -- |
  | ECDH(clientPriv, serverPub) = secret       | ECDH(serverPriv, clientPub) = secret
  | HKDF(secret, "game-udp-v1") = key          | HKDF(secret, "game-udp-v1") = key
  | -- ENCRYPTED(seq, nonce, cipher, tag) ---> |
~~~

Публичные ключи передаются открыто — это нормально. Все остальные пакеты
идут только внутри ENCRYPTED.

## Wireshark: до и после

~~~text
tshark -i loopback -f "udp port 7777" -w p5_plain.pcapng
tshark -i loopback -f "udp port 7777" -w p6_encrypted.pcapng
~~~

- p5_plain: в Data видны типы 1..10 и структура Input/Snapshot.
- p6_encrypted: после 5-байтового заголовка случайные байты, полей позиции нет.

Скриншоты для Moodle:

- media/security_wireshark_before.png
- media/security_wireshark_after.png
- media/security_auth_fail.png
- media/spectrum_panel.png

## Ответы на вопросы

**Почему в nonce нельзя rand()?**
Случайные 12 байт могут совпасть. Повтор nonce в GCM раскрывает ключ
аутентификации и позволяет подделывать пакеты. Счётчик гарантирует
уникальность внутри сессии.

**Что делает MITM на голом DH и как исправить?**
Злоумышленник подменяет публичные ключи в KEY_EXCHANGE и получает две разные
сессии; он может читать и менять трафик. ECDH не аутентифицирует стороны.
Нужны подписи публичных ключей (Ed25519/ECDSA), TLS-сертификат, общий секрет
или pinning ключа сервера. В прототипе этого нет — ограничение.

**Зачем закрывать origin для всех, кроме Cloudflare?**
Spectrum скрывает IP, только если origin принимает трафик лишь от сети
Cloudflare. Если UDP-порт открыт всему интернету, атакующий найдёт IP
сканерами и будет бить напрямую, обходя прокси.

**Что видит сервер в адресе отправителя после Spectrum и как это влияет на бан по IP?**
Сервер видит IP Cloudflare, а не клиента. Бан по IP клиента на сервере
невозможен; нужен бан на уровне Spectrum/WAF или по игровому идентификатору.
Несколько игроков могут выглядеть как один IP Cloudflare.

## Ограничения

- Нет аутентификации ключей (MITM возможен).
- P-256 вместо X25519 из-за ограничений .NET 8.
- Нет ratchet/перевыпуска ключей; сессия живёт до перезапуска.
- Cloudflare Spectrum нужно настроить вручную; в репозитории только инструкция.
