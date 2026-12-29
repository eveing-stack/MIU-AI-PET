<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/hero-night.webp">
  <img src="assets/hero.webp" width="100%" alt="MIU AI PET · 住在桌面上的 AI 伙伴">
</picture>

<p align="center">
  <strong>简体中文</strong> · <a href="README.en.md">English</a> · <a href="https://github.com/eveing-stack/MIU-AI-PET/releases">版本</a> · <a href="https://github.com/eveing-stack/MIU-AI-PET/issues">反馈</a> · <a href="windows/README.md">源码与构建</a>
</p>

MIU 是一只住在桌面上的电子猫。点一下，和它聊聊刚冒出来的想法。你忙的时候，它就在一旁安静地打个盹。

**V0.9.0 · Windows 11 x64**　[下载安装包](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.0/MIU-AI-PET-V0.9.0-Setup-x64.exe) · [便携版 ZIP](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.0/MIU-AI-PET-V0.9.0-Portable-x64.zip) · [源码 ZIP](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.0/MIU-AI-PET-V0.9.0-Windows-PublicSource.zip) · [更新说明与 SHA-256](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.9.0)

**本次更新**　MIU 的桌宠、观景舱和内置表情用 Direct3D 11 实时绘制。新版可直接在主窗口换装，支持自选安装位置，并修复关闭 3D 后预览拉伸变形的问题。[完整更新日志](CHANGELOG.md#zh)

升级前请先备份。安装版可原地升级或更改目录，成功后会清理校验通过的旧帧包和图集。便携版请完整解压到新目录，运行 `MIU-AI-PET.exe`，再迁移资料。两个版本均未签名，可在「设置 → 关于」检查更新。

### 给 MIU 换一身颜色

打开 **角色 → 外观工作室**，就在「形态与动画」右边。先选珍珠白、冰晶、电影柔光或混搭，再进入 **专业模式 → 材质 → 外壳 → 基础色**，点「调色盘」。拖动色面时，左侧的 MIU 会跟着变色。

<img src="assets/appearance-studio-zh.png" width="100%" alt="MIU 外观工作室的基础色调色盘与实时预览，粉色外壳配蓝色猫耳">

点「确定」保留试色，按 Esc 取消。用「另存为」收藏方案，点「应用外观」让桌宠换装。还能把当前外观的表情导出为透明图片或动图。

### 「记住：我喜欢简短的回答，最好带一个例子。」

新档案会自动保存以「记住：」开头的消息。打开 **角色 → 记忆**，就能找到刚才那一句。你可以查看来源和保存时间，也可以修改、锁定或删除它。

已经在用其他 AI？点 **从 AI 导入**，复制模板给它，再把回复粘回来。你可以逐条选择要带给 MIU 的记忆。

<img src="assets/memory-zh.png" width="100%" alt="MIU 记忆页，展示五条示例记忆、来源、置顶和锁定状态">

### 「一起看流星雨吧。」

从桌面气泡聊到主窗口。发图片和文档，选一句话复制，或一键复制整篇 Markdown 回复。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/chat-night.webp">
  <img src="assets/chat.webp" width="100%" alt="MIU 实机预览，聊天、会话列表和输入区的思考强度调节">
</picture>

### 会眨眼，也会犯困

MIU 思考时眼睛会亮起来，十分钟没互动就会睡着。还可以把眨眼的表情当贴纸发出去。

<img src="assets/role.webp" width="100%" alt="角色预览和表情贴纸窗口，展示云端观景舱、动作和贴纸收藏">

### 把流星划过的那一帧留下来

沿着缩略图和音频波形拖选片段，跟着播放线找到想要的瞬间，再导出画面、音频或字幕。

<img src="assets/studio.webp" width="100%" alt="深色模式下的视频与音频工作台，时间线与导出的流星雨分镜">

### Windows 源码

[浏览代码](windows/src) · [本地构建与验证](windows/README.md) · [非商业源码许可](LICENSE)

**源码公开，仅限非商业用途。** 你可以学习、使用、修改和分享。分享原版或修改版时，请保留 EVEING 署名，随附完整许可，提供所分享版本的完整对应源码，并沿用相同的非商业条款。

MIU 角色、品牌、美术和视听素材保留权利。第三方组件遵循[各自的许可](windows/THIRD-PARTY-NOTICES.txt)。

### 发布与反馈

当前支持 **Windows 11 x64**。macOS（Apple Silicon）和 Android 版正在规划中。可在仓库右上角选择 **Watch → Custom → Releases** 订阅发布通知。

使用在线模型时，发送的消息和所选素材可能交由你配置的服务商处理。[提交反馈](https://github.com/eveing-stack/MIU-AI-PET/issues/new)时，请附上系统、版本和复现步骤，遮住 API 密钥、私人聊天与本地路径。

界面截图来自 Windows 开发版，对话为演示内容。

<img src="assets/cast.webp" width="100%" alt="MIU 的六种表情，从眨眼到睡着">

<p align="center"><sub>MIU AI PET &nbsp;·&nbsp; Copyright © 2026 EVEING</sub></p>
