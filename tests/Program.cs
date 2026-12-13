using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

static void Check(bool ok) { if (!ok) throw new Exception("Check failed"); }
using var server=new TcpListener(IPAddress.Loopback,0);
server.Start();
var address=$"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/v1";
var profile=new ApiProfile(address,"test-model",Guid.NewGuid().ToString("N"));
Check(profile.Endpoint().AbsolutePath=="/v1/chat/completions");
Check((profile with {Address=address+"/chat/completions/"}).Endpoint()==profile.Endpoint());
foreach(var bad in new[]{"http://example.org","https://a:b@example.org","https://example.org/?key=value","file:///temp"}){
    try{(profile with{Address=bad}).Endpoint();throw new Exception("Unsafe URL accepted");}
    catch(ArgumentException){}
}
async Task Respond(int status,string payload){
    using var client=await server.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10));
    using var stream=client.GetStream();
    using var reader=new StreamReader(stream,Encoding.UTF8);
    Check((await reader.ReadLineAsync()).StartsWith("POST /v1/chat/completions "));
    bool authorized=false;
    int size=0;
    while(await reader.ReadLineAsync() is {Length:>0} line){
        if(line=="Authorization: Bearer "+profile.Key)authorized=true;
        if(line.StartsWith("Content-Length:"))size=int.Parse(line.Split(':')[1]);
    }
    Check(authorized);
    if(size==0)size=Convert.ToInt32(await reader.ReadLineAsync(),16);
    var buf=new char[size];
    Check(await reader.ReadBlockAsync(buf.AsMemory())==size);
    var json=JsonDocument.Parse(new string(buf)).RootElement;
    Check(json.GetProperty("model").GetString()==profile.Model);
    Check(json.GetProperty("messages")[0].GetProperty("content").GetString()=="校对\n\n原文：\n测试");
    var bytes=Encoding.UTF8.GetBytes(payload);
    var headers=$"HTTP/1.1 {status} Test\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: {bytes.Length}\r\nLocation: {address}/other\r\n\r\n";
    await stream.WriteAsync(Encoding.ASCII.GetBytes(headers));
    await stream.WriteAsync(bytes);
}
foreach(int status in new[]{200,401,307}){
    var listener=Respond(status,"""{"choices":[{"message":{"content":"处理成功"}}]}""");
    try{
        var answer=await profile.Complete("校对","测试",CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(12));
        Check(status==200 && answer=="处理成功");
    }catch(HttpRequestException ex){Check((int)ex.StatusCode==status && status!=200);}
    await listener;
}
try{await profile.Complete("校对","测试",new CancellationToken(true));throw new Exception("Cancel failed");}
catch(OperationCanceledException){}
Console.WriteLine("PASS URL validation, routing, auth, Chinese request/response, 401, no redirects, cancellation");

Exception uiError=null;
var ui=new Thread(()=>{
    try{
        using var dialog=new ApiSettings(profile);
        dialog.Shown+=(_,_)=>{
            try{
                dialog.Controls.OfType<Button>().Single(b=>b.Text=="填入 DeepSeek").PerformClick();
                var fields=dialog.Controls.OfType<TextBox>().OrderBy(b=>b.Top).ToArray();
                Check(fields[0].Text=="https://api.deepseek.com");
                Check(fields[1].Text=="deepseek-flash");
                Check(fields[2].UseSystemPasswordChar && fields[2].Text=="");
                Check((profile with {Address=fields[0].Text}).Endpoint().AbsoluteUri=="https://api.deepseek.com/chat/completions");
            }catch(Exception ex){uiError=ex;}
            finally{dialog.Close();}
        };
        dialog.ShowDialog();
    }catch(Exception ex){uiError=ex;}
});
ui.SetApartmentState(ApartmentState.STA);
ui.Start();ui.Join();
if(uiError!=null)throw uiError;
Console.WriteLine("PASS DeepSeek preset, endpoint and credential reset");
var tmp=Directory.CreateTempSubdirectory("FlowType-test-");
ApiProfile.DirectoryPath=tmp.FullName;
try{
    (profile with {Remember=true}).Save();
    Check(ApiProfile.Load().Key==profile.Key);
    Check(!Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(tmp.FullName,"api.dat"))).Contains(profile.Key));
    profile.Save();
    Check(ApiProfile.Load().Key=="" && ApiProfile.Load().Model==profile.Model);
    ApiProfile.Forget();
    Check(ApiProfile.Load()==new ApiProfile());
    Console.WriteLine("PASS encrypted storage, session-only key, forget");
}finally{ApiProfile.Forget();tmp.Delete();}
