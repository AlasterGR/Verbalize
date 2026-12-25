# Verbalize

![The Verbalize window: a short story to read aloud, the voice settings, and the Speak and Save buttons](docs/images/verbalize-window.png)

Verbalize is a Windows desktop app that turns text into natural speech with Azure AI Speech. Type or load a text, choose a language, voice and style, listen to it, and save it as a sound file.

## The story so far

Verbalize began in 2022 as a Windows Forms app with most of its logic inside the window's own code. In late 2026 it was reworked step by step:

- **From old code to a tested core.** The app moved from .NET 7 to .NET 10, and the logic that does not need Windows moved into its own library, [`Verbalize.Core`](Verbalize.Core), now covered by 187 unit tests. Along the way, bugs in the pitch slider, batch export, loading files, choosing voices and stopping the speech were fixed.
- **A UX audit against named principles.** The window was checked against nine principles based on Joe Natoli's work, each with a check that passes or fails. The findings, decisions and progress are in the [UI plan](docs/ui-plan.md). Six of its ten steps are built, including one Speak/Stop button, Undo after Clear, plain labels, and messages in the window instead of pop-ups. The plan notes the small gaps left in them. The other steps are paused while the app's direction is reconsidered.
- **A safety review.** The Azure key moved out of the code. XML files that contain document type definitions are refused, so a crafted file cannot hang the app or read other files. Only plain region names are accepted, so the key can only be sent to an Azure address.

## Setting up your Azure key

Verbalize needs an [Azure AI Speech](https://learn.microsoft.com/azure/ai-services/speech-service/) key. The key is not stored in the code, so set it in one of two ways:

- **Environment variables:** set `VERBALIZE_SPEECH_KEY` to your key, and optionally `VERBALIZE_SPEECH_REGION` to your resource's region (the default is `westeurope`).
- **Settings file:** create `%APPDATA%\Verbalize\settings.json` containing:
  ```json
  { "SpeechKey": "your key", "SpeechRegion": "westeurope" }
  ```

Environment variables take priority over the settings file. Without a key, the app still opens but tells you that speaking, exporting sound and downloading voices will not work yet.

Early versions of this repository contained Azure keys, and they are still visible in its history. They no longer work: their Azure resource was deleted and purged on 13 November 2026.

## Building and testing

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). The app runs on Windows; building and testing also work on Linux and macOS.

```sh
dotnet build Verbalize.sln
dotnet test Verbalize.Core.Tests
dotnet run --project 2022TextToSpeech   # Windows only
```
