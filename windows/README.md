# MIU AI PET · Windows V0.8.2

[简体中文](#zh) · [English](#en) · [LICENSE](../LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.txt)

<a id="zh"></a>
## 在 Windows 上构建

这是 V0.8.2 的 Windows 程序源码。仅限非商业用途。分享时须保留 EVEING 署名和完整许可，提供该版本的完整对应源码，并沿用相同条款。角色、品牌和视听素材保留权利。详见[非商业源码许可](../LICENSE)。

1. 准备 Windows 11 x64 和 64 位 PowerShell 7.6 或更高版本。
2. 获取完整仓库，并单独下载[官方 V0.8.2 便携包][portable]。将原始 ZIP 放入“下载”文件夹，无须解压。
3. 从仓库根目录运行下方命令。输出目录须为新目录。再次编译时可传入 `-Output .\windows\build-2`。

```powershell
$zip = Join-Path $HOME 'Downloads/MIU-AI-PET-V0.8.2-Portable-x64.zip'
pwsh -NoProfile -File .\windows\Build.ps1 -PortableZip $zip
```

程序位于 `windows/build/app/MIU-AI-PET.exe`。如需查看程序自检结果，先运行下方的[自检命令](#check)。构建过程不需要 API 密钥，不会安装程序或设置开机启动。

**构建过程**　脚本先校验便携包，再从中读取运行库、启动器、配套素材和预编译渲染器。原应用 DLL 仅用于读取表情图和两组片名字形。脚本将它们补入工作副本，并用仓库中的 C# 源码和界面资源重新编译 `MIU-AI-PET.dll`。修改源码后请使用新的输出目录重建。

**重编译 3D 渲染器**　安装 Visual Studio 的“使用 C++ 的桌面开发”工具和包含 `fxc.exe` 的 Windows SDK，然后运行下面的命令。若工具无法自动定位，可追加 `-VS` 并指定 Visual Studio 的安装根目录。

```powershell
pwsh -NoProfile -File .\windows\Build.ps1 -PortableZip $zip -RebuildRenderer -Output .\windows\build-native
```

**发布范围**　这是本地开发构建。仓库不包含角色原画、音频文件、字体、已编译程序或私人打包环境。要分享修改版，请先替换权利保留的素材或另行取得授权。原有 `scripts/Build.ps1`、`scripts/Build-Living328.ps1`、工程文件和安装器源码供查阅，直接使用这些打包流程还需要原版素材及构建工具。请从上面的 `windows/Build.ps1` 开始。

<a id="en"></a>
## Build on Windows

This is the Windows V0.8.2 application source. Use it only for noncommercial purposes. When sharing, preserve EVEING attribution, include the full license, provide the complete corresponding source for your version and keep the same terms. Character, brand and audiovisual rights are reserved. Read the [license](../LICENSE).

1. Use Windows 11 x64 with 64-bit PowerShell 7.6 or later.
2. Get the full repository and download the [official V0.8.2 portable ZIP][portable] separately. Keep the original ZIP in Downloads.
3. Run the first PowerShell block above from the repository root. The output directory must be new. Use `-Output .\windows\build-2` for another build.

The executable is `windows/build/app/MIU-AI-PET.exe`. Building requires no API key and does not install the program or enable startup.

The script checks the ZIP digest and uses its runtime, launcher, reserved media and prebuilt renderer. It reads only the expression sheet and two fixed title outlines from the original application DLL. It restores those resources in a working copy and compiles a new `MIU-AI-PET.dll` from the C# and UI sources in this checkout.

To compile the native 3D renderer as well, install Visual Studio Desktop development with C++ and a Windows SDK containing `fxc.exe`. Run the second PowerShell block above. If discovery fails, add `-VS` with the Visual Studio installation root.

This is a local development build. Reserved media, fonts, prebuilt programs and the private packaging environment are excluded. Replace reserved assets or obtain separate permission before sharing modified builds. The project file, installer sources and original packaging scripts under `scripts/` document the distribution build and require additional assets and tooling. Use `windows/Build.ps1` for this checkout.

<a id="check"></a>
## 本地自检 / Local self-test

```powershell
$app = Resolve-Path .\windows\build\app\MIU-AI-PET.exe
$report = Join-Path $env:TEMP ("miu-self-" + [guid]::NewGuid())
& $app --self-test $report | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Self-test failed. See $report" }
Get-Content -LiteralPath (Join-Path $report 'self.json')
```

预期结果为 `"ok": true`。自检使用临时目录，请勿将测试输出或个人配置提交到仓库。

Expect `"ok": true`. The self-test uses a temporary directory. Keep test outputs and personal settings out of Git.

## 目录 / Source map

| 路径 / Path | 内容 / Contents |
| --- | --- |
| [src/UI](src/UI) · [src/Chat](src/Chat) | WPF 界面与聊天 / WPF interface and chat |
| [src/Companion](src/Companion) · [src/Rendering](src/Rendering) | 桌面宠物、Direct3D 和着色器 / Desktop pet, Direct3D and shaders |
| [src/Multimodal](src/Multimodal) · [src/Vision](src/Vision) | 附件与视觉 / Attachments and vision |
| [src/Tests](src/Tests) · [tests](tests) | 内置检查与测试 / Built-in checks and tests |
| [installer](installer) · [scripts](scripts) | 安装器和工具 / Installer and tooling |

**V0.8.2 portable ZIP · SHA-256**

```text
e9a27704e98d2f68f90b4a7a4ebd33a9333af15213cdd97b5fe1057239020b79
```

[portable]: https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.8.2/MIU-AI-PET-V0.8.2-Portable-x64.zip
