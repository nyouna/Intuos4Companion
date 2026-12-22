# Intuos4 Bluetooth Bridge

An [OpenTabletDriver](https://opentabletdriver.net) plugin that makes the **Wacom Intuos4 Wireless (PTK-540WL)** work over **Bluetooth on macOS**.

OpenTabletDriver supports this tablet over USB only. With this plugin it is detected over Bluetooth as the same tablet, so your existing area, pressure and binding settings apply to both connections.

## Requirements

- macOS
- OpenTabletDriver 0.6.8.1 (other versions are untested)
- A PTK-540WL (USB ID `056A:00BC`, Bluetooth ID `056A:00BD`)

Tested on an Apple silicon Mac (Darwin 27.3.0) with OpenTabletDriver 0.6.8.1.

## Installation

1. Download `Intuos4BluetoothBridge.zip` from the [latest release](https://github.com/nyouna/Intuos4BluetoothBridge/releases/latest).
2. In OpenTabletDriver, open the Plugin Manager, choose **Install plugin...** and select the zip file.
3. In the **Tools** tab, select **Intuos4 Bluetooth Bridge** and tick **Enable**.
4. Click **Save**, then **Apply**.

<details>
<summary>Or from a terminal, with OpenTabletDriver running</summary>

```sh
OTD=/Applications/OpenTabletDriver.app/Contents/MacOS/OpenTabletDriver.Console
"$OTD" installplugin "$PWD/Intuos4BluetoothBridge.zip"
"$OTD" enabletools Intuos4BluetoothBridge.BluetoothBridge
"$OTD" save-defaults
```

</details>

## Usage

1. Unplug the USB cable and turn the tablet on.
2. Press the tablet's Bluetooth button, then pair or connect it in **System Settings > Bluetooth**.
3. OpenTabletDriver detects it within a few seconds.

The console should show something like this. The battery line appears once the tablet sends its first pen or button data:

```
[Detect:Info]                    Found tablet 'Wacom PTK-540WL'
[Intuos4 Bluetooth Bridge:Info]  Battery: 70%
```

The battery level is logged whenever it changes, and a notification is sent at 15% or below. The tablet only reports eight levels: 1, 15, 30, 45, 60, 70, 85 and 100%.

## Troubleshooting

| Symptom | What to do |
| --- | --- |
| The tablet is not detected | Check that it is listed as *connected* in the Bluetooth settings, and that the tool is enabled and applied. If it does not connect, remove it from the list and pair it again. |
| `macOS denied access to the tablet` | Allow OpenTabletDriver in **System Settings > Privacy & Security > Input Monitoring**, then restart it. |
| `More than 1 matching device has been found` | The tablet is available through more than one connection or plugin. Use either USB or Bluetooth, and only one plugin that adds Bluetooth support. |
| It still runs after being disabled | Disabling the tool takes effect after restarting OpenTabletDriver. |

## Limitations

- Only macOS and the PTK-540WL are supported.
- The displays and lights of the tablet are not controlled.

## How it works

Three things prevent OpenTabletDriver from using the tablet over Bluetooth:

1. **Different product ID.** The tablet is `00BC` over USB but `00BD` over Bluetooth, which is in none of the built-in configurations.
2. **Device enumeration.** HidSharp, the HID library used by OpenTabletDriver, identifies devices by their IORegistry path. On the tested version of macOS all Bluetooth HID devices have the same path, so none of them can be looked up. This plugin uses IOKit directly and identifies the tablet by its registry ID.
3. **Different packets.** Over Bluetooth, several USB reports are packed together with the battery status:

   | Packet ID | Length | Content |
   | --- | --- | --- |
   | `0x03` | 22 bytes | ID, 2 × 10 byte USB report, power status |
   | `0x04` | 32 bytes | ID, 3 × 10 byte USB report, power status |

   In the power status, bits 0-2 are the battery level and bit 3 is set while charging. These packets are enabled with the feature report `03 00`, instead of `02 02` over USB.

The plugin adds a device hub that checks for the tablet every 2 seconds. It exposes it as a USB PTK-540WL and unpacks the packets into individual USB reports, leaving the rest to OpenTabletDriver's own configuration and parser.

The packet format is documented by the [Linux kernel driver](https://github.com/torvalds/linux/blob/master/drivers/hid/wacom_wac.c) (`wacom_intuos_bt_irq`).

## Building

Requires the .NET SDK 10 or later.

```sh
./build.sh          # creates dist/Intuos4BluetoothBridge.zip
dotnet test tests   # also checks the real tablet if it is connected over Bluetooth
```

## License

[MIT](LICENSE). This project is not affiliated with Wacom or OpenTabletDriver.
