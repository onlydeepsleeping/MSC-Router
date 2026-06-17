## MSC Router v2.1.1

Click [here](#features) for the english version.
### Funktionsweise:
Dieses Projekt hat das Ziel Cue-Trigger von grandMA2-Lichtstellputen die als MSC-Nachrichten verschickt werden zu loggen, filtern und an andere Geräte oder Programme (wie Moving Light Assistant) weiterzuleiten.
Dafür gibt es im primären Fenster des Programms ein Log-Fenster in dem die erhaltenen MSC-Nachrichten von Cues erscheinen, sowie Stoppuhren, welche starten sobald der erste Cue gefahren wurde. Diese zeigen die vergangene Zeit des aktuellen und letzten Cues an.

![Main window and settings](screenshots/msc_router.png)

In den Einstellungen lassen sich die Ports festlegen, welche zum Senden und Empfangen verwendet werden. Des Weiteren gibt es diverse Filter für eingehende Nachrichten und die Möglichkeit sie an einen vom Nutzer gewählten Netzwerkadapter weiterzuleiten. Diese Einstellung ist standardmäßig deaktiviert und es wird automatisch der Loopback-Adapter präferiert.

> **Anmerkung:** Einstellungen sind nicht über den Neustart der Software hinweg beständig und müssen bei jeder Nutzung der Software erneut getätigt werden.

> **Warnung:** Die Nutzung des Loopback-Adapters ist empfohlen. Vorsicht beim Auswählen der Netzwerkadapter und dem Senden von MSC-Nachrichten an die Broadcast-Adresse in Netzwerken! Es werden nur /24 Subnetze unterstützt.

### Nutzung des Programms:
Um dieses Programm zu verwenden reicht es die für das Betriebssystem passende Version herunterzuladen und auszuführen. Es gibt keine Installation und es werden weder Dateien gespeichert noch Daten gesammelt.

Es ist möglich den Log über eingegangene MSC-Nachrichten als Text-Datei abzuspeichern. Der gesamte Log kann über die Schaltfläche "Save Console" gespeichert, oder einzelne Nachrichten aus dem Log-Fenster kopiert werden. 

### Quellcode und Lizensierung:
Dieses Programm wurde in C# geschrieben und nutzt das plattformübergreifende UI-Framework Avalonia UI. In den Assets des [Release](https://github.com/onlydeepsleeping/MSC-Router/releases) befinden sich kompilierte Versionen für verschiedene Betriebssysteme. Der vollständige Quellcode ist öffentlich und Teil dieses Repositories. 

Dieses Projekt ist unter der GNU General Public License v3.0 lizensiert. Siehe [LICENSE](LICENSE) für Details.

-------------------------------------------------------------------
### Features:
This project aims to receive cue trigger from grandMA2 lighting consoles and log, filter and forward them to other devices or programs (like moving light assistant).
In the main window is a logging window to view the incoming MSC messages and two timer. They show the past time of the current and last cue.

![Main window and settings](screenshots/msc_router.png)

It is possible to define the used ports for sending and receiving in the settings window. There are also multiple options to filter incoming messages and the option to forward them to a user defined network adapter. This setting is disabled by default and the loopback adapter is preselected.

> **Note:** Settings aren't persistent and need to be reconfigured after a restart of the software.

> **Warning:** Using the loopback adapter is recommended. Attention when selecting a network adapter and sending MSC messages to the broadcast address of a network! Only /24 subnets are supported.

### Using the app
To use this program, simply download and run the version appropriate for your operating system. No installation is required and no files are saved or data is being collected. 

It is possible to save the log of incoming MSC messages in a text file. The complete log can be saved by clicking the button "Save Console", or individual messages can be copied from the logging window.

### Source code and open source license
This program was written in C# and uses the cross-platform UI framework Avalonia UI. Compiled versions for various operating systems are included in the [release](https://github.com/onlydeepsleeping/MSC-Router/releases) assets. The complete source code is public and part of this repository.

This project is licensed under the GNU General Public License v3.0. See the [LICENSE](LICENSE) file for details.
