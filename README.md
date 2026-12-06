# Word 划词翻译

Windows 桌面工具。在 Microsoft Word 或 WPS 文字中选中英文，程序将选区及附近文字交给本机翻译服务，并在选区旁显示简体中文译文。系统托盘菜单可暂停或退出。

## 编译与运行

在项目根目录运行 PowerShell 命令。

```powershell
New-Item -ItemType Directory -Force bin | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /out:bin\Word划词翻译.exe /reference:System.Windows.Forms.dll,System.Drawing.dll,System.Net.Http.dll,System.Web.Extensions.dll,Microsoft.CSharp.dll 源代码\Program.cs 源代码\LocalTranslator.cs 源代码\WordSelection.cs
```

从官方渠道准备与程序参数兼容的 llama.cpp Windows x64 CPU 运行时及配套 DLL，放入 bin/本地翻译/。下载 [Qwen Q4_K_M GGUF](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/blob/main/qwen2.5-1.5b-instruct-q4_k_m.gguf)，核对 SHA-256 后以 model.gguf 保存到同一目录。打开 Word 或 WPS 文档，启动新编译的程序并选中英文。首次使用需等待模型加载。

服务绑定到 127.0.0.1。来源、风险和许可见[第三方组件](THIRD_PARTY.md)。应用源码许可待权利人确认。
