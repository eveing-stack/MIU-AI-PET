# MIU AI PET · 更新日志 / Changelog

[简体中文](#zh) · [English](#en) · [Windows x64](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.8.2)

## [V0.8.2](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.8.2) · 2026-12-29

<a id="zh"></a>
## 简体中文

### 记忆和人设

- 现在可以在 **角色 → 记忆** 查看 MIU 记住的每件事、来源和保存时间。搜索或编辑一条记忆，把常用内容置顶，锁定后可以防止误改。来源不明的旧记录会标为「早期记录」。
- 新档案默认保存以「记住：」或「Remember:」开头的消息。试试发一句「记住：我喜欢简短的回答，最好带一个例子」。想自己挑选时，可以关掉这个开关，右键消息选择「让 MIU 记住这句话」。点错了可以立即撤销。
- 选择 **从 AI 导入**，复制内置模板给你常用的 AI。把回复粘回 MIU，逐条勾选要保留的记忆，并决定是否追加人设。长系统提示词可以展开编辑，调整窗口大小时保留选区。

### 对话与桌面气泡

- 可引用、收藏、编辑后重发，也能跨会话搜索正文。每个会话单独保留草稿，等回复时可以继续写下一条。中断后可继续生成，超时后可重试原消息。
- 粘贴图片后立即预览，拖动调整多张图的发送顺序。打开大图后可用滚轮缩放、拖动画面、按方向键切换，也能复制或另存原图。
- 气泡从靠近 MIU 的一侧展开，收起途中重新打开会从当前位置继续。新增连续点击反应、拖动回弹、睡醒动作和独立互动音量。靠近和拖动时保持安静。

### 备份与换机

- 在 **设置 → 备份与换机** 导出一个 `.miu` 文件。把文件复制到新电脑，拖进主窗口即可预览。默认合并资料，也可只导入记忆。恢复前自动备份，失败时回滚。仍可导入旧版 ZIP。
- 可在备份历史中查看、恢复或删除备份。**数据与存储** 显示分类占用，资料位置的第一项改为「资料主目录」。

### 模型与界面修复

- 模型页显示连接结果和耗时，支持测试图片理解、搜索和收藏模型。达到本机预算上限后，主窗口和气泡都能直接打开 **用量与预算**。
- 修复矮窗口误触退出、记忆编辑区折叠和搜索栏被挤掉的问题。窄窗中的人格数值、英文提示和日志说明保持可读。英文版区分本地文件页和文件操作，补全五处读屏名称。
- 遇到损坏或不支持的媒体文件时，会给出简短提示，可继续打开其他文件。

### 升级须知

请先备份现有资料。安装版可直接运行安装包。便携版请完整解压到新的可写目录。两种版本均未做 Windows 代码签名。使用早期 V0.8.2 测试版时，请手动下载本次发布的文件，同版本不会触发升级提示。

**换机提醒**　`.miu` 文件未加密，可能包含私人对话和附件，请妥善保管。外部引用的文件要另行复制。API 密钥和未发送的草稿不会随包迁移，请在新电脑重新填写密钥。

已手动关闭「记住：」自动保存的档案，会保留原来的选择。

---

<a id="en"></a>
## English

### Memory and profile

- Open **Character → Memory** to see what MIU remembers, when it was saved and where it came from. Search, edit, pin or lock an entry. Older entries without a known source are marked as earlier records.
- New profiles save messages starting with “Remember:” or “记住：” by default. Try “Remember: I prefer short answers with an example.” You can turn this off, save individual messages from the right-click menu in either chat window, and undo a save.
- Choose **Import from AI**, give the built-in template to your usual assistant, then paste the reply into MIU. Review each memory and decide whether to append profile text. The expanded system prompt editor keeps your selection when you resize the window.

### Chat and desktop bubble

- Quote or favorite a message, edit and resend it, or search message text across conversations. Drafts stay with each chat. Write the next message while waiting, resume an interrupted reply or retry a timed-out request.
- Preview pasted images and drag to reorder them. In the image viewer, use the wheel to zoom, drag to pan, use the arrow keys to switch images, or copy and save originals.
- The bubble opens from the side closest to MIU. Reopen it mid-close and it continues from its current size and opacity. MIU now reacts to repeated clicks, springs back after a drag and wakes up with a new animation. Interaction volume is separate. Hovering and dragging stay silent.

### Backups and moving to a new PC

- Export a `.miu` file from **Settings → Backup & transfer**. Copy it to the new PC and drop it into the main window to preview the contents. Merge is the default. You can also import just your memories. MIU backs up your current data before restoring and rolls back if the restore fails. Older ZIP backups are still supported.
- View, restore and delete backups in one place. **Storage** shows disk usage by category. The first location is now called **Main data folder**.

### Models and fixes

- Check connection status and latency, test image understanding, search the catalog and save favorite models. When you reach a local limit, open **Settings → Usage** directly from either chat window.
- Fixed accidental clicks on Quit in short windows. Memory editing, search, placeholder text, personality values and log hints fit compact layouts. **Local files** and **File actions** now have distinct names. Five screen reader labels now use English.
- Damaged or unsupported media shows a short message. You can open another file immediately.

### Before updating

Back up your data first. Run the installer for an installed copy, or extract the entire portable ZIP to a new writable folder. Neither Windows build is code-signed. If you already have a preview labeled V0.8.2, download this release manually. The updater only offers higher version numbers.

**Moving PCs**　The `.miu` file is unencrypted and may contain personal conversations and attachments. Keep it private. Copy externally linked files separately. API keys and unsent drafts stay on the original PC. Enter your API key on the new PC.

If you turned off automatic saving for “Remember:” messages, MIU keeps that setting.

---

## 历史版本 / Earlier releases

[V0.8.1](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.8.1) · [V0.8.0](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.8.0)
