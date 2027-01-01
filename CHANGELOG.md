# MIU AI PET · 更新日志 / Changelog

[简体中文](#zh) · [English](#en) · [Windows x64](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.9.2)

## [V0.9.2](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.9.2) · 2027-01-01

<a id="zh"></a>
## 简体中文

### 聊天和输入

- 在桌面小窗里写长草稿时，减少与隐藏的主窗口重复同步。滚动长对话时，优先排版靠近屏幕的消息，向上翻阅仍可查看早先的记录。
- 在普通聊天里说「给我写一段视频提示词」或「帮我设计海报」会留在当前对话。要交给 Codex，可点小窗菜单里的「转为任务草稿」，或使用 `/codex`、`/design`。

### 拖动和连点

- 拖动桌宠时，聊天小窗同步跟随。窗口移动按显示器在当前分辨率和色深下支持的刷新率单独调度，即使把动画限制在 30 或 60 FPS，拖动也能利用更高的刷新率。实际显示效果取决于 Windows 当前的刷新率和设备负载。
- 松手时按最后的指针位置落下，保留原有的靠边吸附。连续点击切换表情时，从当前姿势过渡到下一动作。

### 安装与升级

适用于 Windows 11 x64。安装版与便携版均未签名。请先备份资料并退出 MIU。安装版可原地升级。便携版请完整解压到新的可写目录，通过「备份与换机」迁移并核对资料。早期 V0.9.2 测试版与正式版版本号相同，需手动下载并重新安装，或使用新的便携目录。

<a id="en"></a>
## English

### Chat and typing

- Long drafts in the desktop bubble need fewer updates to the hidden main window. As you scroll, MIU prioritizes messages near the visible area. Scroll up to read earlier messages as usual.
- Requests such as “Write a video prompt” or “Design a poster” stay in regular chat. To start a Codex task, create a task draft from the bubble menu or use `/codex` or `/design`.

### Dragging and repeated clicks

- The chat bubble moves with MIU. Window movement now follows a separate timer based on the refresh rates supported at the current resolution and color depth. You can keep animations at 30 or 60 FPS while dragging on a faster display. Visible motion depends on your active Windows refresh rate and system load.
- MIU follows the last pointer position when you let go and still snaps to screen edges. Click several times in a row and each new reaction starts from the current pose.

### Installation and upgrades

Both Windows 11 x64 builds are unsigned. Back up your data and exit MIU. For an installed copy, run the installer to upgrade in place. For a portable copy, extract the ZIP into a new writable folder, transfer your data and verify it there. Earlier V0.9.2 test builds share this version number. Download the release manually and reinstall it or use a new portable folder.

---

## [V0.9.1](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.9.1) · 2027-01-01

<a id="zh-091"></a>
## 简体中文

### MIU 记住了什么？

- 在 **角色 → 记忆** 按目录阅读和编辑「记忆摘要」。在下方输入问题，点「查看引用」即可在本机核对命中的内容。打开「原始记录」可追溯来源、锁定或删除记录。
- 新档案默认开启日常学习和「记住：」保存。本地规则从新发送的文字里识别明确的习惯与偏好，不会批量回看旧聊天。自动保存后会提示，提示消失或重启后仍可在「变更记录」撤销。可在「学习与隐私」关闭学习，或针对当前会话暂停记忆引用。
- 新会话先带入简短的常用资料，再按问题查找相关段落。改进称呼、日常作息、项目、工具用途和偏好的匹配，以及改口后的更新。手动编辑和锁定的内容受到保护。自动识别可能遗漏细节，重要内容可以直接编辑确认。
- 「从 AI 导入」支持带小标题的长文和旧版 JSON。先预览、修改并勾选章节，再确认保存。重复内容和检测到的敏感内容会被过滤。使用在线模型时，消息与引用到的记忆可能发送给你配置的服务商。

### 换装和桌面互动

- **角色 → 外观工作室** 新增 6 种眼睛、6 种耳型和 9 套主题穿搭。可以单独挑选帽子、眼镜、围巾和披肩，给部件调色。拖动 MIU 再松手，耳尖和织物会随动作摆动。
- 修复「形态与动画」动作列表滚动和预览问题，补齐 22 种动作缩略图。48 个内置表情支持预览音效，聊天中的新表情保留发送时的造型，可导出透明图片和动图。
- 在 **设置 → 桌宠随机表情** 分别开关点击和待机反应，选择待机间隔和是否播放声音。

### 安装与升级

安装时在本机批量准备穿搭预览图。便携版在首次启动时准备缓存，未完成的部分会在后续启动时继续。首次准备可能需要一些时间。

适用于 Windows 11 x64，安装版与便携版均未签名。请先备份资料。安装版可原地升级。便携版请完整解压到新的可写目录，使用「备份与换机」迁移并核对资料。已使用早期 V0.9.1 测试版的用户须手动下载，版本号相同不会触发更新提示。

<a id="en-091"></a>
## English

### What does MIU remember?

- Open **Character → Memory** to browse and edit a summary by topic. Enter a question and select **Show matches** to preview the relevant text locally. Use **Saved records** to check the source of a memory, lock it or delete it.
- New profiles learn from daily chats and save messages beginning with “Remember:” by default. Local rules look for clear preferences in new messages only. A notice appears after an automatic save. You can undo it under **Changes** even after the notice disappears or MIU restarts. **Learning & privacy** lets you turn learning off or pause recall for a conversation.
- New conversations use a short profile and look up relevant passages as you ask questions. This release improves matching for names, routines, projects, tools and preferences, including changes of mind. Manual edits and locked entries have priority. If MIU misses a detail, you can edit the summary directly.
- **Import from AI** accepts summaries with headings and the previous JSON format. Review, edit and select sections before saving. MIU filters duplicates and detected sensitive details. When you use an online model, your configured provider may receive messages and relevant memories.

### Outfits and reactions

- In **Character → Appearance Studio**, mix nine outfits with six eye styles and six ear shapes. Recolor individual pieces and combine hats, glasses, scarves and capes. Watch the ears and fabric move as you drag MIU and let go.
- The animation list scrolls again and has previews for all 22 states. The 48 built-in stickers have sound effects in preview. New stickers in chat retain the look used when sent. Export still or animated stickers with transparency.
- **Settings → Random desktop stickers** lets you control click and idle reactions separately, set the idle interval and choose whether to play idle sounds.

### Installation and upgrades

The installer prepares outfit thumbnails in a batch on your PC. The portable build starts this work on first launch. MIU can resume unfinished work on later launches. Initial preparation may take a while.

Both Windows 11 x64 builds are unsigned. Back up your data first. For an installed copy, run the installer. For a portable copy, extract the whole ZIP into a new writable folder, transfer your data and check it there. If you used an earlier V0.9.1 test build, download these files manually. The version number has not changed.

---

## [V0.9.0](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.9.0) · 2026-12-29

<a id="zh-090"></a>
## 简体中文

### 在主窗口里为 MIU 换装

- 进入 **角色 → 外观工作室**。标签就在「形态与动画」右边。按 F11 可以在原窗口内放大预览，再按一次或按 Esc 返回。
- 简易模式提供珍珠白、冰晶、电影柔光和混搭。切换到专业模式后，可以单独调整外壳、面罩、猫耳、眼睛、灯带和阴影。拖动光照球改变光源方向，按住对比查看修改前的效果。
- 在 **专业模式 → 材质 → 外壳 → 基础色** 点「调色盘」。拖动色相条和色面就能试色，也可以输入 HEX 或 RGB。按 Esc 取消本次试色，点「确定」写入草稿。
- 想收藏方案就点「另存为」，想立即换装就点「应用外观」。两个模式共用一份草稿，退出程序前请保存。可以用 `.miuskin` 导入和导出外观。

### 实时 3D 与表情

- 桌宠、角色预览、云端观景舱、欢迎与换机场景、内置表情使用 Direct3D 11 实时绘制。转动角色可观察玻璃折射、耳缘色散、眼睛辉光和环境反射，拖动后松手会有惯性回弹。
- 在 **设置 → 渲染与画质** 调整画质、抗锯齿和目标帧率，也可选择在待机、Blender 繁忙或显存紧张时限帧。修复关闭实时 3D 后拉宽窗口会压扁角色的问题，静态预览保持原比例并居中。
- 新发出的内置表情会记录当时的外观。按已应用的外观与灯光导出透明 PNG、PNG 序列、APNG、动态 WebP 或 GIF，分辨率最高可选 4096 × 4096。GIF 只支持全透明和不透明。

### 安装与旧版资源

- 新装、重装和升级都能在「安装位置」输入路径或点「更改…」。支持中文、空格及跨盘。升级默认沿用原目录和自启选择，改安装位置不会迁移资料主目录。
- 升级成功后，安装器会按路径和 SHA-256 清理原版 `hd-frames.zip` 和 `atlas.png`。两者在 V0.8.2 共约 **732 MiB**，其中帧包包含 2,730 张 PNG。改过的文件和自己放进去的图片会保留。
- 从 V0.8.2 升级时，安装器先创建完整备份。成功切换后，若六份内置素材都与原版一致，会将这次自动备份转为兼容的换机格式，逐项校验保留的数据。校验或精简失败时保留完整备份。已有备份不变，升级时请预留临时空间。

### 升级前请看

先备份资料。安装版运行安装包即可。便携版请完整解压到新的可写目录，通过「备份与换机」迁移并核对资料，新副本不会清理旧目录。早期 V0.9.0 测试版需要手动下载本次文件，同版本号不会提示更新。

本版适用于 Windows 11 x64，未做代码签名。目标帧率是上限。高负载测试中未稳定达到 144 FPS，放大到 500% 时可按需降低画质。不同硬件的实际显示帧率及 24 / 72 小时连续运行仍待验证。

<a id="en-090"></a>
## English

### Change MIU’s look in the main window

- Open **Character → Appearance Studio**, next to Animation. Press F11 for a larger preview in the same window. Press F11 again or Esc to return.
- Start with Porcelain, Crystal, Cinema or Fusion in Simple mode. Switch to Pro to edit the shell, visor, ears, eyes, rim and shadow separately. Drag the lighting sphere to aim a light. Hold Compare to see the applied look.
- Open **Pro → Material → Shell → Base color → Palette**. Drag the hue strip and color field, pick a swatch or enter HEX or RGB values. Esc cancels the color change. Confirm keeps it in your draft.
- Use **Save as** to keep a preset or **Apply look** to dress your desktop pet. Both modes share one draft. Save before quitting. Import and export looks as `.miuskin` files.

### Real-time 3D and stickers

- Direct3D 11 now renders the desktop pet, character preview, observatory, welcome and transfer scenes, and built-in stickers in real time. Turn MIU to see glass refraction, color dispersion along the ears, eye glow and reflections. Release a drag to see MIU settle back into position.
- Choose quality, anti-aliasing and a frame limit in Settings. MIU can limit rendering when idle, when Blender is busy or when video memory runs low. With 3D off, resizing the window now keeps the still centered at its original aspect ratio.
- New built-in stickers in chat keep a record of the look used when sent. Export the applied look and lighting as a PNG, PNG sequence, APNG, animated WebP or GIF at up to 4096 × 4096. GIF supports only binary transparency.

### Installation and legacy files

- Type a folder or browse for one on a fresh install, reinstall or upgrade. Paths can contain spaces and Chinese characters. Upgrades keep the existing path and sign-in preference by default. Moving the app to another drive leaves your data folder in place.
- After a successful upgrade, the installer removes the original `hd-frames.zip` and `atlas.png` only if their paths and SHA-256 hashes match. Together they account for about **732 MiB** in V0.8.2, including 2,730 PNG frames. Modified copies and personal images stay in place.
- Upgrading from V0.8.2 creates a full backup first. After the switch, if all six built-in assets match the originals, the installer converts this new snapshot to the compatible transfer format and checks the retained files. It keeps the full backup if verification or conversion fails. Existing backups are untouched. Allow temporary disk space for the full copy.

### Before updating

Back up your data first. For installed copies, run the installer. For portable copies, extract the full ZIP into a new writable folder, transfer your data and verify it there. The old portable folder is left alone. If you used an earlier V0.9.0 test build, download these files manually. The version number has not changed.

Both Windows 11 x64 builds are unsigned. The frame setting is a limit. Testing under load did not sustain 144 FPS. Consider lowering quality at 500% zoom. Displayed frame rates on other hardware and continuous 24- and 72-hour runs remain unverified.

---

## [V0.8.2](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.8.2) · 2026-12-29

<a id="zh-082"></a>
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

<a id="en-082"></a>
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
