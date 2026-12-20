<div align="center">

<img src="docs/media/cover.webp" width="100%" alt="NOIR for Windows with the main voice panel open">

# NOIR for Windows

**Talk to your Windows desktop. Interrupt a task and give the next instruction without reaching for the mic again.**

[**Download Windows setup**](https://github.com/Shahzar07/NOIR/releases/download/v0.5.0/NOIR-0.5.0-Setup-x64.exe)  ·  [Release and checksum](https://github.com/Shahzar07/NOIR/releases/tag/v0.5.0)  ·  [User guide](docs/guide.md)  ·  [Windows test report](TEST-RESULTS.txt)

[![Windows verification](https://github.com/Shahzar07/NOIR/actions/workflows/windows.yml/badge.svg)](https://github.com/Shahzar07/NOIR/actions/workflows/windows.yml)
![Platform](https://img.shields.io/badge/Windows-x64-184B56?style=flat-square)
![Voice](https://img.shields.io/badge/English-local%20recognition-266259?style=flat-square)
![Preview](https://img.shields.io/badge/v0.5.0-unsigned%20preview-64598E?style=flat-square)

</div>

## Start live

Select **Start live** and approve the microphone session. Say **“Open Google Chrome.”** Focus a long page, then say **“Scroll down.”** After NOIR verifies the scroll it keeps listening. Say **“Stop”** or press **Alt + Shift + X** to end the session.

| Live mode | How it works |
|---|---|
| Talk and control apps | Runs supported navigation locally. If a model is connected, other requests can get an answer or a proposed plan. |
| Conversation only | Sends final speech transcripts for answers. No app actions. |
| Local commands only | Recognizes English on the PC. No account or cloud requests. |

After session consent, a direct single request to scroll, move to an adjacent tab, maximize or restore a window, or launch a supported app can run after a short preview. **Use in a private space.** Bystanders can trigger commands. AI plans, text insertion, clicks and other edits require **Ctrl + Shift + Y** for each step. Speaking again cancels a pending action. An already dispatched operation cannot be undone by Stop.

## Try a two-step edit

Open the practice page in Chrome or Edge and say **“Focus Project note then type hello world.”** NOIR checks the field, waits for your approval, then shows the exact text before you approve insertion. This command runs locally. You can try it without a provider account.

<table>
<tr>
<td width="50%" align="center"><img src="docs/media/confirm.webp" width="96%" alt="NOIR asking for confirmation of a focus action in the Windows test workspace"><br><b>Review the field</b></td>
<td width="50%" align="center"><img src="docs/media/verified.webp" width="96%" alt="NOIR reporting the result of the Windows test insertion"><br><b>Check the readback</b></td>
</tr>
</table>

[▶ Watch the desktop walkthrough](https://github.com/Shahzar07/NOIR/raw/main/docs/media/desktop.mp4) · [▶ Watch the voice panel](https://github.com/Shahzar07/NOIR/raw/main/docs/media/voice.mp4)

The desktop walkthrough uses a sequence of real panel captures from the disposable Windows test app. The voice clip shows synthetic English speech through WebView2. The model response is simulated. The scroll and approval checks run against a separate Windows application. Both previews are silent. Test approvals are automated only in the isolated fixture.

## Install

1. Download the x64 setup file and SHA256SUMS.txt from the [preview release](https://github.com/Shahzar07/NOIR/releases/tag/v0.5.0). Verify the file with PowerShell before opening it.
2. Run setup under your own Windows account. Open **NOIR** from Start. If Windows blocks the unsigned preview, review the source or consult your administrator. Keep Windows protections on.
3. Expand **Voice, apps and privacy** and select **Find mics**. Pick the right input and try **Quiet voice** if the meter barely moves. Run **Calibrate microphone and speaker**. Keep quiet during playback, then repeat the phrase when prompted. Use **Windows sound devices** to change the system defaults.
4. Open `%LOCALAPPDATA%\Programs\NOIR\Practice.html`. Leave the page focused. Press **Ctrl + Shift + Space** and speak. Keep the pointer still while approving a step.

```powershell
Get-FileHash .\NOIR-0.5.0-Setup-x64.exe -Algorithm SHA256
```

Designed for Windows 11 x64. Setup includes .NET and the local speech models. Microphone capture needs Microsoft Edge WebView2 Runtime. Some systems also need the Visual C++ x64 runtime. Remove NOIR through Windows Settings → Apps → Installed apps.

## Voice that stays local

<img src="docs/media/listen.gif" align="right" width="38%" alt="Live interim transcript in the NOIR Windows voice fixture">

**Fast stream** shows words as you speak. Short commands end after five consecutive quiet frames, about 320 ms under controlled conditions. Turn off the short-pause setting if NOIR cuts you off. Try Whisper Base for longer dictation or Whisper Tiny to reduce decoding work.

**Mini** leaves the voice status, microphone indicator and emergency stop within reach. The full panel returns for review.

**Once** records a single request. If a quiet phrase misses the speech detector, press Finish to try a second local decode. Use Start live for a continuous session. Microphone audio stays on your computer. Connected modes may send final text to your chosen provider.

<br clear="all">

<p align="center"><img src="docs/media/mini.webp" width="50%" alt="NOIR in compact mode"></p>

## Things to try

| Say | What NOIR does |
|---|---|
| “List windows” | Lists visible window titles locally. |
| “Switch window” followed by an exact title | Finds a unique visible window, including another window in the same app. |
| “Maximize window” or “Restore window” | Checks and changes the window state when supported. |
| “Open Google Chrome” or “Open Microsoft Edge” | Launches a supported browser after Live consent or individual approval. |
| “Inspect window” | Reads the focused control and accessible labels. |
| “Toggle Show tips” | Checks the named checkbox and reads its new state. |
| “Scroll to top” or “Scroll to bottom” | Moves a compatible scrolling surface and checks its position. |
| “Click here” | Uses the pointer location you chose on an unnamed control. Check it carefully and confirm once. |
| “Focus Project note then type hello world” | Runs a two-step local plan, with a fresh approval for each action. |

Say “next tab” or “previous tab” to navigate a compatible tab strip. NOIR uses Windows UI Automation. It cannot control every application, elevated window, protected field or custom interface. The pointer fallback is local only. It rechecks focus, pointer position and the captured image. A visual change does not prove that an app completed your intended task. Do not use it for sensitive actions.

## Review and stop

| Shortcut | Action |
|---|---|
| Ctrl + Shift + Space | Start or finish one request, or end Live |
| Ctrl + Shift + Enter | Review against the focused app |
| Ctrl + Shift + Y | Approve one step within 30 seconds |
| Ctrl + Shift + F8 | Review a screenshot before sharing |
| Alt + Shift + X | Stop listening, watching, playback and pending work |

**Watch** follows the foreground app or selected desktop scope for up to ten minutes. The latest screen sample stays in memory on this PC. A separate preview and approval are required for each image upload. Stop cannot undo an edit or retrieve data already sent.

## Optional AI

Select a provider for Ask, Draft, Plan, Live and approved screenshot questions. If you connect ChatGPT, select an available model and choose **Start live**. The sign-in is session-only. Restarting requires signing in again.

By default, natural-language planning receives your final words. **Include visible control names** lets the model also see up to 28 filtered interface labels during Live control requests. These can include private information. Form values and screenshots are excluded from that pathway. Live conversation can include up to two previous exchanges. A screen question with Watch active still requires image approval.

The ChatGPT option requests [eligible plan access](https://developers.openai.com/siwc/token-sharing-open-source). The OpenAI and Claude API options use your own separately billed keys for this session. NOIR does not switch providers automatically. See the [guide](docs/guide.md) for data flow, time limits and resetting local state.

## Measured on Windows

| Check | Result |
|---|---|
| Five commands replayed at speaking speed | 395 ms median from the last loud frame to visible text, 5/5 intents |
| Ten clean commands | 8/10 on the first pass, 2 correct additional suggestions for review |
| Ten commands with 15 dB uniform noise | 9/10 on the first pass, 1 correct additional suggestion for review |
| Chrome and Edge | Verified focus, insertion, toggle and rejection of stale approvals |
| Windows setup | Installed, launched, self-tested and uninstalled |

These are small, controlled Windows Server 2025 tests. The runner has no physical audio devices. Microphone accuracy, speaker echo, real-world conversation latency and account eligibility need separate testing. [Read the evidence](TEST-RESULTS.txt).

## Build from source

Use .NET 10 SDK, Node.js and PowerShell on Windows. Model downloads are checked before installation.

```powershell
./Models.ps1
dotnet run --project Checks -c Release
node --test Checks/audio.test.js
dotnet publish Desktop -r win-x64 -c Release --self-contained true -o publish
./publish/NOIR.exe --self-test
```

For installer builds, install Inno Setup 6 and run `./packaging/Windows.ps1` after publishing. The script uses Chocolatey to install the compiler if missing. The [Windows workflow](.github/workflows/windows.yml) contains the complete verification sequence. Dependencies and model notices are in [Notices](Notices).

Inspired by [Freefall](https://github.com/walidboulanouar/freefall) and [Skydive](https://openai.com/index/meet-skydive/). NOIR is an independent Windows project.
