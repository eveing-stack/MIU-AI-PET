<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/hero-night.webp">
  <img src="assets/hero.webp" width="100%" alt="MIU AI PET · 住在桌面上的 AI 伙伴">
</picture>

<p align="center">
  <strong>简体中文</strong> · <a href="README.en.md">English</a> · <a href="https://github.com/eveing-stack/MIU-AI-PET/releases">版本</a> · <a href="https://github.com/eveing-stack/MIU-AI-PET/issues">反馈</a> · <a href="windows/README.md">源码与构建</a>
</p>

MIU 是一只住在桌面上的电子猫。点一下，和它聊聊刚冒出来的想法。你忙的时候，它就在一旁安静地打个盹。

**V0.9.2 · Windows 11 x64**　[下载安装包](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.2/MIU-AI-PET-V0.9.2-Setup-x64.exe) · [便携版 ZIP](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.2/MIU-AI-PET-V0.9.2-Portable-x64.zip) · [源码 ZIP](https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.2/MIU-AI-PET-V0.9.2-Windows-PublicSource.zip) · [更新说明与 SHA-256](https://github.com/eveing-stack/MIU-AI-PET/releases/tag/windows-v0.9.2)

**本次更新**　长对话里打字和滚动更流畅。带着聊天小窗拖动 MIU 时，窗口跟随速度独立于角色动画帧率。连续点击时，动作从当前姿势自然衔接。写视频提示词也能留在普通聊天里。[完整更新日志](CHANGELOG.md#zh)

升级前请备份资料。安装版可原地升级。便携版请完整解压到新目录，运行 `MIU-AI-PET.exe`，再通过「备份与换机」迁移资料。两个版本均未签名。可在「设置 → 关于」检查更新。

### 给 MIU 戴上耳机，或围上一条红围巾

打开 **角色 → 外观工作室**，在 **穿搭** 里试试蓝调耳机、绒羊暖铃或瑞狮迎春。9 套主题可以拆开混搭，还能从 6 种眼睛和 6 种耳型里挑选喜欢的组合。专业模式下，穿搭在 **造型** 里。

<img src="assets/appearance-studio-zh.png" width="100%" alt="MIU 外观工作室的基础色调色盘与实时预览，粉色外壳配蓝色猫耳">

在 **专业模式 → 材质 → 外壳 → 基础色** 打开调色盘。点「确定」保留试色，按 Esc 取消。点「另存为」收藏方案，点「应用外观」让桌宠换装。试着拖动再松手，看看耳朵和围巾怎样回到原位。

### 「我周末喜欢做什么？」

打开 **角色 → 记忆**，从目录跳到感兴趣的章节，点铅笔直接修改。下方的「查看引用」可以先试问一句，看看 MIU 会参考哪些内容。想追溯来源、锁定或删除一条记忆，点「原始记录」。

新档案默认开启「从日常聊天学习」和「自动保存以『记住：』开头的消息」。本地规则只分析新发送的文字。自动保存后会提示，重启后也能在「变更记录」撤销。可在「学习与隐私」调整。已有其他 AI 的记忆？点「从 AI 导入」，复制[通用模板](docs/memory-template-zh.txt)，粘贴对方写好的摘要，按章节核对后导入。

<img src="assets/memory-zh.png" width="100%" alt="MIU 记忆摘要示例，目录里有周末观鸟、吃饭习惯、学习英语和说话方式">

### 「一起看流星雨吧。」

从桌面气泡聊到主窗口。发图片和文档，选一句话复制，或一键复制整篇 Markdown 回复。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/chat-night.webp">
  <img src="assets/chat.webp" width="100%" alt="MIU 实机预览，聊天、会话列表和输入区的思考强度调节">
</picture>

### 会眨眼，也会犯困

点一下桌宠，看看 MIU 会做出什么表情。48 个内置表情都配有音效。进入 **设置 → 桌宠随机表情**，可分别控制点击和待机反应、待机间隔及待机音效。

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

使用在线模型时，消息、相关记忆和所选素材可能交由你配置的服务商处理。[提交反馈](https://github.com/eveing-stack/MIU-AI-PET/issues/new)时，请附上系统、版本和复现步骤，遮住 API 密钥、记忆、私人聊天与本地路径。

记忆页截图来自 Windows V0.9.1，其余画面为 Windows 版功能演示。示例资料和对话均为虚构。

<img src="assets/cast.webp" width="100%" alt="MIU 的六种表情，从眨眼到睡着">

<p align="center"><sub>MIU AI PET &nbsp;·&nbsp; Copyright © 2026–2027 EVEING</sub></p>
