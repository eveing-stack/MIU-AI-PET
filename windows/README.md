# MIU AI PET · Windows V0.9.2

[简体中文](#zh) · [English](#en) · [LICENSE](../LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.txt)

<a id="zh"></a>
## 在 Windows 上构建

这是 V0.9.2 的 Windows 程序源码。开发构建复用 V0.9.1 的原生启动器，应用版本以 DLL 和 version.json 为准。仅限非商业用途。分享时须保留 EVEING 署名和完整许可，提供该版本的完整对应源码，并沿用相同条款。角色、品牌和视听素材保留权利。详见[非商业源码许可](../LICENSE)。

1. 准备 Windows 11 x64 和 64 位 PowerShell 7.6 或更高版本。
2. 获取完整仓库，并单独下载[官方 V0.9.1 便携包][portable]。将原始 ZIP 放入“下载”文件夹，无须解压。
3. 从仓库根目录运行下方命令。输出目录须为新目录。再次编译时可传入 `-Output .\windows\build-2`。

```powershell
$zip = Join-Path $HOME 'Downloads/MIU-AI-PET-V0.9.1-Portable-x64.zip'
pwsh -NoProfile -File .\windows\Build.ps1 -PortableZip $zip
```

程序位于 `windows/build/app/MIU-AI-PET.exe`。如需查看程序自检结果，先运行下方的[自检命令](#check)。构建过程不需要 API 密钥，不会安装程序或设置开机启动。

**构建过程**　脚本先校验便携包，再从中读取运行库、启动器、配套素材和预编译渲染器。脚本从原应用 DLL 读取两组片名字形，从便携包读取静态待机图，在工作副本中补齐这些资源，再用仓库中的 C#、工作室 XAML 和其他界面资源重新编译 `MIU-AI-PET.dll`。修改源码后请使用新的输出目录重建。

**重编译 3D 渲染器**　要启用 V0.9.2 的实时头像帧复用，请使用下面的 `-RebuildRenderer`。默认开发构建沿用 V0.9.1 渲染器，头像会走兼容路径。安装 Visual Studio 的“使用 C++ 的桌面开发”工具和包含 `fxc.exe` 的 Windows SDK，然后运行下面的命令。若工具无法自动定位，可追加 `-VS` 并指定 Visual Studio 的安装根目录。

```powershell
pwsh -NoProfile -File .\windows\Build.ps1 -PortableZip $zip -RebuildRenderer -Output .\windows\build-native
```

**表情编码器**　默认构建使用便携包里的 `MIU.WebP.dll`。如需单独编译，把 [libwebp v1.6.0 源码](https://github.com/webmproject/libwebp/archive/refs/tags/v1.6.0.tar.gz) 保存为 `windows/scripts/libwebp-1.6.0.tar.gz`，运行 `windows/scripts/Build-WebP.ps1`。该脚本校验 SHA-512，使用上述 C++ 工具，将 DLL 写入 `windows/assets/webp`。可将它复制到本地开发输出的 `app/assets/webp` 下验证。

**发布范围**　这是本地开发构建。仓库不包含角色原画、音频文件、字体、已编译程序或私人打包环境。要分享修改版，请先替换权利保留的素材或另行取得授权。原有 `scripts/Build.ps1`、`scripts/Build-Living328.ps1`、工程文件和安装器源码供查阅，直接使用这些打包流程还需要原版素材及构建工具。请从上面的 `windows/Build.ps1` 开始。

<a id="en"></a>
## Build on Windows

This is the Windows V0.9.2 application source. Local builds reuse the V0.9.1 native launcher. Check the DLL and version.json for the app version. Use it only for noncommercial purposes. When sharing, preserve EVEING attribution, include the full license, provide the complete corresponding source for your version and keep the same terms. Character, brand and audiovisual rights are reserved. Read the [license](../LICENSE).

1. Use Windows 11 x64 with 64-bit PowerShell 7.6 or later.
2. Get the full repository and download the [official V0.9.1 portable ZIP][portable] separately. Keep the original ZIP in Downloads.
3. Run the first PowerShell block above from the repository root. The output directory must be new. Use `-Output .\windows\build-2` for another build.

The executable is `windows/build/app/MIU-AI-PET.exe`. Building requires no API key and does not install the program or enable startup.

The script checks the ZIP digest and uses its runtime, launcher, reserved media and prebuilt renderer. It reads two fixed title outlines from the original application DLL and the idle still from the portable assets. It restores these in a working copy and compiles a new `MIU-AI-PET.dll` from the C# and UI sources in this checkout.

Use `-RebuildRenderer` to enable the shared desktop frame for live portraits in V0.9.2. The default development build uses the V0.9.1 renderer and its compatibility path. To compile the native 3D renderer, install Visual Studio Desktop development with C++ and a Windows SDK containing `fxc.exe`. Run the second PowerShell block above. If discovery fails, add `-VS` with the Visual Studio installation root.

The default build uses the portable `MIU.WebP.dll`. To rebuild it separately, save the [libwebp v1.6.0 tarball](https://github.com/webmproject/libwebp/archive/refs/tags/v1.6.0.tar.gz) as `windows/scripts/libwebp-1.6.0.tar.gz` and run `windows/scripts/Build-WebP.ps1`. It checks SHA-512 and uses the same C++ toolchain. Copy the DLL from `windows/assets/webp` to `app/assets/webp` in your local build to test it.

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

### 拖动回归检查 / Drag regression check

```powershell
pwsh -NoProfile -File .\windows\tests\Test-Drag091.ps1 -App .\windows\build\app
```

V0.9.2 已同步内置拖动测试。 `RealtimePet.Motion` 用正值表示耳尖向右倾。上面的独立测试直接检查已编译的 DLL，覆盖 60 Hz、144 Hz 下的左右拖动、耳尖反应、松手回弹与减少动效。预期四组 `ok` 均为 `True`。这是运动数值检查，不测量硬件帧率。

The built-in drag test now follows the same convention. In V0.9.2, `RealtimePet.Motion` uses positive roll when the ears tip right. This separate check runs against the built DLL. It tests both directions, ear response, settling and reduced motion at simulated 60 and 144 Hz. Expect four `True` results for `ok`. It does not measure display performance.

## 目录 / Source map

| 路径 / Path | 内容 / Contents |
| --- | --- |
| [src/Core](src/Core) | 记忆摘要、导入与检索 / Memory summaries, import and retrieval |
| [src/UI](src/UI) · [src/Chat](src/Chat) | WPF 界面与聊天 / WPF interface and chat |
| [src/Companion](src/Companion) · [src/Rendering](src/Rendering) | 桌面宠物、Direct3D 和着色器 / Desktop pet, Direct3D and shaders |
| [src/Appearance](src/Appearance) · [src/Stickers](src/Stickers) | 外观工作室与表情导出 / Appearance Studio and sticker export |
| [src/Multimodal](src/Multimodal) · [src/Vision](src/Vision) | 附件与视觉 / Attachments and vision |
| [src/Tests](src/Tests) · [tests](tests) | 内置检查与测试 / Built-in checks and tests |
| [installer](installer) · [scripts](scripts) | 安装器和工具 / Installer and tooling |

**V0.9.1 portable ZIP · SHA-256**

```text
1189803f1aa23dec2216086e6ed2605ae55aa52847f6e8865fc6eba36f6e27f7
```

[portable]: https://github.com/eveing-stack/MIU-AI-PET/releases/download/windows-v0.9.1/MIU-AI-PET-V0.9.1-Portable-x64.zip
