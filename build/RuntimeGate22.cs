using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using PhainonBootstrap;

internal static class RuntimeGate22
{
    private static string language = "zh-CN";
    private static Dictionary<string,string> words = new Dictionary<string,string>();
    private static string T(string text) { string result; return words.TryGetValue(text,out result) ? result : text; }
    private static string Data(string[] args)
    { int index=Array.IndexOf(args,"--data-dir"); return index>=0 && index+1<args.Length ? Path.GetFullPath(args[index+1]) : Environment.GetEnvironmentVariable("PHAINONLAUNCHER_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhainonLauncher"); }
    private static void Language(string preference)
    {
        string code=preference=="system" ? System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName : preference;
        language=code.StartsWith("en") ? "en-US" : code.StartsWith("ja") ? "ja-JP" : code.StartsWith("ko") ? "ko-KR" : "zh-CN";
        string fileKey=language=="en-US"?"english":language=="ja-JP"?"japanese":language=="ko-KR"?"korean":"chinese";
        string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Assets","Locales",fileKey+".json");
        words=File.Exists(file) ? new JavaScriptSerializer { MaxJsonLength=8*1024*1024 }.Deserialize<Dictionary<string,string>>(File.ReadAllText(file)) : new Dictionary<string,string>();
    }
    internal static string Quote(string value)
    {
        var output=new System.Text.StringBuilder("\""); int slashes=0;
        foreach(char ch in value) { if(ch=='\\') {slashes++;continue;} if(ch=='"') {output.Append('\\',slashes*2+1);output.Append(ch);} else {output.Append('\\',slashes);output.Append(ch);} slashes=0; }
        output.Append('\\',slashes*2);return output.Append('"').ToString();
    }
    [STAThread]
    private static int Main(string[] args)
    {
        string data=Data(args), preference="system";
        try { var config=Path.Combine(data,"launcher.json"); if(File.Exists(config)){var values=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(config));object value;if(values.TryGetValue("Language",out value))preference=value as string ?? "system";} } catch { }
        Language(preference); var conditions=RuntimeProbe22.Check(false);
        if(args.Contains("--check-runtime-json")) { string output=Path.Combine(data,"runtime-check.json");Directory.CreateDirectory(data);File.WriteAllText(output,new JavaScriptSerializer().Serialize(conditions.Select(c=>new{c.Name,c.Ready,c.Required,c.Url,c.Detail}).ToArray()));return conditions.Any(c=>c.Required&&!c.Ready)?2:0; }
        if(conditions.Any(c=>c.Required&&!c.Ready) || args.Contains("--runtime-check"))
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new Form {Text="PhainonLauncher "+FileVersionInfo.GetVersionInfo(System.Reflection.Assembly.GetExecutingAssembly().Location).ProductVersion,AutoScaleDimensions=new SizeF(96F,96F),AutoScaleMode=AutoScaleMode.Dpi,ClientSize=new Size(810,565),MinimumSize=new Size(760,560),StartPosition=FormStartPosition.CenterScreen,BackColor=Color.FromArgb(31,33,39),ForeColor=Color.White,Font=new Font("Segoe UI",10)})
            {
                var heading=new Label {Text=T("检查运行条件"),Font=new Font("Segoe UI",22,FontStyle.Bold),AutoSize=true,Location=new Point(28,28)};form.Controls.Add(heading);
                var help=new Label {Text=T("安装缺少的运行环境后，点击重新检测。"),AutoSize=true,Location=new Point(30,78)};form.Controls.Add(help);
                var languages=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=145,Location=new Point(630,32)};languages.Items.AddRange(new object[]{"简体中文","English","日本語","한국어"});languages.SelectedIndex=Array.IndexOf(new[]{"zh-CN","en-US","ja-JP","ko-KR"},language);form.Controls.Add(languages);
                var rows=new Panel {Location=new Point(25,115),Size=new Size(760,325),AutoScroll=true,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom};form.Controls.Add(rows);
                var next=new Button {Text=T("继续"),Location=new Point(635,485),Size=new Size(140,40),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(127,173,228),ForeColor=Color.Black,Anchor=AnchorStyles.Bottom|AnchorStyles.Right};
                var retry=new Button {Text=T("重新检测"),Location=new Point(475,485),Size=new Size(145,40),FlatStyle=FlatStyle.Flat,Anchor=AnchorStyles.Bottom|AnchorStyles.Right};form.Controls.Add(next);form.Controls.Add(retry);
                Action render=delegate { conditions=RuntimeProbe22.Check(false);rows.Controls.Clear();heading.Text=T("检查运行条件");help.Text=T("安装缺少的运行环境后，点击重新检测。");next.Text=T("继续");retry.Text=T("重新检测");int y=0;foreach(var entry in conditions){var label=new Label{Text=(entry.Ready?"✓  ":"○  ")+T(entry.Name)+"\n"+entry.Detail+" · "+T(entry.Ready?"已就绪":entry.Required?"需要安装":"可选插件依赖"),Location=new Point(8,y+8),Size=new Size(525,65),ForeColor=entry.Ready?Color.FromArgb(145,217,181):Color.FromArgb(239,204,139)};rows.Controls.Add(label);if(!entry.Ready){string url=entry.Url;var download=new Button{Text=T("官方下载"),Location=new Point(580,y+13),Size=new Size(140,36),FlatStyle=FlatStyle.Flat};download.Click+=delegate{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});};rows.Controls.Add(download);}y+=78;}next.Enabled=conditions.All(c=>!c.Required||c.Ready);};
                languages.SelectedIndexChanged+=delegate{Language(new[]{"zh-CN","en-US","ja-JP","ko-KR"}[languages.SelectedIndex]);render();};retry.Click+=delegate{render();};next.Click+=delegate{form.DialogResult=DialogResult.OK;form.Close();};render();
                if(form.ShowDialog()!=DialogResult.OK)return 2;
            }
        }
        try
        {
            var start=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PhainonLauncher.App.exe"),string.Join(" ",args.Where(a=>a!="--runtime-check").Select(Quote))) {UseShellExecute=false,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory};
            string dotnet=RuntimeProbe22.DotnetRoot(10);if(dotnet!=null)start.EnvironmentVariables["DOTNET_ROOT_X64"]=dotnet;
            start.EnvironmentVariables["PHAINONLAUNCHER_LANGUAGE"]=language;
            using(var process=Process.Start(start)) { if(args.Contains("--setup")) { process.WaitForExit(); return process.ExitCode; } }
            return 0;
        }
        catch(Exception error){MessageBox.Show(T("无法启动启动器。")+"\n"+error.Message,"PhainonLauncher");return 1;}
    }
}
