# Updates

[User guide](../README.md#user-guide)

The viewer tells you when a new version is out. It never interrupts you. Nothing downloads or changes until you choose.

## How you find out

The viewer asks GitHub for the list of releases once a day for your whole computer, however many windows you open. Only that list is fetched. Nothing about you or your documents is sent.

- About 20 seconds after a window opens, the viewer looks, unless a look was made in the last day.
- A window left open sees each hour whether a day has passed.
- If a look fails, for example because you are offline, the viewer tries once more an hour later. After that it waits until the next day.
- When another window or an earlier start has already looked that day, the viewer uses the list that look kept, so it still tells you of a new version without asking GitHub again.

When a newer version is out:

- A banner above your document says so. Choose **See the update** to open the update window, or **Not now** to close the banner. The banner shows once for each new version and stays until you close it. It never disappears by itself.
- An **Update available** button appears at the right end of the tool bar, and stays until you update or skip that version.

To look yourself, choose **Help → Check for Updates…**. This always asks GitHub, and counts as that day's look.

To stop the viewer looking, untick **Look for new versions** in **Edit → Preferences → General**. **Check for Updates…** still works.

Builds made from source, which have no release, never look by themselves.

## The update window

| Button | What it does |
|---|---|
| **Install the update** or **Download and open the installer** | Downloads the new version, checks it against the SHA-256 that GitHub published for it, then installs it as shown below |
| **Stop the download** | Stops. Nothing is changed. |
| **Restart now** | Closes the viewer and opens the new version. You are asked first about anything not saved. Your tabs open again. |
| **See what is new** | Opens the release page in your web browser |
| **Look again** | Asks GitHub again |
| **Skip this version** | Hides the banner and the tool bar button for this version. A later version shows them again. |

## How each copy updates

How the viewer updates depends on how you installed it.

| You installed | What happens |
|---|---|
| AppImage | The viewer puts the new AppImage in place of the old one. The new version starts next time, or choose **Restart now**. If the AppImage's folder cannot be written to, use **See what is new** to download it. |
| macOS app (disk image or app zip) | The viewer puts the new app in place of the old one. The new version starts next time, or choose **Restart now**. If the app's folder cannot be written to, the viewer opens the new disk image instead. |
| Windows MSI | The viewer opens the new MSI. Windows Installer replaces the old version and may ask you to close the viewer. |
| Windows MSIX | The viewer opens the new MSIX. App Installer updates the app and may ask you to close it. |
| `.deb` or `.rpm` package | The viewer opens the new package in your software installer. |
| Arch User Repository (`hyperpdf-bin`) | Your package manager updates the viewer. Update your system as you usually do. |
| Zip or tar.gz | Use **See what is new** to download the new version, then use it in place of this copy. |

Downloads are kept in the `hyperpdf/updates` folder of your local app data. Each new download removes the ones before it. The time of the last look and the list it fetched are kept in `hyperpdf/update-check`.
