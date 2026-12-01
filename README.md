# QUVIAI for Rhino

Official Rhino plug-in for [QUVIAI](https://quvi.ai). Capture your Rhino viewport and turn it into a photorealistic architectural render with AI, or generate a 3D object from a text prompt or an image and bring it straight into your model.

> Rhinoceros® is a registered trademark of Robert McNeel & Associates. QUVIAI is not affiliated with or endorsed by McNeel.

## Requirements

- Rhino 8 or newer for Windows (tested on Rhino 9.1). macOS support is coming soon.
- A [QUVIAI account](https://quvi.ai): the free plan includes 5 credits a day, no credit card required

## Installation

**Package Manager (recommended):** in Rhino, run `PackageManager`, search for **QUVIAI** and click *Install*. Restart Rhino when asked.

**Manual:** download the `.yak` file from [Releases](https://github.com/quvi-ai/rhino-plugin/releases) and drag it onto the Rhino window.

## Getting started

1. Run the `Quviai` command (or open *Panels → QUVIAI*).
2. Log in with your QUVIAI email and password, or with Google. Your credit balance is shown in the panel.
3. Set up the view you want in the active viewport.
4. Choose a **Category**, **Style**, **Render type**, **Time of day** and **Weather**, and optionally describe the scene in the **Prompt**.
5. Click **Render viewport** (the button shows the credit cost). The result opens in a window and is saved to `Documents/QUVIAI`.

Every render is also saved to your QUVIAI library. Use **Open my library on quvi.ai** in the panel to edit details, change materials, upscale or turn renders into videos. **Buy credits** opens the pricing page.

Defaults match the QUVIAI web app: *Exterior · Day · Sunny*.

## Render options

| Option | Values |
|---|---|
| Category | Architectural, General |
| Style | 30 architectural styles (Modern, Bauhaus, Scandinavian, …) or 49 general styles |
| Render type | Exterior, Interior, Site (architectural only) |
| Time of day | Day, Night (exterior and interior) |
| Weather | Sunny, Cloudy, Rainy, Snowy, Windy, Foggy (exterior) |
| Prompt | Free text, e.g. "brick facade, large windows, trees in front" |

## 3D objects

In the **3D object** section, describe an object (or choose a reference image) and click **Generate 3D object**. The result is downloaded as a `.glb` file, saved to `Documents/QUVIAI` and imported into the active document.

## What is sent to QUVIAI

- **Render:** a capture of the active viewport (long edge 1920 px), your prompt and the selected options.
- **3D object:** your prompt or the image you selected.
- Your login tokens are stored in Rhino's settings for this plug-in; your password is never stored.

Nothing else from your model is uploaded. See [SECURITY.md](SECURITY.md) and the [QUVIAI terms and privacy policy](https://quvi.ai/all-terms).

## Messages

| Message | What to do |
|---|---|
| Log in to render | Log in from the panel |
| Not enough credits | Top up at [quvi.ai](https://quvi.ai) |
| Too many requests | Wait a moment and try again |
| Blocked by our content policy | Change the prompt or image |
| Your session expired | Log in again |

## Building from source

Requires the .NET 8 SDK.

```bash
dotnet build src/QuviaiRhino/QuviaiRhino.csproj -c Release
# or build and stage a Yak package folder in dist/:
bash scripts/build.sh
```

Then, on Windows or macOS, create the package with Rhino's Yak tool. On a Turkish system set
`DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` first; otherwise the package name is lower-cased as "quvıaı".

```powershell
cd dist\QUVIAI
$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = '1'
& 'C:\Program Files\Rhino 9\System\Yak.exe' build --platform win
```

## License

[MIT](LICENSE) © Quick Vision Studios
