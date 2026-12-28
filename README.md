# Screenshot by KORASAKA Studio

Capture a region of your Windows desktop, draw an arrow or type a label directly on the frozen screen, then paste the result into another app. Screenshot processes the image locally and does not upload it.

**v0.6.3 · Windows x64 preview** · .NET Framework 4.8.1 · Portable

[**Download Screenshot for Windows x64 (ZIP)**](https://raw.githubusercontent.com/KORASAKA-studio/screenshot_korasaka/main/downloads/Screenshot-v0.6.3-win-x64.zip) · [Source code](https://github.com/KORASAKA-studio/screenshot_korasaka/archive/refs/heads/main.zip)

<details>
<summary>Verify the Windows ZIP (SHA-256)</summary>

<code>6a266fec1c2dffcbff10f7705999668fe62c31aeb6e09d0a9012531d91718fba</code>

</details>

## Updating Screenshot

Exit Screenshot from the tray and replace the executable in its existing folder to keep your sign-in startup path. If you run a new copy from another folder, open Settings and choose to start this version, then save. Changing only the shortcut leaves the previous startup path intact.

## Take a screenshot

1. Extract the Windows ZIP and run **Screenshot.exe**. Press **Ctrl+Shift+S** or use the tray menu to freeze the monitor under the pointer. Right-click the tray icon for settings and exit. Sign-in startup is off by default. To practice on a generated grid, run `.\Screenshot.exe --grid` in PowerShell.
2. Drag to select a region. The pencil is ready as soon as you release the mouse. Drag to draw. To move the frame, select the four-way arrow below the pencil and drag inside the selection. Drag an edge to resize it. Select the pencil to draw again, or hold **Shift** while drawing tools are selected to adjust the frame temporarily.
3. Draw anywhere on the frozen monitor with the marker, arrow or rectangle. Only the selected region and the parts of annotations inside it are copied or saved. For text, select **T**, click the starting point, type and press **Enter**.
4. Press **Ctrl+C** to copy, then **Ctrl+V** in the destination app. Or press **Ctrl+S** to save a PNG. A successful export closes the overlay. Use the shortcut again for another capture.

| Shortcut | Action |
| --- | --- |
| Mouse wheel | Adjust stroke width or text size before or during editing |
| Ctrl+Z | Undo one edit, including an entire marker stroke |
| F2 | Hide or restore the toolbar |
| Esc | Cancel without exporting |

Use the color swatch to choose a color. Screenshot remembers it across captures and restarts in %LOCALAPPDATA%\Korasaka\Screenshot\color.txt. Stroke widths and the default text size are also saved across captures and restarts, separately for each tool. Resizing an existing label affects only that label. A dot previews stroke width as you scroll. With **T** selected, the I-beam shows the font size and a blinking caret marks the insertion point. Drag a label to move it. After pressing **Enter**, hover over a label until its outline appears, then scroll to resize it. These guides stay out of the exported image.

## Build and test

In the source folder on Windows, run the following in PowerShell.

```powershell
.\Build.ps1 -Test
```

The script uses the .NET Framework 64-bit C# compiler, WinForms and System.Drawing. Omit `-Test` to build only Screenshot.exe. Tests generate Settings.png, Menu.png, Editor.png and Result.png from a synthetic scene in the working directory.

## Preview limits

Each capture uses one monitor. If assigning Print Screen, disable the Windows screen capture shortcut first and restart Screenshot. The automated checks compare the rendered PNG with the image passed to a test clipboard. Live desktop capture, physical mouse input at different display scales, the Windows save dialog and pasting into Paint still need manual verification.

© 2026 KORASAKA Studio
