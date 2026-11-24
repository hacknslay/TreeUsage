# Installing TreeUsage

All packages are *self-contained*: they bring their own .NET 8 runtime, so .NET does not need to be
installed. Download the package for your system from the release page (or build it yourself, see the
[README](../README.md#building-the-packages)).

| System | Package |
|---|---|
| Debian 11–13, Ubuntu 20.04–24.04 and derivatives, 64-bit PC | `treeusage_<version>_amd64.deb` |
| The same on 64-bit ARM (e.g. Raspberry Pi 4/5 with a 64-bit OS) | `treeusage_<version>_arm64.deb` |
| Windows 10/11, 64-bit | `TreeUsage-<version>-win-x64-setup.exe` or `TreeUsage-<version>-win-x64.zip` |

## Debian and Ubuntu

Install with `apt`, which also installs the few required system libraries (X11, fontconfig, ICU):

```
sudo apt install ./treeusage_0.9.0_amd64.deb
```

Start *TreeUsage* from the application menu (category *System*) or run `treeusage` in a terminal.

What gets installed:

| Path | Content |
|---|---|
| `/opt/treeusage/` | The application with its .NET runtime |
| `/usr/bin/treeusage` | Link to start it from a terminal |
| `/usr/share/applications/treeusage.desktop` | Menu entry |
| `/usr/share/icons/hicolor/*/apps/treeusage.*` | Icon |

**Update:** install the newer `.deb` the same way; it replaces the old version.

**Uninstall:** `sudo apt remove treeusage`. Your settings, scan history and log stay in your home folder
(see below); delete them by hand if you no longer need them.

TreeUsage needs a graphical session (X11, or Wayland with XWayland). To scan folders that only root may
read, it is better to give your user read access than to run TreeUsage as root.

## Windows

### Installer

Run `TreeUsage-<version>-win-x64-setup.exe`. By default TreeUsage is installed for the current user
only (`%LOCALAPPDATA%\Programs\TreeUsage`) and needs no administrator rights; the setup also offers to
install for all users (`C:\Program Files\TreeUsage`, needs administrator rights). A desktop icon is
optional.

Windows SmartScreen may warn about an unknown publisher because the installer is not signed. Choose
*More info* → *Run anyway* if you downloaded it from the official release page.

**Update:** run the setup of the newer version; it replaces the old one.

**Uninstall:** *Settings* → *Apps* → *TreeUsage* → *Uninstall*. Settings, history and log stay in
`%APPDATA%\TreeUsage` and `%LOCALAPPDATA%\TreeUsage`.

Silent installation (e.g. for scripts): `TreeUsage-<version>-win-x64-setup.exe /VERYSILENT /CURRENTUSER`.

### Portable ZIP

Unpack `TreeUsage-<version>-win-x64.zip` into any folder and start `TreeUsage.App.exe`. Nothing is
registered in Windows; delete the folder to remove it. Settings, history and log are stored in the same
places as with the installer.

## Data and log files

| | Linux | Windows |
|---|---|---|
| Settings | `~/.config/TreeUsage/settings.json` | `%APPDATA%\TreeUsage\settings.json` |
| Scan history | `~/.local/share/TreeUsage/history.db` | `%LOCALAPPDATA%\TreeUsage\history.db` |
| Log file | `~/.local/share/TreeUsage/logs/treeusage.log` | `%LOCALAPPDATA%\TreeUsage\logs\treeusage.log` |

A damaged or missing settings file is replaced by the defaults. The log file is limited to about 1 MB;
the previous content is kept in `treeusage.1.log`.

## Troubleshooting

- **The error dialog appears ("Something went wrong")**: TreeUsage can usually continue. Please report the
  problem and attach the log file named in the dialog.
- **Linux: the app does not start**: run `treeusage` in a terminal to see the error message, and check the
  log file.
- **Windows: a file cannot be moved to the recycle bin**: the recycle bin does not accept paths longer than
  259 characters or items on some network drives. TreeUsage then reports the reason and deletes nothing;
  move a parent folder to the recycle bin instead, or delete the item in Explorer.
