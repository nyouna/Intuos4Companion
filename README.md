# Intuos4 Companion

**[See all screenshots and pictures](docs/screenshots.md)**

An [OpenTabletDriver](https://opentabletdriver.net) plugin that brings the features of the **Wacom Intuos4 Wireless (PTK-540WL)** to **macOS**:

- **Bluetooth:** OpenTabletDriver supports this tablet over USB only. With this plugin it is detected over Bluetooth as the same tablet, so your existing area, pressure and binding settings apply to both connections.
- **Button displays:** show the action of each of the 8 buttons, or your own labels.
- **Wacom's button functions:** Show Settings, Precision Mode and Display Toggle.
- **Wheel modes:** up to four configurable modes, switched with the center button and shown on the ring light. Scroll/zoom, layers, brush size and undo/redo by default.
- **Ready to use:** a default layout close to that of Wacom's driver, until you set your own actions.
- **Hidden Dock:** the pen reveals it at the edge of the screen, which OpenTabletDriver 0.6.8.1 [often doesn't do](#hidden-dock).
- **Battery:** the level is logged, with a notification when it is low.

<img src="docs/tablet.jpg" width="450" alt="A Wacom PTK-540WL with the names of the button actions on its displays">

## Requirements

- macOS
- OpenTabletDriver 0.6.8.1 (other versions are untested). [Canvas rotation in Photoshop](#canvas-rotation-in-photoshop) needs a patched version.
- A PTK-540WL (USB ID `056A:00BC`, Bluetooth ID `056A:00BD`)

Tested on an Apple silicon Mac (Darwin 27.3.0) with OpenTabletDriver 0.6.8.1.

## Installation

### With Homebrew

```sh
brew install --cask yonote-org/tap/intuos4-companion
```

Restart OpenTabletDriver, select **Intuos4 Companion** in the **Tools** tab, tick **Enable**, then click **Save** and **Apply**.

Optionally, install the patched version of OpenTabletDriver from the same tap. It is only needed for [canvas rotation in Photoshop](#canvas-rotation-in-photoshop), and replaces the official version, so uninstall that one first:

```sh
brew install --cask yonote-org/tap/opentabletdriver-patched
```

To update the plugin:

```sh
brew update
brew upgrade --cask yonote-org/tap/intuos4-companion
```

If OpenTabletDriver is running, Homebrew restarts it to load the new version. Save your settings first, those that are only applied are lost.

### With the Plugin Manager

1. Download `Intuos4Companion.zip` from the [latest release](https://github.com/yonote-org/Intuos4Companion/releases/latest).
2. In OpenTabletDriver, open the Plugin Manager, choose **Install plugin...** and select the zip file.
3. In the **Tools** tab, select **Intuos4 Companion** and tick **Enable**.
4. Click **Save**, then **Apply**.

<details>
<summary>Or from a terminal, with OpenTabletDriver running</summary>

```sh
OTD=/Applications/OpenTabletDriver.app/Contents/MacOS/OpenTabletDriver.Console
"$OTD" installplugin "$PWD/Intuos4Companion.zip"
"$OTD" enabletools Intuos4Companion.CompanionTool
"$OTD" save-defaults
```

</details>

To update it, install the zip file of the [latest release](https://github.com/yonote-org/Intuos4Companion/releases/latest) the same way, then restart OpenTabletDriver. Your settings are kept.

#### Updating from Intuos4 Bluetooth Bridge

This plugin was called *Intuos4 Bluetooth Bridge* up to version 1.2.0. Its settings and bindings are not carried over automatically. Either set them up again, or convert them:

1. Install Intuos4 Companion, then quit OpenTabletDriver.
2. Run the following in a terminal. It keeps a backup of the settings next to the original file.

   ```sh
   cd ~/Library/Application\ Support/OpenTabletDriver
   sed -i .bak -e 's/Intuos4BluetoothBridge\.BluetoothBridge/Intuos4Companion.CompanionTool/' \
               -e 's/Intuos4BluetoothBridge\./Intuos4Companion./' settings.json
   ```

3. Start OpenTabletDriver and uninstall *Intuos4BluetoothBridge* in the Plugin Manager.

## Usage

### Bluetooth

1. Unplug the USB cable and turn the tablet on.
2. Press the tablet's Bluetooth button, then pair or connect it in **System Settings > Bluetooth**.
3. OpenTabletDriver detects it within a few seconds.

The console should show something like this. The battery line appears once the tablet sends its first pen or button data:

```
[Detect:Info]                    Found tablet 'Wacom PTK-540WL'
[Intuos4 Companion:Info]  Battery: 70%
```

The tablet only reports eight levels: 1, 15, 30, 45, 60, 70, 85 and 100%. A notification is sent at 15% or below, unless it is plugged in.

### Button and wheel functions

The buttons and the wheel work right away with the [default layout](#default-layout). To use your own actions, these can be selected as bindings, next to those included in OpenTabletDriver:

| Binding | Function |
| --- | --- |
| Intuos4: Show Settings | Opens OpenTabletDriver |
| Intuos4: Precision Mode | Slows down the cursor while held, to 25% by default. Requires Absolute Mode. |
| Intuos4: Display Toggle | Switches between all displays together and each display, starting with the primary one. A custom display area is included as well. Applying settings restores the configured area. Requires Absolute Mode. |
| Intuos4: Next Wheel Mode | Shows the wheel modes and switches between them, for the center button of the wheel |
| Intuos4: Wheel Action | Performs the action of the current wheel mode. Assign it to both rotations, each with the matching direction. |

To assign one to a button, open **Auxiliary Settings**:

<img src="docs/auxiliary-settings.png" width="720" alt="The Auxiliary Settings of OpenTabletDriver, with the actions of the eight buttons">

Click **…** next to the button, select the binding and click **Apply**:

<img src="docs/binding-options.png" width="400" alt="The list of bindings in OpenTabletDriver, including those starting with Intuos4">

#### Wheel modes

The wheel has up to four modes, one for each segment of the ring light. They are used by default. If you have set actions for the wheel in **Wheel 1 Bindings**, assign *Next Wheel Mode* to the wheel button and *Wheel Action* to both rotations instead. Choose what each mode does in the **Tools** tab, under **Intuos4 Companion**:

<img src="docs/settings.png" width="720" alt="The settings of Intuos4 Companion in OpenTabletDriver, with a list of actions for each wheel mode and custom keys for the fourth">

| Choice | Clockwise | Counterclockwise |
| --- | --- | --- |
| Scroll, or zoom in graphics apps (default of mode 1) | Scroll down, or ⌘= | Scroll up, or ⌘- |
| Scroll | Down | Up |
| Zoom | ⌘= | ⌘- |
| Brush size (default of mode 3) | ] | [ |
| Brush hardness (Photoshop) | ⇧] | ⇧[ |
| Layers (Photoshop) (default of mode 2) | ⌥] | ⌥[ |
| Canvas rotation (Krita) | 6 | 4 |
| Canvas rotation (Photoshop), [only with a patched OpenTabletDriver](#canvas-rotation-in-photoshop) | ⌥F13 | ⌥F14 |
| Undo and redo (default of mode 4) | ⇧⌘Z | ⌘Z |
| Switch tabs | ⌃Tab | ⌃⇧Tab |
| Volume | Up | Down |
| Custom keys | The keys entered below the mode | The keys entered below the mode |
| Off | The mode is skipped | |

Graphics apps are recognized by name, such as Photoshop, Illustrator, Affinity, Krita and Figma. Custom keys can be different for each mode. Enter them as `⌘Z`, `Cmd+Z` or `shift cmd z`, or with the names used by *Multi-Key Binding*. For the delete keys, type `backspace` (delete to the left, the usual delete key of a Mac) or `delete` (delete to the right).

Over Bluetooth, the button displays are used as a menu to switch modes:

1. Press the wheel button. The four displays above the wheel show the modes, with the current one in inverted colors.
2. Press it again to select the next mode.
3. The menu closes 3 seconds after the last press, and the displays show the button labels again.

<img src="docs/wheel-menu.jpg" width="450" alt="The wheel menu on a Wacom PTK-540WL: the first four displays show the wheel modes, with Layers selected">

The duration can be changed under **Intuos4 Companion**. With 0, and over USB, pressing the button switches modes directly.

The sensitivity of the wheel is set by the rotation threshold in its bindings.

#### Canvas rotation in Photoshop

**This only works if your OpenTabletDriver contains the patch for the full set of function keys (F13 to F19).** Photoshop rotates the canvas with ⌥F13 and ⌥F14, by 5° each, but the official OpenTabletDriver 0.6.8.1 can only send F1 to F12 on macOS.

To use it:

1. Quit OpenTabletDriver and uninstall it, with `brew uninstall --cask opentabletdriver` if you installed it with Homebrew, or by moving it to the Trash. Your settings and plugins are kept.
2. Install the patched version:

   ```sh
   brew install --cask yonote-org/tap/opentabletdriver-patched
   ```

   Or download [OpenTabletDriver 0.6.8.1.2](https://github.com/nyouna/OpenTabletDriver/releases/tag/v0.6.8.1.2) and move it to the Applications folder. It is an unofficial build of version 0.6.8.1 that adds these keys, and the [fix for the hidden Dock](#hidden-dock) that is also part of this plugin.
3. macOS treats it as a new app, so allow it again in **System Settings > Privacy & Security**: with **Open Anyway** after the first attempt to open it, then under **Input Monitoring** and **System & App Protection Override** (*Accessibility* on macOS 26 and earlier). If OpenTabletDriver is already listed there, remove it first.
4. Select **Canvas rotation (Photoshop)** for one of the wheel modes, then click **Save** and **Apply**.

Without the patch, this mode is disabled: it is skipped like one set to *Off*, and a notification tells you so when you select it. All other modes work with the official version. The plugin checks for the keys and not for the version, so any later version of OpenTabletDriver that includes them works as well. They were [proposed to OpenTabletDriver](https://github.com/OpenTabletDriver/OpenTabletDriver/pull/5416).

These shortcuts are not documented by Adobe, and have not been tested with this plugin in Photoshop yet. If they don't work for you, please [open an issue](https://github.com/yonote-org/Intuos4Companion/issues).

### Hidden Dock

If the Dock is hidden automatically, moving the pen to the edge of the screen should reveal it. With OpenTabletDriver 0.6.8.1 this [often doesn't work](https://github.com/OpenTabletDriver/OpenTabletDriver/issues/4726), because it moves the cursor one pixel too far, or further if displays with different sizes are mapped together.

The plugin keeps the cursor on the nearest display instead. There is nothing to set up: it works while **Intuos4 Companion** is enabled, in Absolute Mode, with the official and the patched version of OpenTabletDriver. The patched version 0.6.8.1.2 does the same by itself, for all tablets.

### Button displays

<img src="docs/labels.svg" width="190" alt="The eight button displays with the button labels: Settings, Undo, Precision Mode, Display Toggle, Shift, Command, Option and Pan."> <img src="docs/displays.svg" width="190" alt="The wheel menu on the first four button displays. Each press of the wheel button selects the next of the four wheel modes: Scroll / Zoom, Layers, Brush Size, and Undo / Redo.">

*What the displays show, drawn with the code of the plugin. Left: the button labels. Right: the [wheel menu](#wheel-modes). The current mode is in inverted colors, and each press of the wheel button selects the next one.*

Each display shows the name of the action its button is bound to in **Auxiliary Settings**, and is updated when settings are applied. Common shortcuts are shown by name, such as *Undo* for ⌘Z, and others by their keys, such as ⌃⌘K. The display of a button without an action is empty.

To show something else, select **Intuos4 Companion - Label Overrides** in the **Tools** tab, tick **Enable** and enter a label for the button, counted from the top, or `-` to show nothing. Those left empty keep the name of the action.

<img src="docs/label-overrides.png" width="720" alt="The label overrides of Intuos4 Companion in OpenTabletDriver, with a field for each of the eight buttons">

The brightness can be set from 0 to 15 under **Intuos4 Companion**.

Labels that are too wide are split into two lines, then made smaller. They are only sent over Bluetooth.

### Default layout

If none of the buttons has an action in **Auxiliary Settings**, they are used as follows, from top to bottom. This is close to the defaults of Wacom's driver, without its Radial Menu:

| Button | Action | Same as this binding |
| --- | --- | --- |
| 1 | Show Settings | Intuos4: Show Settings |
| 2 | Undo | Multi-Key Binding: `Application+Z` |
| 3 | Precision Mode | Intuos4: Precision Mode |
| 4 | Display Toggle | Intuos4: Display Toggle |
| 5 | Shift | Key Binding: `Shift` |
| 6 | Command | Key Binding: `Application` |
| 7 | Option | Key Binding: `Alt` |
| 8 | Pan | Key Binding: `Space`, which pans in most graphics applications |

In the same way, the wheel uses the [wheel modes](#wheel-modes) if it has no action in **Wheel 1 Bindings**.

As soon as you set an action for one of the buttons, only your own are used for all of them, so set the others as well. **Auxiliary Settings** doesn't show the default layout. To turn it off, untick **Default Layout** in the **Tools** tab, under **Intuos4 Companion**.

## Troubleshooting

| Symptom | What to do |
| --- | --- |
| The tablet is not detected | Check that it is listed as *connected* in the Bluetooth settings, and that the tool is enabled and applied. If it does not connect, remove it from the list and pair it again. |
| `macOS denied access to the tablet` | Allow OpenTabletDriver in **System Settings > Privacy & Security > Input Monitoring**, then restart it. |
| `More than 1 matching device has been found` | The tablet is available through more than one connection or plugin. Use either USB or Bluetooth, and only one plugin that adds Bluetooth support. |
| The pen doesn't reveal the hidden Dock | Update the plugin to version 2.2.1 or later, and check that the tool is enabled and applied. |
| `Canvas rotation (Photoshop)` is disabled | OpenTabletDriver can't send F13 and F14. Install a [version with the patch](#canvas-rotation-in-photoshop). |
| It still runs after being disabled | Disabling the tool takes effect after restarting OpenTabletDriver. |

## Limitations

- Only macOS and the PTK-540WL are supported.
- Labels are not sent over USB.
- Wacom's Radial Menu is not available, and there is no default for its canvas rotation mode of the wheel.
- Canvas rotation in Photoshop needs a [patched OpenTabletDriver](#canvas-rotation-in-photoshop).

## How it works

Three things prevent OpenTabletDriver from using the tablet over Bluetooth:

1. **Different product ID.** The tablet is `00BC` over USB but `00BD` over Bluetooth, which is in none of the built-in configurations.
2. **Device enumeration.** HidSharp, the HID library used by OpenTabletDriver, identifies devices by their IORegistry path. On the tested version of macOS all Bluetooth HID devices have the same path, so none of them can be looked up. This plugin uses IOKit directly and identifies the tablet by its registry ID.
3. **Different packets.** Over Bluetooth, several USB reports are packed together with the battery status:

   | Packet ID | Length | Content |
   | --- | --- | --- |
   | `0x03` | 22 bytes | ID, 2 × 10 byte USB report, power status |
   | `0x04` | 32 bytes | ID, 3 × 10 byte USB report, power status |

   In the power status, bits 0-2 are the battery level and bit 4 is set while plugged in. Bit 3 indicates charging, but keeps toggling. These packets are enabled with the feature report `03 00`, instead of `02 02` over USB.

The plugin adds a device hub that checks for the tablet every 2 seconds. It exposes it as a USB PTK-540WL and unpacks the packets into individual USB reports, leaving the rest to OpenTabletDriver's own configuration and parser.

Each button display has 64 × 32 pixels in black and white. An image is sent as four feature reports `26` with 64 bytes each, between `21 01` and `21 00`. Every two lines take 16 bytes, from right to left: each byte covers 4 columns, with 2 bits per column for the upper and lower pixel, starting from the lowest bits. This was determined from what a real tablet displays, and differs from the bit order in the [Linux documentation](https://github.com/torvalds/linux/blob/master/Documentation/ABI/testing/sysfs-driver-wacom).

The packet format is documented by the [Linux kernel driver](https://github.com/torvalds/linux/blob/master/drivers/hid/wacom_wac.c) (`wacom_intuos_bt_irq`).

## Building

Requires the .NET SDK 10 or later.

```sh
./build.sh          # creates dist/Intuos4Companion.zip
dotnet test tests   # also checks the real tablet if it is connected over Bluetooth
```

## License

[MIT](LICENSE). This project is not affiliated with Wacom or OpenTabletDriver.
