# Screenshot by KORASAKA Studio

Capture a region of your Windows desktop, draw an arrow or type a label directly on the frozen screen, then paste the result into another app. Screenshot processes the image locally and does not upload it.

**v0.1.0 · Windows x64 preview** · .NET Framework 4.8.1 · Portable

[**Download Screenshot for Windows x64 (ZIP)**](https://raw.githubusercontent.com/KORASAKA-studio/screenshot_korasaka/main/downloads/Screenshot-v0.1.0-win-x64.zip) · [Source code](https://github.com/KORASAKA-studio/screenshot_korasaka/archive/refs/tags/v0.1.0.zip)

<details>
<summary>Verify the Windows ZIP (SHA-256)</summary>

<code>b84ef3f2866eeb0040b329921224baf4920b20172f4e4ae877dcb2ed802910a9</code>

</details>

## Take a screenshot

1. Extract the Windows ZIP and run **Screenshot.exe**. The monitor under the pointer freezes. To practice on a generated grid, run `.\Screenshot.exe --grid` in PowerShell.
2. Drag to select a region. Drag the middle to move it or pull an edge to resize it. Hold **Shift** to adjust the selection while a tool is active.
3. Draw with the marker, arrow or rectangle. For text, select **T**, click the starting point, type and press **Enter**.
4. Press **Ctrl+C** to copy, then **Ctrl+V** in the destination app. Or press **Ctrl+S** to save a PNG. A successful export closes the overlay. Launch the app again for another capture.

| Shortcut | Action |
| --- | --- |
| Ctrl+Z | Undo one edit, including an entire marker stroke |
| F2 | Hide or restore the toolbar |
| Esc | Cancel without exporting |

## Build and test

In the source folder on Windows, run the following in PowerShell.

```powershell
.\Build.ps1 -Test
```

The script uses the .NET Framework 64-bit C# compiler, WinForms and System.Drawing. Omit `-Test` to build only Screenshot.exe. Tests generate Editor.png and Result.png from a synthetic scene in the working directory.

## Preview limits

One monitor and one capture per launch. No global Print Screen shortcut. The automated checks compare the rendered PNG with the image passed to a test clipboard. Live desktop capture, physical mouse input at different display scales, the Windows save dialog and pasting into Paint still need manual verification.

© 2026 KORASAKA Studio
