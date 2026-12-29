<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/hero-en-night.webp">
  <img src="assets/hero-en.webp" width="100%" alt="MIU AI PET · Your desktop AI companion">
</picture>

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong> · <a href="https://github.com/eveing-stack/MIU-AI-PET/releases">Releases</a> · <a href="https://github.com/eveing-stack/MIU-AI-PET/issues">Feedback</a> · <a href="windows/README.md">Source &amp; build</a>
</p>

MIU is a little digital cat that lives on your desktop. Click to talk through an idea. When you get back to work, MIU settles in for a nap.

**V0.9.0 · Windows 11 x64** · [Download installer](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.0/MIU-AI-PET-V0.9.0-Setup-x64.exe) · [Portable ZIP](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.0/MIU-AI-PET-V0.9.0-Portable-x64.zip) · [Source ZIP](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.0/MIU-AI-PET-V0.9.0-Windows-PublicSource.zip) · [Release notes and SHA-256](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.9.0)

**What’s new**　Direct3D 11 renders MIU, the observatory and built-in stickers in real time. Edit MIU’s look in the main window, choose an install folder and resize static previews without stretching the image. [Full changelog](CHANGELOG.md#en)

Back up before updating. The installer can upgrade in place or move to another folder. It removes verified legacy frames and the atlas after a successful upgrade. For portable use, extract the entire ZIP into a new folder, run `MIU-AI-PET.exe` and transfer your data. Both builds are unsigned. Check for updates in **Settings → About**.

### Try a new look

Open **Character → Appearance Studio** next to Animation. Start with Porcelain, Crystal, Cinema or Fusion, then choose **Pro → Material → Shell → Base color → Palette**. Drag in the color field to see the new finish on MIU.

<img src="assets/appearance-studio-en.png" width="100%" alt="MIU Appearance Studio with the material editor, shell color controls and four presets in dark mode">

Confirm the color or press Esc to cancel. Choose **Save as** to keep a preset or **Apply look** to use it on the desktop. Export stickers with the applied look as transparent stills or animations.

### “Remember: I prefer short answers with an example.”

New profiles automatically save messages that begin with “Remember:”. Open **Character → Memory** to see the entry, its source and the time you saved it. Edit, lock or delete it whenever you like.

Already use another assistant? Choose **Import from AI**, copy the template into your other chat, then paste the reply back into MIU. Pick the memories you want to keep.

<img src="assets/memory-en.png" width="100%" alt="MIU Memory in dark mode showing five sample entries, sources, pins and locks">

### “Let’s watch the meteor shower.”

Start a conversation in a floating bubble and pick it up in the main window. Add an image or a document, then copy a sentence or the full reply in Markdown.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/chat-en-night.webp">
  <img src="assets/chat-en.webp" width="100%" alt="Chat in MIU for Windows with the conversation list and reasoning level selector">
</picture>

### A wink, a smile, a little nap

MIU lights up while thinking and dozes off after ten quiet minutes. Send a favorite expression as a sticker.

<img src="assets/role-en.webp" width="100%" alt="Live character preview and sticker collection in the Windows app">

### Keep the frame where the sky lights up

Video thumbnails and audio waveforms share one timeline. Drag to select a range, follow the playhead, then export frames, audio or subtitles.

<img src="assets/studio-en.webp" width="100%" alt="Media Studio showing the meteor shower, synced timeline and extracted frames">

### Windows source

[Browse the code](windows/src) · [Build and verify locally](windows/README.md) · [Noncommercial source license](LICENSE)

**Source available for noncommercial use only.** You may study, use, modify and share the code. When sharing an original or modified version, retain EVEING attribution, include the full license, supply the complete corresponding source for that version and keep the same noncommercial terms.

Rights to the MIU character, branding, artwork and audiovisual assets are reserved. [Third-party components](windows/THIRD-PARTY-NOTICES.txt) retain their own licenses.

### Releases and feedback

MIU is available for **Windows 11 x64**. macOS (Apple Silicon) and Android versions are planned. Choose **Watch → Custom → Releases** to get release notifications.

With an online model, your chosen provider may receive your messages and selected files. When [reporting an issue](https://github.com/eveing-stack/MIU-AI-PET/issues/new), include your operating system, app version and steps to reproduce. Hide API keys, private conversations and local paths before sharing screenshots.

Screenshots show the Windows development build with sample chats.

<img src="assets/cast.webp" width="100%" alt="Six MIU expressions, from a wink to a nap">

<p align="center"><sub>MIU AI PET &nbsp;·&nbsp; Copyright © 2026 EVEING</sub></p>
