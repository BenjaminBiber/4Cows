<p align="center">
  <img src="docs/images/banner.png" alt="Meadow: Klauen- und Tierbehandlungen dokumentieren und planen" width="100%">
</p>

<p align="center">
  <a href="https://github.com/BenjaminBiber/4Cows/releases/latest"><img src="https://img.shields.io/github/v/release/BenjaminBiber/4Cows?label=Version&color=3F7D6C" alt="Neueste Version"></a>
  <a href="https://hub.docker.com/r/benjaminbiber/4cows"><img src="https://img.shields.io/badge/Docker-benjaminbiber%2F4cows-2496ED?logo=docker&logoColor=white" alt="Docker-Image"></a>
  <img src="https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet&logoColor=white" alt=".NET 8">
  <img src="https://img.shields.io/badge/Blazor-WebAssembly-512BD4?logo=blazor&logoColor=white" alt="Blazor WebAssembly">
  <img src="https://img.shields.io/badge/MariaDB-Datenbank-0B2E3C?logo=mariadb&logoColor=white" alt="MariaDB">
  <img src="https://img.shields.io/badge/MCP-für_Claude-0B2E3C?logo=modelcontextprotocol&logoColor=white" alt="MCP für Claude">
</p>

<p align="center">
  <a href="https://meadow.benjaminbiber.de"><b>Demo ansehen</b></a> ·
  <a href="#funktionen">Funktionen</a> ·
  <a href="#installation">Installation</a> ·
  <a href="#kuh-abgleich">Kuh-Abgleich</a> ·
  <a href="#claude-anbinden-mcp">Claude</a> ·
  <a href="#demo-modus">Demo-Modus</a>
</p>

Meadow dokumentiert und verwaltet **Klauen- und Tierbehandlungen**, vor allem für Rinder. Es läuft auf dem eigenen
Server, wird im Browser bedient und übernimmt den Kuhbestand auf Wunsch aus **Lely Horizon**.

<p align="center">
  <img src="docs/screenshots/demo/01-dashboard.jpg" alt="Dashboard mit Kennzahlen und den Behandlungen je Monat" width="860">
</p>

## Funktionen

- **Behandlungen** für Klauen und Tiere erfassen, verwalten und planen
- **Erinnerungen** per Push-Nachricht an überfällige Verbände und fällige Behandlungspläne
- **Kuhbestand** aus Lely Horizon übernehmen, direkt oder über XLink
- **Medikamente** mit Dosiereinheit, Standarddosierung und Standard-Verabreichungsart pflegen; alles belegt die
  Behandlungs-Dialoge vor
- **Excel-Export** der Klauen- und Kuhbehandlungen
- **Claude** über MCP lesen und eintragen lassen
- **Helles und dunkles** Design

<table>
  <tr>
    <td width="50%" align="center"><img src="docs/screenshots/demo/08-kuh-detail.jpg" alt="Kuh-Seite mit Verlauf, Klauen, Eutervierteln und Behandlungen" width="100%"><br>Alles zu einer Kuh</td>
    <td width="50%" align="center"><img src="docs/screenshots/demo/02-kuh-behandlungen.jpg" alt="Liste der Kuhbehandlungen" width="100%"><br>Kuhbehandlungen</td>
  </tr>
  <tr>
    <td width="50%" align="center"><img src="docs/screenshots/demo/05-klauen-behandlung-detail.jpg" alt="Klauenbehandlung mit Befund je Klaue" width="100%"><br>Befund je Klaue</td>
    <td width="50%" align="center"><img src="docs/screenshots/demo/06-verbaende.jpg" alt="Übersicht der Verbände" width="100%"><br>Verbände</td>
  </tr>
</table>

## So hängt alles zusammen

<p align="center">
  <img src="docs/images/ablauf.svg" alt="Meadow holt den Bestand von Meadow.Horizon, speichert in MariaDB und wird im Browser oder über Claude bedient." width="860">
</p>

## Installation

Empfohlen wird Docker Compose. Datenbank und Tabellen legt Meadow beim Start selbst an.

1. Die folgende Datei als `docker-compose.yml` speichern und das Datenbank-Passwort an beiden Stellen ändern.
2. Mit `docker compose up -d` starten.
3. Meadow unter `http://<server>:5750` öffnen.
4. Unter [Kuh-Abgleich](#kuh-abgleich) festlegen, woher der Kuhbestand kommt.

```yaml
version: '3.8'

networks:
  meadow-network: 
    driver: bridge

services:
  meadow:
    container_name: meadow
    image: benjaminbiber/4cows:latest
    restart: unless-stopped
    depends_on:
      meadow-db:
        condition: service_healthy
    ports:
      - "5750:8080"
    environment:
      DB_SERVER: "meadow-db"  
      DB_User: "root" 
      DB_Password: "4cows"
      DB_DB: "4cows_v2"
      # Nur fuer eine oeffentliche Demo-Instanz. Ist Demo__Enabled gesetzt,
      # zeigt "/" eine Landing-Page statt des Dashboards, das Dashboard liegt
      # dann unter "/app". Ausserdem werden Beispieldaten angelegt, der
      # Kuh-Abgleich abgeschaltet und die Daten jede Nacht zurueckgesetzt.
      # Achtung: nur "true"/"false" werden erkannt, nicht "1" oder "yes".
      # Demo__Enabled: "true"
      # Demo__ResetHour: "3"
    networks:
      - meadow-network 

  meadow-db:
    image: mariadb:latest
    container_name: meadow-db
    restart: unless-stopped
    environment:
      MYSQL_ROOT_PASSWORD: 4cows
      MYSQL_DATABASE: 4cows
    ports:
      - "3306:3306"
    volumes:
      - ./4cows-db:/var/lib/mysql
    # Meadow startet erst, wenn die Datenbank Verbindungen annimmt.
    healthcheck:
      test: ["CMD", "healthcheck.sh", "--connect", "--innodb_initialized"]
      interval: 10s
      timeout: 5s
      retries: 10
      start_period: 20s
    networks:
      - meadow-network 

```

## Kuh-Abgleich

Meadow übernimmt den Kuhbestand aus Lely Horizon. Dafür gibt es zwei Wege, von denen immer nur
einer aktiv ist. Welcher, legt die Umgebungsvariable `CowSyncSource` am Dienst `meadow` fest:

| | Horizon (Standard, empfohlen) | XLink |
|---|---|---|
| `CowSyncSource` | `Horizon` | `XLink` |
| Funktionsweise | Meadow holt den Bestand vom Programm Meadow.Horizon auf dem Horizon-PC | Meadow ruft die XLink-Weboberfläche ab |
| Verbindung | Meadow → Horizon-PC | Meadow → XLink-Server |
| Übernommen werden | Halsbandnummer, Ohrmarke, Abgang, Ort, Gruppe, Beschreibung | Halsbandnummer, Ohrmarke, Abgang |
| Takt | beim Start, danach alle 15 Minuten | beim Start, danach alle 24 Stunden |
| Installation | eine EXE auf dem Horizon-PC | keine, nur Umgebungsvariablen |

Von Hand lässt sich der Abgleich in den Einstellungen bei den Kuh-Stammdaten über
**Von Horizon aktualisieren** bzw. **Von XLink aktualisieren** anstoßen. Den letzten Stand und
Fehler zeigt der Dialog **Datenbank Informationen**.

Die folgenden Variablen kommen in der Compose-Datei von oben unter `environment` des Dienstes
`meadow`. Danach `docker compose up -d` erneut ausführen. Wer stattdessen
`deploy/docker-compose.yml` benutzt, trägt die Werte in die `.env` ein, siehe
[deploy/README.md](deploy/README.md).

### Horizon

Auf dem Horizon-PC läuft [Meadow.Horizon](https://github.com/BenjaminBiber/Meadow.Horizon), ein
kleines Programm neben der Uhr. Es liest die Horizon-Datenbank und stellt sie nur lesend im
lokalen Netz bereit. Der Server, auf dem Meadow läuft, muss den Horizon-PC dafür über HTTP erreichen.

1. `Meadow.Horizon.exe` aus dem
   [neuesten Release](https://github.com/BenjaminBiber/Meadow.Horizon/releases/latest) auf dem
   Horizon-PC in einen festen Ordner legen und starten.
2. Im Fenster **Verbindung testen**, dann **Im lokalen Netz freigeben** anhaken und speichern.
3. Adresse und Schlüssel bei Meadow eintragen. Beides liefert der Knopf
   **Meadow-Einstellungen kopieren**:

   ```yaml
   CowSyncSource: "Horizon"
   Horizon__BaseUrl: "http://<Adresse des Horizon-PCs>:5760"
   Horizon__ApiKey: "<Schlüssel>"
   ```

Dasselbe Programm bringt einen MCP-Server mit, über den Claude Tier- und Roboterdaten aus
Horizon abfragen kann. Wer noch den früheren Windows-Dienst (Horizon-Agent) benutzt, findet den Umstieg in
[deploy/README.md](deploy/README.md).

> [!NOTE]
> Zum Schutz lehnt Meadow einen leeren Bestand ab, ebenso einen, bei dem mehr als die Hälfte der
> aktiven Kühe abgehen würde (ab 10 aktiven Kühen).

### XLink

Der ältere Weg: Meadow liest die Berichtstabelle der XLink-Weboberfläche aus. Der Server, auf dem
Meadow läuft, muss den XLink-Server dafür über HTTP erreichen.

```yaml
CowSyncSource: "XLink"
XLinkUrl: "http://<XLink-Server-IP>/Xlink/"
XLinkID: "10672"
```

| Umgebungsvariable | Bedeutung |
|---|---|
| `CowSyncSource` | Muss auf `XLink` stehen, sonst werden die übrigen Werte nicht benutzt. |
| `XLinkUrl` | Adresse der XLink-Weboberfläche, **mit** Schrägstrich am Ende. |
| `XLinkID` | Nummer des XLink-Berichts (`ReportTable.aspx?id=…`). Der Bericht muss in den ersten beiden Spalten Halsbandnummer und Ohrmarke enthalten. Standard: `10672`. |
| `XLinkSyncIntervalHours` | Optional. Abstand zwischen zwei Abgleichen in Stunden. Standard: `24`. |

> [!IMPORTANT]
> Kühe mit Ohrmarke, die im Bericht fehlen, werden als abgegangen markiert. Der Bericht muss also
> den **gesamten** Bestand enthalten.

Liefert XLink gar keine Tiere oder würde mehr als die Hälfte
der aktiven Kühe mit Ohrmarke abgehen (ab 10 solcher Kühe), bricht der Abgleich ab, ohne etwas
zu ändern. Der Grund steht dann unter **Datenbank Informationen**.

## Claude anbinden (MCP)

Meadow bringt einen MCP-Server (Model Context Protocol) mit, über den Claude
die Daten lesen sowie Behandlungen, Planungen, Kuh-Stammdaten, Basisdaten und
Standardwerte anlegen oder ändern kann. Löschen ist über MCP absichtlich
nicht möglich.

- Adresse: `http(s)://<host>/api/mcp` (Streamable HTTP)
- Einrichtung in der App: **Einstellungen → MCP** – mit fertigem Befehl für
  Claude Code, JSON für Claude Desktop und der Werkzeugliste.
- Für Claude selbst: `GET /api/mcp/setup` liefert dieselbe Anleitung als
  Markdown. Claude kann diese Adresse lesen und den Server danach selbst
  einrichten.

| Umgebungsvariable | Bedeutung |
|---|---|
| `Mcp__Enabled` | `false` schaltet den MCP-Server ab (Standard: `true`). |
| `Mcp__Token` | Optional. Ist er gesetzt, muss jede Anfrage `Authorization: Bearer <token>` tragen. Wird nirgends angezeigt. |
| `Mcp__PublicUrl` | Optional. Äußere Basisadresse (z. B. `https://meadow.example.de`), falls die automatisch erkannte Adresse hinter einem Proxy nicht stimmt. |

> [!WARNING]
> Ist Meadow außerhalb des Hof-Netzes erreichbar, unbedingt `Mcp__Token` setzen. Sonst kann über MCP jeder mitlesen
> und eintragen.

## Demo-Modus

<details>
<summary>Für eine öffentliche Demo-Instanz: Schalter und Wirkung anzeigen</summary>

Für eine öffentlich erreichbare Demo-Instanz gibt es einen Schalter in
`appsettings.json`:

```json
"Demo": {
  "Enabled": true,
  "ResetHour": 3
}
```

Per Umgebungsvariable (Docker) heißt derselbe Schlüssel `Demo__Enabled` –
mit **doppeltem** Unterstrich. Erkannt werden nur `true` und `false`,
nicht `1` oder `yes`; alles andere gilt als `false`.

Was sich damit ändert:

| | Demo aus (Standard) | Demo an |
|---|---|---|
| `/` | Dashboard, wie bisher | Landing-Page |
| `/app` | Dashboard (Alias) | Dashboard |
| Daten | nur KPI- und Standardwerte | zusätzlich Beispieldaten |
| Kuh-Abgleich | aktiv | **aus** |
| Nachts um `ResetHour` | – | Beispieldaten werden neu erzeugt |

Der Kuh-Abgleich ist im Demo-Modus abgeschaltet, weil er die Beispieltiere
nicht kennt und sie als abgegangen markieren würde – sie wären danach
in keiner Auswahl mehr sichtbar.

</details>

## Technologie

| Teil | Womit |
| --- | --- |
| Frontend | Blazor WebAssembly mit MudBlazor (`Meadow.Client`) |
| Backend | ASP.NET Core (`Meadow.Api`), liefert auch das Frontend aus |
| Datenbank | MariaDB |
| Anbindung an Horizon | [Meadow.Horizon](https://github.com/BenjaminBiber/Meadow.Horizon), eigenes Windows-Programm |

## Lizenz

Proprietär, alle Rechte vorbehalten – siehe [LICENSE](LICENSE). Lely und Horizon sind Marken von Lely. Dieses Projekt
steht in keiner Verbindung zu Lely.
