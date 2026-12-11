# Gumiko Transcribe

[![Tests](https://github.com/DaiCapra/gumiko-transcribe/actions/workflows/tests.yml/badge.svg?branch=master)](https://github.com/DaiCapra/gumiko-transcribe/actions/workflows/tests.yml)
[![Release](https://img.shields.io/github/v/release/DaiCapra/gumiko-transcribe?logo=github)](https://github.com/DaiCapra/gumiko-transcribe/releases/latest)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![Windows](https://img.shields.io/badge/platform-Windows-0078D4)](https://github.com/DaiCapra/gumiko-transcribe/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

A Windows app that types what you say when you press a hotkey. Everything runs on your computer.

![The models list](docs/models.png)

![Live text while recording](docs/voice.png)

## Features

- Hold a hotkey to record. Let go and the text is pasted where you're typing.
- Local speech models only. Nothing leaves your computer.
- Pick from Whisper, Parakeet, Canary, Cohere and Qwen models, with speed and accuracy scores.
- Fast on your GPU, with live text while you speak.

## Building

You need Windows 10 or later, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and an internet connection for the first build, which downloads the speech engine and the speech detector.

```sh
git clone https://github.com/DaiCapra/gumiko-transcribe.git
cd gumiko-transcribe
dotnet build GumikoTranscribe/GumikoTranscribe.csproj -c Release
```

The app is then at `GumikoTranscribe/bin/Release/net10.0-windows/GumikoTranscribe.exe`. Only one copy runs at a time, so close any installed copy first.
