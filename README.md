# NOIR 0.3.0 | Windows x64 preview

This is a supervised accessibility and voice preview. It is unsigned, and this package was cross-compiled on Linux. See TEST-RESULTS.txt for hosted Windows checks. Physical microphones, real speaker echo, everyday browser use and account eligibility remain unverified. Do not use for confidential, destructive or financial tasks. Do not disable Windows protections.

## Start on Windows 11 x64

1. Extract the entire Windows ZIP. Keep all files together. Run as a normal user. The .NET runtime and three multilingual speech models are included. The Whisper microphone bridge needs Microsoft Edge WebView2 Runtime. Native Whisper may also require the Microsoft Visual C++ x64 runtime and a compatible CPU. If blocked, use the source or ask your administrator.
2. Close all NOIR instances and run Check Windows.cmd. A report shows which shortcuts, legacy voice components, UI Automation and private edit controls worked. Legacy dictation can fail on PCs with no installed Windows recognizer. This check does not test Whisper capture.
3. Run Benchmark Windows.cmd for 100 reads of the local UI Automation process ID and 100 native text operations on a private control. The result includes p50, p95, CPU time and process memory. No personal windows are edited. This benchmark excludes recognition, real-world automation and network latency.
4. Launch NOIR.exe. Drag the header to move the panel. Use the settings expander for models and speech. Test the typed path first. If a shortcut conflict appears, resolve it and restart. Active hotkeys may conflict with other programs.
5. In Chrome or Edge open the included Practice.html. Keep the page focused. Press Ctrl+Shift+Space to start dictation, then again to finish, or type in the panel and return focus to the page. Choose Command or Text before review.

## Work with a provider

Open Models, privacy and voice. Select ChatGPT plan and Continue with ChatGPT, or choose OpenAI API or Claude API and enter a personal API key plus the exact model ID from your provider. API keys are used in memory for this session and cleared on a route change or Disconnect. No shared key is included. No provider fallback. Model availability and service charges depend on your own account. Claude subscription sign-in is not integrated. An OpenAI API key uses API billing independently from ChatGPT. Configure spending controls with your provider before enabling live mode.

- **Ask** sends just the preview as a single question. **Draft** requests proposed text. Review the result before inserting it.
- **Live** asks for explicit consent. It keeps the mic open until Stop, three minutes or ten service requests. Detected speech, including speech from bystanders, becomes text that goes to the selected provider with up to two prior exchanges when space allows. This is conversation only. No raw audio, screen or actions. Live requires reported echo cancellation, Whisper and an installed Windows voice. Interrupt by speaking, or press Alt+Shift+X. Speech during generation requests cancellation. Already submitted work may still be billed. Use a headset and a quiet room. System voice pronunciation depends on the default voice.
- **Plan** sends the request only. Try “Focus Project note and type Hello from NOIR” on Practice.html. The AI proposes up to six supported actions. Unrecognized formats or unsupported actions stop the plan. Read the full list, focus the target and review and confirm each step separately. After verification review the next step. A changed focus target before insertion cancels the sequence. Always inspect the app name and proposed text. No automatic replan.
- **Screen** shows shortcut instructions. Put a question in the preview, focus the target, then press Ctrl+Shift+F8. Review the JPEG before sharing. It contains visible pixels in the window rectangle, including anything overlapping it. “Screen preview includes all monitors” captures the virtual desktop instead, up to 48 megapixels, scaled to a 2000 pixel long edge. Close sensitive apps first. There is no OCR masking or guarantee that password fields are hidden. Cancel discards the image. Approving sends that one picture and the question to your selected provider. This needs a vision-capable model. The answer cannot execute actions.
- **Device check** in settings plays a local phrase, then opens the microphone after consent. Repeat the phrase. Compare what you heard with the transcript and check the peak level and decoding time. No provider connection is needed. A successful device check alone cannot establish echo or interruption quality.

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
| Switch window EXACT TITLE | Request focus on a unique visible existing window of a different supported process, including Chrome, Edge, Firefox, Notepad, Explorer, VS Code and selected Office apps |
| Switch tab NAME | Select a uniquely named accessible tab using its full label |
| نیچے کرو / اوپر کرو | Scroll down / up |
| لکھو سلام | Insert the Urdu greeting |

Focus and type are separate actions. Plain Text mode treats the entire preview as proposed content. An empty Windows Notepad document uses a dedicated native editor adapter. To undo, use the target application's own undo if available. Browser support relies on Windows UI Automation in your active session. There is no debugging port, browser extension, saved credential access or simulated pointer click. Only controls exposing the required role and patterns work. Ambiguity, unsupported views, protected apps and stale observations can block an action. Exact label matching is case insensitive. Chromium sometimes omits labels or scroll information. Password flags and label exclusions reduce risk but cannot identify every private field. Some sites react immediately to focus or text changes. Review before approving.

No arbitrary submit, purchase, deletion, application launching, continuous desktop streaming, arbitrary app scripting, or unattended control. Inspect shows up to 40 accessibility labels in a bounded snapshot and can miss content. Untrusted labels may be misleading. They cannot call the executor.

## Speech and privacy

- Tiny, Base and Small are local quantized Whisper models. In settings choose automatic detection, English, Urdu or experimental mixed Urdu-English. The mixed setting supplies Urdu language guidance with a bilingual vocabulary prompt. A rolling local Tiny pass previews recent speech roughly every two seconds when resources allow. The selected model decodes the complete turn after a pause. Partial transcripts are never submitted as actions. Transcripts can change substantially. The Windows option offers partial transcripts using the first installed System.Speech recognizer. All use default devices. No promise of code-switch accuracy.
- Whisper requests WebView2 acoustic echo cancellation, automatic gain and noise suppression. Settings show whether the device reports support. Basic energy detection handles pauses and optional interruption. It does not separate speakers. A TV can trigger it.
- Optional listening during spoken verification is off by default. When on, NOIR opens the microphone for its reply, requires reported echo cancellation, and listens for sustained speech to interrupt playback and start a new transcript. Use a headset. Test with disposable text. The indicator shows capture. No audio files are saved by NOIR.
- Continue with ChatGPT uses the system browser, OAuth PKCE, a loopback callback, validated ID tokens, granted plan scopes and the account's model catalog. Draft sends the editable preview to the chosen model. Explain sends the inspected labels only after a separate review and confirmation. These labels can include private titles or visible names. The ChatGPT and OpenAI routes request streamed responses with store=false. Claude uses Messages. Only the dedicated Plan mode interprets a restricted list of actions. No API-key fallback. Plan allowances and allowed credits apply.
- Tokens are session-only. Disconnect and revoke grants in ChatGPT settings as needed. Close NOIR and remove %LOCALAPPDATA%\NOIR to reset the registration ID, hashed subject and WebView profile. Live turns are held in memory during the session. Clear removes visible text. Diagnostic reports in %TEMP% can be removed separately. The WebView runtime may perform its own OS-managed service activity.

## Reproduction

Source ZIP includes the code, tests and Actions workflow. Model binaries are in the Windows package only. From the source root on Windows with .NET 10 SDK, Node.js and PowerShell, run the following or copy audio/*.bin from the app to Desktop/audio instead of the model download step.

    ./Models.ps1
    dotnet run --project Checks -c Release
    node --test Checks/audio.test.js
    dotnet publish Desktop -r win-x64 -c Release --self-contained true -o publish
    ./publish/NOIR.exe --self-test
    ./publish/NOIR.exe --benchmark

The workflow downloads checksum-verified models and the public speech sample, tests all three local models and launches temporary Chrome/Edge profiles against disposable pages on Windows. It checks local UIA focus, insertion and refusal of a second write. Browser checks can fail without an interactive session. Reports are retained for 7 days. A failed or missing report is not a passing test. Microphone, echo, interruption and live sign-in require a real device. For comparison with FreeFall, use identical 30-command playlists per language, same distance, volume, background and provider, recording end of speech to final transcript and confirmation to verified action separately. Report p50, p95, error and unintended-action counts. Do not infer product latency from synthetic checks.

## Sources

https://github.com/walidboulanouar/freefall/tree/main/clients/windows
https://developers.openai.com/siwc/token-sharing-open-source
https://github.com/sandrohanea/whisper.net
https://huggingface.co/ggerganov/whisper.cpp
https://github.com/ggml-org/whisper.cpp/tree/master/samples

https://platform.claude.com/docs/en/api/overview
https://developers.openai.com/api/docs/guides/images-vision

## Verification for this preview

The [Windows run](https://github.com/Shahzar07/NOIR/actions/runs/50589988119) passed the native editor, Chrome, Edge, JPEG capture, offline speech and synthetic WebView2 input checks. The test-only build uses a JavaScript audio source in place of a microphone and confirms that a provisional transcript appears during capture, that final text reaches the editor, and that Stop returns to idle. The normal release excludes that fixture. These tests do not validate real echo cancellation, interruption during cloud inference, live OAuth, remote model outputs or the accuracy of a screenshot answer. See TEST-RESULTS.txt for measurements and limitations.

Start with Tiny in English. Base with the experimental bilingual setting retained words from both languages in a single concatenated test clip, but made errors. Small performed poorly on that clip. Keep mixed-language commands under manual review. Test devices locally before using Live. Use low-risk content for the first trial.
