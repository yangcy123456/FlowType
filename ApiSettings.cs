internal sealed class ApiSettings : Form
{
    internal ApiProfile Profile { get; private set; }
    public ApiSettings(ApiProfile current)
    {
        Profile=current;
        Text="API 设置  ·  Chat Completions";
        Font=new Font("Microsoft YaHei UI",9);
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;
        MaximizeBox=MinimizeBox=false;
        ClientSize=new Size(570,432);
        BackColor=Color.FromArgb(243,247,248);
        ForeColor=Color.FromArgb(25,46,63);
        void Caption(string text,int y) => Controls.Add(new Label{Text=text,Left=22,Top=y,Width=527,Height=28});
        TextBox Field(string value,string hint,int y){
            var box=new TextBox{Text=value,PlaceholderText=hint,Left=22,Top=y,Width=525};
            Controls.Add(box);
            return box;
        }
        Caption("接口地址  ·  按服务商要求填写",18);
        var url=Field(current.Address,"https://api.example.com/v1",50);
        Caption("模型 ID",94);
        var model=Field(current.Model,"填写服务商提供的模型名称",125);
        Caption("API Key  ·  无需鉴权的本地服务可以留空",168);
        var key=Field(current.Key,"粘贴密钥",199);
        key.UseSystemPasswordChar=true;
        var remember=new CheckBox{Text="在此 Windows 账户下加密保存密钥",Left=22,Top=241,Width=525,Height=30,Checked=current.Remember};
        Controls.Add(remember);
        Caption("只有点击「发送到 API」时才会发送指令和原文。",285);
        Caption("剪贴板跟随已关闭。复制正文后，可在主窗口重新勾选。",316);
        Button ActionButton(string text,int x,int width){
            var b=new Button{Text=text,Left=x,Top=370,Width=width,Height=38,FlatStyle=FlatStyle.Flat,BackColor=Color.White};
            Controls.Add(b);return b;
        }
        var deepSeek=ActionButton("填入 DeepSeek",362,185);
        deepSeek.Top=7;
        deepSeek.Click+=(_,_)=>{
            url.Text="https://api.deepseek.com";
            model.Text="deepseek-flash";
            key.Focus();
        };
        var forget=ActionButton("清除配置",22,120);
        var cancel=ActionButton("取消",311,105);
        var save=ActionButton("保存",427,120);
        save.BackColor=Color.FromArgb(0,110,104);save.ForeColor=Color.White;
        cancel.DialogResult=DialogResult.Cancel;
        CancelButton=cancel;
        AcceptButton=save;
        // A changed endpoint must never silently receive an existing credential.
        url.TextChanged+=(_,_)=>{if(key.TextLength>0) key.Clear();};
        forget.Click+=(_,_)=>{
            try {ApiProfile.Forget();Profile=new();DialogResult=DialogResult.OK;}
            catch {MessageBox.Show(this,"无法清除配置，请检查本机文件权限。");}
        };
        save.Click+=(_,_)=>{
            try {
                var updated=new ApiProfile(url.Text.Trim(),model.Text.Trim(),key.Text.Trim(),remember.Checked);
                updated.Endpoint();
                updated.Save();
                Profile=updated;
                DialogResult=DialogResult.OK;
            }catch(ArgumentException ex){MessageBox.Show(this,ex.Message,"检查配置");}
            catch{MessageBox.Show(this,"无法保存到本机，请检查文件权限。");}
        };
    }
}
