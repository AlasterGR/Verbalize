# Verbalize

![The Verbalize window: a short story to read aloud, the voice settings, and the Speak and Save buttons](docs/images/verbalize-window.png)

Verbalize is a Windows desktop app that turns text into natural speech with Azure AI Speech. Type or load a text, choose a language, voice and style, listen to it, and save it as a sound file.

## The story so far

Verbalize began in 2022 as a Windows Forms app with most of its logic inside the window's own code. In late 2026 it was reworked step by step:

- **From old code to a tested core.** The app moved from .NET 7 to .NET 10, and the logic that does not need Windows moved into its own library, [`Verbalize.Core`](Verbalize.Core), now covered by 292 unit tests. Along the way, bugs in the pitch slider, batch export, loading files, choosing voices and stopping the speech were fixed.
- **A UX audit against named principles.** The window was checked against nine principles based on Joe Natoli's work, each with a check that passes or fails. The findings, decisions and progress are in the [UI plan](docs/ui-plan.md). Six of its ten steps are built, including one Speak/Stop button, Undo after Clear, plain labels, and messages in the window instead of pop-ups. The plan notes the small gaps left in them. The other steps are paused while the app's direction is reconsidered.
- **A safety review.** The Azure key moved out of the code. XML files that contain document type definitions are refused, so a crafted file cannot hang the app or read other files. Only plain region names are accepted, so the key can only be sent to an Azure address.

## Placeholder voice for game dialogue

`verbalize` is a command-line tool built on the same core. It reads the dialogue of a game and makes one sound file for each line, with captions and lip-sync data. Use it to hear and time your scenes before the real recordings exist. It is meant for placeholders, not to replace voice actors.

It reads the strings file from [Yarn Spinner](https://www.yarnspinner.dev)'s **Export Strings as CSV**, or any CSV file with `id` and `text` columns, and optionally `character` and `locale`.

```sh
dotnet run --project Verbalize.Cli -- generate --input samples/Harbour-en.csv --input samples/Harbour-el.csv --out VO --srt --visemes
```

```
VO/en/harbour-mara-01.wav                      the sound, named the way Yarn Spinner looks for it
VO/captions/en/harbour-mara-01.srt             the captions, with --srt
VO/visemes/en/harbour-mara-01.visemes.json     the mouth shapes, with --visemes
VO/verbalize-manifest.json                     what each file was made from
```

- **It works without a key on Windows**, with the voices built into it. They are free but sound robotic. With an [Azure key](#setting-up-your-azure-key) it uses Azure's natural voices in many languages, and on macOS and Linux it needs one. `--provider windows` or `--provider azure` picks one yourself.
- **It makes only what changed.** Edit one line, run it again, and only that line is made again.
- **It keeps your recordings.** Replace a sound file with a real recording of the same name, and later runs leave it alone unless you add `--force`.
- **It shows the cost first.** `--dry-run` lists the lines and counts their characters without making anything.
- **Values the game fills in**, such as `{0}`, are not spoken, and the summary lists those lines.

In Yarn Spinner, set each language's assets folder to its own folder, such as `VO/en`. The captions and mouth shapes are kept out of it because Yarn Spinner takes any file with a line's name for its sound.

[Mouth shapes](docs/visemes.md) explains the lip-sync files and how to move a face with them in Unity.

### Choosing voices

Every language has a default voice, so this is optional. List the voices with `verbalize voices --locale el-GR`, then write a settings file and pass it with `--config verbalize.json`:

```json
{
  "voices": [
    { "character": "Mara", "locale": "en-US", "provider": "azure", "voice": "en-US-AriaNeural", "style": "cheerful" },
    { "character": "Tom", "provider": "azure", "voice": "en-US-GuyNeural", "rate": "-10%", "pitch": "-5%" },
    { "locale": "el-GR", "provider": "azure", "voice": "el-GR-NestorasNeural" }
  ],
  "paths": { "audio": "{locale}/{id}.wav" }
}
```

Each voice setting applies to the lines that match its character, language and provider, and the most particular one wins. A character's voice is used only for the languages it speaks, unless the setting names the language. The paths may use `{id}`, `{locale}` and `{character}`.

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

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). The app runs on Windows; building and testing also work on Linux and macOS. For the command-line tool on another system, use `linux-x64`, `osx-arm64` or `osx-x64` in the last command. On Linux, Azure's speech library also needs OpenSSL and ALSA.

```sh
dotnet build Verbalize.sln
dotnet test Verbalize.Core.Tests
dotnet run --project Verbalize.App   # Windows only
dotnet publish Verbalize.Cli --configuration Release --runtime win-x64 --output publish   # one file that needs nothing installed
```
