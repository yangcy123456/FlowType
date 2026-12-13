# FlowType · 流式输入

**学习通网页版里能打字，却粘贴不了？** 在 Windows 上复制文字，点进学习通输入框，按 **F8** 即可尝试逐字输入。基础功能离线可用，无需配置 API 或本地模型。

**复制的文字断行错乱？** 可以用本地 Qwen 或 DeepSeek API 整理段落、换行和空格。核对预览后再采用，原文不会自动替换。

[下载 Windows 版](https://github.com/yangcy123456/FlowType/releases/latest) · [安装与快捷键](#快速开始) · [API 设置](#api-设置)

## 在学习通网页版使用

1. 启动 FlowType，复制一小段文字，核对「待输入原文」中的内容。
2. 点击学习通网页上允许手动输入的文本框，确认光标闪烁，按 **F8** 或 **Ctrl + Alt + V**。
3. 先试打几个字。按 **F9** 暂停或继续，按 **Esc** 停止。若出现漏字，可把间隔从 55 毫秒调到 100 毫秒再试。

FlowType 通过 Windows 逐字发送键盘输入，不触发网页粘贴事件。默认将换行转为空格，避免按回车误提交。

> **兼容性说明**　已在 Chrome 本地测试页验证禁用粘贴的普通输入框和富文本编辑器。学习通实际页面尚未实测，是否可用取决于具体编辑器能否接收模拟按键。请遵守课程和平台的使用规则。

## 快速开始

从 [Releases](https://github.com/yangcy123456/FlowType/releases) 下载 Windows 压缩包，完整解压后运行「流式输入.exe」。需要 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)。切换版本前请先退出旧版。

1. 复制正文，上方会显示待输入文本。也可以直接编辑，编辑后会关闭「跟随剪贴板」。
2. 点击「测试输入」试打，或将光标放进其他窗口的输入框。
3. 按 **F8** 或 **Ctrl + Alt + V** 开始。按 **F9** 暂停或继续，按 **Esc** 停止。热键冲突时可用「3 秒后输入」。
4. 默认每个字符间隔 55 毫秒，换行和 Tab 转为空格。可选的 Enter 和 Shift + Enter 可能触发提交，请先试打。

输入使用触发时的文本快照。前台窗口变化时会停止，同一页面内切换输入框可能无法检测。某些应用会拒绝模拟按键。请确认光标和内容，并遵守目标应用的使用规则。

## 用 Qwen 或 DeepSeek 整理排版

默认指令要求保留原文字词、数字和标点，只调整空格、断行和段落。若模型改动了非空白字符，使用默认指令时界面会提示核对。

- **本地 Qwen**　从下拉框选择已配置的模型，点击「发送给 Qwen」。原文在本机处理。
- **DeepSeek API**　点击「API 设置」→「填入 DeepSeek」，输入自己的 API Key 并保存。预设使用 `https://api.deepseek.com` 和 `deepseek-flash`，也可按[官方文档](https://api-docs.deepseek.com/zh-cn/)更改模型。点击「发送到 API」后，指令和原文将发送给 DeepSeek，可能产生费用。

核对下方预览后，点击「采用结果」。要保留分段，请在输入前选择目标编辑器支持的换行方式，并确认不会触发提交。默认的「换行转空格」会合并段落。

## API 设置

支持 OpenAI 兼容的 Chat Completions 接口。点击「API 设置」填写以下三项。

| 字段 | 填法 |
| --- | --- |
| 接口地址 | 服务商给出的基础地址，如 https://api.example.com/v1，或以 /chat/completions 结尾的完整地址 |
| 模型 ID | 服务商指定的准确模型名 |
| API Key | 通过 Bearer 方式鉴权。无需鉴权时可留空 |

远程接口要求 HTTPS。本机服务可用 http://127.0.0.1:端口/v1。请保留服务商要求的路径前缀。更改接口地址会清空旧密钥。打开设置会关闭剪贴板跟随，复制正文后可重新勾选。

保存后检查原文和处理指令，再点击「发送到 API」。程序仅发送当前指令和原文，等待一次完整回复。可以取消等待。结果显示在下方，点击「采用结果」才会替换上方原文，之后由用户触发输入。服务商可能计费或留存数据，请自行核对服务条款。

## 数据与隐私

- 基础输入不会联网。程序不保存剪贴板历史或对话。跟随开启时，复制的内容可能显示在主窗口。
- 配置保存在当前用户的 %LOCALAPPDATA%\FlowType\api.dat，用 Windows DPAPI 加密。默认仅在内存中保留密钥，退出后需重新填写。勾选记住密钥后会加密保存。点「清除配置」可删除本地 API 配置。
- 不要把配置文件、密钥、真实原文、测试输出或含个人信息的截图提交到仓库。加密不能防止同一 Windows 用户下运行的其他程序读取数据。

## 可选的本地 Qwen

准备装有 PyTorch 和支持 Qwen3.5 的 Transformers 的 Python 环境，以及本地 Hugging Face 格式模型。在 %LOCALAPPDATA%\FlowType 下创建 local.json。以下路径仅为示例，按实际安装位置替换。

```json
{
  "python": "C:/Models/venv/Scripts/python.exe",
  "small": "C:/Models/Qwen3.5-0.8B",
  "standard": "C:/Models/Qwen3.5-2B"
}
```

在下拉框选择本地模型，点击「发送给 Qwen」。模型按需加载，生成结束释放进程。输入含模板上限 8192 tokens，生成上限 1024 tokens。长文请分段核对。模型文件与 Python 环境不随安装包分发。

## 构建和测试

Windows x64，.NET 10 SDK。在仓库根目录执行以下命令。

```powershell
dotnet run --project tests/Checks.csproj
dotnet publish Flow.csproj -c Release --no-self-contained -o dist
```

测试使用本机临时 HTTP 服务、随机测试密钥与独立临时目录，不读取用户 API 配置。发布时保留 dist 内的配套文件。
