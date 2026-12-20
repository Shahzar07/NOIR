# NOIR 0.5.0 | English voice and desktop preview

NOIR is a supervised Windows x64 assistant. You can issue local voice commands, review a sequence, inspect an app and talk to a connected model. The assistant operates named controls exposed by Windows UI Automation. It cannot operate every app or verify arbitrary clicks.

This preview is unsigned. The installer is built on a hosted Windows runner with .NET 10 and Inno Setup. See TEST-RESULTS.txt in the repository for verification. Use disposable examples first. Never disable Windows security to run the preview.

## Start live

Click Start live in the floating top panel. This requires microphone consent each session. You can use local voice commands without an account. Sign in and select a model for free-form questions and planning.

1. Choose Voice, apps and privacy → Find mics to briefly open the microphone for device names. Choose the correct input, then adjust sensitivity. Quiet voice helps with a faint signal and can pick up more bystander noise. A flat meter can mean a muted or disconnected device. Choose Windows sound devices to check your speaker, microphone level and default audio routing.
2. Select Live · talk and control apps. Under the consent you grant when starting, direct single spoken scroll commands, next or previous tab, maximize or restore, and supported app launches can run after a short preview. Use a private space. Other voices can trigger commands. Select conversation only for no actions or local commands only to stay offline.
3. Try “Open Google Chrome”. Then focus a long web page and say “scroll down”. Say “next tab” if the browser exposes two accessible tabs. Speak over a pending step to replace it, or say “stop” to end. Use Alt+Shift+X if voice detection misses your interruption.
4. Free-form requests go to your selected model as text when connected. The model can answer or propose a plan. The optional control-names checkbox includes filtered labels of up to 28 controls. Labels can include private names. Turn it off to keep labels local. NOIR never uses raw partial speech for desktop actions. Every model step, ambiguous app correction, pointer click, or text change requires a separate Ctrl+Shift+Y. The live microphone stays active during review. Speaking again discards the pending action. Stop cannot undo actions already dispatched.

If you want to dictate once instead, select Once or use Ctrl+Shift+Space. Pressing the shortcut during Live ends the session. Live defaults to a three-minute limit with up to ten requests. Short commands use a local recognizer. This is not the hosted Skydive service.

## Start on Windows 11 x64

1. Run NOIR-0.5.0-Setup-x64.exe after checking the published checksum. The installer creates a Start menu shortcut. Remove NOIR in Windows Settings under Installed apps. Run as a standard user. The package includes .NET and three English models. Local streaming and Whisper need Microsoft Edge WebView2 Runtime. Native libraries can also require the Microsoft Visual C++ x64 runtime and a compatible CPU. Windows speech is an alternative on machines with an English recognizer installed.
2. With NOIR closed, run NOIR.exe --self-test from the installed application folder. It checks shortcut registration, Windows speech components and an isolated text control. The optional NOIR.exe --benchmark times 100 native operations and 100 accessibility lookups. Neither uses a real microphone.
3. Start NOIR.exe. Move the panel by dragging its header. Resolve any shortcut conflict and restart. Under Voice, apps and privacy, use Calibrate microphone and speaker. Stay quiet while the test measures the room and plays a random phrase. Repeat the phrase when asked. Compare your transcript with the expected phrase. The app shows processed input levels and local decode time. A quiet playback reading alone cannot establish the quality of echo cancellation. It replaces any preview. Windows chooses the default input and output devices.
4. Open Practice.html in Chrome or Edge. Leave the page in front, keep NOIR visible, and press Ctrl+Shift+Space. Say “focus project note then type hello world” and pause. Or type the request into the panel, refocus the page and press Ctrl+Shift+Enter.
5. Read the action, target and proposed text. Press Ctrl+Shift+Y once for focus. Wait for the next review, check it and press Ctrl+Shift+Y again to insert. Verify the result on the page. Reload the page to reset it. Stop immediately with Alt+Shift+X.

Local commands do not require login. Keep the pointer still while reviewing and confirming. If a result is uncertain, check the target yourself before making another request.

## Speed and recognition

- English fast stream is the default. NOIR warms the small US English Vosk model, feeds it 16 kHz mono frames while you speak and shows partial text. In the controlled audio test, five quiet 64 ms frames end a short command after about 320 ms. Turn off Short pauses to allow about 512 ms. The longer setting also applies in conversation-only and Text modes. Real pauses, buffering and noise change the timing. Turn off Finish after a pause for manual dictation endpoints. Live always uses automatic endpoints.
- A recognized command normally goes directly to review if another app is focused. Turn off Review spoken commands immediately to edit first. Only final transcripts can reach review. An unclear, short open or launch phrase gets a second local reading using the list of supported application names. This can force a wrong match. If it suggests a supported app, NOIR shows the first reading and the proposed correction. Check it and press Ctrl+Shift+Enter before confirming. A correction never runs automatically. In Live it goes straight to a manual confirmation preview. Try the full names “Open Google Chrome” or “Open Microsoft Edge”.
- For longer English dictation try Whisper Base. Whisper Tiny is the lighter alternative. Both use an English-only model, provisional Tiny decoding when possible and a full final decode after roughly a second of quiet. Windows English dictation uses its installed recognizer. Windows speech uses the system defaults. Fast and Whisper can use your selected input. The v0.3 multilingual speech models are not included in this English release.
- WebView2 requests noise suppression for background noise, acoustic echo cancellation for playback leakage, and automatic gain. The panel displays reported support. Energy-based voice detection identifies sustained sound and quiet. It cannot isolate a particular speaker. Fans, televisions, other voices and poor microphones can cause missed or false starts. Try headphones and use manual endpoints for long pauses.

## New desktop options

- Mini shrinks the panel, keeping the microphone indicator and Stop visible. Full controls return when you need to review an action.
- List windows shows visible titles locally. Switch window EXACT TITLE targets a unique visible nonmodal window, including another window of the same app. Maximize window and Restore window need window pattern support.
- Try Scroll to top or Scroll to bottom on an accessible vertical scroll container. Additional open commands include Word, Excel, PowerPoint, Firefox, Paint and Character Map in supported system locations.
- Click here is a manual fallback for an unnamed canvas. Point at a harmless target, keep the mouse still and issue the command locally. Review the exact location and confirm once using Ctrl+Shift+Y. Release those keys promptly. NOIR checks the pointer, foreground app and image again. A changed view is only a signal for manual verification. Screen animations may block the click. A page can change between validation and dispatch. Never use this for sensitive content. This single step cannot be provided by a model or chained.
- For privacy, close unrelated windows before using Watch. No automatic startup or background microphone service is installed.

## Controls

| Shortcut or button | Function |
|---|---|
| Ctrl+Shift+Space | Start or finish one recording, limited to about 20 seconds. After a verified command this starts a fresh request. Otherwise clear the preview first. |
| Ctrl+Shift+Enter | Review a typed, edited or spoken action in the foreground app. |
| Ctrl+Shift+Y | Confirm that one preview within 30 seconds. Wait for the next preview before confirming again. |
| Alt+Shift+X or Stop | Cancel pending operations, request microphone closure, stop watching and stop playback. Already dispatched changes or requests cannot be retracted. |
| Watch | Start or stop up to ten minutes of visible, local screen observation. Minimizing also ends it. |
| Ctrl+Shift+F8 | Preview one still image of the foreground window or all displays, then choose whether to send it with your question. |
| Clear | Stop and remove the visible transcript and output. |

### Local actions

In Command mode join up to six supported steps with “then”. Once a type step begins, the rest is literal text. Use Text mode for verbatim insertion. Each step of a chain requires a new approval. Review reads the foreground window again, binds the approval to the observed control and checks the result. A changed or unknown result halts the sequence. No automatic retries. To undo, use the target application's undo if supported.

| Example | Required support |
|---|---|
| Inspect window | Read-only title, focus and up to 40 accessibility labels |
| Open calculator | System Notepad, Calculator, File Explorer Documents or a system installation of Chrome or Edge |
| Switch window EXACT TITLE | Unique, visible window in an accessible process such as Chrome, Edge, Firefox, Notepad, Explorer, VS Code or selected Office apps |
| Switch tab NAME | Named tab with a selection pattern |
| Focus Project note | Uniquely named, keyboard-focusable control |
| Type Hello from NOIR | Focused, labeled, readable and empty editable field or supported blank Notepad editor |
| Scroll down or scroll up | Accessible vertical scroll container |
| Select Music | Selectable list, tree, data or radio item |
| Expand Documents or collapse Documents | Accessible expandable item |
| Toggle Show tips | Visible checkbox or button with a readable toggle state |
| Click Demo view | Invokable button, link or menu item. Only a changed window title is reported. Check the actual outcome manually. Use clicks last. |

Matching is case-insensitive and exact. Browsers use accessibility support in the current session. Inaccessible views, duplicate labels, large trees, unsupported layouts and protected applications can block a task. NOIR has no shell command mode or unattended mode. Named controls can have side effects. A sensitive-label blocklist is incomplete, and malicious content can mislabel controls. Never authorize financial, destructive, permission or publishing tasks. Approvals expire on detected changes. Takeover checks poll at 60 ms, so brief input events may be missed. The hotkeys depend on the UI thread.

## Screen access and privacy

Watch requires consent and samples the current foreground rectangle or all displays locally about every 900 ms. Choose the scope before enabling Watch. It shows the application, window title, focus and number of image changes, retaining only the latest observation in memory between samples. It pauses for NOIR, blocked apps, password focus or inaccessible windows. A blinking caret can count as a change. This is change detection and accessibility context, with no continuous cloud video or background visual reasoning.

To ask about the screen, enter a question and use Ctrl+Shift+F8, or start Watch, start Live, focus the target and say “screen what am I looking at”. The Live shortcut needs a recent watched sample and recaptures the same window for review. A fresh JPEG preview, scaled to a maximum 1600-pixel long edge, is required before each upload. Only the approved image and question are sent to the selected model. Screen answers cannot issue actions. Other visible windows, notifications or sensitive content may appear. No automatic redaction is guaranteed. Close private apps and inspect the image before sharing.

## Optional connected features

Choose ChatGPT plan and Continue with ChatGPT, or enter a personal OpenAI or Claude API key and the exact model ID. ChatGPT plan usage requires authorization and an eligible model. It uses the system browser, loopback OAuth with PKCE, validated ID tokens and the account's model catalog. API billing is separate. Claude subscription login is not integrated. There is no automatic provider fallback. Set spending limits with your provider. Model access, network speed, quota, image support and service pricing vary.

- Ask sends the preview for a short answer. Draft requests text for editing. Explain sends inspected labels after a separate confirmation. These may contain names and private window titles.
- Plan sends your request for a proposed list of up to six allowed actions. Inspect each step and control name before confirming. Images and webpage instructions never become an executable plan. A failed step stops the sequence.
- Live control sends only nonlocal requests to the connected provider. Conversation-only mode may include up to two previous exchanges. Other voices can be transcribed. NOIR sends no raw audio. With echo cancellation unconfirmed, spoken Live replies are muted. Already submitted requests may still be billed. The separate Listen during replies setting is for one-shot approvals.
- Keys and access tokens stay in memory for the session. Disconnect clears them. Revoke grants in ChatGPT settings if needed. To remove the WebView profile, registration ID and hashed account binding, close NOIR and delete %LOCALAPPDATA%\NOIR. Delete saved diagnostic reports separately from %TEMP%. NOIR saves no transcript or audio archive. Windows and WebView2 may perform their own service activity.

## Build and repeat verification

The source package contains no model binaries. Use Windows, the .NET 10 SDK, Node.js and PowerShell. From the repository root run the following commands.

    ./Models.ps1
    dotnet run --project Checks -c Release
    node --test Checks/audio.test.js
    dotnet publish Desktop -r win-x64 -c Release --self-contained true -o publish
    ./publish/NOIR.exe --self-test
    ./publish/NOIR.exe --benchmark

The Windows verification workflow additionally uses a checksum-verified speech recording, synthetic Windows speech in clean and noisy conditions, temporary Chrome and Edge profiles, and an isolated WebView2 build with synthetic audio. The normal app excludes the input fixture. See TEST-RESULTS.txt in the repository for measurements and gaps. Model downloads are checksum checked on initial installation.

### Device acceptance before wider use

Use disposable data and record the Windows build, CPU, devices, selected recognizer and input distance. Test at least 30 distinct English commands per speaker across accents, first in quiet, then with fan noise, keyboard noise and a television. Separately count exact intents, word errors, refusals, missing results and wrong actions. Test quiet speech and pauses inside sentences. Compare a headset with speakers. Try interrupting playback at several points, including while the provider is responding. Verify that no assistant reply starts a turn by itself. Test Stop, a changed tab and a changed target before every step. Review redacted timing totals only.

Proposed release gates are at least 95% correct command intents in quiet, at least 90% in noise, p95 below 900 ms from end of speech to final local fast transcript, and zero unconfirmed or wrong-target changes. Measure p50 and p95 for speech end, transcript, first audible response and verified action separately. Measure battery, process memory and CPU on the target laptop. Compare other assistants on identical tasks and hardware. These are targets, not achieved release claims.

## References

- https://openai.com/index/meet-skydive/
- https://github.com/walidboulanouar/freefall
- https://developers.openai.com/siwc/token-sharing-open-source
- https://developers.openai.com/api/docs/guides/images-vision
- https://platform.claude.com/docs/en/api/overview
- https://alphacephei.com/vosk/models
- https://github.com/sandrohanea/whisper.net
- https://huggingface.co/ggerganov/whisper.cpp
- https://github.com/ggml-org/whisper.cpp/tree/master/samples
