# Installing the Android app on your tablet

You can install 2D6 Dungeon directly from an `.apk` file, without an app store. Android calls this sideloading.

You need a device with Android 12 or later, a 64-bit processor, and an up-to-date Android System WebView. The app is made for tablets and runs in landscape.

## 1. Back up your saves first

Skip this step the first time you install.

Your adventurers and adventures are stored only on the device. In the app, open **Settings**, select **Export all**, and save the file outside the app, for example in **Downloads** or a cloud drive. If your **Settings** page has no **Export all** button, your version is older than the export feature.

## 2. Download the app

On the project's GitHub page, open **Releases** and download the file named like `2d6-dungeon-v1.2.3.apk` from the latest release that has one.

The same file is also attached to the run that built it, under **Actions** > **Build Android APK**. Downloading from there requires a GitHub account, gives you a ZIP file to extract, and works for 90 days.

Do not install a file with `TEST-ONLY` in its name on a device with saves you care about. See [Test-only builds](#test-only-builds).

If you downloaded the file on a computer, copy it to the tablet with a USB cable or a cloud drive.

## 3. Install it

1. On the tablet, open your file manager (for example **Files**) and go to the folder that holds the `.apk` file.
2. Tap the file.
3. If Android says that this app is not allowed to install unknown apps, tap **Settings**, turn on **Allow from this source**, and go back.
4. Tap **Install**, then **Open**.

Android or Play Protect can show a warning because the app does not come from a store. Only continue with a file you downloaded from this project's GitHub page.

Afterwards, you can turn **Allow from this source** off again (search for **Install unknown apps** in the Android settings). The app keeps working.

### If the install stays on "Installing..."

On some tablets (seen on a Galaxy Tab S6 with Android 12), a Google Play Protect scan prompt flashes by and the installer then waits for minutes. The file is fine. Cancel, turn on **airplane mode** (Wi-Fi off), and tap the `.apk` again: it installs in seconds. Then turn airplane mode off. Turning off **Scan apps with Play Protect** in the Play Store settings (profile picture > **Play Protect** > gear icon) also works; turn it back on afterwards.

## Updating

Download the newer `.apk` and install it over the app you have. **Do not uninstall first.** Your saves stay.

Android refuses to install an older version over a newer one.

## Uninstalling and your saves

Uninstalling the app, or clearing its data, removes your adventurers and adventures from the device. If Android backup is on, they may be restored when you reinstall the app, but do not count on it: use **Export all** first.

To bring saves back, or to move them to another device or to the web app, select **Import** on the **Settings** page and choose your exported file. An import always adds new saves and never replaces existing ones, so importing the same file twice creates duplicates. A file larger than 20 MB cannot be imported.

## If Android will not install the update

Android installs an update only when it is signed with the same key as the app you have. This fails if the installed app was built on a computer for development, or is a test-only build. Then:

1. Open the installed app and export your saves (**Settings** > **Export all**). Check that the file is where you saved it.
2. Uninstall the app.
3. Install the new `.apk`.
4. Import the file.

If the installed app has no **Export all** button, uninstalling it loses its saves.

## Test-only builds

A file named like `2d6-dungeon-v1.2.3-TEST-ONLY-debug-signed.apk` is signed with a temporary key that is different for every build. You cannot update it with a release or with another test build without uninstalling it, which removes its saves. It is only for checking that a build works.
