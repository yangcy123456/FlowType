using System.Net.Http;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

class Flow : Form {
    [STAThread] static void Main(){
        using var mutex=new Mutex(true,@"Local\FlowType_Chinese_202612",out var first);
        ApplicationConfiguration.Initialize();
        if(first) Application.Run(new Flow()); else MessageBox.Show("流式输入已运行。切换版本前请先退出旧版。");
    }
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] keys,int size);
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort vk;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint flags;
    }
    static Input Key(ushort code,bool up=false,bool unicode=false)=> new Input{type=1,vk=unicode?(ushort)0:code,scan=unicode?code:(ushort)0,flags=(uint)((up?2:0)|(unicode?4:0))};
    static bool Emit(string s,int mode){
        var keys=new List<Input>();
        if(s=="\n"){
            if(mode==1) keys.Add(Key(16));
            keys.Add(Key(13)); keys.Add(Key(13,true));
            if(mode==1) keys.Add(Key(16,true));
        }else foreach(char c in s){ keys.Add(Key(c,false,true)); keys.Add(Key(c,true,true)); }
        return SendInput((uint)keys.Count,keys.ToArray(),40)==keys.Count;
    }
    static readonly Color teal=Color.FromArgb(0,110,104), ink=Color.FromArgb(25,46,63);
    const string LayoutPrompt="只整理段落、换行和空格，保留原文字词、数字和标点，仅输出正文。";
    TextBox source,result,prompt;
    Label state,count,aiState;
    CheckBox follow;
    ComboBox line,model;
    NumericUpDown delay;
    Button ask,settings;
    ApiProfile api=new();
    bool configuring;
    CancellationTokenSource requestCancel;
    ProgressBar progress;
    Process worker;
    bool active,paused,reading,waiting,cancelled;
    string pending="";
    int pos,mode,interval;
    IntPtr target;
    System.Windows.Forms.Timer timer=new(){Interval=50},retry=new(){Interval=160};
    T Put<T>(T c,int x,int y,int w,int h,string text="") where T:Control {
        c.SetBounds(x,y,w,h); c.Text=text; Controls.Add(c); return c;
    }
    Label Lab(string t,int x,int y,int w,int h=30)=>Put(new Label{TextAlign=ContentAlignment.MiddleLeft},x,y,w,h,t);
    Button Btn(string t,int x,int y,int w,Action fn,bool primary=false){
        var b=Put(new Button{FlatStyle=FlatStyle.Flat,BackColor=primary?teal:Color.White,ForeColor=primary?Color.White:ink,Cursor=Cursors.Hand},x,y,w,34,t);
        b.FlatAppearance.BorderColor=primary?teal:Color.FromArgb(195,211,218);
        b.Click+=(_,_)=>fn();return b;
    }
    TextBox Box(int x,int y,int w,int h,string hint)=>Put(new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=0,PlaceholderText=hint,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.White,ForeColor=ink},x,y,w,h);
    ComboBox SelectBox(int x,int y,int w,params string[] items){
        var c=Put(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},x,y,w,30);
        c.Items.AddRange(items); c.SelectedIndex=0;return c;
    }
    public Flow(){
        Text="流式输入   ·   FlowType"; StartPosition=FormStartPosition.CenterScreen;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Font=new Font("Microsoft YaHei UI",8.6f); BackColor=Color.FromArgb(243,247,248);ForeColor=ink;
        ClientSize=new Size(792,650);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;AutoScroll=true;
        Lab("流式输入",24,12,175,42).Font=new Font(Font.FontFamily,16,FontStyle.Bold);
        Lab("F8  开始     /     F9  暂停或继续     /     Esc  停止",310,19,465).ForeColor=teal;
        Lab("待输入原文",24,65,120).Font=new Font(Font,FontStyle.Bold);
        count=Lab("",144,65,130);
        follow=Put(new CheckBox{Checked=true},307,65,150,30,"跟随剪贴板");
        Btn("重新读取",466,62,120,()=>ReadClip());
        Btn("清空",596,62,76,()=>{follow.Checked=false;source.Clear();result.Clear();});
        Put(new CheckBox(),686,65,87,30,"置顶").CheckedChanged+=(s,_)=>TopMost=((CheckBox)s).Checked;
        source=Box(24,103,744,151,"复制文字后会显示在这里，也可以直接编辑。");
        source.TextChanged+=(_,_)=>{count.Text=source.TextLength+" 字符";if(!reading)follow.Checked=false;};
        follow.CheckedChanged+=(_,_)=>{if(follow.Checked)ReadClip();};
        Lab("间隔 ms",24,270,98);
        delay=Put(new NumericUpDown{Minimum=10,Maximum=2000,Increment=10},125,272,82,30);delay.Value=55;
        line=SelectBox(223,272,217,"换行转空格（默认）","Shift + Enter 换行","Enter 换行");
        Btn("3 秒后输入",455,267,131,Countdown,true);
        Btn("测试输入",596,267,105,TestWindow);
        Btn("停",711,267,57,()=>Stop("已停止"));
        progress=Put(new ProgressBar(),24,314,744,6);
        state=Lab("基础模式  ·  点入目标输入框，按 F8 或 Ctrl + Alt + V",24,325,748,32);state.ForeColor=teal;
        model=SelectBox(24,374,198,"API · 自定义接口","本地 Qwen3.5 0.8B","本地 Qwen3.5 2B");
        settings=Btn("API 设置",232,369,116,Configure);
        aiState=Lab("",360,372,410);
        aiState.AutoEllipsis=true;
        prompt=Put(new TextBox(),24,417,592,31,LayoutPrompt);
        ask=Btn("发送到 API",626,412,142,Ask,true);
        model.SelectedIndexChanged+=(_,_)=>RefreshMode();
        try{api=ApiProfile.Load();RefreshMode();}
        catch{aiState.Text="配置读取失败，请重新设置 API";}
        result=Box(24,459,744,122,"排版结果会显示在这里。请核对文字和段落后再采用。");
        Btn("复制结果",493,596,112,()=>{if(result.TextLength>0){follow.Checked=false;try{Clipboard.SetText(result.Text);}catch{aiState.Text="剪贴板忙，请重试";}}});
        Btn("采用结果",615,596,153,()=>{
            if(result.TextLength==0)return;
            follow.Checked=false;
            source.Text=result.Text;
            if(line.SelectedIndex==0 && result.Text.Contains('\n'))
                state.Text="当前换行会转为空格。要保留分段，请先在上方选择换行方式并试打。";
        },true);
        Lab("原文可编辑，编辑后自动关闭剪贴板跟随。",24,598,457);
        timer.Tick+=(_,_)=>TickInput();
        retry.Tick+=(_,_)=>{retry.Stop();if(follow.Checked&&!active&&!waiting)ReadClip(false);};
        Shown+=(_,_)=>{
            var f=RegisterHotKey(Handle,1,0x4000,119);var v=RegisterHotKey(Handle,2,0x4003,86);
            if(!f||!v)state.Text="可用启动方式："+(f?"F8  ":"")+(v?"Ctrl + Alt + V  ":"")+"倒计时";
            AddClipboardFormatListener(Handle);ReadClip();
        };
        FormClosing+=(_,_)=>{Stop("");RemoveClipboardFormatListener(Handle);foreach(int id in new[]{1,2})UnregisterHotKey(Handle,id);requestCancel?.Cancel();KillWorker();};
    }
    void TestWindow(){
        var test=new Form{Text="测试输入  ·  点击下方空白处后按 F8",Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(550,260)};
        test.Controls.Add(new TextBox{Multiline=true,MaxLength=0,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,PlaceholderText="在这里试打，确认速度和换行效果。"});
        test.Show(this);
    }
    bool ReadClip(bool again=true){
        try{reading=true;var value=Clipboard.GetText();if(api.Key.Length>0 && value.Contains(api.Key)){source.Clear();state.Text="剪贴板包含已配置的密钥，已忽略";return false;}source.Text=value;return true;}
        catch{source.Clear();state.Text="剪贴板忙，请重新复制";if(again)retry.Start();return false;}
        finally{reading=false;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x31D&&follow?.Checked==true)ReadClip();
        if(m.Msg==0x312)switch(m.WParam.ToInt32()){
            case 1:case 2:StartTyping();break;
            case 3:Pause();break;
            case 4:Stop("已停止");break;
        }
        base.WndProc(ref m);
    }
    int ticket;
    async void Countdown(){
        if(active||waiting||configuring)return;
        waiting=true;int t=++ticket;
        if(!RegisterHotKey(Handle,4,0x4000,27)){waiting=false;state.Text="Esc 被占用，请释放后重试";return;}
        for(int i=3;i>0;i--){state.Text=$"请点击目标输入框，{i} 秒后开始，Esc 取消";await Task.Delay(1000);if(t!=ticket)return;}
        waiting=false;UnregisterHotKey(Handle,4);StartTyping();
    }
    void StartTyping(){
        if(active||waiting||configuring)return;
        target=GetForegroundWindow();if(target==Handle||target==0){state.Text="请先点击其他窗口中的输入框";return;}
        if(follow.Checked&&!ReadClip())return;
        mode=line.SelectedIndex;interval=(int)delay.Value;
        pending=Regex.Replace(source.Text.ReplaceLineEndings("\n").Replace('\t',' '),@"[\x00-\x09\x0b-\x1f\x7f]","");
        if(mode==0)pending=pending.Replace('\n',' ');
        if(pending.Length==0){state.Text="没有可输入的文本";return;}
        if(!RegisterHotKey(Handle,4,0x4000,27)||!RegisterHotKey(Handle,3,0x4000,120)){Stop("Esc 或 F9 被占用，请释放后重试");return;}
        active=true;paused=false;pos=0;progress.Value=0;progress.Maximum=pending.Length;
        timer.Interval=100;timer.Start();state.Text="准备输入，请松开快捷键";
    }
    void Pause(){
        if(!active)return;
        if(paused&&GetForegroundWindow()!=target){state.Text="请返回原窗口按 F9 继续";return;}
        paused=!paused;state.Text=paused?"已暂停，回到原输入框按 F9 继续":"继续输入";
    }
    void Stop(string msg){
        ticket++;waiting=active=paused=false;timer.Stop();pending="";
        UnregisterHotKey(Handle,3);UnregisterHotKey(Handle,4);state.Text=msg;
    }
    void TickInput(){
        if(!active||paused)return;
        if(GetForegroundWindow()!=target){Stop("已切换窗口，输入已停止");return;}
        foreach(int key in new[]{1,2,16,17,18,91,92,119,120})if(GetAsyncKeyState(key)<0){if(key<=2)Stop("鼠标按下，已停止");return;}
        timer.Interval=interval;
        int len=StringInfo.GetNextTextElementLength(pending.AsSpan(pos));
        if(!Emit(pending.Substring(pos,len),mode)){Stop("目标拒绝输入，请检查窗口权限");return;}
        pos+=len;progress.Value=pos;state.Text=$"正在输入   {pos} / {pending.Length}";
        if(pos==pending.Length)Stop($"输入事件已发送完毕，共 {pos} 个字符");
    }
    void RefreshMode(){
        ask.Text=model.SelectedIndex==0?"发送到 API":"发送给 Qwen";
        aiState.Text=model.SelectedIndex!=0?"仅在本机处理原文":api.Address==""?"可用 DeepSeek 或本地 Qwen 整理排版":
            $"{api.Endpoint().Authority}  ·  {api.Model}";
    }
    void Configure(){
        if(active||waiting||requestCancel!=null)return;
        configuring=true;
        follow.Checked=false;
        try{
            using var dialog=new ApiSettings(api);
            if(dialog.ShowDialog(this)==DialogResult.OK){
                api=dialog.Profile;
                model.SelectedIndex=0;
                if(api.Key.Length>0 && source.Text.Contains(api.Key,StringComparison.Ordinal))source.Clear();
                RefreshMode();
            }
        }finally{configuring=false;}
    }
    void KillWorker(){try{if(worker!=null&&!worker.HasExited)worker.Kill(true);}catch{}}
    async Task<string> LocalReply(string instruction,string text,CancellationToken token){
        var file=Path.Combine(ApiProfile.DirectoryPath,"local.json");
        if(!File.Exists(file))throw new InvalidDataException("请按 README 配置 local.json");
        using var paths=JsonDocument.Parse(File.ReadAllText(file));
        var python=paths.RootElement.GetProperty("python").GetString();
        var path=paths.RootElement.GetProperty(model.SelectedIndex==1?"small":"standard").GetString();
        if(!File.Exists(python)||!Directory.Exists(path))throw new InvalidDataException("请检查本机 Python 和模型路径");
        var data=JsonSerializer.Serialize(new{path,instruction,text});
        var info=new ProcessStartInfo(python){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        info.Environment["PYTHONUTF8"]="1";info.ArgumentList.Add("-B");info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"qwen.py"));
        worker=Process.Start(info);
        var output=worker.StandardOutput.ReadToEndAsync();var err=worker.StandardError.ReadToEndAsync();
        await worker.StandardInput.WriteAsync(data.AsMemory(),token);worker.StandardInput.Close();
        await worker.WaitForExitAsync(token);
        var reply=await output;await err;
        if(worker.ExitCode!=0||string.IsNullOrWhiteSpace(reply))throw new InvalidDataException("本地生成失败，请检查环境或缩短原文");
        return reply.TrimEnd().ReplaceLineEndings();
    }
    async void Ask(){
        if(requestCancel!=null){cancelled=true;requestCancel.Cancel();KillWorker();return;}
        bool remote=model.SelectedIndex==0;
        if(remote && api.Address==""){Configure();return;}
        if(string.IsNullOrWhiteSpace(source.Text)||string.IsNullOrWhiteSpace(prompt.Text)){aiState.Text="请填写原文和指令";return;}
        if(api.Key.Length>0 && (source.Text.Contains(api.Key)||prompt.Text.Contains(api.Key))){
            aiState.Text="原文或指令中含密钥，已阻止发送";return;
        }
        string instruction=prompt.Text,text=source.Text;
        follow.Checked=false;cancelled=false;result.Clear();
        requestCancel=new CancellationTokenSource();
        model.Enabled=settings.Enabled=false;
        ask.Text="取消生成";
        try{
            aiState.Text=remote?"正在请求 "+api.Endpoint().Authority:"正在本机加载模型并生成…";
            var reply=remote?await api.Complete(instruction,text,requestCancel.Token):
                await LocalReply(instruction,text,requestCancel.Token);
            requestCancel.Token.ThrowIfCancellationRequested();
            result.Text=reply;
            bool changed=instruction==LayoutPrompt &&
                Regex.Replace(text,@"\s","")!=Regex.Replace(reply,@"\s","");
            aiState.Text=changed?"注意：模型改动了正文，请核对后再采用":source.Text==text?"已完成，请核对后再采用":"原文已变化，结果对应发送时的文本";
        }catch(OperationCanceledException){aiState.Text=cancelled?"已取消":"请求超时，请重试";}
        catch(HttpRequestException e){aiState.Text=e.StatusCode switch{
            System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden=>"鉴权失败，请检查密钥和权限",
            System.Net.HttpStatusCode.TooManyRequests=>"请求过多或额度不足，请稍后重试",
            null=>"网络连接失败，请检查地址和网络",
            _=>$"接口返回 HTTP {(int)e.StatusCode}，请核对地址与模型"};}
        catch(InvalidDataException ex){aiState.Text=ex.Message;}
        catch{aiState.Text=cancelled?"已取消":remote?"响应格式不兼容，请检查接口":"本机模型配置或运行环境异常";}
        finally{
            worker?.Dispose();worker=null;requestCancel.Dispose();requestCancel=null;
            ask.Text=remote?"发送到 API":"发送给 Qwen";
            model.Enabled=settings.Enabled=true;
        }
    }
}
