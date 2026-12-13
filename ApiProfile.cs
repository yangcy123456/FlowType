using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

internal record ApiProfile(string Address="", string Model="", string Key="", bool Remember=false)
{
    internal static string DirectoryPath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlowType");
    static string FilePath => Path.Combine(DirectoryPath, "api.dat");
    public static ApiProfile Load() => !File.Exists(FilePath) ? new() :
        JsonSerializer.Deserialize<ApiProfile>(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser)) ?? new();

    public void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(Remember ? this : this with { Key = "" });
        var temp = FilePath + ".tmp";
        File.WriteAllBytes(temp, ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
        File.Move(temp, FilePath, true);
    }

    public static void Forget() => File.Delete(FilePath);

    public Uri Endpoint()
    {
        if (!Uri.TryCreate(Address, UriKind.Absolute, out var url) ||
            !(url.Scheme=="https" || (url.Scheme=="http" && url.IsLoopback)) ||
            url.Host.Length==0 || url.UserInfo!="" || url.Query!="" || url.Fragment!="")
            throw new ArgumentException("请输入 HTTPS 地址或本机 HTTP 地址，不含账号、查询参数或片段。");
        if (string.IsNullOrWhiteSpace(Model)) throw new ArgumentException("请填写服务商提供的模型 ID。");
        if (Key.Any(c=>c<33||c>126)) throw new ArgumentException("密钥含有空格或无效字符。");
        string baseUrl = url.AbsoluteUri.TrimEnd('/');
        return new Uri(baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? baseUrl : baseUrl + "/chat/completions");
    }

    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false })
        { Timeout=TimeSpan.FromMinutes(3), MaxResponseContentBufferSize=4*1024*1024 };

    public async Task<string> Complete(string instruction, string text, CancellationToken token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint());
        if (Key.Length>0) req.Headers.Authorization=new AuthenticationHeaderValue("Bearer", Key);
        req.Content=JsonContent.Create(new {
            model=Model, stream=false,
            messages=new [] { new { role="user", content=instruction+"\n\n原文：\n"+text } }
        });
        using var response=await Client.SendAsync(req, token);
        response.EnsureSuccessStatusCode();
        using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        var choices=json.RootElement.GetProperty("choices");
        if (choices.GetArrayLength()==0) throw new JsonException();
        var choice=choices[0];
        if (choice.TryGetProperty("finish_reason",out var finish) && finish.GetString()=="length")
            throw new InvalidDataException("回复被截断，请缩短原文后重试。");
        var reply=choice.GetProperty("message").GetProperty("content").GetString();
        if(string.IsNullOrWhiteSpace(reply)) throw new JsonException();
        return reply.TrimEnd().ReplaceLineEndings();
    }
}
