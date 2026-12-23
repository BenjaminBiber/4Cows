<p align="center">
  <img src="Meadow.Client/wwwroot/LOGO.png" alt="4Cows-Logo" width="128">
</p>

# 4Cows

4Cows dient zur Dokumentation und Verwaltung von Klauen und Tierbehandlungen, mit Primären Fokus auf Rinder.
## Funktionen

- Speichern und Verwalten von Klauen- und Tierbehandlungen
- Planen von Klauen- und Tierbehandlungen
- Dark- & Lightmode
- Exportieren der Klauen- und Kuhbehandlungen als Excel-Dokument
- Übernehmen des Kuhbestands aus Lely Horizon, über den Horizon-Agenten oder XLink
- Medikamente mit Dosiereinheit, Standarddosierung und Standard-Verabreichungsart
  pflegen; alles belegt die Behandlungs-Dialoge vor

## Installation

Um 4Cows zu installieren wird Docker Compose empfohlen. Datenbank und Tabellen legt 4Cows beim
Start selbst an. Woher der Kuhbestand kommt, wird danach unter [Kuh-Abgleich](#kuh-abgleich)
eingerichtet.

```yaml
version: '3.8'

networks:
  4cows-network: 
    driver: bridge

services:
  4Cows:
    container_name: 4Cows
    image: benjaminbiber/4cows:latest
    depends_on:
      - 4Cows-DB
    ports:
      - "5750:8080"
    environment:
      DB_SERVER: "4Cows-DB"  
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
      - 4cows-network 

  4Cows-DB:
    image: mariadb:latest
    container_name: 4Cows-DB
    environment:
      MYSQL_ROOT_PASSWORD: 4cows
      MYSQL_DATABASE: 4cows
    ports:
      - "3306:3306"
    volumes:
      - ./4cows-db:/var/lib/mysql
    networks:
      - 4cows-network 

```

## Kuh-Abgleich

4Cows übernimmt den Kuhbestand aus Lely Horizon. Dafür gibt es zwei Wege, von denen immer nur
einer aktiv ist. Welcher, legt die Umgebungsvariable `CowSyncSource` am Dienst `4Cows` fest:

| | Horizon-Agent (Standard, empfohlen) | XLink |
|---|---|---|
| `CowSyncSource` | `HorizonAgent` | `XLink` |
| Funktionsweise | Windows-Dienst auf dem Horizon-PC schickt den Bestand an 4Cows | 4Cows ruft die XLink-Weboberfläche ab |
| Verbindung | Horizon-PC → 4Cows | 4Cows → XLink-Server |
| Übernommen werden | Halsbandnummer, Ohrmarke, Abgang, Ort, Gruppe, Beschreibung | Halsbandnummer, Ohrmarke, Abgang |
| Takt | alle 15 Minuten | beim Start, danach alle 24 Stunden |
| Installation | Agent auf dem Horizon-PC | keine, nur Umgebungsvariablen |

Von Hand lässt sich der Abgleich in den Einstellungen bei den Kuh-Stammdaten über
**Von Horizon aktualisieren** bzw. **Von XLink aktualisieren** anstoßen. Den letzten Stand und
Fehler zeigt der Dialog **Datenbank Informationen**.

Die folgenden Variablen kommen in der Compose-Datei von oben unter `environment` des Dienstes
`4Cows`. Danach `docker compose up -d` erneut ausführen. Wer stattdessen
`deploy/docker-compose.yml` benutzt, trägt die Werte in die `.env` ein, siehe
[deploy/README.md](deploy/README.md).

### Horizon-Agent

Der Agent liest den Bestand direkt aus der Horizon-Datenbank und schickt ihn an 4Cows. Der
Horizon-PC muss 4Cows dafür über das Netz erreichen, umgekehrt ist kein Zugriff nötig.

1. Gemeinsamen Schlüssel erzeugen:

   ```
   openssl rand -hex 32
   ```

2. Schlüssel bei 4Cows eintragen:

   ```yaml
   CowSyncSource: "HorizonAgent"
   HorizonAgent__ApiKey: "<Schlüssel>"
   ```

   Ohne `HorizonAgent__ApiKey` nimmt 4Cows nichts vom Agenten an (Antwort `404`).

3. Auf dem Horizon-PC `Meadow.HorizonAgent-<version>-win-x64.zip` aus dem GitHub-Release
   entpacken und in der `appsettings.json` Adresse und Schlüssel eintragen:

   ```json
   "Meadow": {
     "BaseUrl": "http://<4Cows-Server-IP>:5750/",
     "ApiKey": "<Schlüssel>",
     "SnapshotIntervalMinutes": 15,
     "HeartbeatSeconds": 60
   }
   ```

4. Probelauf, liest nur und schickt nichts: `Meadow.HorizonAgent.exe --dry-run`
5. `install.ps1` als Administrator ausführen, dann `Start-Service MeadowHorizonAgent`.

Voraussetzungen auf dem Horizon-PC (unter anderem der Nur-Lese-Benutzer in der
Horizon-Datenbank), Updates und Fehlersuche stehen in
[Meadow.HorizonAgent/README.md](Meadow.HorizonAgent/README.md).

Zum Schutz lehnt 4Cows einen leeren Bestand ab, ebenso einen, bei dem mehr als die Hälfte der
aktiven Kühe abgehen würde (ab 10 aktiven Kühen).

### XLink

Der ältere Weg: 4Cows liest die Berichtstabelle der XLink-Weboberfläche aus. Der Server, auf dem
4Cows läuft, muss den XLink-Server dafür über HTTP erreichen.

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

Kühe mit Ohrmarke, die im Bericht fehlen, werden als abgegangen markiert. Der Bericht muss also
den **gesamten** Bestand enthalten. Die Schutzregeln des Horizon-Agenten gelten hier nicht.

## Demo-Modus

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

## Claude anbinden (MCP)

4Cows bringt einen MCP-Server (Model Context Protocol) mit, über den Claude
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
| `Mcp__Token` | Optional. Ist er gesetzt, muss jede Anfrage `Authorization: Bearer <token>` tragen. Wird nirgends angezeigt. **Unbedingt setzen, wenn 4Cows außerhalb des Hof-Netzes erreichbar ist.** |
| `Mcp__PublicUrl` | Optional. Äußere Basisadresse (z. B. `https://meadow.example.de`), falls die automatisch erkannte Adresse hinter einem Proxy nicht stimmt. |

## Technologie

**Frontend:** Blazor WebAssembly App (Meadow.Client) mit MudBlazor, ausgeliefert von Meadow.Api

**Backend:** MariaDB Datenbank

## Roadmap

## Ideenspeicher
- Anpassung der KPIs über eine Settings Seite
- Weitere Einstellungen wie Standard-Werte für Klauenbehandlungen

## Lizenz

MIT – siehe [LICENSE](LICENSE).
