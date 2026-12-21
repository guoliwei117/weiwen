# 微温 Weiwen

微温是一个 Windows 桌面学习搭子。看课或读文章时，它会跟着你阅读，等到适合停下来的时候，冒出一个问题。按住气泡，把刚学到的内容讲给它听。

![微温的气泡冒出过程](微温/preview/微温-气泡冒出过程.png)

## 第一次体验

1. 在 Windows 10 或 11 x64 上，下载并运行 [微温.exe](微温/微温.exe)。需要 .NET Framework 4.8。
2. 右键点击微温，选择「试一题」。这个模式使用内置问题，无需 API 密钥。
3. 想一起看课时，双击微温的脑袋开始共读。再次双击即可让它休眠。

默认使用本机文字识别。按住气泡会启用麦克风，在本机判断音量。启用云端功能后，课程文字或截图可能发送给配置的服务。处理私人内容前请先让微温休眠。

[完整使用说明](微温/使用说明.md) · [热力变化](微温/preview/微温-热力变化.png) · [睡眠状态](微温/preview/微温-睡眠鼻涕泡.png)

使用说明中提到的演示视频未随仓库发布。

## 从源码构建

准备 PowerShell 7、Visual Studio 的 Roslyn 编译器、.NET Framework 4.8 开发人员包和 Windows SDK。物理效果对比还需要 MSVC x64 C++ 工具。以下命令分别从仓库根目录执行。

| 项目 | 命令 |
| --- | --- |
| [微温主程序与测试](微温/) | `pwsh -File ./微温/build.ps1 -Test` |
| [悬空下垂预览](微温-悬空下垂预览/) | `pwsh -File ./微温-悬空下垂预览/build.ps1` |

[物理效果对比](微温-物理效果对比/预览说明.md) 提供 Jello Physics 和 XPBD 两种模拟方式。运行以下命令生成「试玩」目录，启动其中的微温双版预览程序，并保留同目录的 DLL。

```powershell
Set-Location ./微温-物理效果对比
New-Item -ItemType Directory -Force -Path build | Out-Null
./package.ps1
```

第三方许可见 [Jello Physics 许可](微温/licenses/Jello-Physics.txt) 和 [物理对比依赖目录](微温-物理效果对比/vendor/)。
