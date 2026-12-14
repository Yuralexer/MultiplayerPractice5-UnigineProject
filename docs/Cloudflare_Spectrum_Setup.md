# Cloudflare Spectrum — настройка UDP-прокси

> Это инструкция и шаблон отчёта. Панель Cloudflare у каждого своя: скриншоты
> нужно сделать в своём аккаунте и положить в media/. Клиент уже поддерживает
> доменное имя: в меню можно ввести game.example.com вместо 127.0.0.1.

## Схема

~~~text
Клиент --UDP:9000--> game.example.com --Spectrum--> origin-vm:9000
                                                        |
                                                   UNIGINE server
~~~

## Шаги

1. **Origin.** Поднять сервер на VM (cloud.ru free tier) или локальной машине.
   Открыть входящий UDP-порт 9000. В firewall разрешить UDP 9000 только с
   IP-диапазонов Cloudflare (список — в документации Spectrum origin allowlist).
   Не открывать порт всему интернету.

2. **Домен.** Зарегистрировать домен или взять бесплатный поддомен,
   подключить к Cloudflare, сменить NS-серверы у регистратора, дождаться
   статуса Active.

3. **Spectrum.** В панели Cloudflare: Spectrum → Create application.
   Protocol UDP, edge port 9000, origin — IP VM и порт 9000.
   Создать DNS-запись game.example.com, указывающую на Spectrum.

4. **Клиент.** В меню игры ввести game.example.com и порт 9000.
   В логе сервера проверить, что адрес отправителя — IP Cloudflare, а не
   домашний IP клиента.

5. **DDoS-правила.** Включить Network-layer DDoS Managed Ruleset.
   Уровень чувствительности Medium: High может рубить легитимные пакеты
   при 4% потерь. Записать, какие правила включены и почему.

## Что приложить в Moodle

- media/spectrum_panel.png — приложение Spectrum (UDP, port 9000, origin).
- media/spectrum_dns.png — DNS-запись game.example.com.
- media/spectrum_rules.png — Network-layer DDoS Managed Ruleset и уровень.
- media/spectrum_test.png — лог сервера с IP Cloudflare вместо IP клиента.
- Схема «клиент → Cloudflare → origin» и список открытых портов VM.

## Ограничения

- Spectrum не аутентифицирует игроков и не заменяет шифрование.
- Он скрывает origin IP, но нужны правила, rate limit и игровые баны.
- Если origin открыт всем, прокси не поможет.
