# Media для практик 5 и 6

## Практика 5

- replication_baseline_hud.png — HUD с BASELINE, «Объектов: 60», «в снимке: 60»,
  «Сервер: ~21 KB/s».
- replication_baseline_log.png — лог с NET: Трафик: mode=Baseline.
- replication_optimized_hud.png — HUD с OPTIMIZED, «в снимке: 5–11»,
  «Сервер: ~3–4 KB/s».
- replication_optimized_log.png — лог с NET: Трафик: mode=Optimized.
- replication_compare.png — baseline и optimized рядом.

## Практика 6

- security_wireshark_before.png — Wireshark до шифрования: видны типы пакетов
  и структура Input/Snapshot.
- security_wireshark_after.png — Wireshark после шифрования: случайные байты.
- security_auth_fail.png — лог с AUTH_FAIL после подмены байта.
- spectrum_panel.png — приложение Cloudflare Spectrum (UDP 9000, origin).
- spectrum_dns.png — DNS-запись game.example.com.
- spectrum_rules.png — Network-layer DDoS Managed Ruleset.
- spectrum_test.png — лог сервера с IP Cloudflare вместо IP клиента.

Скриншоты снимаются на оконном запуске; в headless они не создаются.
