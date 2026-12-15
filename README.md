# Taskbar Stack

**English** · [العربية](README.ar.md)

[![Download for Windows](https://img.shields.io/badge/Download%20for%20Windows-TaskbarStack.exe-2ea44f?style=for-the-badge)](https://github.com/amjadss/TaskbarStack/releases/latest/download/TaskbarStack.exe)
[![All releases](https://img.shields.io/badge/All%20releases-555555?style=for-the-badge)](https://github.com/amjadss/TaskbarStack/releases/latest)

One icon on the Windows taskbar that opens a small panel with the apps you choose, like the folder stacks in the macOS Dock.

![Taskbar Stack running on Windows 11](docs/screenshot.png)

## The idea

The taskbar fills up quickly, especially with the growing number of AI apps. Instead of one icon per app, group them behind a single icon:

- Pin the icon to the taskbar and drag it wherever you like, for example next to the Start button.
- One click opens a panel above it with your apps, as a grid or a list.
- Clicking an app opens it normally and closes the panel.
- You can create several groups, each with its own icon and its own list.

![The taskbar before and after](docs/design-before-after.en.png)

## Designs

These are the early designs the app was built from. Their icons are coloured letter tiles used as placeholders; the real app shows each program's own icon.

### Grid view

The group icon sits right after the Start button, with the panel above it. The buttons at the top switch between the two views and open the settings menu (⋯).

![Grid view](docs/design-grid.png)

### List view

The same panel, narrower: one app per row with a small icon and its name.

![List view](docs/design-list.png)

### Editing and adding

The group name becomes editable, every app gets an × to remove it, and a tile adds a new app. Next to it is the ⋯ menu.

![Editing and adding](docs/design-edit.en.png)

## Installation

1. Download [`TaskbarStack.exe`](https://github.com/amjadss/TaskbarStack/releases/latest/download/TaskbarStack.exe) from the [latest release](https://github.com/amjadss/TaskbarStack/releases/latest).
2. Run it and click **Install**. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**: the file is not code-signed. Windows asks for administrator permission.
3. The app is installed in `C:\Program Files\TaskbarStack`, gets a shortcut in the Start menu, and opens.
4. On first launch it asks for the name of your first group, creates it and adds it to the taskbar.
5. The panel opens together with the list of installed apps: pick your apps, then **Add**, then **Done**.
6. Drag the icon along the taskbar to where you want it.

After installing, the downloaded file can be deleted.

To build it yourself instead, download the source and double-click `build.bat`; it produces the same `TaskbarStack.exe` using the compiler that ships with Windows.

Windows gives programs no official way to pin themselves to the taskbar, and some versions block it. Setup therefore drags the shortcut onto the taskbar for you, moving the mouse by itself for a couple of seconds. If that does not work, it shows an icon to drag onto the taskbar yourself and continues as soon as the shortcut is pinned.

## Usage

- Click the icon to open the panel; click any app to open it and close the panel.
- The panel closes by itself when you click outside it or press Esc.
- The buttons at the top: grid view, list view, and the settings menu (⋯).
- The add window lists every installed app, Store apps included, with search.
- In edit mode: rename the group, remove apps with ×, drag icons to reorder them, or drag files and shortcuts from any folder into the panel.
- The ⋯ menu also changes the icon size and the group's own icon.

## Language

The app supports English and Arabic. It follows the Windows display language automatically, and you can change it from the ⋯ menu under **Language**, or with the language link at the bottom of the setup window. The choice applies to all shortcuts.

## Managing groups

Open **Taskbar Stack** from the Start menu to see all your groups. From there you can:

- create a new group,
- open a group,
- delete a group, together with its shortcut and its list of apps.

A group can also be deleted from inside it: ⋯, then **Delete this group**. The same menu has **Create a new group** and **Manage groups**.

If a deleted group's icon stays on the taskbar, right-click it and choose **Unpin from taskbar**.

## Uninstalling

Any of these removes the app, all groups, their settings and their shortcuts:

- **Uninstall Taskbar Stack** in the Start menu,
- Windows Settings, then Apps, then Installed apps, then Taskbar Stack,
- the **Uninstall** link at the bottom of the main window.

The apps you added to groups are not affected.

## Where settings are stored

The program is in `C:\Program Files\TaskbarStack`, each group's shortcut program is in `%LOCALAPPDATA%\TaskbarStack`, and each group's list is in `%APPDATA%\TaskbarStack\<group name>`, which holds `config.txt` and an `icons` folder. If an app's icon looks wrong, delete its file from `icons` and it is fetched again.

## Technology and requirements

- Windows 10 or 11.
- Written in C# with WPF on .NET Framework 4.8.
- No prerequisites: it runs on the .NET Framework that ships with Windows.
- No internet access and nothing running in the background: it opens on click and closes after you choose.

## Developer

Developed by **Amjad Alsulaimani** — [github.com/amjadss](https://github.com/amjadss)

The developer and version details also appear inside the app under ⋯, then **About**.
