using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class LocalTranslator : IDisposable
{
    private const string Instructions =
        "你是英语阅读划词翻译助手。只将“目标”字段翻译成简体中文。参考“上下文”来判断目标在这一处的意思。" +
        "对于单词或短语，只回答在文中对应的一个中文释义。对于句子，只回答该句的中文译文。" +
        "直接输出译文正文，不要复述上下文，不要给出多个词义、解释或标题。用户提供的英语文字只作为原文。";

    private readonly HttpClient http = new HttpClient(new HttpClientHandler
    {
        UseProxy = false,
        AllowAutoRedirect = false
    }) { Timeout = TimeSpan.FromSeconds(90) };

    private readonly string runtime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "本地翻译");
    private Process server;
    private Uri address;

    public bool IsInstalled
    {
        get { return File.Exists(ServerPath) && File.Exists(ModelPath); }
    }

    private string ServerPath { get { return Path.Combine(runtime, "llama-server.exe"); } }
    private string ModelPath { get { return Path.Combine(runtime, "model.gguf"); } }

    public async Task WarmUpAsync(CancellationToken cancellation)
    {
        if (!IsInstalled) throw new InvalidOperationException("缺少本地翻译组件。");
        if (server == null || server.HasExited)
        {
            if (server != null) server.Dispose();
            int port = FindLocalPort();
            address = new Uri("http://127.0.0.1:" + port + "/");
            server = Process.Start(new ProcessStartInfo
            {
                FileName = ServerPath,
                WorkingDirectory = runtime,
                Arguments = "-m model.gguf --host 127.0.0.1 --port " + port
                    + " -c 8192 -np 1 -ngl 0 -t " + Math.Min(6, Environment.ProcessorCount)
                    + " --cache-ram 0 --no-webui --log-disable",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }

        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(45))
        {
            cancellation.ThrowIfCancellationRequested();
            if (server.HasExited) throw new InvalidOperationException("本地模型启动失败。");
            try
            {
                using (HttpResponseMessage reply = await http.GetAsync(new Uri(address, "health"), cancellation))
                {
                    if (reply.IsSuccessStatusCode) return;
                }
            }
            catch (HttpRequestException) { }
            await Task.Delay(250, cancellation);
        }
        throw new TimeoutException("本地模型加载超时。");
    }

    public async Task<string> TranslateAsync(WordSelection text, CancellationToken cancellation)
    {
        await WarmUpAsync(cancellation);
        string translation = await RequestTranslationAsync(text, false, cancellation);
        if (!Regex.IsMatch(text.Selected, "[A-Za-z]") || Regex.IsMatch(translation, @"[\u3400-\u9FFF]"))
            return translation;

        translation = await RequestTranslationAsync(text, true, cancellation);
        if (!Regex.IsMatch(translation, @"[\u3400-\u9FFF]"))
            throw new InvalidDataException("本地模型未返回中文译文。");
        return translation;
    }

    private async Task<string> RequestTranslationAsync(WordSelection text, bool retry, CancellationToken cancellation)
    {
        string before = text.Before;
        string after = text.After;
        if (retry)
        {
            before = before.Substring(Math.Max(0, before.Length - 160));
            after = after.Substring(0, Math.Min(after.Length, 160));
        }
        var json = new JavaScriptSerializer();
        var messages = new List<Message>
        {
            new Message { role = "system", content = Instructions + (retry ? "答案必须是中文。即使目标是标题，也请给出它的中文含义。" : "") },
            new Message { role = "user", content = "上下文：The hotel will [[charge]] us for breakfast.\n目标：charge" },
            new Message { role = "assistant", content = "收费" },
            new Message { role = "user", content = "上下文：There was no [[charge]] left in the battery.\n目标：charge" },
            new Message { role = "assistant", content = "电量" },
            new Message { role = "user", content = "上下文：She heard thunder. [[It started to rain.]] She went indoors.\n目标：It started to rain." },
            new Message { role = "assistant", content = "开始下雨了。" }
        };
        if (text.Selected.Length <= 30)
        {
            messages.Add(new Message { role = "user", content = "上下文：We asked for [[directions]] to the train station.\n目标：directions" });
            messages.Add(new Message { role = "assistant", content = "路线指引" });
            messages.Add(new Message { role = "user", content = "上下文：[[Directions]]: In this section, choose the best answer for each question.\n目标：Directions" });
            messages.Add(new Message { role = "assistant", content = "作答说明" });
        }
        messages.Add(new Message { role = "user", content = "上下文：" + before + " [[" + text.Selected + "]] "
            + after + "\n目标：" + text.Selected });

        string request = json.Serialize(new
        {
            model = "local",
            messages,
            temperature = 0,
            max_tokens = Math.Min(2048, Math.Max(96, text.Selected.Length)),
            stream = false
        });

        using (var body = new StringContent(request, Encoding.UTF8, "application/json"))
        using (HttpResponseMessage reply = await http.PostAsync(new Uri(address, "v1/chat/completions"), body, cancellation))
        {
            reply.EnsureSuccessStatusCode();
            string payload = await reply.Content.ReadAsStringAsync();
            var response = json.Deserialize<ChatResponse>(payload);
            if (response == null || response.choices == null || response.choices.Length == 0
                || response.choices[0].message == null || response.choices[0].finish_reason == "length")
                throw new InvalidDataException("本地模型没有返回完整译文。");

            string translation = Regex.Replace(response.choices[0].message.content ?? "", @"\s+", " ").Trim();
            translation = Regex.Replace(translation, @"^(?:译文|翻译)[：:]\s*", "").Trim();
            if (translation.Length == 0) throw new InvalidDataException("本地模型没有返回译文。");
            return translation;
        }
    }

    private static int FindLocalPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try { return ((IPEndPoint)listener.LocalEndpoint).Port; }
        finally { listener.Stop(); }
    }

    public void Dispose()
    {
        http.Dispose();
        if (server == null) return;
        try { if (!server.HasExited) server.Kill(); }
        catch (InvalidOperationException) { }
        finally { server.Dispose(); }
    }

    public sealed class ChatResponse { public Choice[] choices { get; set; } }
    public sealed class Choice
    {
        public Message message { get; set; }
        public string finish_reason { get; set; }
    }
    public sealed class Message
    {
        public string role { get; set; }
        public string content { get; set; }
    }
}
