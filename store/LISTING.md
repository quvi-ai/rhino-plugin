# Store listing: QUVIAI for Rhino

Texts and images for the Rhino Package Manager (Yak) and the food4Rhino page.

## Package Manager (Yak)

The package name, description and keywords come from [`manifest.yml`](../manifest.yml).

- **Package name:** `QUVIAI` (users search for "quviai")
- **Distribution:** `rh8_0-win` (Windows only for now; macOS will be added as a separate distribution of the same version after it is tested on a Mac). Rhino 9.1 accepts rh8 packages: tested on Windows with `yak install`, and it loads from `packages\9.0`.

## food4Rhino page

**App name:** QUVIAI for Rhino

**Short description (one line):**
Turn your Rhino viewport into a photorealistic architectural render with AI, and generate 3D objects from text or images.

**Description:**

QUVIAI for Rhino renders the active viewport as a photorealistic architectural image in about a minute, without leaving Rhino. Set up your view, choose a style and click Render. Your model's geometry and camera stay the same, so the render matches your design.

**Features**

- Render the active viewport as an exterior, interior or site (aerial) image
- 30 architectural styles (Modern, Scandinavian, Bauhaus, Industrial, …) and 49 general styles (oil painting, line art, cinematic, …)
- Day or night, and six weather presets: sunny, cloudy, rainy, snowy, windy, foggy
- Optional prompt to describe materials, landscape and mood
- Generate 3D objects from a text prompt or a photo. The model is added to your scene, on the ground and selected.
- Every render is also saved to your QUVIAI library on quvi.ai, where you can edit details, change materials, upscale or turn renders into videos
- Results are saved to Documents/QUVIAI
- The credit cost is shown on every button; your balance is shown in the panel

**How it works**

1. Install from the Package Manager (search "QUVIAI") and restart Rhino.
2. Run the `Quviai` command to open the panel.
3. Log in with your QUVIAI account (email or Google). New accounts get 5 free credits a day, no credit card required.
4. Set up your view and click **Render viewport**.

**Requirements**

- Rhino 8 or newer for Windows (tested on Rhino 9.1). macOS support is coming soon.
- A QUVIAI account (free plan available)
- Internet connection

**Pricing:** The plug-in is free. Renders and 3D objects use credits from your QUVIAI account. The free plan includes 5 credits a day; paid plans are on [quvi.ai/pricing](https://quvi.ai/pricing/).

**Privacy:** When you render, a capture of the active viewport and your prompt and options are sent to QUVIAI over HTTPS. For 3D objects, your prompt or the selected image is sent. Nothing else from your model is uploaded. See [quvi.ai/all-terms](https://quvi.ai/all-terms/).

**Links**

- Website: https://quvi.ai
- Source code: https://github.com/quvi-ai/rhino-plugin (MIT)
- Support: support@quvi.ai

**Trademark:** Rhinoceros® is a registered trademark of Robert McNeel & Associates. QUVIAI is not affiliated with or endorsed by McNeel.

**Suggested categories / tags:** Rendering, Visualization, Architecture, AI, Interior design, Landscape

## Images (`store/images/`, 1920×1080)

| File | Caption |
|---|---|
| `01-rhino-viewport-to-render.png` | Render your Rhino viewport with AI: the panel and a finished render inside Rhino |
| `02-before-after-exterior.png` | From viewport to photoreal render: same camera, same geometry |
| `03-before-after-interior.png` | Interiors too |
| `04-one-model-many-looks.png` | One model, many looks: day, night, oil painting, site |
| `05-3d-objects.png` | Generate 3D objects from text or a photo |
| `06-panel.png` | Everything in one panel |

All renders in the images are real outputs of the plug-in from the shown viewports. The account shown is a demo (you@example.com).

## Publishing steps (needs the owner's Rhino account)

Run these in PowerShell on Windows, from the folder that holds the built `.yak`. Set `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` first. On a Turkish system, Yak otherwise lower-cases "QUVIAI" to "quvıaı" (with dotless ı).

```powershell
$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = '1'
$yak = 'C:\Program Files\Rhino 9\System\Yak.exe'
& $yak login                                                        # opens the browser: log in with the Rhino account
& $yak push --source https://test.yak.rhino3d.com quviai-<version>-rh8_0-win.yak   # test server (wiped nightly)
& $yak search --source https://test.yak.rhino3d.com --all quviai   # check it is there
& $yak push quviai-<version>-rh8_0-win.yak                        # public Package Manager (cannot be deleted, only yanked)
```

Then on food4Rhino: log in with the same Rhino account, create the app page with the texts and images above, and link it to the `QUVIAI` package.
