# 塔什干双版本构建

在 Rider 打开 `TashkentSpire2.Impl.sln` 并执行 **Build Solution**，或在项目根目录运行：

```powershell
dotnet build TashkentSpire2.Impl.sln -c Release
```

每次构建生成一个可直接安装的目录。Release 成品为 `.artifacts/Release/TashkentSpire2/`，Debug 成品为 `.artifacts/Debug/TashkentSpire2/`。将整个目录作为同一份内容分发。玩家在两个受支持的游戏版本之间切换时可以继续使用同一个安装目录。

| 包内文件 | 0.111 系列 | 0.115 系列 |
| --- | --- | --- |
| `mod_manifest.json`、`TashkentSpire2.dll` | 官方清单和启动入口 | 同一清单和入口 |
| `TashkentSpire2.111.dll` | 启动器读取游戏版本后加载并向 ModManager 登记 | — |
| `TashkentSpire2.Impl.dll` | — | 由官方 `extra_dlls` 加载和登记 |
| `TashkentSpire2.pck` | 官方加载完整底包 | 官方先加载同一底包 |
| `TashkentSpire2.115.pck` | — | 官方通过 `extra_pcks` 叠加本次构建的差异包 |

清单的最低游戏版本为 `0.111.0`。启动器读取游戏已解析的版本号，只接受 0.111 和 0.115 系列。0.111 没有额外 DLL 的声明式加载接口，因此旧版入口需要按固定文件名加载随包 DLL。0.115 入口只初始化官方已登记的实现。0.115 运行时使用官方加载接口，工坊对含旧版 DLL 加载代码的整个上传包仍可能单独审核。

两个实现分别从 `branch_tashkent_0.111.0` 的最新提交和当前工作区编译。Godot 从旧版源码导出完整底包，然后根据这个底包从当前工作区导出差异 PCK。不同构建的文件应整套替换。工坊上传器需要包含表中全部六个文件；只收集根目录同名 DLL、PCK 和 JSON 的上传方式会漏掉三个文件。

## 部署

默认 Build 将同一套六个文件安装到当前游戏的 `mods/TashkentSpire2/`，会清理早期 `bin/g*/` 布局中已知的旧产物。以下命令也可用于打包或安装：

```powershell
# 仅打包
dotnet build TashkentSpire2.Impl.sln -c Release -p:DeployBundle=false

# 将现有成品安装到另一套受支持的游戏
./build/Build-Bundle.ps1 -InstallOnly -Configuration Release -ModsPath "D:/Games/STS2-0.111.0/mods"
```

## 环境与维护

需要 .NET 9 SDK、Git、tar、Godot 4.5.1 Mono、0.115.0 游戏安装，以及一份 0.111.0 游戏引用程序集。两套游戏运行时分别安装兼容的 BaseLib，清单要求至少 3.4.8。Godot 导出沿用各自源码中的 `BasicExport` 预设，日志位于 `.artifacts/<配置>/godot-g<版本>.log`。

可在本地 `Directory.Build.props` 覆盖路径：

```xml
<Project>
  <PropertyGroup>
    <GodotPath>D:/Godot/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe</GodotPath>
    <Sts2Path>D:/STEAM/steamapps/common/Slay the Spire 2</Sts2Path>
    <StableSts2DataDir>D:/Games/STS2-0.111.0/data_sts2_windows_x86_64</StableSts2DataDir>
  </PropertyGroup>
</Project>
```

旧版维护分支从 `9234a74` 建立。旧版改动需要先提交到该分支，或用 `-p:StableSourceRef=<Git引用>` 指定快照。新版本直接使用 0.115.0 游戏程序集。修改主工作区 `mod_manifest.json` 的 `version` 会同步成品清单、启动器和两套实现 DLL 的模组版本。只检查当前实现的 C# 编译可加 `-p:BuildBundle=false`。
