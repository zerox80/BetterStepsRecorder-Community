# BetterStepsRecorder
The "Better Steps Recorder" is a modern alternative to the now-deprecated PSR.exe tool, offering enhanced functionality and ease of use. Designed to document user actions with precision, this application captures screenshots and metadata of every step, making it ideal for troubleshooting, tutorials, and documentation. Unlike PSR.exe, "Better Steps Recorder" saves changes in real-time to prevent data loss, ensuring that all information is securely preserved as you work.

```diff
! The installer includes everything needed – no separate .NET installation required.

- Advance Anti-Virus such as Crowd Strike may mark this application as suspicious.
- This is because it records user click data.
- Feel free to view and build from source if you have any cyber concerns.

```

## Installation (Deutsch)

1. `BetterStepsRecorder-Setup-<Version>.exe` herunterladen (unter **Releases** bzw. **Actions → Installer bauen → Artifacts**).
2. Ausführen und wählen: **Nur für mich** (keine Administratorrechte nötig) oder **Für alle Benutzer**.
3. Fertig – Startmenü-Eintrag, optional Desktop-Verknüpfung, und `.BSR`-Aufnahmen öffnen sich per Doppelklick.

Der Installer passt sich automatisch an den hellen bzw. dunklen Modus von Windows an, bringt die .NET-Laufzeit mit,
schließt eine laufende Instanz vor Updates selbst und kann beim Deinstallieren auf Wunsch auch die Einstellungen entfernen.
Gespeicherte Aufnahmen (`.BSR`) werden nie gelöscht. Zusätzlich gibt es eine **portable ZIP-Version** ohne Installation.

Unbeaufsichtigte Installation (z. B. per Softwareverteilung):

```
BetterStepsRecorder-Setup-<Version>.exe /VERYSILENT /ALLUSERS /NORESTART
BetterStepsRecorder-Setup-<Version>.exe /VERYSILENT /CURRENTUSER /TASKS="desktopicon,fileassoc"
```

Installer selbst bauen (Windows, .NET 10 SDK):

```
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

Das Skript lädt Inno Setup 7 automatisch (mit Prüfsumme) und legt Installer und ZIP in `installer\output` ab.

Oder ohne eigenen Windows-PC über GitHub: **Actions → „Installer bauen“ → „Run workflow“**. Der Workflow läuft nur
bei manuellem Start, baut den Installer, testet ihn auf Windows (Installation, Dateizuordnung, Programmstart,
Deinstallation) und stellt ihn unter „Artifacts“ zum Download bereit. Mit dem Häkchen „Release erstellen“
wird zusätzlich ein GitHub-Release `v<Version>` angelegt.

## Features
- Recorded Events
  - Left Click
  - Right Click
  - Drag and Drop (Highlight and positioning)
- Settings
  - Click Indicator
    - Arrow 
    - Circle
    - Cursor
  - Arrow (Indicator) Colour
- Markup Tools
 - Blur
 - Highlight
   -  Highlight Colour
 - Text
 - Arrow
 - Crop
 - Undo
- Steps
  - Right click
    - Move Up
    - Move Down
    - Delete
  - Drag to change step order or position
  - Auto-Generated and editable Step Descriptions
- User interface in German (menus, dialogs, settings, auto-generated step descriptions and export documents)
- Export
  - File
    - PDF (same look as the HTML export incl. screenshots, A4; rendered in the background with Microsoft Edge or Google Chrome)
    - Word (DOCX) with embedded screenshots
    - HTML
    - ODT with embedded screenshots (openable in LibreOffice and Word)
    - RTF (openable in word, where you can save in other formats or as PDF)
    - Markdown



## Usage

### Starting a Project:
Open the File menu and select "New" or "Open" to begin a new recording session.
![image](https://raw.githubusercontent.com/Mentaleak/BetterStepsRecorder/main/Docs/2024-08-02_09-36-06.png)

### Recording Steps:
Click the "Start Recording" button to begin capturing steps. When finished, click the "Pause Recording" button.
![image](https://raw.githubusercontent.com/Mentaleak/BetterStepsRecorder/main/Docs/2024-08-02_09-38-26.png)

When finished, click the "Pause Recording" button.
Recorded steps appear in the upper-left listbox. 
![image](https://raw.githubusercontent.com/Mentaleak/BetterStepsRecorder/main/Docs/2024-08-02_09-40-45.png)

### Viewing and Editing:
Selecting a step displays the corresponding screenshot and metadata, allowing for easy review and editing of the step text.
![image](https://raw.githubusercontent.com/Mentaleak/BetterStepsRecorder/main/Docs/2024-08-02_09-47-41.png)

### Saving and Exporting: 
rom the File menu, use "Save As" to create a copy of your project, preserving the original. Use "Export" to generate an RTF document, editable in WordPad or Word, for versatile formatting or PDF creation. 
HTML Export
ODT Export
Export to Obsidian Vault

![image](https://raw.githubusercontent.com/Mentaleak/BetterStepsRecorder/main/Docs/2024-08-02_09-50-21.png)

#### The Exported File will look similar to this
![image](https://raw.githubusercontent.com/Mentaleak/BetterStepsRecorder/main/Docs/Export_Example.png)

