# NOIR 0.2.0 | Windows x64 preview

This is a supervised accessibility and voice preview. It is unsigned, and this package was cross-compiled on Linux. See TEST-RESULTS.txt for hosted Windows checks. Physical microphones, real speaker echo, everyday browser use and account eligibility remain unverified. Do not use for confidential, destructive or financial tasks. Do not disable Windows protections.

## Start on Windows 11 x64

1. Extract the entire Windows ZIP. Keep all files together. Run as a normal user. The .NET runtime and two multilingual speech models are included. The Whisper microphone bridge needs Microsoft Edge WebView2 Runtime. Native Whisper may also require the Microsoft Visual C++ x64 runtime and a compatible CPU. If blocked, use the source or ask your administrator.
2. Close all NOIR instances and run Check Windows.cmd. A report shows which shortcuts, legacy voice components, UI Automation and private edit controls worked. Legacy dictation can fail on PCs with no installed Windows recognizer. This check does not test Whisper capture.
3. Run Benchmark Windows.cmd for 100 reads of the local UI Automation process ID and 100 native text operations on a private control. The result includes p50, p95, CPU time and process memory. No personal windows are edited. This benchmark excludes recognition, real-world automation and network latency.
4. Launch NOIR.exe. Drag the header to move the panel. Use the settings expander for models and speech. Test the typed path first. If a shortcut conflict appears, resolve it and restart. Active hotkeys may conflict with other programs.
5. In Chrome or Edge open the included Practice.html. Keep the page focused. Press Ctrl+Shift+Space to start dictation, then again to finish, or type in the panel and return focus to the page. Choose Command or Text before review.

## Shortcuts

- Ctrl+Shift+Space toggles listening. Whisper finishes after approximately one second of silence following detected speech when enabled. Maximum about 20 seconds. Clear old text before a new recording.
- Ctrl+Shift+Enter inspects the foreground window and prepares the action. The window focused at review time is the target. Inspect requires no confirmation because it is read-only.
- Ctrl+Shift+Y confirms the displayed operation once. Keep the mouse still after review. Movement, detected input or focus loss cancels the pending ticket. It expires after 30 seconds. No automatic retries.
- Alt+Shift+X or Stop cancels pending work, stops playback and requests microphone closure. It cannot retract an already dispatched edit or network request. Hotkeys use the UI thread and takeover checks poll at 60 ms. Very brief events can be missed. Keep the panel open and watch the target. If a result is uncertain, inspect it manually.

## Try these one at a time

Command mode accepts a small local grammar. Edit speech errors or punctuation before approval.

| Request | Effect |
|---|---|
| Inspect window | Show local window title, focused role and selected accessibility labels |
| Focus Project note | Focus an exactly named accessible field on Practice.html |
| Type Hello from NOIR | Fill a focused empty readable field, then read it back |
| Scroll down or Scroll up | Move a supported vertical scroll container by one step |
| Switch tab NAME | Select a uniquely named accessible tab using its full label |
| نیچے کرو / اوپر کرو | Scroll down / up |
| لکھو سلام | Insert the Urdu greeting |

Focus and type are separate actions. Plain Text mode treats the entire preview as proposed content. An empty Windows Notepad document uses a dedicated native editor adapter. To undo, use the target application's own undo if available. Browser support relies on Windows UI Automation in your active session. There is no debugging port, browser extension, saved credential access or simulated pointer click. Only controls exposing the required role and patterns work. Ambiguity, unsupported views, protected apps and stale observations can block an action. Exact label matching is case insensitive. Chromium sometimes omits labels or scroll information. Password flags and label exclusions reduce risk but cannot identify every private field. Some sites react immediately to focus or text changes. Review before approving.

No arbitrary submit, purchase, deletion, application launching, screen pixel analysis, continuous desktop streaming, general multi-step agent, or unattended control. Inspect shows up to 40 accessibility labels in a bounded snapshot and can miss content. Untrusted labels may be misleading. They cannot call the executor.

## Speech and privacy

- Tiny and Base are local quantized Whisper models. In settings choose automatic language, English or Urdu. Whisper decodes at the end of the utterance. The Windows option offers partial transcripts using the first installed System.Speech recognizer. All use default devices. No promise of code-switch accuracy.
- Whisper requests WebView2 acoustic echo cancellation, automatic gain and noise suppression. Settings show whether the device reports support. Basic energy detection handles pauses and optional interruption. It does not separate speakers. A TV can trigger it.
- Optional listening during spoken verification is off by default. When on, NOIR opens the microphone for its reply, requires reported echo cancellation, and listens for sustained speech to interrupt playback and start a new transcript. Use a headset. Test with disposable text. The indicator shows local capture. No saved recordings or automatic background uploads.
- Continue with ChatGPT uses the system browser, OAuth PKCE, a loopback callback, validated ID tokens, granted plan scopes and the account's model catalog. Draft sends the editable preview to the chosen model. Explain sends the inspected labels only after a separate review and confirmation. These labels can include private titles or visible names. Responses are read as streamed text with store=false, never executable tools. No API-key fallback. Plan allowances and allowed credits apply.
- Tokens are session-only. Disconnect and revoke grants in ChatGPT settings as needed. Close NOIR and remove %LOCALAPPDATA%\NOIR to reset the registration ID, hashed subject and WebView profile. No transcript history. Diagnostic reports in %TEMP% can be removed separately. The WebView runtime may perform its own OS-managed service activity.

## Reproduction

Source ZIP includes the code, tests and Actions workflow. Model binaries are in the Windows package only. From the source root on Windows with .NET 10 SDK, Node.js and PowerShell, run the following or copy audio/*.bin from the app to Desktop/audio instead of the model download step.

    ./Models.ps1
    dotnet run --project Checks -c Release
    node --test Checks/audio.test.js
    dotnet publish Desktop -r win-x64 -c Release --self-contained true -o publish
    ./publish/NOIR.exe --self-test
    ./publish/NOIR.exe --benchmark

The workflow downloads checksum-verified models and the public speech sample, tests both recognizers and launches temporary Chrome/Edge profiles against disposable pages on Windows. It checks local UIA focus, insertion and refusal of a second write. Browser checks can fail without an interactive session. Reports are retained for 7 days. A failed or missing report is not a passing test. Microphone, echo, interruption and live sign-in require a real device. For comparison with FreeFall, use identical 30-command playlists per language, same distance, volume, background and provider, recording end of speech to final transcript and confirmation to verified action separately. Report p50, p95, error and unintended-action counts. Do not infer product latency from synthetic checks.

## Sources

https://github.com/walidboulanouar/freefall/tree/main/clients/windows
https://developers.openai.com/siwc/token-sharing-open-source
https://github.com/sandrohanea/whisper.net
https://huggingface.co/ggerganov/whisper.cpp
https://github.com/ggml-org/whisper.cpp/tree/master/samples
