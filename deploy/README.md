# Betrieb auf dem Hof

Drei Container: die Anwendung, MariaDB, und Caddy davor. Nur Caddy hat
veroeffentlichte Ports, und die haengen an genau einer LAN-Adresse.

```
docker compose up -d
```

## Veroeffentlichen

Die Action „Build & Push Image to Docker Hub“ wird von Hand gestartet und fragt
dabei die Art der Aenderung ab (`major` / `minor` / `patch`). Sie errechnet daraus
die naechste Version aus dem letzten `v*`-Tag, schiebt das Image unter
`benjaminbiber/4cows:<version>` **und** weiterhin unter `:latest` – dieser Tag
steht in `docker-compose.yml` und bleibt der zuletzt veroeffentlichte Stand –,
legt den Tag `v<version>` an und erzeugt dazu ein GitHub-Release. Mit
`dry_run: true` laeuft alles ohne Push, Tag und Release durch.

## Warum ueberhaupt ein Zertifikat

Nicht wegen Vertraulichkeit im eigenen Netz, sondern weil **Chrome ohne
gueltiges Zertifikat keinen Service Worker registriert**. Ohne Service Worker
gibt es keine PWA, kein Homescreen-Icon und kein Offline. Ein selbstsigniertes
Zertifikat reicht dafuer nicht, auch nicht mit importierter Wurzel auf dem
Geraet.

Deshalb DNS-01: der Nachweis gegenueber Let's Encrypt laeuft ueber einen
TXT-Eintrag im DNS, nicht ueber eine Anfrage von aussen. **Es muss kein
einziger Port nach aussen offen sein.**

## Was nur Benjamin tun kann

1. **Eine Domain besitzen**, deren DNS bei einem Anbieter mit `caddy-dns`-Modul
   liegt (Cloudflare, deSEC, Hetzner, INWX, Netcup, …). Der Registrar ist egal,
   die Nameserver sind es nicht. Steht ein anderer Anbieter an, in
   `caddy/Dockerfile` das Modul tauschen und neu bauen.

2. **Einen eng gefassten API-Token anlegen** — bei Cloudflare
   `Zone → DNS → Edit`, beschraenkt auf diese eine Zone. In die `.env` neben
   die compose-Datei, `chmod 600`, und `.env` gehoert in `.gitignore`. Das ist
   eine Schreibberechtigung aufs DNS; sie darf weder ins Image noch ins Repo.

3. **Die DNS-Form entscheiden.**
   - *Einfach:* ein oeffentlicher `A`-Eintrag `meadow.example.de →
     192.168.50.10`. Eine private IP in oeffentlichem DNS ist erlaubt und
     ueblich; sie verraet die interne Adresse und sonst nichts.
   - *Strenger, empfohlen:* **gar kein** oeffentlicher `A`-Eintrag. Das
     Zertifikat kommt aus DNS-01 und braucht keinen. Den Namen nur auf dem
     LAN-Resolver anlegen (Split-Horizon).

4. **Den LAN-Resolver** (Fritz!Box, Pi-hole, Unbound) fuer diesen Namen auf
   `192.168.50.10` zeigen lassen.

5. **Keine Portfreigabe fuer 80 oder 443 einrichten.** Danach gegenpruefen, vom
   Mobilfunk mit ausgeschaltetem WLAN:
   ```
   curl -v --max-time 10 https://meadow.example.de
   ```
   Das muss in einen Timeout laufen. Ein `403` oder `502` hiesse, dass etwas
   erreichbar ist.

6. **Feste DHCP-Reservierung** fuer `192.168.50.10`. Die Adresse steht woertlich
   in `docker-compose.yml` und im Caddyfile-Kommentar; wandert sie, laeuft
   nichts mehr.

7. Falls das Hofnetz einen anderen Bereich benutzt: beide Vorkommen von
   `192.168.50.` anpassen (compose-Ports, `XLinkUrl`).

## Kuh-Abgleich: Horizon oder XLink

Vorgabe ist Horizon: auf dem Horizon-PC läuft das Tray-Programm
[Meadow.Horizon](https://github.com/BenjaminBiber/Meadow.Horizon), und Meadow holt dort
alle 15 Minuten den Bestand. Im Programm **Im lokalen Netz freigeben** einschalten, auf
**Meadow-Einstellungen kopieren** klicken und die zwei Zeilen in die `.env` neben
`docker-compose.yml` einfügen:

```
HORIZON_URL=http://<Adresse des Horizon-PCs>:5760
HORIZON_KEY=<Schlüssel>
```

Der Horizon-PC braucht dafür eine feste DHCP-Reservierung. Solange das Programm dort noch
nicht läuft, `COW_SYNC_SOURCE=XLink` setzen, sonst findet kein Abgleich statt.

### Umstieg vom alten Horizon-Agent

Den Windows-Dienst `MeadowHorizonAgent` gibt es nicht mehr, und `/api/horizon/*` auch
nicht. Ohne Lücke geht es so:

1. `COW_SYNC_SOURCE=XLink` in die `.env`, `docker compose up -d`.
2. Auf dem Horizon-PC das alte `uninstall.ps1` als Administrator ausführen.
3. Meadow.Horizon einrichten und freigeben, `HORIZON_URL` und `HORIZON_KEY` eintragen.
4. `COW_SYNC_SOURCE` und `HORIZON_AGENT_KEY` aus der `.env` löschen, dann
   `docker compose pull && docker compose up -d`.

## Gegenprobe nach dem Start

```
# Caddy lauscht NUR auf der LAN-Adresse, nie auf 0.0.0.0
ss -ltnp | grep -E ':(80|443)'

# Anwendung und Datenbank haben gar keine veroeffentlichten Ports
docker compose ps

# Zertifikat geholt
docker compose logs caddy | grep -i "certificate obtained"
```

## Was bewusst nicht konfiguriert ist

`UseHttpsRedirection` und `UseHsts` stehen weiterhin in Program.cs, wirken in
diesem Aufbau aber nicht: TLS endet in Caddy, der Container spricht intern nur
`http:8080` und bekommt nie eine als https markierte Anfrage zu sehen. HSTS
setzt deshalb das Caddyfile, nicht `UseHsts`.

`Kpi__AllowScriptValidation` steht auf der Vorgabe `false`. Der Endpunkt fuehrt
SQL aus dem Anfragerumpf aus, und die Anwendung hat keine Authentifizierung.
Wer ihn einschaltet, sollte Punkt 5 vorher wirklich geprueft haben.
