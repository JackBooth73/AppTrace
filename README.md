# 溯净 AppTrace

**当前版本：v0.1 测试版（Pre-release）**

本版本处于测试阶段。涉及卸载、注册表和文件清理的操作请先备份重要数据，并优先在测试环境中验证。

溯净是一款 Windows 桌面应用，用于查看应用来源、分析文件与目录占用，并辅助卸载和检查残留。项目使用 C#、Windows Forms 和 .NET Framework 4.8。

## Windows x64 下载

[下载 v0.1 测试版（Windows x64 ZIP）](https://github.com/JackBooth73/AppTrace/releases/download/v0.1/AppTrace-v0.1-win-x64.zip)

解压后运行 `溯净.exe`，并将 `溯净.exe.config` 保留在同一目录。需要 Windows x64 和 .NET Framework 4.8。

## 功能

- 拖入应用、安装包或目录，查看来源线索和相关路径。
- 浏览已安装应用，查看卸载信息和残留建议。
- 分析磁盘与文件夹占用，查看启动项和文件占用进程。
- 提供清理确认、路径保护、注册表备份和操作记录。
- 支持深浅主题、字体缩放和便携设置。

## 构建

在 Windows 上安装 .NET SDK 10 和 .NET Framework 4.8 Developer Pack，然后在仓库根目录执行

```powershell
dotnet build "溯净_.csproj" -c Release
```

构建产物位于 `bin/Release/net48/`。运行时请保留同目录的 `溯净.exe.config`。

## 安全检查

使用 Windows PowerShell 5.1 执行以下脚本。脚本会在系统临时目录创建测试数据，验证路径保护、目录联接、注册表范围及命令解析。

```powershell
powershell -NoProfile -File .\tests\SafetyChecks.ps1 -AssemblyPath .\bin\Release\net48\溯净.exe
```

脚本会保留临时测试目录供检查。请在隔离的 Windows 测试环境验证管理员操作、真实卸载和系统服务变更。

## 使用注意

清理和卸载可能影响用户数据及系统配置。执行前请核对清单并备份重要数据。来源和残留判断依赖可获取的证据，目录中也可能包含个人文件。

## 许可

源代码采用 MIT 许可证。仓库中的 `Assets/` 和 `app.ico` 属于随项目提供的美术素材，具体权属及再利用许可尚未核实，详见 `ASSET-NOTICE.md`。
