# Offline-Firmenlizenz

Eine Firmenlizenz gilt für AMCore.Desktop und benennt Organisation und Lizenz-ID. Es gibt keine Onlinepflicht, Zeitbegrenzung oder Arbeitsplatz-Zählung. Vertragsbedingungen, Vertrieb und produktive Freigabe legt der Herausgeber fest.

## Herausgeber einrichten

In einem geschützten Verzeichnis außerhalb des Repositorys einen verschlüsselten RSA-Schlüssel erzeugen und sicher sichern. Ein Schlüsselwechsel erfordert die Neuausgabe der Lizenzen.

```sh
openssl genpkey -algorithm RSA -aes-256-cbc -pkeyopt rsa_keygen_bits:3072 -out issuer.pem
openssl pkey -in issuer.pem -pubout -outform DER | openssl base64 -A
```

Die zweite Ausgabe als GitHub-Actions-Variable `AMCORE_PUBLISHER_KEY` eintragen. Nur der öffentliche Schlüssel wird in die EXE einkompiliert. Eine Firmenlizenz ausstellen:

```sh
python3 /pfad/zu/AMCore/scripts/issue-license.py issuer.pem "Beispielfirma GmbH" firma.amlicense
```

Für die Windows-Bedienprüfung separat eine Lizenz für eine Testorganisation ausstellen. Den Base64-Inhalt dieser Datei als Actions-Secret `AMCORE_SMOKE_LICENSE` hinterlegen. Der private Schlüssel bleibt offline.

## Arbeitsplatz aktivieren

Bei einer Kundenausgabe fragt AMCore beim ersten Start nach der .amlicense-Datei und prüft die Signatur. Die Lizenz wird im Datenverzeichnis gespeichert und bei jedem Start erneut geprüft. Eine ungültige Datei kann durch eine gültige Lizenz ersetzt werden. Die Firma erscheint im Fensterkopf.

Development-Builds ohne Herausgeberschlüssel zeigen „Entwicklungsfassung“. Stable- und Release-Workflows verlangen den Herausgeberschlüssel. Eine Firmenlizenz bestätigt die Nutzung durch eine Organisation, keine technische oder normative Anlagenfreigabe.
